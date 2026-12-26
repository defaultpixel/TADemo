using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
namespace Study.Meridian
{
    public sealed partial class Meridian
    {
        // One dynamic mesh for smoke, muzzle petals, shock fronts and spinning fragments.
        struct Cinder{
            public Vector3 pos,vel;
            public float age,life,size,rot,spin;
            public int kind;
            public Color color;
        }
        const int Smoke=0,Petal=1,Ring=2,Shard=3;
        readonly List<Cinder> debris=new(420);
        readonly List<Vector3> ashPos=new(2048);
        readonly List<Vector4> ashUV=new(2048);
        readonly List<int> ashTri=new(3072);
        readonly List<Color> ashColor=new(2048);
        Mesh ash;
        void SetupCinders(){
            var obj=new GameObject("Cinders");obj.transform.SetParent(effects,false);
            ash=new Mesh{name="Impact fragments"};ash.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh=ash;
            var shell=obj.AddComponent<MeshRenderer>();shell.sharedMaterial=Resources.Load<Material>("Meridian07/Cinder");
            shell.shadowCastingMode=ShadowCastingMode.Off;shell.receiveShadows=false;
        }
        void Eject(int kind,Vector3 origin,Vector3 velocity,float scale,float lifetime,Color c,float opacity=1){
            if(debris.Count>=480)return;
            c.a=opacity;
            debris.Add(new Cinder{pos=origin,vel=velocity,kind=kind,size=scale,life=lifetime,
                rot=Random.value*6.28f,spin=Random.Range(-2f,2f)*(kind==Shard?10:1),color=c});
        }
        void ImpactFx(Vector3 p,Vector3 normal,bool weak){
            float size=sidearm?.48f:.23f;
            Eject(Petal,p+normal*.085f,Vector3.zero,size,.107f,weak?Amber:ShotTint);
            Eject(Smoke,p+normal*.081f,normal*.64f+Up*.71f,size,.47f,ShotTint,.51f);
            for(int i=0;i<(sidearm?8:3);i++){
                var v=(normal+Random.onUnitSphere)*Random.Range(1.4f,4.2f);
                Eject(Shard,p,v,Random.Range(.017f,.067f),Random.Range(.24f,.52f),Amber);
            }
        }
        void Rupture(Sentinel enemy){
            var c=enemy.core.position;float s=enemy.Boss?2.3f:1;
            Detonate(c,1.23f*s,Plasma,true);
            for(int i=0;i<(enemy.Boss?37:17);i++){
                var dir=Random.onUnitSphere;
                var origin=enemy.Center+dir*enemy.Radius*.59f;
                Eject(Shard,origin,(dir*4.48f+Up*3.5f)*Random.Range(.68f,1.6f),s*Random.Range(.065f,.231f),Random.Range(.67f,1.38f),i%3==0?Amber:Plasma);
            }
            for(int i=0;i<6;i++){
                var p=enemy.Center+Random.onUnitSphere*s*.72f;
                Arc(p,c,i%2==0?Amber:Ion);
                Eject(Smoke,p,(p-enemy.Center)*.77f+Up*1.17f,s*.93f,Random.Range(.87f,1.48f),Plasma,.81f);
            }
        }
        void Footfall(Sentinel unit){
            var p=unit.Contact;p.y=.079f;
            Eject(Smoke,p,Up*.4f,unit.Boss?.8f:.28f,.53f,Color.gray,.38f);
            if(!unit.Boss)return;
            Sound("Thud",.27f,.68f,Pan(p));
            Eject(Ring,p,Vector3.zero,1.45f,.42f,new Color(.38f,.46f,.54f));
        }
        void Quad(Vector3 p,Vector3 x,Vector3 y,Cinder b,float k){
            int j=ashPos.Count;
            ashPos.Add(p-x-y);ashPos.Add(p+x-y);ashPos.Add(p+x+y);ashPos.Add(p-x+y);
            ashTri.Add(j);ashTri.Add(j+1);ashTri.Add(j+2);ashTri.Add(j);ashTri.Add(j+2);ashTri.Add(j+3);
            ashUV.Add(new Vector4(-1,-1,k,b.kind));ashUV.Add(new Vector4(1,-1,k,b.kind));
            ashUV.Add(new Vector4(1,1,k,b.kind));ashUV.Add(new Vector4(-1,1,k,b.kind));
            for(int i=0;i<4;i++)ashColor.Add(b.color);
        }
        void Cinders(float dt){
            ashPos.Clear();ashTri.Clear();ashUV.Clear();ashColor.Clear();
            var right=sight.transform.right;var up=sight.transform.up;
            for(int i=debris.Count-1;i>=0;i--){
                var b=debris[i];b.age+=dt;
                float t=b.age/b.life;
                if(t>=1){debris.RemoveAt(i);continue;}
                if(b.kind==Shard)b.vel.y-=dt*16;
                b.pos+=b.vel*dt;b.rot+=b.spin*dt;
                if(b.pos.y<.04f&&b.kind==Shard){
                    b.pos.y=.041f;b.vel.y=Mathf.Abs(b.vel.y)*.45f;b.vel*=.77f;b.spin*=.63f;
                }
                debris[i]=b;
                float r=b.size;
                if(b.kind==Ring){
                    r*=1-Mathf.Pow(1-t,3);
                    Quad(b.pos,Vector3.right*r,Vector3.forward*r,b,t);continue;
                }
                if(b.kind==Smoke)r*=.34f+1.36f*t;
                var a=right*Mathf.Cos(b.rot)+up*Mathf.Sin(b.rot);
                var d=up*Mathf.Cos(b.rot)-right*Mathf.Sin(b.rot);
                if(b.kind==Shard){
                    float glint=Mathf.Abs(Mathf.Cos(b.rot*1.6f));
                    b.color=Color.Lerp(new Color(.063f,.087f,.115f)*(.47f+glint),b.color,Mathf.Pow(1-t,6));
                    b.color.a=Mathf.Clamp01(5-5*t);
                    Quad(b.pos,a*r*(.067f+.32f*glint),d*r,b,t);
                    b.color+=new Color(.28f,.293f,.31f,0)*glint;
                    Quad(b.pos+d*r*.95f,a*r*(.067f+.32f*glint),d*r*.057f,b,t);
                }else Quad(b.pos,a*r,d*r,b,t);
            }
            ash.Clear();
            if(ashPos.Count==0)return;
            ash.SetVertices(ashPos);ash.SetColors(ashColor);ash.SetUVs(0,ashUV);ash.SetTriangles(ashTri,0,true);
        }
    }
}