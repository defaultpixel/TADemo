using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random=UnityEngine.Random;
namespace Study.Meridian
{
    public sealed partial class Meridian
    {
        sealed class LightPath {public Vector3 a,b; public Color c;public float life,total,width;}
        sealed class Mote {public Vector3 p,v;public float life,total,scale;public Color c;}
        sealed class Pulse {public float radius,age;public Vector3 p;public Color c;}
        readonly List<LightPath> paths=new();
        readonly List<Mote> bits=new();
        readonly List<Pulse> pulses=new();
        readonly List<Vector3> beamPos=new(1024);
        readonly List<int> beamIndex=new(1536);
        readonly List<Vector2> beamUV=new(1024);
        readonly List<Color> beamTint=new(1024);
        Mesh beams;
        readonly List<Vector3> verts=new(5000);
        readonly List<Color> tint=new(5000);
        readonly List<Vector2> tex=new(5000);
        readonly List<int> indices=new(7500);
        readonly List<Transform> shells=new();
        Transform effects,projector;
        Mesh sprites;
        int rings;
        Light blastLight;float flash;
        void SetupFx(){
            effects=new GameObject("Discharges").transform;effects.SetParent(transform,false);
            SetupCinders();
            var batch=new GameObject("Arc ribbons");batch.transform.SetParent(effects,false);
            beams=new Mesh{name="Arc ribbons"};beams.MarkDynamic();
            batch.AddComponent<MeshFilter>().sharedMesh=beams;
            var ribbon=batch.AddComponent<MeshRenderer>();ribbon.sharedMaterial=line;
            ribbon.shadowCastingMode=ShadowCastingMode.Off;ribbon.receiveShadows=false;
            var unit=Resources.Load<GameObject>("Meridian07/Storm");
            if(unit)projector=Instantiate(unit,effects,false).transform;
            sprites=new Mesh{name="Ion stream"};sprites.MarkDynamic();effects.gameObject.AddComponent<MeshFilter>().sharedMesh=sprites;
            var renderer=effects.gameObject.AddComponent<MeshRenderer>();renderer.sharedMaterial=glow;
            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            blastLight=new GameObject("Pulse").AddComponent<Light>();blastLight.transform.SetParent(effects);blastLight.type=LightType.Point;blastLight.range=13;
        }
        void ResetFx(){
            if(projector)projector.gameObject.SetActive(false);
            debris.Clear();ash.Clear();hitscan.Clear();paths.Clear();pulses.Clear();rounds.Clear();bits.Clear();sprites.Clear();flash=0;blastLight.intensity=0;
            beams.Clear();
            foreach(var t in shells)t.gameObject.SetActive(false);
        }
        void Trace(Vector3 a,Vector3 b,float width,float duration,Color c){
            paths.Add(new LightPath{a=a,b=b,width=width,total=duration,life=duration,c=c});
        }
        void Arc(Vector3 a,Vector3 b,Color c){
            Vector3 prev=a;float span=(b-a).magnitude;
            int sections=Mathf.Clamp(Mathf.CeilToInt(span*.84f),5,19);
            for(int i=1;i<=sections;i++){
                float t=i/(float)sections;
                Vector3 p=Vector3.Lerp(a,b,t)+Random.insideUnitSphere*Mathf.Min(.55f,span*.047f)*Mathf.Sin(t*Mathf.PI);
                Trace(prev,p,.044f,.148f,c);Trace(prev,p,.013f,.093f,Color.white);
                if(i%4==0&&t<.93f){
                    var split=p+(b-a)*.048f+Random.onUnitSphere*.26f;
                    Trace(p,split,.024f,.096f,c);Trace(split,split+Random.onUnitSphere*.43f,.012f,.077f,Ion);
                }
                prev=p;
            }
        }
        void Scatter(Vector3 p,Vector3 dir,float length,Color c,int n,float duration){
            for(int i=0;i<n;i++){
                float t=duration*Random.Range(.44f,1.22f);
                bits.Add(new Mote{p=p,life=t,total=t,c=c,scale=Random.Range(.018f,.089f)*Mathf.Sqrt(length),
                    v=(dir*.49f+Random.onUnitSphere)*length/duration*Random.Range(.38f,1.37f)});
            }
        }
        void Detonate(Vector3 p,float r,Color c,bool light){
            pulses.Add(new Pulse{p=p,radius=r,c=c});
            Scatter(p,Up,r*.86f,c,r>3?66:34,.69f);
            if(!light)return;
            for(int i=0;i<5;i++){
                var dir=Random.onUnitSphere;
                Eject(Smoke,p+dir*r*.094f,dir*r*.29f+Up*1.06f,Mathf.Min(1.65f,r*.47f),.87f,c,.66f);
            }
            if(p.y<r+1)Eject(Ring,new Vector3(p.x,.063f,p.z),Vector3.zero,r*1.18f,.62f,c);
            blastLight.transform.position=p+Up;blastLight.color=c/c.maxColorComponent;flash=.41f;
        }
        void Streak(Vector3 a,Vector3 b,float width,Color c,float intensity){
            Vector3 side=Vector3.Cross(b-a,Eye-a);
            if(side.sqrMagnitude<1e-10f)side=sight.transform.up;
            side=side.normalized*(width*.5f);c.a=intensity;
            int j=beamPos.Count;
            beamPos.Add(a-side*.44f);beamPos.Add(b-side);beamPos.Add(b+side);beamPos.Add(a+side*.44f);
            beamUV.Add(Vector2.zero);beamUV.Add(Vector2.right);beamUV.Add(Vector2.one);beamUV.Add(Vector2.up);
            for(int i=0;i<4;i++)beamTint.Add(c);
            beamIndex.Add(j);beamIndex.Add(j+1);beamIndex.Add(j+2);beamIndex.Add(j);beamIndex.Add(j+2);beamIndex.Add(j+3);
        }
        void Sprite(Vector3 p,float r,Color c,float strength,Vector3 velocity=default){
            Vector3 y=sight.transform.up*r,x=sight.transform.right*r;
            if(velocity.sqrMagnitude>.00001f){y+=velocity;x=Vector3.Cross(y,Aim).normalized*r;}
            c.a=strength;int i=verts.Count;
            verts.Add(p-x-y);verts.Add(p+x-y);verts.Add(p+x+y);verts.Add(p-x+y);
            tex.Add(Vector2.zero);tex.Add(Vector2.right);tex.Add(Vector2.one);tex.Add(Vector2.up);
            tint.Add(c);tint.Add(c);tint.Add(c);tint.Add(c);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);indices.Add(i);indices.Add(i+2);indices.Add(i+3);
        }
        void Bubble(Vector3 p,float size){
            if(rings==shells.Count){
                var ball=GameObject.CreatePrimitive(PrimitiveType.Sphere);ball.layer=2;ball.transform.SetParent(effects);
                Destroy(ball.GetComponent<Collider>());var r=ball.GetComponent<Renderer>();r.sharedMaterial=shock;r.shadowCastingMode=ShadowCastingMode.Off;
                shells.Add(ball.transform);
            }
            var t=shells[rings++];t.gameObject.SetActive(true);t.position=p;t.localScale=Vector3.one*size;
        }
        void UpdateFx(float dt){
            for(int j=hitscan.Count-1;j>=0;j--)if(clock-hitscan[j].time>.55f)hitscan.RemoveAt(j);
            Cinders(dt);
            beamPos.Clear();beamIndex.Clear();beamUV.Clear();beamTint.Clear();
            rings=0;verts.Clear();tex.Clear();tint.Clear();indices.Clear();
            flash=Down(flash,dt);blastLight.intensity=flash*flash*528;
            if(sidearm)cometLight.intensity=heat*148;else muzzleLight.intensity=heat*136;
            if(heat>0){
                var tip=ActiveBore;
                Sprite(tip.position,sidearm?.107f:.089f,ShotTint,heat*13);
                Streak(tip.position,tip.position+tip.forward*(sidearm?.39f:.28f),sidearm?.138f:.094f,ShotTint,heat*18);
                if(sidearm)Sprite(tip.position,.087f,Color.white,heat*25);
            }
            foreach(var f in foes){
                if(!f||!f.Alive)continue;
                float glowSize=f.Boss?.43f:f.Air?.226f:.235f;
                Sprite(f.core.position,glowSize*(1.71f+f.wind),Plasma,.47f+f.wind);
                Sprite(f.core.position,glowSize*.73f,Color.white,1.65f);
                if(f.flash>0)Sprite(f.core.position,glowSize*2.3f,Ion,f.flash*6.4f);
                if(f.Air){
                    for(int i=0;i<2;i++){
                        Vector3 nozzle=f.Center+f.transform.right*(i==0?-.77f:.77f)-Up*.161f;
                        Streak(nozzle-Up*(.45f+.12f*Mathf.Sin(f.age*36)),nozzle,.25f,Plasma,.41f);
                        Sprite(nozzle,.222f,Amber,.64f);
                    }
                }
                if(f.Kick>.11f)Sprite(f.cannons[(f.volley+1)%2].position,.51f,Amber,f.Kick*2.3f);
                if(f.wind>0){
                    var a=f.cannons[f.volley%f.cannons.Length].position;
                    float t=f.Ignition;
                    Sprite(a,.14f+t*.5f,Plasma,.78f+t);
                    for(int i=0;i<5;i++){
                        float angle=clock*10+i*Mathf.PI*.4f;
                        Vector3 u=sight.transform.right*Mathf.Cos(angle)+sight.transform.up*Mathf.Sin(angle);
                        Streak(a+u*(1-t)*.64f,a+u*.061f,.032f,Amber,.72f);
                    }
                    if(f.Boss||f.wind<.25f)Streak(a,f.aim,.022f,Plasma,.37f);
                }
            }
            foreach(var b in rounds){
                Color c=b.grenade?Ion:Plasma;float r=b.boss?.52f:.319f;
                Sprite(b.p,r,c,1);Sprite(b.p,r*.41f,Color.white,2);
                Streak(b.p-b.v*.106f,b.p,r*.384f,c,.94f);
                if(b.grenade)Bubble(b.p,.27f);
            }
            var stormNode=super>0?OverloadPoint:Eye;
            bool showStorm=super>0&&(stormNode-Eye).sqrMagnitude>.81f;
            if(projector&&projector.gameObject.activeSelf!=showStorm)projector.gameObject.SetActive(showStorm);
            if(showStorm){
                var c=stormNode;
                float size=Mathf.Clamp01(Mathf.Min(StormTime-super,super)*8)*Mathf.Lerp(1,.69f,ads);
                if(projector){
                    projector.SetPositionAndRotation(c,Quaternion.LookRotation(c-Eye,Up)*Quaternion.Euler(0,0,clock*93));
                    projector.localScale=Vector3.one*size;
                }
                Sprite(c,.151f*size,Nova,.9f);
                Sprite(c,.061f*size,Color.white,1.45f);
                for(int i=0;i<12;i++){
                    float a=clock*-4+i*Mathf.PI/6;
                    var u=sight.transform.right*Mathf.Cos(a)+sight.transform.up*Mathf.Sin(a);
                    var v=sight.transform.right*Mathf.Cos(a+.29f)+sight.transform.up*Mathf.Sin(a+.29f);
                    float r=size*(.232f+.009f*Mathf.Sin(clock*16+i*.765f));
                    Streak(c+u*r,c+v*r,.011f*size,i%3==0?Ion:Nova,.97f);
                    if(i%3==0)Sprite(c+u*r,.02f*size,Ion,1.07f);
                }
            }
            for(int i=paths.Count-1;i>=0;i--){
                var x=paths[i];float f=x.life/x.total;
                Streak(x.a,x.b,x.width,f<.43f?x.c*.64f:x.c,f);
                x.life-=dt;if(x.life<=0)paths.RemoveAt(i);
            }
            for(int i=bits.Count-1;i>=0;i--){
                var b=bits[i];b.life-=dt;
                if(b.life<=0){bits.RemoveAt(i);continue;}
                b.v.y-=dt*7.3f;b.p+=dt*b.v;
                if(b.p.y<.03f){b.v.y=Mathf.Abs(b.v.y)*.49f;b.p.y=.04f;}
                Sprite(b.p,b.scale,b.c,b.life/b.total,b.v*.017f);
            }
            for(int i=pulses.Count-1;i>=0;i--){
                var b=pulses[i];b.age+=dt;float t=b.age/.69f;
                if(t>=1){pulses.RemoveAt(i);continue;}
                float front=1-Mathf.Pow(1-t,4);
                Sprite(b.p,b.radius*(.21f+front*.7f),b.c,1.62f*(1-t)*(1-t));
                if(t<.28f)Bubble(b.p,b.radius*front*1.64f);
                for(int j=0;j<36;j++){
                    float a=j*6.2832f/36;
                    Vector3 v=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    var p=b.p+v*b.radius*front;
                    Sprite(p,.17f+.13f*t,b.c,(1-t)*.76f,v*.19f);
                }
            }
            for(int i=0;i<192;i++){
                float x=Mathf.Repeat(17.87f*i+clock*.72f,43)-21.5f;
                float y=Mathf.Repeat(i*5.872f-clock*.61f,12);
                float z=Mathf.Repeat(9.432f*i+clock*.19f,44)-19;
                Sprite(new Vector3(x,y,z),.027f,new Color(.78f,.92f,1),.62f);
            }
            beams.Clear();
            if(beamPos.Count>0){
                beams.SetVertices(beamPos);beams.SetUVs(0,beamUV);beams.SetColors(beamTint);
                beams.SetTriangles(beamIndex,0,true);
            }
            for(int i=rings;i<shells.Count;i++)shells[i].gameObject.SetActive(false);
            sprites.Clear();if(verts.Count>0){sprites.SetVertices(verts);sprites.SetUVs(0,tex);sprites.SetColors(tint);sprites.SetTriangles(indices,0,true);}
        }
    }
}