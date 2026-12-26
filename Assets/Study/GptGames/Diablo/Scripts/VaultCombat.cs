using UnityEngine;
using System.Collections.Generic;

namespace Study.AshenVault
{
    public sealed partial class AshenVault
    {
        void Hurt(Unit u,int damage,Vector3 from,bool smash){
            if(u.hp<=0||u.Player&&immune>0)return;
            u.recoil=.36f;u.guard=false;
            if(u.Player){
                immune=.45f;hit=.4f;Sound("Flesh",.76f,.83f);
            }else{
                u.guard=!u.Boss&&!u.Bow&&!smash&&u.stun<=0&&u.wind<=0&&Vector3.Dot(from-u.pos,u.dir)>0;
                float pan=(u.pos.x-hero.pos.x)*.18f;
                if(u.guard){
                    damage=12;
                    if(clock>=nextGuard){Sound("Plate",.62f,.91f,0,pan);nextGuard=clock+.105f;}
                }else if(clock>=nextBody){
                    Sound(smash?"Crack":"Blow",smash?.35f:.67f,u.Boss?.69f:1,0,pan);
                    nextBody=clock+.09f;
                }
                if(!smash&&!hitPauseUsed){
                    freeze=u.guard?.018f:.026f;hitPauseUsed=true;
                    Kick(hero.dir,u.guard?.22f:.29f);
                }
                ContactFx(u,from,smash);
                if(!u.Boss){
                    if(smash){u.stun=.87f;u.wind=u.after=0;}
                    u.push=(u.pos-from).normalized*(smash?4.4f:.94f);
                }
            }
            numbers.Add(new Number{position=u.pos+Up*1.46f*u.size,damage=damage,red=u.Player});
            u.hp=Mathf.Max(0,u.hp-damage);
            if(u.hp>0)return;
            u.wind=u.after=0;Burst(u.pos,.86f,true);
            if(!u.Player)Sound("Chip",u.Boss?.47f:.23f,u.Boss?.55f:1.12f,.085f,(u.pos.x-hero.pos.x)*.1f);
            if(u.Player)Phase=Defeat;
            else if(u.Boss)Phase=Victory;
            else if(++Kills==6){
                Phase=Arrival;intro=2.1f;
                hero.hp=Mathf.Min(hero.max,hero.hp+75);
                hammerCD=0;Sound("Bells",.27f,.44f,.21f);Sound("Crunch",.32f,.49f,.41f);
            }
        }
        // The broad head travels through an arc. Resolve each target once as the
        // arc reaches it, or as the ground wave travels out from the strike.
        int touched;
        bool hitPauseUsed;
        void ResolveStrike(Unit h,float time){
            Vector3 center=h.pos+h.dir*Contact;
            float fan=Mathf.Clamp01((time+.064f)/.145f);
            float spread=Radius*Mathf.Sqrt(Mathf.Clamp01(time/.115f));
            for(int i=1;i<8;i++){
                var u=units[i];int bit=1<<i;
                if((touched&bit)!=0||u.hp<=0||u.Boss&&Phase!=Duel)continue;
                Vector3 delta=u.pos-h.pos;
                float ahead=Vector3.Dot(delta,h.dir);
                if(h.heavy){
                    if(time<0||ahead<0||Vector3.Distance(u.pos,center)>spread+.31f*u.size)continue;
                }else{
                    if(delta.magnitude>1.69f+.32f*u.size||ahead<-.12f*delta.magnitude&&delta.magnitude>=.75f)continue;
                    float side=Vector3.Dot(delta,Vector3.Cross(Up,h.dir))*(h.backhand?-1:1);
                    float part=Mathf.InverseLerp(-1.72f,1.72f,Mathf.Atan2(side,Mathf.Max(.02f,ahead)));
                    if(part>fan+.085f)continue;
                }
                touched|=bit;Hurt(u,h.heavy?87:36,h.pos,h.heavy);
            }
        }
        void Simulate(float dt,Vector3 move){
            bool light=swingBuffer>0,heavy=hammerBuffer>0,evade=rollBuffer>0;
            if(!Started){
                if(autoPlay||idleTest){if(clock<2.5f)return;}
                else if(move==Vector3.zero&&!light&&!heavy&&!evade)return;
                Started=true;hero.wait=0;
            }
            if(Phase>=Victory){
                foreach(var u in units){u.wind=u.moving=0;u.after=Mathf.Max(0,u.after-dt);}
                return;
            }
            immune=Mathf.Max(0,immune-dt);dash=Mathf.Max(0,dash-dt);
            rollCD=Mathf.Max(0,rollCD-dt);hammerCD=Mathf.Max(0,hammerCD-dt);
            if(Phase==Arrival){
                intro-=dt;
                if(intro<=0){
                    Phase=Duel;boss.tr.gameObject.SetActive(true);boss.wait=1.3f;
                    Burst(boss.pos,3.17f,true);Debug.Log("[AshenVault] Boss entered after "+Kills+" kills");
                }
            }
            Unit h=hero;
            h.wait=Mathf.Max(0,h.wait-dt);h.after=Mathf.Max(0,h.after-dt);
            if(evade&&rollCD<=0&&h.wind<=0&&h.after<.19f){
                rollBuffer=0;h.after=h.wait=0;h.backhand=false;h.carry=0;
                rollDir=move.sqrMagnitude<.001f?aim:move;dash=.19f;immune=.31f;rollCD=1.45f;h.evade=.32f;
                Sound("Cloth",.61f,.92f);Sound("Skid",.29f,.86f,.12f);
            }
            if(dash>0)move=h.dir=rollDir;
            else if(h.wait<=0&&h.wind<=0&&(light||heavy&&hammerCD<=0)){
                h.backhand=!h.heavy&&!h.backhand&&h.carry>.68f;
                h.heavy=heavy&&hammerCD<=0;
                if(h.heavy){hammerBuffer=0;h.backhand=false;}else swingBuffer=0;
                h.carry=0;h.dir=aim;h.after=0;touched=0;hitPauseUsed=false;
                h.duration=h.wind=h.heavy?HammerWind:h.backhand?.20f:AttackWind;
                h.wait=h.wind+(h.heavy?HammerAfter:After);
                if(h.heavy)hammerCD=Cooldown;
                Sound("Cloth",h.heavy?.8f:.38f,h.heavy?.74f:1);
                if(h.heavy)Sound("Skid",.29f,.83f,.145f);
            }else if(h.wind<=0&&h.after<.1f&&!holding)h.dir=move==Vector3.zero?aim:move;
            if(h.after>0&&!h.heavy&&!h.backhand)
                h.carry=Mathf.MoveTowards(h.carry,holding&&!(heavy&&hammerCD<=0)?1:0,dt*11);
            else if(h.after<=0&&h.wind<=0)h.carry=0;
            float recover=h.after/(h.heavy?HammerAfter:After);
            float pace=h.wind>0?(h.heavy?.65f:1.28f):3.92f-(h.heavy?3.41f:2.46f)*Smooth(recover*1.5f);
            travel=Vector3.MoveTowards(travel,move*pace,dt*(h.wind>0?40:29));
            h.moving=dash>0?0:travel.magnitude/3.92f;
            if(dash>0){
                travel=Vector3.zero;
                float t=1-dash/.19f;
                h.pos+=rollDir*(dt*(7+11.5f*Mathf.Sin(Mathf.PI*t)));
            }else h.pos+=travel*dt;
            if(h.wind>0){
                float soundAt=h.heavy?.205f:.153f;
                if(h.wind>soundAt&&h.wind-dt<=soundAt)
                    Sound("Edge",h.heavy?.69f:.42f,h.heavy?.73f:h.backhand?1.19f:1.02f);
                h.wind-=dt;
                if(h.wind<=0){
                    h.after=h.heavy?HammerAfter:After;
                    h.wait=h.after;
                    if(h.heavy)Burst(h.pos+h.dir*Contact,Radius,false);
                }
            }
            if(h.wind>0&&!h.heavy&&h.wind<=.064f)ResolveStrike(h,-h.wind);
            if(h.after>0){
                float since=(h.heavy?HammerAfter:After)-h.after;
                if(since<.17f)ResolveStrike(h,since);
            }
            for(int i=1;i<8&&Phase!=Arrival&&Phase<Victory;i++){
                Unit u=units[i];if(u.hp<=0||u.Boss&&Phase!=Duel)continue;
                u.wait-=dt;u.stun-=dt;u.after=Mathf.Max(0,u.after-dt);
                u.pos+=u.push*dt;u.push*=Mathf.Exp(-dt*5);u.moving=0;
                if(u.stun>0)continue;
                Vector3 delta=h.pos-u.pos;
                float d=delta.magnitude;
                bool rage=u.Boss&&u.hp<390;
                if(u.wind>0){
                    if(!u.Bow&&!u.Boss&&u.wind>.124f&&u.wind-dt<=.124f)
                        Sound("Edge",.19f,1.24f,0,(u.pos.x-hero.pos.x)*.12f);
                    u.wind-=dt;
                    if(u.wind>0)continue;
                    u.after=After;
                    if(u.Bow){
                        Fire(u.pos+u.dir*.4f,u.dir*6.1f,false);Sound("Bow",.38f,1.15f,0,(u.pos.x-hero.pos.x)*.1f);
                    }else if(u.Boss){
                        bool nova=u.pattern%3==0;
                        Vector3 center=nova?u.pos:u.target;float rad=nova?3.6f:2.23f;
                        Burst(center,rad,true);
                        if((h.pos-center).magnitude<rad+.25f)Hurt(h,nova?52:38,u.pos,true);
                        if(nova||rage)for(int k=0;k<12;k++)Fire(center,Dir(k*Mathf.PI/6+clock)*3.72f,true);
                    }else{
                        if(d<1.58f&&Vector3.Dot(delta.normalized,u.dir)>.06f)Hurt(h,16,u.pos,false);

                    }
                }else{
                    if(d>.001f)u.dir=delta.normalized;
                    if(d<(u.Bow?11.3f:u.Boss?4.32f:1.22f)&&u.wait<=0){
                        u.pattern++;
                        u.duration=u.wind=u.Bow?.73f:u.Boss?(rage?.68f:.95f):.53f;
                        u.wait=u.Bow?2.6f:u.Boss?(rage?1.51f:2.16f):1.89f;
                        u.target=h.pos;
                    }else{
                        float speed=u.Bow?(d<3.94f?-1.22f:d>7.03f?1.25f:0):u.Boss?(d>1.83f?rage?2.85f:2.2f:0):(d>1?1.56f:0);
                        u.pos+=u.dir*(speed*dt);u.moving=speed==0?0:Mathf.Sign(speed)*(u.Boss?Mathf.Abs(speed)/2.2f:1);
                    }
                }
            }
            for(int i=bolts.Count-1;i>=0;i--){
                var b=bolts[i];b.pos+=b.velocity*dt;
                bool strike=(h.pos-b.pos).magnitude<(b.hell?.54f:.42f);
                if(strike&&Phase!=Arrival&&Phase<Victory){Hurt(h,b.hell?18:14,b.pos,false);Burst(b.pos,.44f,b.hell);}
                if(strike||b.pos.magnitude>10.6f||Phase==Arrival||Phase>=Victory){Recycle(b.line);bolts.RemoveAt(i);}
            }
            for(int i=1;i<8;i++){
                var u=units[i];if(u.hp<=0||u.Boss&&Phase!=Duel)continue;
                for(int j=0;j<i;j++){
                    var other=units[j];if(other.hp<=0||j==0&&dash>0)continue;
                    Vector3 delta=u.pos-other.pos;
                    float overlap=.42f*(other.size+u.size)+(u.Boss?.35f:0)-delta.magnitude;
                    if(overlap<=0)continue;
                    var push=(delta==Vector3.zero?Vector3.forward:delta.normalized)*overlap;
                    u.pos+=push*.55f;other.pos-=push*.45f;
                }
                u.pos=Vector3.ClampMagnitude(u.pos,u.Boss?7.38f:8.15f);
            }
            h.pos=Vector3.ClampMagnitude(h.pos,8.15f);
        }
    }
}
