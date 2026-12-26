using UnityEngine;
using System.Collections.Generic;
using Random=UnityEngine.Random;
namespace Study.Meridian
{
    public sealed partial class Meridian
    {
        sealed class Orb { public Vector3 p,v;public float t;public bool grenade,boss; }
        readonly List<Orb> rounds=new();
        static readonly Vector3[] DropZones={
            new(-1.6f,0,3.2f),new(5,0,5.1f),new(-6.5f,0,10),new(1.6f,0,15),
            new(-10,0,14),new(9.6f,0,18),new(1.3f,0,6.4f),new(-.5f,0,19)
        };
        void Wave(){
            Round++;nextRound=0;
            int[] pack=Round==1?new[]{1,0,0,1}:Round==2?new[]{0,1,1,0,1,0,0}:new[]{2,0,0,1,0};
            for(int i=0;i<pack.Length;i++){
                Vector3 loc=DropZones[i];int type=pack[i];
                if(type==2)loc=new Vector3(0,0,11);
                if((loc-Feet).magnitude<6)loc.z=Feet.z>4?-8:18;
                var enemy=Instantiate(reserves[type],loc+Up*(type==0?3.2f+(i%3)*.64f:type==1?1.023f:2.67f),Quaternion.identity,transform);
                enemy.transform.rotation=Quaternion.LookRotation(Flat(enemy.Center-Feet).normalized);
                enemy.Setup(i,Round);foes.Add(enemy);
                if(enemy.Boss)boss=enemy;
                if(Round>1)Detonate(enemy.Center,1.67f,Plasma,false);
            }
            if(Round>1){Sound("Sting",.74f,.68f);if(Round==3)charge=100;}
            Debug.Log("ORBIT phase "+Round);
        }
        static Vector3 Flat(Vector3 v)=>new Vector3(v.x,0,v.z);
        bool Clear(Vector3 a,Vector3 b)=>!Physics.Linecast(a,b,1,QueryTriggerInteraction.Ignore);
        static float Sphere(Vector3 origin,Vector3 dir,Vector3 center,float radius){
            var to=center-origin;float z=Vector3.Dot(to,dir);
            float discriminant=radius*radius-(to.sqrMagnitude-z*z);
            if(z<0||discriminant<0)return 999;
            return Mathf.Max(0,z-Mathf.Sqrt(discriminant));
        }
        void Shoot(){
            Shots++;ammo--;
            if(sidearm){
                automatic=hammer=CometInterval;heat=.077f;
                kickSpeed+=Random.Range(59f,68f)*(1-.36f*ads);
                Sound("CometReport",.92f);shake=Mathf.Max(shake,.069f);
            }else{
                automatic=.091f;heat=.055f;kickSpeed+=Random.Range(10.7f,14.9f)*(1-.42f*ads);
                Sound("Carbine",.58f);shake=Mathf.Max(shake,.041f);
            }
            float spread=sidearm?Mathf.Lerp(.004f,.00045f,ads):Mathf.Lerp(.006f,.0012f,ads);
            var ray=(Aim+Random.insideUnitSphere*spread).normalized;
            float near=Physics.Raycast(Eye,ray,out var wall,114,1)?wall.distance:114;
            Sentinel enemy=null;bool critical=false;
            foreach(var e in foes){
                if(!e||!e.Alive)continue;
                float hit=Sphere(Eye,ray,e.Center,e.Radius);
                if(e.Boss)hit=Mathf.Min(hit,Sphere(Eye,ray,e.Center+Up*1.18f,1.84f));
                float eye=Sphere(Eye,ray,e.core.position,e.Boss?.7f:e.Air?.29f:.38f);
                bool smart=eye<near;
                if(smart)hit=eye;
                if(hit>=near)continue;
                near=hit;enemy=e;critical=smart;
            }
            Vector3 point=Eye+ray*near;
            Vector3 muzzle=ActiveBore.position;
            Eject(Petal,muzzle,ActiveBore.forward*.21f,sidearm?.208f:.138f,sidearm?.082f:.067f,ShotTint);
            Eject(Smoke,muzzle+ActiveBore.forward*.08f,Up*.36f+Aim*.23f,.081f,.25f,ShotTint,.18f);
            Trace(muzzle,point,sidearm?.049f:.026f,sidearm?.093f:.072f,ShotTint);
            Scatter(muzzle,Aim,sidearm?.37f:.21f,ShotTint,sidearm?11:6,.061f);
            if(sidearm)Trace(muzzle,point,.013f,.057f,Color.white);
            if(enemy){
                int damage=sidearm?(critical?228:108):(critical?59:31);
                Damage(enemy,damage,critical,ray);
                Sound("Ping",critical?.32f:.16f,critical?1.47f:1,Pan(point));
                ImpactFx(point,-ray,critical);
                Scatter(point,-ray,sidearm?1.48f:1.04f,critical?Plasma:ShotTint,sidearm?19:10,.22f);
            }else if(near<113){ImpactFx(point,wall.normal,false);Scatter(point,wall.normal,sidearm?1.12f:.71f,ShotTint,sidearm?16:8,.26f);}
        }
        void Damage(Sentinel e,int amount,bool critical,Vector3 dir,bool storm=false){
            if(!e.Alive)return;
            if(!storm){marker=.138f;crit=critical;}
            if(!storm||link%3==1)hitscan.Add(new HitNumber{value=amount,head=critical,storm=storm,
                p=e.core.position+sight.transform.right*(storm?-1.2f:.24f+Shots%4*.12f),time=clock});
            e.Impact(dir,critical);e.flash=.102f;e.hp=Mathf.Max(0,e.hp-amount);e.push+=Flat(dir).normalized*(e.Boss?.33f:1.1f);
            if(e.hp>0)return;
            Kills++;charge=Mathf.Min(100,charge+(super>0?3:10));
            e.death=.88f;Rupture(e);
            Sound("Shatter",.45f,e.Boss?.58f:.94f,Pan(e.Center));
            Sound("Blast",e.Boss?.81f:.34f,e.Boss?.7f:1.35f,Pan(e.Center));
        }
        void Hit(float amount){
            if(Failed||Won||!started)return;
            if(super>0)amount*=.18f;
            float impact=Mathf.Min(shield,amount);shield-=impact;hp=Mathf.Max(0,hp-(amount-impact));
            if(clock-lastDamage>.13f)Sound(impact>0?"Sting":"Pain",.37f,1.32f);
            lastDamage=clock;wound=.37f;shake=Mathf.Max(shake,.095f);
            if(Failed){CursorState(false);Sound("Thud",.68f,.71f);}
        }
        void Toss(){
            var v=(Aim+Up*.21f).normalized*21.7f;
            var hand=capsule.TransformPoint(new Vector3(.095f,.062f,.047f));
            rounds.Add(new Orb{p=Clear(Eye,hand)?hand:Eye,v=v,t=1.48f,grenade=true});
        }
        void Frag(Vector3 p){
            Detonate(p,6.85f,Ion,true);shake=.185f;Sound("Blast",.94f,.97f,Pan(p));
            foreach(var e in foes)if(e&&e.Alive){
                float d=(e.Center-p).magnitude;
                if(d>7+e.Radius||!Clear(p+Up*.07f,e.Center))continue;
                Damage(e,Mathf.RoundToInt(Mathf.Lerp(310,88,d/7)),false,e.Center-p);
                e.stagger=e.Boss?.15f:1;e.wind=0;e.push+=Flat(e.Center-p).normalized*4;
            }
        }
        // The projector follows the pilot. Targeting uses world positions, never the aim ray.
        Vector3 OverloadPoint{
            get{
                Vector3 offset=motor.transform.TransformDirection(new Vector3(1.04f+.046f*Mathf.Sin(clock*5),.51f+.035f*Mathf.Cos(clock*6),1.77f));
                if(Physics.SphereCast(Eye,.2f,offset.normalized,out var wall,offset.magnitude,1,QueryTriggerInteraction.Ignore))
                    return Eye+offset.normalized*wall.distance;
                return Eye+offset;
            }
        }
        readonly Sentinel[] locks=new Sentinel[3];
        void SuperPulse(){
            int tick=Mathf.Min(16,1+Mathf.FloorToInt((StormTime-super)*4));
            if(tick<=link)return;
            link=tick;
            Vector3 center=OverloadPoint;
            System.Array.Clear(locks,0,locks.Length);
            foreach(var e in foes){
                if(!e||!e.Alive)continue;
                var p=e.core.position;
                float distance=(p-Eye).sqrMagnitude;
                if(distance>32*32||!Clear(Eye,p)||!Clear(center,p))continue;
                for(int j=0;j<locks.Length;j++){
                    if(locks[j]&&(locks[j].core.position-Eye).sqrMagnitude<=distance)continue;
                    for(int i=locks.Length-1;i>j;i--)locks[i]=locks[i-1];
                    locks[j]=e;break;
                }
            }
            if(!locks[0])return;
            Vector3 away=center-Eye;
            if(away.sqrMagnitude>.36f)Scatter(center,Up,.52f,Nova,5,.2f);
            foreach(var target in locks){
                if(!target)break;
                Vector3 p=target.core.position;
                Arc(center,p,Nova);Scatter(p,(center-p).normalized,1.23f,Ion,6,.23f);
                Damage(target,target.Boss?63:42,false,p-Eye,true);
            }
            if(link%2==1)Sound("Pulse",.35f,1.22f,Pan(locks[0].Center));
        }
        void Wreck(Sentinel e,float dt){
            if(e.death<=0)return;
            e.death=Down(e.death,dt);
            if(e.death<=0){e.gameObject.SetActive(false);return;}
            e.Collapse(dt);
            if(e.death<=.42f&&e.death+dt>.42f)
                Detonate(e.Center,e.Boss?4.3f:e.Air?1.22f:1.62f,Plasma,true);
        }
        void MoveEnemies(float dt,bool attack){
            foreach(var e in foes){
                if(!e)continue;
                if(!e.Alive){Wreck(e,dt);continue;}
                Vector3 diff=Flat(Feet-e.Center);float dist=diff.magnitude;
                var face=diff.normalized;var lateral=Vector3.Cross(Up,face);
                e.stagger=Down(e.stagger,dt);
                bool canSee=Clear(e.core.position,Eye);
                float forward=e.Boss?2.16f:e.Air?3.13f:2.72f;
                float range=e.Boss?12:e.Air?13:7.2f;
                var delta=face*Mathf.Clamp((dist-range)*.53f,-1,1)*forward+
                        lateral*Mathf.Sin(clock*.93f+e.phase)*(e.Air?3.41f:e.Boss?.81f:1.1f);
                if(!canSee)delta=face*1.86f+lateral*(Mathf.Sin(e.phase+1)>0?2.8f:-2.8f);
                if(!attack||e.stagger>0)delta=Vector3.zero;
                if(e.wind>0)delta*=.24f;
                foreach(var o in foes){
                    if(!o||o==e||!o.Alive)continue;
                    var between=e.Center-o.Center;
                    if(between.magnitude<e.Radius+o.Radius+.74f)delta+=Flat(between.normalized)*3;
                }
                if(dist<e.Radius+1.07f)delta-=face*4;
                var p=e.Center;
                var step=(delta+e.push)*dt;e.push*=Mathf.Exp(-dt*6);
                if(Physics.SphereCast(p,e.Radius*.57f,step.normalized,out var block,step.magnitude+.12f,1)){
                    step=Vector3.ProjectOnPlane(step,block.normal);
                    if(step.magnitude<dt*.73f)step=lateral*dt*1.58f;
                }
                p+=step;p.x=Mathf.Clamp(p.x,-16.7f,16.7f);p.z=Mathf.Clamp(p.z,-15.2f,21.2f);
                float gait=Mathf.Clamp01(delta.magnitude/forward);
                p.y=e.Air?e.anchor.y+Mathf.Sin(clock*2.1f+e.phase)*.41f:
                    e.anchor.y-(e.Boss?.084f:.029f)*gait*(1+Mathf.Cos(e.step*2))-.098f*Mathf.Clamp01(e.stagger*4);
                Vector3 look=-face;if(look.sqrMagnitude<.01f)look=Vector3.forward;
                var rot=Quaternion.LookRotation(look);
                e.transform.SetPositionAndRotation(p,Quaternion.Slerp(e.transform.rotation,rot,Damp(6.8f,dt)));
                e.Pose(dt,step/Mathf.Max(.001f,dt),Eye);
                if(e.Landed)Footfall(e);
                if(!attack||e.stagger>0)continue;
                e.fire-=dt;
                if(e.wind>0){
                    e.wind=Down(e.wind,dt);
                    if(e.wind<=0)ShootBack(e);
                }else if(e.fire<=0&&canSee){
                    e.wind=e.Boss?1.1f:e.Air?.42f:.68f;
                    e.aim=Eye-Up*.49f+walk*(e.Boss?.33f:.16f);
                    e.fire=e.Boss?(e.hp<e.maxHP*.5f?1.97f:2.45f):Random.Range(2.09f,3.32f);
                    if(e.Boss)Sound("Shield",.38f,.72f);
                }
            }
        }
        void ShootBack(Sentinel e){
            e.Discharge();
            bool salvo=e.Boss&&e.volley%2==0;
            Vector3 start=e.cannons[e.volley++%e.cannons.Length].position;
            int k=salvo?3:e.Boss?1:0;
            for(int i=-k;i<=k;i++){
                Vector3 d=Quaternion.Euler(0,i*6.1f,0)*(e.aim-start).normalized;
                rounds.Add(new Orb{p=start,v=d*(e.Boss?12.9f:e.Air?10.8f:12.1f),boss=e.Boss,t=5});
            }
            Scatter(start,(Eye-start).normalized,.7f,Plasma,8,.16f);
            Sound(e.Boss?"Pulse":"Enemy",e.Boss?.59f:.33f,e.Air?1.18f:.88f,Pan(e.Center));
        }
        void Projectiles(float dt){
            for(int i=rounds.Count-1;i>=0;i--){
                var b=rounds[i];b.t-=dt;
                if(b.grenade)b.v.y-=dt*17.5f;
                Vector3 delta=b.v*dt;
                if(Physics.Raycast(b.p,delta.normalized,out var wall,delta.magnitude+.04f,1)){
                    b.p=wall.point+wall.normal*.085f;
                    if(b.grenade){
                        b.v=Vector3.Reflect(b.v,wall.normal)*.37f;b.t=Mathf.Min(b.t,.33f);
                        Sound("Ping",.31f,.77f,Pan(b.p));
                    }else b.t=0;
                }else b.p+=delta;
                if(b.grenade){
                    foreach(var e in foes)if(e&&e.Alive&&(e.Center-b.p).magnitude<e.Radius+.38f){b.t=0;break;}
                }else{
                    var diff=Feet-b.p;diff.y=Mathf.Clamp(b.p.y-Feet.y,.48f,1.45f)+diff.y;
                    if(diff.magnitude<(b.boss?.73f:.54f)){Hit(b.boss?23:14);b.t=0;}
                }
                if(b.t>0)continue;
                if(b.grenade)Frag(b.p);
                else Scatter(b.p,Up,.64f,Plasma,6,.26f);
                rounds.RemoveAt(i);
            }
        }
    }
}