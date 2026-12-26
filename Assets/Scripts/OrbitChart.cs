using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Assets.Scripts.Vizzy.Launch
{
    // All drawing uses UI coordinates. The symbol is generated once per flight.
    public sealed class OrbitChart : MonoBehaviour, IPointerClickHandler
    {
        private Action<int,int> pick;
        private const int W=RouteSearch.W, H=RouteSearch.H, CellSize=6;
        internal const int GridHeight=H*CellSize;

        internal static Texture2D CreateTexture()
        {
            return new Texture2D(W*CellSize,GridHeight,TextureFormat.RGBA32,false)
                {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        }

        internal static void AddGrid(Transform row,Texture texture,Action<int,int> onPick)
        {
            var image=Fill(row,"VZ Transfer Grid",texture,0);
            var fit=image.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio=(float)W/H;
            fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
            image.gameObject.AddComponent<OrbitChart>().pick=onPick;
        }

        public void OnPointerClick(PointerEventData e)
        {
            var t=(RectTransform)transform;
            if(e.button!=PointerEventData.InputButton.Left ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(t,e.position,e.pressEventCamera,out var p))return;
            // Use the same pixel-adjusted bounds as RawImage, including after a panel resize.
            var bounds=GetComponent<RawImage>().GetPixelAdjustedRect();
            if(!bounds.Contains(p))return;
            var uv=Rect.PointToNormalized(bounds,p);
            pick?.Invoke(Mathf.Min((int)(uv.x*W),W-1),Mathf.Min((int)(uv.y*H),H-1));
            e.Use();
        }

        internal static Texture2D Symbol()
        {
            const int size=96;
            var t=new Texture2D(size,size,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[size*size];
            for(int j=0;j<size;j++)for(int i=0;i<size;i++)
            {
                float x=(i+.5f)/48-1, y=(j+.5f)/48-1;
                float a=.866f*x+.5f*y, b=-.5f*x+.866f*y;
                float radius=Mathf.Sqrt(a*a+3.4f*b*b);
                float ring=Mathf.Abs(radius-.84f)/1.55f-.044f;
                float dot=Mathf.Sqrt((a+.67f)*(a+.67f)+(b+.27f)*(b+.27f))-.125f;
                // A north-east pointing split-tail navigation arrow.
                float u=.54f*x+.842f*y, v=Mathf.Abs(.842f*x-.54f*y);
                float arrow=Mathf.Max(v-.405f*(.865f-u),-.09f-v*.64f-u);
                var c=new Color(.45f,.935f,1f,Mathf.Clamp01(.5f-48*ring));
                if(arrow<.07f)c=new Color(1,1,1,Mathf.Clamp01(.5f-48*arrow));
                if(dot<.028f)c=new Color(1,.765f,.275f,Mathf.Clamp01(.5f-48*dot));
                pixels[i+size*j]=c;
            }
            t.SetPixels32(pixels);t.Apply(false,true);return t;
        }

        internal static RawImage Fill(Transform parent,string name,Texture texture,int inset)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(RawImage));
            go.layer=parent.gameObject.layer;
            var t=(RectTransform)go.transform;
            t.SetParent(parent,false);t.anchorMin=Vector2.zero;t.anchorMax=Vector2.one;
            t.offsetMin=Vector2.one*inset;t.offsetMax=Vector2.one*(-inset);
            var img=go.GetComponent<RawImage>();img.texture=texture;
            return img;
        }

        internal static void Paint(Texture2D t,RouteSearch routes,Route selected)
        {
            const int s=CellSize;
            var pixels=new Color32[W*H*s*s];
            var dark=new Color(.035f,.075f,.13f);
            var teal=new Color(.08f,.94f,.8f);
            var blue=new Color(.085f,.33f,.67f);
            var hot=new Color(.99f,.45f,.20f);
            double best=routes.Picks[0].Cost;
            double range=Math.Max(.1,Math.Log(Math.Min(5,routes.Worst/best)));
            for(int y=0;y<H;y++)for(int x=0;x<W;x++)
            {
                var r=routes.Cells[y*W+x];
                float v=r==null?1:Mathf.Clamp01((float)(Math.Log(Math.Max(1,r.Cost/best))/range));
                var c=r==null?dark:v<.57f?Color.Lerp(teal,blue,v/.57f):Color.Lerp(blue,hot,(v-.57f)/.43f);
                for(int j=0;j<s;j++)for(int i=0;i<s;i++)
                {
                    // Texel centres straddle the midpoint of an even-sized cell.
                    float dx=(x-selected.X)*s+i+.5f-s*.5f,dy=(y-selected.Y)*s+j+.5f-s*.5f;
                    bool line=Mathf.Abs(dx)<1f||Mathf.Abs(dy)<1f;
                    float d=dx*dx+dy*dy;
                    var shade=line?Color.Lerp(c,Color.white,.38f):c;
                    if(d>=24&&d<=65)shade=d>=35&&d<=53?Color.white:dark;
                    pixels[(y*s+j)*W*s+x*s+i]=shade;
                }
            }
            t.SetPixels32(pixels);t.Apply();
        }
    }
}
