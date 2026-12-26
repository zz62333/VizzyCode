using System;

namespace Assets.Scripts.Vizzy.Launch
{
    // All distances here use the same reference radius as Juno's orbit inspector.
    // This class deliberately has no Unity dependency so that complete flights can be tested.
    internal enum Leg { Vertical, Turn, Coast, Insert, Settling, Complete, Failed }

    internal struct FlightSample
    {
        public double Dt, Radius, Mu, Height, Apo, Peri, TimeToApo;
        public double UpSpeed, EastSpeed, NorthSpeed, Latitude, Inclination;
        public double AvailableAcceleration, ActualAcceleration, SpoolTime;
        public double Horizontal => Math.Sqrt(EastSpeed * EastSpeed + NorthSpeed * NorthSpeed);
    }

    internal sealed class OrbitPilot
    {
        internal const double Deg = Math.PI / 180.0;
        private readonly double altitude, inclination, start, turn, sense;
        private double lastApo = double.NaN, apoRate, time, legTime, maxSeen, northSign;
        private bool passedVertex;
        public Leg Phase { get; private set; }
        public double Pitch { get; private set; } = 90;
        public double Heading { get; private set; }
        public double Throttle { get; private set; }
        public double BurnIn { get; private set; }
        public string Failure { get; private set; }
        public double Tolerance => Clamp(altitude * .005, 350, 2000);
        public static bool Finite(double x) => !double.IsNaN(x) && !double.IsInfinity(x);
        private static double Clamp(double x, double lo, double hi) => Math.Max(lo, Math.Min(x, hi));

        public OrbitPilot(double targetMeters, double inclinationDeg, double startHeight, double turnMeters, bool south)
        {
            altitude = targetMeters;
            inclination = inclinationDeg;
            start = startHeight;
            turn = turnMeters;
            sense = Math.Cos(inclinationDeg * Deg);
            northSign = south ? -1 : 1;
        }

        public static string Check(double h, double inc, double launchHeight, double turnHeight,
                                   double latitude, double atmosphere, double limit)
        {
            if (!Finite(h + inc + launchHeight + turnHeight + latitude + atmosphere)) return L.T("请检查轨道参数", "Check orbital parameters");
            if (h <= launchHeight + 1000 || h <= atmosphere + 1000) return L.T("目标过低，请高于大气层和发射点至少 1 km", "Set target at least 1 km above atmosphere and launch site");
            if (limit > 0 && h >= limit) return L.T("目标超出当前天体引力范围", "Target outside SOI");
            if (turnHeight < 0 || turnHeight >= (h - launchHeight) * .5) return L.T("转弯起点过高或无效", "Invalid turn altitude");
            if (inc < 0 || inc > 180 || inc + .001 < Math.Abs(latitude) || inc > 180 - Math.Abs(latitude) + .001)
                return L.T("倾角不可直达，请检查发射纬度", "Inclination unreachable. Check latitude");
            return null;
        }

        private void Change(Leg leg)
        {
            Phase = leg;
            legTime = 0;
        }

        private void Fail(string reason)
        {
            Throttle = 0;
            Failure = reason;
            Change(Leg.Failed);
        }

        private void Aim(FlightSample s, double speed)
        {
            // Choose one of the two local tangents to the requested orbital plane.
            // Subtract *inertial* horizontal velocity, including the planet's spin.
            double c = Math.Max(.000001, Math.Cos(s.Latitude * Deg));
            double east = Clamp(sense / c, -1, 1);
            if (!passedVertex && northSign * s.Latitude > 0 && Math.Abs(east) >= .9999999)
            {
                northSign = -northSign;
                passedVertex = true;
            }
            double north = northSign * Math.Sqrt(Math.Max(0, 1 - east * east));
            double de = speed * east - s.EastSpeed, dn = speed * north - s.NorthSpeed;
            double baseAngle = Math.Atan2(east, north);
            double correction = Math.Atan2(de * north - dn * east, de * east + dn * north);
            double limit = Clamp((speed - s.Horizontal) / speed * 2.5, .015, .65);
            double angle = baseAngle + Clamp(correction, -limit, limit);
            if (Phase == Leg.Insert && speed - s.Horizontal < 15)
                angle = Math.Atan2(s.EastSpeed, s.NorthSpeed);
            Heading = (angle / Deg + 360) % 360;
        }

        public void Tick(FlightSample s)
        {
            if (Phase == Leg.Failed || Phase == Leg.Complete) return;
            if (!Finite(s.Height + s.Mu + s.Radius + s.Horizontal + s.UpSpeed + s.Latitude +
                        s.ActualAcceleration + s.AvailableAcceleration + s.Dt) ||
                s.Radius <= 0 || s.Mu <= 0 || s.Dt <= 0)
            {
                Fail(L.T("飞行数据不可用", "Flight data unavailable"));
                return;
            }
            time += s.Dt;
            legTime += s.Dt;
            double r = s.Radius + s.Height, rt = s.Radius + altitude;
            double g = s.Mu / (r * r), circular = Math.Sqrt(s.Mu / rt);
            double a = s.AvailableAcceleration;
            if (a > .01) maxSeen = a;
            double effective = Math.Max(.1, a > .01 ? a : maxSeen);
            double lag = Finite(s.SpoolTime) ? Clamp(s.SpoolTime, 0, 5) : 0;
            double height = s.Height - start;
            double gap = altitude - s.Height;
            double vt = s.Horizontal;
            double dv = circular - vt;
            Throttle = 0;
            Aim(s, circular);

            if (time > 12 && height < 2 && s.UpSpeed < 1) { Fail(L.T("未离架，请检查推重比和分级", "Still on pad. Check thrust and staging")); return; }
            if (time > 12 && s.UpSpeed < -70 && Phase < Leg.Coast) { Fail(L.T("上升速度不足", "Climb rate too low")); return; }
            if (height > 1000 && (!Finite(s.Apo) || s.Apo < -1 || s.Apo > altitude * 2 + 5000))
            { Fail(L.T("远点异常，已停止", "Invalid apoapsis. Stopped")); return; }
            if (gap < -Math.Max(altitude * .08, 2000)) { Fail(L.T("已超出目标高度", "Above target altitude")); return; }
            if (Finite(lastApo) && Finite(s.Apo))
                apoRate += Clamp(s.Dt / .25, 0, 1) * (Clamp((s.Apo - lastApo) / s.Dt, -20000, 20000) - apoRate);
            lastApo = s.Apo;

            if (Phase == Leg.Vertical && height >= turn && s.UpSpeed > 25) Change(Leg.Turn);
            if (Phase == Leg.Vertical || Phase == Leg.Turn)
            {
                double span = altitude - start;
                double progress = Math.Max(0, height - turn) / span;
                double nominal = 90 - Math.Atan(progress / .145) / Deg;
                // Retain enough vertical lift on low thrust stages.
                double floor = Math.Asin(Clamp((g - vt * vt / r) / effective, 0, .95)) / Deg;
                double margin = Math.Sqrt(Math.Max(0, 2 * g * gap));
                double support = floor * Clamp(1.6 - s.UpSpeed / Math.Max(1, margin), 0, 1);
                Pitch = Phase == Leg.Vertical ? 90 : Math.Max(nominal, support);
                Throttle = Math.Min(1, Math.Max(3.2 * g, 18) / effective);
                double remaining = altitude - s.Apo;
                if (height > 100 && Finite(s.Apo) && s.Apo > start + span * .7)
                {
                    double lead = Math.Max(0, apoRate) * (.5 * lag * Throttle + s.Dt);
                    if (remaining <= Math.Max(12, lead) || gap <= 0)
                    {
                        Change(Leg.Coast);
                        Throttle = 0;
                    }
                    else if (apoRate > 1)
                        Throttle *= Clamp(remaining / (apoRate * (1.1 + lag)), .1, 1);
                }
                if (Phase < Leg.Coast) return;
            }

            if (Phase == Leg.Coast)
            {
                double ra = s.Radius + s.Apo;
                double needed = Math.Max(0, circular - r * vt / ra);
                double duration = needed / effective;
                double tta = s.UpSpeed <= 0 ? 0 : s.TimeToApo;
                if (!Finite(tta) || tta < 0 || tta > 86400) { Fail(L.T("无法预测远点", "Cannot predict apoapsis")); return; }
                BurnIn = tta - (.61 * duration + .5 * lag);
                Pitch = 0;
                if (BurnIn > 0 && gap > 25) return;
                Change(Leg.Insert);
            }

            double err = Math.Max(Math.Abs(s.Apo - altitude), Math.Abs(s.Peri - altitude));
            if (Phase == Leg.Settling)
            {
                if (legTime < Math.Max(.8, lag + .2)) return;
                if (Finite(err) && err <= Tolerance && Math.Abs(s.Inclination - inclination) <= .5)
                    Change(Leg.Complete);
                else Fail(L.T("已关机，轨道仍有偏差", "Engines off. Orbit off target"));
                return;
            }
            if (legTime > 900 || s.UpSpeed < -250 || dv < -Math.Max(3, .001 * circular))
            { Fail(L.T("圆化偏差过大，已关机", "Circularization error too large. Engines off")); return; }

            if ((Finite(err) && err <= Tolerance * .55) ||
                (dv <= .12 && Math.Abs(s.UpSpeed) < 1.5))
            {
                Change(Leg.Settling);
                return;
            }
            // Finite-duration insertion: steer radial speed to zero at the requested
            // radius while building horizontal velocity. Recalculate after staging.
            double horizon = Math.Max(5 + 2 * lag, Math.Max(dv, 0) / effective * 1.04);
            double radial = g - vt * vt / r + (6 * gap / horizon - 4 * s.UpSpeed) / horizon;
            double tangential = Clamp(dv / Math.Max(1.1, 1.6 * lag), .01, effective);
            double maxPitch = Clamp(legTime * 4 + 8, 8, 58);
            Pitch = Clamp(Math.Atan2(radial, tangential) / Deg, -maxPitch, maxPitch);
            Throttle = Clamp(tangential / Math.Cos(Pitch * Deg) / effective, 0, 1);
            if (dv <= .08) { Throttle = 0; Change(Leg.Settling); }
        }
    }
}
