using System;
using System.Threading;
using static System.Math;

namespace Assets.Scripts.Vizzy.Launch
{
    // Immutable snapshots in game coordinates. No scene or Unity objects on the search thread.
    internal readonly struct D3
    {
        public readonly double X, Y, Z;
        public D3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public double Length => Sqrt(Dot(this));
        public D3 Unit => this / Max(Length, 1e-25);
        public double Dot(D3 b) => X*b.X + Y*b.Y + Z*b.Z;
        public D3 Cross(D3 b) => new D3(Y*b.Z-Z*b.Y, Z*b.X-X*b.Z, X*b.Y-Y*b.X);
        public static D3 operator +(D3 a, D3 b) => new D3(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
        public static D3 operator -(D3 a, D3 b) => new D3(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
        public static D3 operator *(D3 a, double k) => new D3(a.X*k,a.Y*k,a.Z*k);
        public static D3 operator /(D3 a, double k) => a*(1/k);
    }

    internal readonly struct State
    {
        public readonly D3 R, V;
        public State(D3 position, D3 velocity) { R=position; V=velocity; }
        public double Peri(double mu)
        {
            var h=R.Cross(V);
            return h.Dot(h)/mu/(1+(V.Cross(h)/mu-R.Unit).Length);
        }
    }

    internal sealed class Track
    {
        public readonly double Mu, Axis, E, Rate, Period, Epoch;
        public readonly D3 Normal;
        private readonly D3 x, y;
        private readonly double mean, b;
        public Track(State initial, double mu, double epoch)
        {
            Mu=mu; Epoch=epoch;
            var r=initial.R; var v=initial.V;
            var h=r.Cross(v);
            Normal=h.Unit;
            Axis=1/(2/r.Length-v.Dot(v)/mu);
            var ecc=v.Cross(h)/mu-r.Unit;
            E=ecc.Length;
            if (!(E<.999999 && Axis>0 && mu>0 && h.Length>0)) throw new ArgumentException(L.T("需要稳定的椭圆轨道", "Stable elliptical orbit required"));
            Rate=Sqrt(mu/(Axis*Axis*Axis)); Period=2*PI/Rate;
            x=E>1e-10 ? ecc.Unit : r.Unit;
            y=Normal.Cross(x);
            b=Axis*Sqrt(1-E*E);
            double a=Atan2(r.Dot(y)/b,r.Dot(x)/Axis+E);
            mean=a-E*Sin(a);
        }
        public State At(double ut)
        {
            double m=IEEERemainder(mean+Rate*(ut-Epoch),2*PI);
            double a=E<.8 ? m : (m>=0?PI:-PI);
            for(int i=0;i<16;i++)
            {
                double step=(a-E*Sin(a)-m)/(1-E*Cos(a));
                a-=step;
                if(Abs(step)<1e-12) break;
            }
            return new State(x*(Axis*(Cos(a)-E))+y*(b*Sin(a)),
                (y*(b*Cos(a))-x*(Axis*Sin(a)))*(Rate/(1-E*Cos(a))));
        }
    }

    internal sealed class Route
    {
        public double Start, Flight, ArrivalDv, Peri, Error;
        public D3 Burn;
        public int X,Y;
        public double Cost => Burn.Length+ArrivalDv;
    }

    internal sealed class RouteSearch
    {
        public const int W=48,H=24;
        public readonly Route[] Cells=new Route[W*H];
        public readonly Route[] Picks=new Route[3]; // economy, balanced, earliest arrival
        public readonly Track Ship, From, To;
        public readonly double Now, First, Span, Short, Long;
        public readonly double TargetMu, TargetSoi, ArrivalRadius, OriginSoi, Floor, StarFloor;
        public readonly bool FlyBy;
        public bool Interplanetary => Ship!=From;
        public int Count;
        public double Worst;
        public RouteSearch(Track ship,Track from,Track to,double now,double lead,double span,
            double targetMu,double targetSoi,double arrivalRadius,double originSoi,double floor,double starFloor,bool flyBy)
        {
            Ship=ship;From=from;To=to;Now=now;First=now+lead;
            TargetMu=targetMu;TargetSoi=targetSoi;ArrivalRadius=arrivalRadius;
            OriginSoi=originSoi;Floor=floor;StarFloor=starFloor;FlyBy=flyBy;
            var axis=(from.Axis+to.Axis)/2;
            double h=PI*Sqrt(axis*axis*axis/from.Mu);
            double synodic=2*PI/Max(1e-20,Abs(from.Rate-to.Rate));
            Span=span>0?span:Min(from.Period*3,Max(1.18*from.Period,1.04*synodic));
            Short=h*(targetMu>0?.36:.16); Long=h*1.55;
            if(targetMu>0 && !(arrivalRadius>0 && arrivalRadius<targetSoi*.9))
                throw new ArgumentException(L.T("目标近点不在有效引力范围内", "Target periapsis outside SOI"));
        }

        // Zero-revolution Lambert solution in the requested direction of travel.
        // x is monotonic in flight time on this branch; bisection also covers fast hyperbolas.
        internal static bool Lambert(D3 a,D3 b,D3 normal,double seconds,double mu,out D3 leave,out D3 arrive)
        {
            leave=arrive=default;
            double r=a.Length,R=b.Length,c=(a-b).Length,s=(r+R+c)*.5;
            if(!(seconds>0 && r>0 && R>0 && c>1e-8 && mu>0))return false;
            D3 n=a.Unit.Cross(b.Unit);
            bool reverse=n.Dot(normal)<0;
            n=n.Length<1e-10 ? normal : n.Unit*(reverse?-1:1);
            double l=Sqrt(Max(0,1-c/s))*(reverse?-1:1);
            double wanted=seconds*Sqrt(2*mu/s)/s;
            double lo=-1,hi=Max(2,2/wanted+2);
            for(int j=0;j<43;j++)
            {
                double x=(lo+hi)*.5,z=1-x*x,y=Sqrt(Max(0,1-l*l*z));
                double t;
                if(Abs(z)<1e-5)
                    t=2*(1-l*l*l)/3+z*(1-Pow(l,5))/5;
                else if(z>0)
                    t=(Acos(Max(-1,Min(1,x*y+l*z)))/Sqrt(z)-x+l*y)/z;
                else
                {
                    double w=(y-x*l)*Sqrt(-z);
                    t=(Log(w+Sqrt(w*w+1))/Sqrt(-z)-x+l*y)/z;
                }
                if(t>wanted)lo=x;else hi=x;
            }
            double u=(lo+hi)*.5,v=Sqrt(Max(0,1-l*l*(1-u*u)));
            double gamma=Sqrt(mu*s*.5),rho=(r-R)/c,trans=Sqrt(Max(0,1-rho*rho))*(v+l*u);
            double p=l*v-u,q=l*v+u;
            leave=(a.Unit*(p-rho*q)+n.Cross(a.Unit)*trans)*(gamma/r);
            arrive=(b.Unit*(-p-rho*q)+n.Cross(b.Unit)*trans)*(gamma/R);
            return OrbitPilot.Finite(leave.Length+arrive.Length);
        }

        // At SOI entry solve for a miss distance producing the requested periapsis.
        // Aim at a point on the boundary, never at the centre of a moon.
        private bool Leg(State start,State end,double seconds,int iterations,out D3 departure,out double capture,out double peri)
        {
            departure=default;capture=peri=0;
            D3 offset=default,relative=default;
            double side=0;
            for(int k=0;k<=iterations;k++)
            {
                if(!Lambert(start.R,end.R+offset,From.Normal,seconds,From.Mu,out departure,out var arrival))return false;
                relative=arrival-end.V;
                if(TargetMu==0){capture=FlyBy?0:relative.Length;break;}
                double speed=relative.Length;
                if(!(speed>.01))return false;
                if(k==iterations)
                {
                    peri=new State(offset,relative).Peri(TargetMu);
                    if(!(peri>0 && Abs(peri-ArrivalRadius)<Max(25,ArrivalRadius*.001)))return false;
                    double vp=Sqrt(speed*speed+2*TargetMu*(1/peri-1/TargetSoi));
                    capture=FlyBy?0:Abs(vp-Sqrt(TargetMu/peri));
                    break;
                }
                double b=ArrivalRadius*Sqrt(1+2*TargetMu*(1/ArrivalRadius-1/TargetSoi)/(speed*speed));
                if(b>=TargetSoi*.98)return false;
                var forward=relative.Unit;
                var across=forward.Cross(To.Normal).Unit;
                if(across.Length<.99)across=forward.Cross(end.R.Unit).Unit;
                if(across.Length<.99)return false;
                // Positive angular momentum relative to the destination's orbital pole.
                var next=across*b-forward*Sqrt(TargetSoi*TargetSoi-b*b);
                side=(next-offset).Length;
                if(k>0 && side<.01)k=iterations-1;
                offset=next;
            }
            // A subterranean periapsis matters only if the arc actually includes it.
            var path=new State(start.R,departure);
            if(path.Peri(From.Mu)<StarFloor && (departure.Dot(start.R)<0 ||
                departure.Cross(start.R).Dot((end.R+offset).Cross(start.R))<0))return false;
            return OrbitPilot.Finite(capture+peri);
        }

        // Hyperbolic escape from a particular parking-orbit position. Find the velocity
        // with the desired asymptote, then propagate it to the origin's SOI boundary.
        internal static bool Escape(State park,D3 excess,double mu,double soi,double floor,
            out D3 burn,out State exit,out double dt)
        {
            dt=0;burn=default;exit=default;
            double r=park.R.Length,u=excess.Length;
            if(!(soi>r && u>.05))return false;
            var radial=park.R.Unit;
            var dir=excess.Unit;
            double cos=Max(-1,Min(1,dir.Dot(radial))),sin=Sqrt(Max(0,1-cos*cos));
            if(sin<1e-6)return false;
            var tangent=(dir-radial*cos)/sin;
            double k=mu/r,raw=u*sin;
            double vt=.5*(raw+Sqrt(raw*raw+4*k*(1-cos)));
            double vr=u*cos+k*sin/vt;
            var v=radial*vr+tangent*vt;
            var h=park.R.Cross(v);
            var eccentric=v.Cross(h)/mu-radial;
            double e=eccentric.Length,p=h.Dot(h)/mu;
            if(!(e>1 && p/(1+e)>floor))return false;
            double cx=(p/soi-1)/e,sx=Sqrt(Max(0,1-cx*cx));
            var x=eccentric.Unit;var y=h.Unit.Cross(x);
            exit=new State((x*cx+y*sx)*soi,(y*(e+cx)-x*sx)*(mu/h.Length));
            double a=mu/(u*u),h0=r*vr/(e*u*a),h1=Sqrt(Max(0,Pow((soi/a+1)/e,2)-1));
            dt=(e*(h1-h0)-Asinh(h1)+Asinh(h0))*a/u;
            burn=v-park.V;
            return dt>0 && OrbitPilot.Finite(dt+burn.Length);
        }
        private static double Asinh(double x)=>Log(Abs(x)+Sqrt(1+x*x))*Sign(x);

        private Route Solve(double time,double duration)
        {
            if(time<First-.01 || time>First+Span+.01 || duration<Short-.01 || duration>Long+.01)return null;
            var end=To.At(time+duration);
            var start=From.At(time);
            if(!Leg(start,end,duration,10,out var launch,out var cap,out var peri))return null;
            D3 burn=launch-start.V;
            double error=0;
            if(Interplanetary)
            {
                // Sample one parking revolution within this date bin, then iterate the
                // patched-conic boundary until the heliocentric velocity is continuous.
                D3 excess=burn;double best=double.PositiveInfinity;
                double chosen=time;
                double low=Max(First,time-Ship.Period*.5);
                low=Max(First,Min(low,First+Span-Ship.Period));
                for(int i=0;i<36;i++)
                {
                    double trial=low+i*Min(Span,Ship.Period)/36;
                    if(!Escape(Ship.At(trial),excess,Ship.Mu,OriginSoi,Floor,out var d,out _,out _))continue;
                    if(d.Length<best){best=d.Length;chosen=trial;}
                }
                if(double.IsInfinity(best))return null;
                time=chosen;
                end=To.At(time+duration);
                var parked=Ship.At(time);
                for(int i=0;i<22;i++)
                {
                    if(!Escape(parked,excess,Ship.Mu,OriginSoi,Floor,out burn,out var boundary,out var delay))return null;
                    var body=From.At(time+delay);
                    var outer=new State(body.R+boundary.R,body.V+boundary.V);
                    if(!Leg(outer,end,duration-delay,i<5?5:10,out launch,out cap,out peri))return null;
                    D3 fix=launch-outer.V;
                    error=fix.Length;
                    if(error<.000001)break;
                    excess+=fix;
                }
                if(!(error<.00002))return null;
            }
            if(!(burn.Length>.01 && burn.Length<1e6))return null;
            return new Route{Start=time, Flight=duration, Burn=burn, ArrivalDv=cap,Peri=peri, Error=error};
        }

        private double Score(Route r,int mode,double floor)
        {
            double arrival=(r.Start-First+r.Flight)/(Span+Long);
            if(mode==0)return r.Cost;
            if(mode==1)return r.Cost+floor*.45*arrival;
            return r.Cost<=2.15*floor ? arrival+.015*r.Cost/floor : 10+r.Cost/floor;
        }
        public RouteSearch Run(CancellationToken token)
        {
            double dx=Span/(W-1),dy=(Long-Short)/(H-1);
            double best=double.PositiveInfinity;
            for(int x=0;x<W;x++)
            {
                token.ThrowIfCancellationRequested();
                for(int y=0;y<H;y++)
                {
                    var r=Solve(First+x*dx,Short+y*dy);
                    if(r==null)continue;
                    r.X=x;r.Y=y;
                    Cells[y*W+x]=r;Count++;best=Min(best,r.Cost);Worst=Max(Worst,r.Cost);
                }
            }
            if(Count==0)return this;
            for(int mode=0;mode<3;mode++)
            {
                Route pick=null;
                foreach(var r in Cells)
                    if(r!=null && (pick==null || Score(r,mode,best)<Score(pick,mode,best)))pick=r;
                var gridPick=pick;
                double stepX=dx,stepY=dy;
                for(int j=0;j<8;j++)
                {
                    token.ThrowIfCancellationRequested();
                    stepX*=.5;stepY*=.5;
                    var prev=pick;
                    for(int a=-1;a<=1;a++)for(int b=-1;b<=1;b++)
                    {
                        if(a==0 && b==0)continue;
                        var trial=Solve(prev.Start+stepX*a,prev.Flight+stepY*b);
                        if(trial!=null && Score(trial,mode,best)<Score(pick,mode,best))pick=trial;
                    }
                }
                // A parking-orbit search can shift Start. Never move the original clickable cell.
                if(pick!=gridPick)
                {
                    pick.X=Max(0,Min(W-1,(int)Round((pick.Start-First)/dx)));
                    pick.Y=Max(0,Min(H-1,(int)Round((pick.Flight-Short)/dy)));
                }
                Picks[mode]=pick;
            }
            return this;
        }
    }
}
