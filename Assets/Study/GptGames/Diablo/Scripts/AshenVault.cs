using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Study.AshenVault
{
    [DisallowMultipleComponent]
    public sealed partial class AshenVault : MonoBehaviour
    {
        [Header("场景引用 · 野蛮人 / 盾兵 × 4 / 弓手 × 2 / 首领")]
        public Animation[] actors;
        public Camera view;
        public Transform maul;
        public Light impactLight, furnace, weaponLight;
        public Light[] braziers;
        public AudioClip[] sounds;
        public Material gold, ember, frost, red, smoke, blade;
        public Mesh chipMesh;
        public Material stone;
        public int Phase { get; private set; }
        public int Kills { get; private set; }
        public float Health => hero == null ? 0 : hero.hp;
        public bool Started { get; private set; }
        [NonSerialized] public bool autoPlay, idleTest;

        const float HammerWind=.48f, HammerAfter=.40f, AttackWind=.234f, After=.30f;
        const float Contact=1.69f, Radius=1.64f, Cooldown=3.2f;
        const int Opening=0, Arrival=1, Duel=2, Victory=3, Defeat=4;
        static readonly Vector3 Up=Vector3.up;
        static float Smooth(float x) => Mathf.SmoothStep(0,1,x);
        static Vector3 Dir(float rad) => new Vector3(Mathf.Sin(rad),0,Mathf.Cos(rad));
        static Vector3 Flat(Vector3 v) => new Vector3(v.x,0,v.z);
        sealed class Unit
        {
            public Animation body;
            public Transform tr;
            public int id,pattern;
            public bool Player=>id==0;
            public bool Bow=>id==5||id==6;
            public bool Boss=>id==7;
            public float size,max,hp,wait,wind,duration,after,stun,death,recoil,walk,step,moving,evade,offset;
            public Vector3 pos,dir,target,push,spawn;
            public bool heavy,guard,backhand;
            public float carry;
            public AnimationState idle,move,hit,fall,dodge,block,attack,special;
            public Unit(Animation a,int i){
                id=i;body=a;tr=a.transform;spawn=tr.position;
                size=tr.localScale.x; offset=Mathf.Repeat(.387f*i,1);
                max=Player?250:Boss?780:Bow?72:98;
                idle=a["Idle"];move=a["Move"];fall=a["Fall"];hit=a["Recoil"];
                attack=a[Player?"Cleave":"Strike"];
                special=Player?a["Smash"]:Boss?a["Cast"]:null;
                if(Player)dodge=a["Evade"];
                else if(!Bow&&!Boss)block=a["Guard"];
                foreach(AnimationState state in body){
                    state.speed=0;state.enabled=true;state.weight=0;
                }
            }
            public void Reset(){
                tr.gameObject.SetActive(!Boss);tr.localScale=Vector3.one*size;
                pos=spawn;dir=Player?Vector3.forward:(new Vector3(0,0,-3.7f)-spawn).normalized;
                tr.SetPositionAndRotation(pos,Quaternion.LookRotation(dir));hp=max;wait=.6f+.18f*id;
                wind=after=stun=death=recoil=walk=step=moving=evade=0;heavy=guard=false;
                pattern=0;push=Vector3.zero;carry=0;backhand=false;
            }
            static void Track(AnimationState clip,float t,float weight){
                if(clip==null)return;
                clip.enabled=true;clip.normalizedTime=Mathf.Clamp01(t);clip.weight=weight;
            }
            public float Pose(float dt,float clock){
                if(!tr.gameObject.activeSelf)return 0;
                if(death>1.17f){tr.gameObject.SetActive(false);return 0;}
                tr.position=pos;
                if(dir.sqrMagnitude>.001f)
                    tr.rotation=Quaternion.RotateTowards(tr.rotation,Quaternion.LookRotation(dir),dt*(Player?(wind>0?1450:840):Boss?253:480));
                walk=Mathf.MoveTowards(walk,Mathf.Abs(moving),dt*(moving==0?5.8f:7.6f));
                step+=dt*moving*(Player?1.74f:Boss?1.12f:Bow?.97f:1.23f);
                float power=0,weight=0,phase=0;
                bool doing=wind>0||after>0, cast=Boss&&pattern%3==0;
                bool big=Player?heavy:cast;
                if(doing){
                    float ready=wind>0?1-wind/duration:1;
                    float release=wind>0?0:1-after/(Player&&heavy?HammerAfter:After);
                    float contact=Player?(heavy?26f/49:14f/33):cast?.61f:Bow?.52f:19f/32;
                    phase=wind>0?ready*contact:Mathf.Lerp(contact,1,release);
                    weight=Smooth(ready/.26f)*Smooth((1-release)/.38f);
                    if(Player&&heavy)power=Smooth(ready*1.7f)*Smooth((1-release)/.86f);
                    if(Player&&!heavy){
                        // Follow through across the body and reverse on the next held attack.
                        if(backhand){
                            phase=(wind>0?Mathf.Lerp(21,14,ready):Mathf.Lerp(14,0,release))/33;
                            weight=Smooth((1-release)/.36f);
                        }else if(wind<=0){
                            float end=Mathf.Lerp(33,21,carry);
                            phase=Mathf.Lerp(14,end,release)/33;
                            weight=Mathf.Lerp(weight,1,carry);
                        }
                    }
                }
                float f=Smooth(death/.14f), t=1-recoil/.36f,e=1-evade/.32f;
                float dodgeWeight=Smooth(e/.19f)*Smooth((1-e)/.42f)*(1-f);
                float flinch=Smooth(t/.16f)*Smooth((1-t)/.30f)*(guard?.9f:Boss?.2f:Player?.46f:.96f)
                    *(doing?(Player&&heavy?0:.21f):1)*(1-f-dodgeWeight);
                float available=1-f-dodgeWeight-flinch;
                float action=weight*available,free=available-action;
                Track(fall,death/.73f,f);
                Track(dodge,e,dodgeWeight);
                Track(block,t,guard?flinch:0);Track(hit,t,guard?0:flinch);
                Track(attack,phase,big?0:action);Track(special,phase,big?action:0);
                Track(move,Mathf.Repeat(step+offset,1),Smooth(walk)*free);
                Track(idle,Mathf.Repeat(clock*(Player?.62f:.49f)+offset,1),(1-Smooth(walk))*free);
                body.Sample();
                recoil=Mathf.Max(0,recoil-dt);evade=Mathf.Max(0,evade-dt);
                if(death>0)tr.localScale=Vector3.one*(size*Mathf.Max(.001f,1-Smooth((death-.8f)/.37f)));
                return hp>0?power:0;
            }
        }
        readonly Unit[] units=new Unit[8];
        Unit hero=>units[0];Unit boss=>units[7];
        Vector3 aim,rollDir,focus;
        float clock,intro,dash,rollCD,hammerCD,immune,shake,freeze,hit,zoom=1,framing;
        MaterialPropertyBlock heat;
        Renderer steel;
        AudioSource[] voices;
        int channel;
        float swingBuffer,hammerBuffer,rollBuffer;
        bool holding;
        Vector3 travel,impactDir;
        float impulse,impulseAge;
        float nextFootstep,nextGuard,nextBody;
        void Kick(Vector3 direction,float amount){
            if(impulse*Mathf.Exp(-impulseAge*16)>amount)return;
            impulseAge=0;impulse=amount;impactDir=direction;
        }
        readonly Dictionary<string,AudioClip> clips=new Dictionary<string, AudioClip>();
        void Awake(){
            for(int i=0;i<8;i++)units[i]=new Unit(actors[i],i);
            foreach(var s in sounds)if(s)clips[s.name.Substring(2)]=s;
            voices=new AudioSource[24];
            for(int i=0;i<voices.Length;i++){
                var a=gameObject.AddComponent<AudioSource>();a.playOnAwake=false;a.spatialBlend=0;voices[i]=a;
            }
            heat=new MaterialPropertyBlock();steel=maul.GetComponent<Renderer>();
            InitEffects();ResetFight();
        }
        void ResetFight(){
            foreach(var u in units)u.Reset();
            foreach(var voice in voices)voice.Stop();
            Kills=Phase=0;Started=false;
            clock=intro=dash=rollCD=hammerCD=immune=shake=freeze=hit=0;
            swingBuffer=hammerBuffer=rollBuffer=impulse=impulseAge=nextFootstep=nextGuard=nextBody=0;
            travel=Vector3.zero;holding=false;
            zoom=1;framing=1.16f;aim=Vector3.forward;focus=new Vector3(0,.7f,-1.32f);
            ResetEffects();UpdateActors(0);CameraStep(0);
        }
        void Sound(string key,float vol=1,float rate=1,float delay=0,float pan=0){
            if(!clips.TryGetValue(key,out var sound))return;
            var voice=voices[channel++%voices.Length];
            voice.Stop();voice.clip=sound;
            voice.volume=Mathf.Clamp01(vol*.76f);
            voice.panStereo=Mathf.Clamp(pan,-.68f,.68f);
            voice.pitch=rate*UnityEngine.Random.Range(.963f,1.037f);
            if(delay>0)voice.PlayDelayed(delay);else voice.Play();
        }
        void UpdateActors(float dt){
            foreach(var u in units){
                if(u.hp<=0)u.death+=dt;
                float before=u.step+u.offset;
                float energy=u.Pose(dt,clock);
                if(u.hp>0&&u.walk>.48f&&u.wind<=0&&u.after<=0&&u.evade<=0&&clock>=nextFootstep&&
                   Mathf.FloorToInt(before*2-.68f)!=Mathf.FloorToInt((u.step+u.offset)*2-.68f)){
                    Sound("Skid",u.Player?.24f:u.Boss?.38f:.073f,
                        u.Player?1:u.Boss?.62f:1.23f,0,(u.pos.x-hero.pos.x)*.1f);
                    nextFootstep=clock+(u.Player?.068f:.035f);
                }
                if(!u.Player)continue;
                maul.localScale=new Vector3(.89f+.48f*energy,.67f+.27f*energy,.76f+.36f*energy);
                heat.SetColor("_EmissionColor",new Color(.11f,.12f,.14f)+new Color(1,.38f,.066f)*(energy*(u.after>0?2.7f:1.65f)));
                steel.SetPropertyBlock(heat);
                weaponLight.transform.position=HammerHead+Up*.12f;
                weaponLight.intensity=energy*4.8f;
                echo.enabled=energy>.025f;
                if(echo.enabled){
                    float scale=1+.58f*energy;
                    echo.transform.localScale=new Vector3(scale,1+.053f*energy,scale);
                    echoMat.SetColor("_Tint",new Color(1,1,1,energy*.88f));
                }
            }
        }
        Vector3 HammerHead=>maul.TransformPoint(Up*1.27f);
        void CameraStep(float dt){
            Vector3 target=!Started?new Vector3(0,.7f,-1.32f):Phase==Duel?Vector3.Lerp(hero.pos,boss.pos,.3f)+Up*1.1f:
                Phase==Arrival?(hero.pos+boss.pos)*.5f+Up*1.1f:hero.pos*.81f+Up*.66f;
            focus=Vector3.Lerp(focus,target,1-Mathf.Exp(-5*dt));
            framing=Mathf.Lerp(framing,Started?1:1.16f,1-Mathf.Exp(-3.4f*dt));
            float width=Mathf.Max(1,1.52f/view.aspect);
            var turn=Quaternion.Euler(52,0,0);
            impulseAge+=dt;
            float fade=impulse*Mathf.Exp(-impulseAge*14);
            var offset=fade*(impactDir*.09f*Mathf.Cos(46*impulseAge)+Up*.135f*Mathf.Sin(73*impulseAge));
            var recoil=Quaternion.Euler(fade*.54f*Mathf.Cos(55*impulseAge),0,fade*.32f*Mathf.Sin(44*impulseAge));
            view.transform.SetPositionAndRotation(focus-turn*Vector3.forward*((17.74f-fade*.32f)*zoom*framing*width)+offset,turn*recoil);
        }
        void Update(){
            float dt=Mathf.Min(Time.deltaTime,.05f);
            clock+=dt;shake=Mathf.Max(0,shake-dt);hit=Mathf.Max(0,hit-dt);
            var kb=Keyboard.current;var mouse=Mouse.current;
            if(kb!=null&&kb.rKey.wasPressedThisFrame){ResetFight();return;}
            if(mouse!=null)zoom=Mathf.Clamp(zoom-Mathf.Sign(mouse.scroll.y.ReadValue())*(mouse.scroll.y.ReadValue()==0?0:.07f),.69f,1.36f);
            Controls(out var move,out var light,out var heavy,out var evade);
            // Preserve presses during hit stop and the last few frames of recovery.
            swingBuffer=light?.12f:Mathf.Max(0,swingBuffer-dt);
            hammerBuffer=heavy?.18f:Mathf.Max(0,hammerBuffer-dt);
            rollBuffer=evade?.16f:Mathf.Max(0,rollBuffer-dt);
            holding=light;
            float paused=Mathf.Min(dt,freeze);
            freeze-=paused;
            float sim=dt-paused;
            if(sim>0)Simulate(sim,move);
            UpdateActors(sim);CameraStep(dt);UpdateEffects(dt);
        }
        void Controls(out Vector3 move,out bool swing,out bool heavy,out bool evade){
            var k=Keyboard.current;var m=Mouse.current;
            move=Vector3.zero;
            if(k!=null)move=new Vector3((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),0,(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0)).normalized;
            swing=(m!=null&&m.leftButton.isPressed)||(k!=null&&k.jKey.isPressed);
            heavy=(m!=null&&m.rightButton.isPressed)||(k!=null&&k.qKey.isPressed);
            evade=k!=null&&k.spaceKey.wasPressedThisFrame;
            if(m!=null){
                var ray=view.ScreenPointToRay(m.position.ReadValue());
                if(ray.direction.y<-.001f){
                    var d=Flat(ray.GetPoint((.55f-ray.origin.y)/ray.direction.y)-hero.pos);
                    if(d.magnitude>.14f)aim=d.normalized;
                }
            }
            ReadTouch(ref move,ref swing,ref heavy,ref evade);
            if(autoPlay||idleTest){
                float dist=Nearest();
                move=dist>(Phase==Duel?1.87f:1.32f)&&dist<100?aim:Vector3.zero;
                swing=dist<(Phase==Duel?2.19f:1.78f);heavy=dist<2.72f;evade=false;
                if(Phase==Duel&&boss.wind>0&&boss.wind<.19f){move=-aim;evade=true;}
                if(idleTest){move=Vector3.zero;swing=heavy=evade=false;}
            }
        }
        float Nearest(){
            float near=999;
            for(int i=1;i<8;i++){
                var u=units[i];if(u.hp<=0||u.Boss&&Phase!=Duel)continue;
                Vector3 delta=u.pos-hero.pos;
                if(delta.magnitude<near){near=delta.magnitude;aim=delta.normalized;}
            }
            return near;
        }
    }
}
