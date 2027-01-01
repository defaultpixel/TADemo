using UnityEngine;
using UnityEngine.UI;

namespace GptGames.MotionAtlas
{
    // Resolution-independent ornament and transport symbols. All marks use the canvas material.
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    public sealed class AtlasMark : MaskableGraphic
    {
        public enum Shape { Fill, Shade, Box, Diamond, Etched, Crest, Tiles, Prev, Next, BackOne, ForwardOne,
            Play, Pause, Repeat, Solo, Group, Hide, Show, Left, Right, Close, Rise, Target, Clock, Tick, Crown, Compass }
        public Shape shape;
        public float radius = 7;
        public float stroke = 1.5f;
        VertexHelper vh;
        Vector2 center;
        float unit;

        public void Set(Shape next)
        {
            if (shape == next) return;
            shape = next;
            SetVerticesDirty();
        }

        void Tri(Vector2 a, Vector2 b, Vector2 c, Color tint)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a + center, tint, Vector2.zero);
            vh.AddVert(b + center, tint, Vector2.zero);
            vh.AddVert(c + center, tint, Vector2.zero);
            vh.AddTriangle(i, i+1, i+2);
        }

        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            Tri(a,b,c,tint); Tri(a,c,d,tint);
        }

        static Vector2 Rad(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        }

        void Card(float halfW,float halfH,bool fill)
        {
            float r = Mathf.Min(radius, halfW, halfH);
            Vector2 first = default, prev = default;
            for (int j=0;j<4;j++)
            {
                Vector2 corner=new Vector2((j==0||j==3?1:-1)*(halfW-r),(j<2?1:-1)*(halfH-r));
                for(int k=0;k<=6;k++)
                {
                    Vector2 p=corner+Rad(j*90+15*k)*r;
                    if(j==0&&k==0)first=p;
                    else if(fill) Tri(Vector2.zero,prev,p,color);
                    else Line(prev,p,stroke,color);
                    prev=p;
                }
            }
            if(fill) Tri(Vector2.zero,prev,first,color);
            else Line(prev,first,stroke,color);
        }

        void Line(Vector2 a,Vector2 b,float width,Color tint)
        {
            Vector2 n=Vector2.Perpendicular((b-a).normalized)*(width*.5f);
            Quad(a-n,a+n,b+n,b-n,tint);
        }

        Vector2 P(float x,float y) => new Vector2(x,y)*unit;
        void L(float x,float y,float u,float v,float width=1.65f) => Line(P(x,y),P(u,v),width*unit,color);
        void A(float x,float y,float u,float v,float s,float t) => Tri(P(x,y),P(u,v),P(s,t),color);
        void Diamond(float x,float y,float w,float h) => Quad(P(x-w,y),P(x,y+h),P(x+w,y),P(x,y-h),color);

        void Ring(float x,float y,float r,float width=1.5f,float start=0,float end=360)
        {
            var pivot=P(x,y);
            int n=Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(end-start)*r*unit*.007f),12,88);
            for(int i=0;i<n;i++){
                Vector2 a=Rad(Mathf.Lerp(start,end,i/(float)n)),b=Rad(Mathf.Lerp(start,end,(i+1f)/n));
                Quad(pivot+a*(r*unit),pivot+b*(r*unit),pivot+b*((r-width)*unit),pivot+a*((r-width)*unit),color);
            }
        }

        protected override void OnPopulateMesh(VertexHelper builder)
        {
            vh=builder;vh.Clear();
            var rect=rectTransform.rect;center=rect.center;unit=Mathf.Min(rect.width,rect.height)/24f;
            float w=rect.width*.5f,h=rect.height*.5f;
            if(unit<.001f) return;
            switch(shape)
            {
                case Shape.Fill: Card(w,h,true);break;
                case Shape.Box: Card(w,h,false);break;
                case Shape.Shade:
                    Color fade=color;fade.a=0;
                    vh.AddVert(center+new Vector2(-w,-h),color,Vector2.zero);
                    vh.AddVert(center+new Vector2(w,-h),color,Vector2.zero);
                    vh.AddVert(center+new Vector2(w,h),fade,Vector2.zero);
                    vh.AddVert(center+new Vector2(-w,h),fade,Vector2.zero);
                    vh.AddTriangle(0,1,2);vh.AddTriangle(2,3,0);break;
                case Shape.Diamond:Diamond(0,0,11,11);break;
                case Shape.Etched:Ring(0,0,11.6f,.45f);Ring(0,0,10.6f,10.6f);break;
                case Shape.Crest:
                    Ring(0,0,9.25f,.5f,12,168);
                    Ring(0,0,9.25f,.5f,192,348);
                    for (int k=-1;k<=1;k+=2){
                        L(0,11.6f,k*11,0,.48f);L(k*11,0,0,-11.6f,.48f);
                        L(0,-9,k*7,-2,.65f);L(k*7,-2,k*2,-5,.95f);
                        Diamond(k*10.7f,0,1.5f,1.5f);
                        A(0,11,k*1.1f,5,0,-2);
                        A(k*1.5f,3,k*6.1f,5,k*1.6f,1);
                        A(k*1.6f,.2f,k*5,1.6f,k*1.8f,-1.4f);
                    }
                    L(-3,-2,3,-2,.88f);L(0,-2,0,-6,.9f);Diamond(0,-6,1,1.6f);break;
                case Shape.Tiles:
                    for (int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)
                        Diamond(x*4.7f,y*4.7f,4,4);
                    break;
                case Shape.Prev:
                case Shape.Next:
                case Shape.BackOne:
                case Shape.ForwardOne: {
                    int d=shape==Shape.Prev||shape==Shape.BackOne?-1:1;
                    L(7*d,-7.6f,7*d,7.6f,2.3f);
                    if(shape==Shape.Prev||shape==Shape.Next) A(-6.8f*d,-7.7f,-6.8f*d,7.7f,5*d,0);
                    else {L(-5*d,-7,3*d,0,2);L(3*d,0,-5*d,7,2);}
                    break; }
                case Shape.Play:A(-5,-8,-5,8,8,0);break;
                case Shape.Pause:L(-3.9f,-7,-3.9f,7,4.6f);L(3.9f,-7,3.9f,7,4.6f);break;
                case Shape.Repeat:
                    for (int sign=-1;sign<=1;sign+=2){
                        L(-5*sign,5.6f*sign,8*sign,5.6f*sign);
                        L(3.8f*sign,9.3f*sign,8*sign,5.6f*sign);
                        L(8*sign,5.6f*sign,3.8f*sign,1.8f*sign);
                        Ring(-5*sign,1.6f*sign,4.84f,1.7f,sign==1?90:-90,sign==1?180:0);
                        L(-9*sign,1.6f*sign,-9*sign,-3.5f*sign);
                    }
                    break;
                case Shape.Group:Ring(-5.7f,3,3.3f,3.3f);Ring(5.7f,3,3.3f,3.3f);
                    Ring(-6,-6,5.2f,4.6f,10,175);Ring(6,-6,5.2f,4.6f,5,170);
                    Ring(0,5,3.85f,3.85f); Ring(0,-7,6.5f,6.2f,0,180);break;
                case Shape.Solo:Ring(0,4.3f,4.4f,4.4f);Ring(0,-8.1f,7.55f,7.55f,0,180);break;
                case Shape.Hide:case Shape.Show:
                    Ring(0,0,3.4f,3.4f);
                    Ring(0,-6,12.5f,1.7f,30,150);Ring(0,6,12.5f,1.7f,210,330);
                    if(shape==Shape.Hide)L(-8,8,8,-8,1.7f);break;
                case Shape.Left:case Shape.Right:
                    int a=shape==Shape.Left?1:-1;L(4*a,8,-4*a,0,2);L(-4*a,0,4*a,-8,2);break;
                case Shape.Close:L(-7,7,7,-7,1.8f);L(-7,-7,7,7,1.8f);break;
                case Shape.Rise:L(-7,-2,0,4,2);L(0,4,7,-2,2);break;
                case Shape.Target:Ring(0,0,8,1.6f);Ring(0,0,3,3);L(-11,0,-6,0);L(11,0,6,0);L(0,11,0,6);L(0,-11,0,-6);break;
                case Shape.Clock:Ring(0,0,10,1.6f);L(0,0,0,6);L(0,0,5,-2);break;
                case Shape.Tick:L(-8,0,-2,-6,2.4f);L(-2,-6,8,6,2.4f);break;
                case Shape.Crown:Diamond(0,0,3,10);Diamond(-6,-1,2,5);Diamond(6,-1,2,5);break;
                case Shape.Compass:Ring(0,0,10,.6f);Diamond(0,0,2.3f,12);Diamond(0,0,12,2.3f);break;
            }
        }
    }
}

