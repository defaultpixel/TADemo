using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Study.AshenVault
{
    public sealed partial class AshenVault
    {
        // Small translucent primitives share one world-space mesh. UV1 contains
        // effect type, elapsed time and a stable noise offset per primitive.
        readonly List<Vector3> posBuf=new List<Vector3>(4096);
        readonly List<Vector2> uvBuf=new List<Vector2>(4096);
        readonly List<Vector4> modeBuf=new List<Vector4>(4096);
        readonly List<Color> colors=new List<Color>(4096);
        readonly List<int> tris=new List<int>(6144);
        Mesh plume;
        MeshRenderer echo;
        Material echoMat;
        static readonly Color Sun=new Color(7.9f,1.87f,.23f);
        static readonly Color Infernal=new Color(6.1f,.35f,.034f);
        static readonly Color Iron=new Color(3.5f,4.6f,5.5f);
        static Color Alpha(Color c,float a){c.a=Mathf.Clamp01(a);return c;}
        static float Noise(int i){return Mathf.Repeat(Mathf.Sin(i*73.531f+1.31f)*3287.14f,1);}
        void BuildPlume(){
            var shade=new GameObject("Ancestral hammer");
            shade.transform.SetParent(maul,false);
            shade.AddComponent<MeshFilter>().sharedMesh=maul.GetComponent<MeshFilter>().sharedMesh;
            echoMat=new Material(ember);
            echoMat.SetFloat("_Mode",5);
            echo=shade.AddComponent<MeshRenderer>();echo.sharedMaterial=echoMat;
            echo.shadowCastingMode=ShadowCastingMode.Off;
            echo.receiveShadows=false;
            var obj=new GameObject("Dust, sparks and fracture field");
            obj.transform.SetParent(fx,false);
            plume=new Mesh{name="Battle layers"};plume.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh=plume;
            var mr=obj.AddComponent<MeshRenderer>();mr.sharedMaterial=blade;
            mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=false;
        }
        void BeginBatch(){
            posBuf.Clear();uvBuf.Clear();modeBuf.Clear();colors.Clear();tris.Clear();
        }
        void FlushBatch(){
            plume.Clear();
            if(posBuf.Count==0)return;
            plume.SetVertices(posBuf);plume.SetUVs(0,uvBuf);plume.SetUVs(1,modeBuf);
            plume.SetColors(colors);plume.SetTriangles(tris,0,true);
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int type,float t,float seed,Color col,Color end){
            int i=posBuf.Count;
            posBuf.Add(a);posBuf.Add(b);posBuf.Add(c);posBuf.Add(d);
            uvBuf.Add(Vector2.zero);uvBuf.Add(Vector2.right);uvBuf.Add(Vector2.one);uvBuf.Add(Vector2.up);
            var data=new Vector4(type,t,seed,0);
            modeBuf.Add(data);modeBuf.Add(data);modeBuf.Add(data);modeBuf.Add(data);
            colors.Add(col);colors.Add(end);colors.Add(end);colors.Add(col);
            tris.Add(i);tris.Add(i+1);tris.Add(i+2);tris.Add(i);tris.Add(i+2);tris.Add(i+3);
        }
        void Stamp(Vector3 p,float radius,int type,float t,float seed,Color c,bool ground=false){
            if(c.a<.002f||radius<=.001f)return;
            Vector3 x,z;
            if(ground){z=Dir(seed)*radius;x=Vector3.Cross(Up,z);}
            else {x=view.transform.right*radius;z=view.transform.up*radius;}
            Quad(p-x-z,p+x-z,p+x+z,p-x+z,type,t,seed,c,c);
        }
        void Spark(Vector3 at,Vector3 delta,float width,Color c){
            if(c.a<=.002f)return;
            var x=Vector3.Cross(view.transform.forward,delta).normalized*width;
            Quad(at-delta-x,at-delta+x,at+x,at-x,6,0,0,c,c);
        }
        struct Trace { public Vector3 tip,inner;public float time; }
        readonly List<Trace> wake=new List<Trace>(40);
        void WeaponWake(){
            Unit h=hero;
            bool slam=h.heavy;
            float life=slam?.151f:.117f;
            while(wake.Count>0&&clock-wake[0].time>=life)wake.RemoveAt(0);
            bool swing=h.wind>0&&h.wind<(slam?.215f:h.backhand?.136f:.175f);
            if(h.hp>0&&(swing||h.after>(slam?HammerAfter-.021f:After-.084f))){
                Vector3 tip=HammerHead;
                if(wake.Count==0||(tip-wake[wake.Count-1].tip).sqrMagnitude>.0001f){
                    Vector3 axis=(tip-maul.position).normalized;
                    wake.Add(new Trace{tip=tip+axis*.16f,inner=tip-axis*(slam?.84f:.55f),time=clock});
                }
            }
            Color hue=slam?Sun:new Color(1.64f,1.21f,.72f);
            for(int i=1;i<wake.Count;i++){
                var l=wake[i-1];var r=wake[i];
                float a=1-(clock-l.time)/life,b=1-(clock-r.time)/life;
                Quad(l.inner,r.inner,r.tip,l.tip,4,0,0,Alpha(hue,a*a*.96f),Alpha(hue,b*b*.96f));
            }
            if(!slam||h.wind<=0||h.hp<=0)return;
            float charge=1-h.wind/HammerWind;
            Stamp(HammerHead,.68f*charge,3,charge,0,Alpha(Sun,.36f*charge*charge));
            for(int j=0;j<22;j++){
                float t=Mathf.Repeat(clock*2.4f+j*.618f,1);
                Vector3 vel=Dir(Noise(j)*6.28f)+Up*(Noise(j+80)*1.14f-.92f);
                Spark(HammerHead+vel*t*.89f,vel*.125f,.018f,Alpha(Sun,(1-t)*charge));
            }
        }
        void ContactFx(Unit u,Vector3 from,bool slam){
            Vector3 n=(u.pos-from).normalized;
            Vector3 aim=u.pos-n*(.24f*u.size)+Up*(u.Boss?1.5f:1.04f);
            bursts.Add(new Pulse{pos=aim,radius=slam?.61f:.45f,heading=n,guard=u.guard,contact=true,seed=clock});
        }
        void DrawPulse(Pulse b){
            float t=b.age,r=b.radius;
            bool large=r>1;
            Color col=b.guard?Iron:b.hell?Infernal:Sun;
            Vector3 p=b.pos+Up*.043f;
            float seed=b.seed;
            if(large){
                Stamp(p,r*1.24f,0,t,seed,col,true);
                if(t>1.09f)return;
                float f=Mathf.Clamp01(t/.36f);
                float front=1-Mathf.Pow(1-f,3);
                Stamp(p+Up*.038f,r*1.46f*front,1,f,seed,Alpha(col,.81f*(1-f)),true);
                Stamp(p+Up*.13f,r*.91f,3,t,0,Alpha(col,.93f*(1-Smooth(t/.19f))));
                // Heavy pieces have an initial ballistic flight and one short bounce.
                for(int i=0;i<19;i++){
                    float k=Noise(i+30),m=Noise(i+70);
                    float u=t/(.43f+.32f*k);
                    if(u>1.3f)continue;
                    Vector3 dir=Dir(seed+i*2.4f);
                    float a=u<=1?u:(u-1)/.3f;
                    float height=(u<=1?1:.091f)*4*a*(1-a)*(.34f+k*1.24f);
                    Vector3 at=p+dir*r*(.26f+.77f*m)*(u<=1?u:1+(u-1)*.39f)+Up*height;
                    var piece=Piece(chips++);
                    piece.SetPositionAndRotation(at,Quaternion.Euler(i*39+u*529,i*14,u*357));
                    piece.localScale=Vector3.one*((.31f+.86f*Noise(i+80))*(1-Smooth((u-.84f)/.46f)));
                }
            }
            float scale=large?Mathf.Min(1.44f,r/Radius):b.contact?.24f:.52f;
            if(!large){
                Stamp(p,.83f*scale+.23f,3,t,0,Alpha(col,.89f*(1-Smooth(t/.13f))));
            }
            int count=large?22:b.contact?3:8;
            for(int i=0;i<count;i++){
                float k=Noise(i+2),m=Noise(i+54);
                float a=(t-m*(large?.106f:.039f))/(large?.68f+.32f*k:b.contact?.24f:.44f);
                if(a<0||a>=1)continue;
                Vector3 dir=Dir(seed+2.4f*i);
                float expand=1-Mathf.Pow(1-a,4);
                Vector3 at=p+dir*((.26f+expand*(1.14f+.8f*m))*scale)+Up*(.09f+scale*a*(.48f+k*.95f));
                float size=scale*(.21f+.56f*expand+.38f*k);
                float opacity=(1-a)*(1-a)*Smooth(a/.14f);
                Stamp(at,size,2,a,seed+k,Alpha(col*.155f,opacity*(large?.62f:.53f)));
            }
            for(int i=0;i<(large?91:b.guard?27:15);i++){
                float k=Noise(i+117),m=Noise(i+38);
                float u=t/((large?.34f:.19f)*(1.02f+m*.91f));
                if(u>=1)continue;
                Vector3 dir=Dir(seed+i*2.4f)+b.heading*(b.contact?.8f:.17f);
                float reach=large?r*(.49f+k):.23f+.71f*k;
                float h=large?.29f+1.39f*m:.22f+m*.37f;
                Vector3 at=p+dir*(reach*u*(1.65f-.65f*u))+Up*(4*u*(1-u)*h-u*u*p.y);
                var v=dir*(reach*(1.65f-1.3f*u))+Up*(4*h*(1-2*u)-2*u*p.y);
                Spark(at,v.normalized*(.08f+.36f*k*(1-u)),.013f+.021f*m,Alpha(col,(1-u*u)));
                if(i%4==0)Stamp(at,.085f,3,u,0,Alpha(col,.55f*(1-u)));
            }
        }
    }
}