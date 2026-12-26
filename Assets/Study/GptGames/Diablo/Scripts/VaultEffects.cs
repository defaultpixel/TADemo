using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Study.AshenVault
{
    public sealed partial class AshenVault
    {
        sealed class Bolt { public Vector3 pos,velocity;public LineRenderer line;public bool hell; }
        sealed class Number { public Vector3 position;public int damage;public float age;public bool red; }
        sealed class Pulse { public Vector3 pos,heading; public float radius,age,seed;public bool hell,guard,contact; }
        readonly List<Number> numbers=new List<Number>();
        readonly List<Bolt> bolts=new List<Bolt>();
        readonly List<Pulse> bursts=new List<Pulse>();
        readonly List<LineRenderer> extra=new List<LineRenderer>();
        readonly List<Transform> debris=new List<Transform>();

        readonly Stack<LineRenderer> quiver=new Stack<LineRenderer>();
        Transform fx;

        int paths,chips;
        LineRenderer NewLine(){
            var obj=new GameObject("Stroke");obj.transform.SetParent(fx,false);
            var l=obj.AddComponent<LineRenderer>();l.shadowCastingMode=ShadowCastingMode.Off;
            l.receiveShadows=false;l.useWorldSpace=true;l.numCapVertices=2;l.numCornerVertices=2;
            return l;
        }
        LineRenderer Path(Material m,float width,float alpha,int count=2){
            if(paths==extra.Count)extra.Add(NewLine());
            var line=extra[paths++];line.enabled=true;line.sharedMaterial=m;line.positionCount=count;
            line.startWidth=line.endWidth=width;line.startColor=line.endColor=new Color(1,1,1,alpha);
            return line;
        }
        void Segment(Vector3 a,Vector3 b,float width,Material m,float alpha=1){
            var l=Path(m,width,alpha);l.SetPosition(0,a);l.SetPosition(1,b);
        }
        void Ring(Vector3 center,float radius,float width,Material m,float alpha=1,float angle=0,float sweep=6.2831853f){
            var line=Path(m,width,alpha,65);var p=center+Up*.037f;
            for(int i=0;i<=64;i++)line.SetPosition(i,p+Dir(angle+sweep*i/64)*radius);
        }
        void Fire(Vector3 p,Vector3 vel,bool hell){
            var l=quiver.Count>0?quiver.Pop():NewLine();l.enabled=true;l.positionCount=2;
            l.sharedMaterial=hell?ember:frost;l.startWidth=.011f;l.endWidth=hell?.19f:.052f;
            l.startColor=new Color(1,1,1,.1f);l.endColor=Color.white;
            bolts.Add(new Bolt{pos=p,velocity=vel,hell=hell,line=l});
        }
        void Recycle(LineRenderer line){line.enabled=false;quiver.Push(line);}
        Transform Piece(int index){
            if(index<debris.Count){debris[index].gameObject.SetActive(true);return debris[index];}
            var g=new GameObject("Shard");
            g.AddComponent<MeshFilter>().sharedMesh=chipMesh;
            var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=stone;
            r.shadowCastingMode=ShadowCastingMode.Off;
            g.transform.SetParent(fx,false);debris.Add(g.transform);return g.transform;
        }
        void InitEffects(){
            fx=new GameObject("Battle effects").transform;
            fx.SetParent(transform,false);
            BuildPlume();
        }
        void ResetEffects(){
            foreach(var b in bolts)Recycle(b.line);
            bolts.Clear();numbers.Clear();bursts.Clear();
            wake.Clear();plume.Clear();
            impactLight.intensity=furnace.intensity=0;
        }
        void Burst(Vector3 p,float radius,bool hell){
            bursts.Add(new Pulse{pos=p,heading=hell?Vector3.zero:hero.dir,radius=radius,hell=hell,seed=Mathf.Repeat(clock*3.785f,6.28f)});
            if(radius<=1)return;
            shake=hell?.19f:.24f;Kick(hell?(hero.pos-p).normalized:hero.dir,hell?.79f:1);
            impactLight.transform.position=p+Up*1.22f;
            impactLight.color=hell?new Color(1,.16f,.03f):new Color(1,.68f,.34f);
            if(hell){Sound("Thunder",.87f,.86f);Sound("Chip",.28f,.75f,.15f);}
            else{
                freeze=.044f;Sound("Boom",.95f,.97f);
                Sound("Chip",.41f,.86f,.088f,.25f);Sound("Skid",.19f,.67f,.32f,-.33f);
            }
        }
        void UpdateEffects(float dt){
            paths=chips=0;BeginBatch();
            impactLight.intensity=shake*shake*592;
            furnace.transform.position=boss.pos+new Vector3(.58f,2.65f,-1.36f);
            furnace.intensity=Phase==Arrival?52:Phase==Duel?14:0;
            for(int i=0;i<braziers.Length;i++)braziers[i].intensity=21+Mathf.Sin(clock*9+i*3)+Mathf.Sin(clock*18+i*7);
            if(hero.hp>0){
                Ring(hero.pos,.53f,.014f,gold,.42f);
                var p=hero.pos+hero.dir*.61f+Up*.04f;
                var s=Vector3.Cross(Up,hero.dir)*.073f;
                Segment(p+s,p+hero.dir*.11f,.023f,gold);Segment(p-s,p+hero.dir*.11f,.023f,gold);
            }
            if(dash>0)for(int i=1;i<=5;i++)
                Stamp(hero.pos-rollDir*(.23f*i)+Up*.23f,.42f+i*.035f,2,.45f,i*.14f,Alpha(Sun*.07f,.38f));
            foreach(var u in units){
                if(u.hp<=0||u.Player||u.wind<=0)continue;
                Vector3 p=u.pos+Up*.05f;
                if(u.Bow)for(int j=0;j<16;j++)Segment(p+u.dir*(j*.66f),p+u.dir*(j*.66f+.37f),.016f,frost,.77f);
                else if(u.Boss){
                    bool nova=u.pattern%3==0;
                    float r=nova?3.6f:2.23f;
                    Vector3 center=nova?u.pos:u.target;
                    float prepare=1-u.wind/u.duration;
                    Stamp(center+Up*.047f,r*1.067f,5,prepare,.56f,Alpha(Infernal,.52f+.44f*prepare),true);
                    Ring(center,r*u.wind/u.duration,.018f,red,.48f);
                }else Ring(u.pos,1.58f,.022f,red,.84f,Mathf.Atan2(u.dir.x,u.dir.z)-1.48f,2.96f);
            }
            if(Phase==Arrival){
                float size=Smooth((2.1f-intro)*1.8f);
                Stamp(boss.pos+Up*.05f,size*2.47f,5,size,2,Alpha(Infernal,.9f),true);
                for(int i=0;i<41;i++){
                    float t=Mathf.Repeat(clock*.86f+i*.483f,1);
                    var p=boss.pos+Dir(i*2.4f+clock*.76f)*(1.83f-.43f*t)*size+Up*(t*t*3.5f);
                    Spark(p,Up*(.17f+.35f*t),.031f,Alpha(Sun,1-t));
                    if(i%3==0)Stamp(p,1.09f,2,t,i*.331f,Alpha(Infernal*.37f,(1-t)*.79f));
                }
            }
            foreach(var b in bolts){
                Vector3 end=b.pos+Up*.9f;
                b.line.SetPosition(0,end-b.velocity.normalized*.84f);b.line.SetPosition(1,end);
                if(b.hell){
                    Stamp(end,.53f,3,0,0,Alpha(Infernal,.63f));
                    for(int i=0;i<5;i++){
                        Vector3 at=end-b.velocity*(i*.057f)+Up*Mathf.Sin(i*6.8f+clock*29)*.052f;
                        Stamp(at,.185f+i*.022f,2,i*.13f,i*.21f,Alpha(Infernal,.92f-.14f*i));
                    }
                }
            }
            for(int index=bursts.Count-1;index>=0;index--){
                var b=bursts[index];
                b.age+=dt;
                if(b.age>(b.radius>1?2.56f:.54f)){bursts.RemoveAt(index);continue;}
                DrawPulse(b);
            }
            WeaponWake();FlushBatch();
            for(int i=0;i<numbers.Count;i++)numbers[i].age+=dt;
            numbers.RemoveAll(n=>n.age>.72f);
            for(int i=paths;i<extra.Count;i++)extra[i].enabled=false;
            for(int i=chips;i<debris.Count;i++)debris[i].gameObject.SetActive(false);

        }
    }
}
