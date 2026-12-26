using UnityEngine;
using UnityEngine.InputSystem;
using System;
using System.Collections.Generic;
using Random = UnityEngine.Random;

namespace Study.Meridian
{
    [DisallowMultipleComponent]
    public sealed partial class Meridian : MonoBehaviour
    {
        [Header("Pilot")]
        public Camera sight;
        public CharacterController motor;
        public Transform gun,cell,glove,bore;
        public Light muzzleLight;
        public float sensitivity=.083f;
        [Header("Encounter")]
        public Sentinel[] reserves,opening;
        public Material line,glow,shock;
        
        public AudioClip[] clips;
        public int Round{get;private set;}
        public int Kills{get;private set;}
        public bool Won{get;private set;}
        public bool Failed=>hp<=0;
        public int Shots{get;private set;}
        public int Nades{get;private set;}
        public int Supers{get;private set;}
        const float Shield=90,HP=110,GrenadeCD=6,StormTime=4;
        static readonly Color Ion=new Color(.09f,1.95f,3.5f),Plasma=new Color(3.3f,.34f,.08f),Nova=new Color(1.3f,.47f,4.8f);
        static readonly Vector3 Up=Vector3.up;
        float victoryDelay,hp,shield,lastDamage,charge,grenade,throwTime,reload,automatic,heat,wound,marker,ads,bob,clock,super,nextRound;
        float yaw,pitch,vertical,kick,kickSpeed,shake,stepSound,strafe,lean;
        Vector3 start,drift,walk;
        bool started,crit,paused,pendingThrow;
        int link,channel;
        Sentinel boss;
        readonly List<Sentinel> foes=new();
        readonly Dictionary<string,AudioClip> bank=new();
        readonly AudioSource[] channels=new AudioSource[24];
        Vector3 Eye=>sight.transform.position;
        Vector3 Aim=>sight.transform.forward;
        Vector3 Feet=>motor.transform.position;
        static float Damp(float rate,float dt)=>1-Mathf.Exp(-rate*dt);
        static float Down(float t,float dt)=>Mathf.Max(0,t-dt);
        void Awake(){
            start=Feet;
            foreach(var c in clips)bank[c.name]=c;
            for(int i=0;i<channels.Length;i++){
                var ch=gameObject.AddComponent<AudioSource>();ch.playOnAwake=false;ch.spatialBlend=0;channels[i]=ch;
            }
            if(bank.TryGetValue("Hum",out var hum)){
                var bg=gameObject.AddComponent<AudioSource>();bg.clip=hum;bg.loop=true;bg.volume=.085f;bg.Play();
            }
            LoadComet();FitSuit();
            SetupFx();
            foreach(var target in opening)target.gameObject.SetActive(false);
            Restart();
        }
        void Start(){CursorState(false);}
        void CursorState(bool capture){
            Cursor.lockState=capture?CursorLockMode.Locked:CursorLockMode.None;
            Cursor.visible=!capture;
        }
        void OnApplicationFocus(bool active){
            if(!active&&started&&!Won&&!Failed){paused=true;CursorState(false);}
        }
        void OnDisable(){CursorState(false);}
        void Restart(){
            foreach(var t in foes)if(t)Destroy(t.gameObject);
            foes.Clear();ResetFx();boss=null;
            foreach(var ch in channels)ch.Stop();
            motor.enabled=false;motor.transform.SetPositionAndRotation(start,Quaternion.identity);motor.enabled=true;
            drift=walk=Vector3.zero;
            yaw=pitch=vertical=kick=kickSpeed=shake=stepSound=strafe=lean=0;
            victoryDelay=reload=heat=automatic=throwTime=grenade=super=wound=marker=ads=bob=clock=nextRound=0;
            ResetWeapons();lastDamage=-10;hp=HP;shield=Shield;charge=100;
            Round=Kills=Shots=Nades=Supers=0;link=0;Won=started=paused=pendingThrow=false;
            Wave();SetView(0);CursorState(false);
        }
        void Sound(string key,float volume,float speed=1,float pan=0,float delay=0){
            if(!bank.TryGetValue(key,out var clip))return;
            AudioSource ch=channels[channel++%channels.Length];
            ch.Stop();ch.clip=clip;ch.volume=volume*.72f;ch.pitch=speed*Random.Range(.952f,1.048f);
            ch.panStereo=Mathf.Clamp(pan,-.83f,.83f);
            if(delay>0)ch.PlayDelayed(delay);else ch.Play();
        }
        float Pan(Vector3 p)=>Vector3.Dot(sight.transform.right,(p-Eye).normalized)*.76f;
        void Update(){
            var k=Keyboard.current;var m=Mouse.current;
            bool click=m!=null&&m.leftButton.wasPressedThisFrame;
            float dt=Mathf.Min(.05f,Time.deltaTime);
            if(Inspect(k,m,dt))return;
            if(Won||Failed){
                if(k!=null&&(k.rKey.wasPressedThisFrame||k.enterKey.wasPressedThisFrame)){Restart();return;}
                clock+=dt;heat=Down(heat,dt);muzzleLight.intensity=0;if(cometLight)cometLight.intensity=0;shake=super=0;
                victoryDelay=Down(victoryDelay,dt);
                marker=Down(marker,dt);wound=Down(wound,dt);hammer=Down(hammer,dt);
                ads=Down(ads,dt*6);SetView(dt);
                foreach(var f in foes)if(!f.Alive)Wreck(f,dt);
                rounds.Clear();
                UpdateFx(dt);return;
            }
            if(started&&k!=null&&k.escapeKey.wasPressedThisFrame){paused=!paused;CursorState(!paused);return;}
            if(paused){
                if(click){paused=false;CursorState(true);}return;
            }
            SelectWeapon(k,m,dt);
            if(!started){
                if(click||k!=null&&(k.enterKey.wasPressedThisFrame||k.wKey.wasPressedThisFrame||k.qKey.wasPressedThisFrame||k.fKey.wasPressedThisFrame)){
                    started=true;CursorState(true);
                }else{
                    clock+=dt;SetView(dt);MoveEnemies(dt,false);UpdateFx(dt);return;
                }
            }
            clock+=dt;
            marker=Down(marker,dt);wound=Down(wound,dt);heat=Down(heat,dt);automatic=Down(automatic,dt);
            grenade=Down(grenade,dt);throwTime=Down(throwTime,dt);shake=Down(shake,dt);
            Reload(dt);
            if(clock-lastDamage>3.5f){shield=Mathf.Min(Shield,shield+24*dt);hp=Mathf.Min(HP,hp+7*dt);}
            if(super<=0)charge=Mathf.Min(100,charge+dt*2.8f);
            if(nextRound>0){nextRound-=dt;if(nextRound<=0)Wave();}
            var axis=Vector2.zero;bool fire=false,zoom=false,jump=false,run=false,prime=false,cast=false,manualReload=false;
            {
                if(m!=null){
                    Vector2 delta=m.delta.ReadValue()*sensitivity*(1-ads*.44f);
                    yaw+=delta.x;pitch=Mathf.Clamp(pitch-delta.y,-86,86);
                    fire=m.leftButton.isPressed;zoom=m.rightButton.isPressed;
                    drift=Vector3.Lerp(drift,new Vector3(-delta.x,-delta.y,0)*.0044f,Damp(13,dt));
                }
                if(k!=null){
                    axis=new Vector2((k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0),(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0));
                    jump=k.spaceKey.wasPressedThisFrame;run=k.leftShiftKey.isPressed;
                    prime=k.qKey.wasPressedThisFrame;cast=k.fKey.wasPressedThisFrame;manualReload=k.rKey.wasPressedThisFrame;
                }
            }
            motor.transform.rotation=Quaternion.Euler(0,yaw,0);
            float desired=zoom&&reload<=0&&draw<=0&&throwTime<=0?1:0;
            ads=Mathf.MoveTowards(ads,desired,dt*7);
            strafe=Mathf.Lerp(strafe,axis.x,Damp(11,dt));
            bool sprint=run&&!zoom&&!fire&&axis.y>0;
            float pace=sprint?9:5.8f-ads*2.1f;
            var velocity=motor.transform.TransformDirection(new Vector3(axis.x,0,axis.y).normalized)*pace;
            walk=Vector3.Lerp(walk,velocity,Damp(motor.isGrounded?16:6,dt));
            if(motor.isGrounded&&vertical<=0)vertical=jump?7.9f:-2;
            vertical-=dt*20;
            motor.Move((walk+Up*vertical)*dt);
            float speed=motor.isGrounded?walk.magnitude:0;
            bob+=dt*speed*2.03f;stepSound+=dt*speed;
            if(stepSound>2.23f){stepSound-=2.23f;Sound(Mathf.Sin(bob)>0?"Step":"Step2",.19f);}
            lean=Mathf.Lerp(lean,sprint?1:0,Damp(9,dt));
            SetView(dt);
            if(cast&&charge>=99.99f&&super<=0){super=StormTime;charge=0;Supers++;Sound("Rift",.96f);link=0;}
            if(prime&&grenade<=0){
                throwTime=.48f;grenade=GrenadeCD;Nades++;Sound("Launch",.53f,1.22f);
                pendingThrow=true;
            }
            if(pendingThrow&&throwTime<=.336f){pendingThrow=false;Toss();}
            // The storm is independent of the weapon and never takes over the camera.
            if(super>0){SuperPulse();super=Down(super,dt);}
            Trigger(fire,click,manualReload);
            MoveEnemies(dt,true);Projectiles(dt);UpdateFx(dt);
            if(!Won&&!Failed&&nextRound<=0&&!foes.Exists(e=>e&&e.Alive)){
                if(Round==3){Won=true;victoryDelay=.97f;Sound("Shield",.54f);CursorState(false);}
                else{nextRound=2.85f;shield=Shield;hp=Mathf.Min(HP,hp+55);grenade=0;charge=Mathf.Min(100,charge+20);Sound("Lock",.27f);}
            }
        }
        void SetView(float dt){
            float force=-kick*243-kickSpeed*23;
            kickSpeed+=force*dt;kick=Mathf.Clamp(kick+kickSpeed*dt,-1.6f,4);
            float movement=Mathf.Min(1,walk.magnitude/5.4f)*(1-ads*.82f);
            float j=shake*shake*19;
            sight.transform.localPosition=Up*(1.64f+Mathf.Sin(bob*2)*movement*.021f);
            sight.transform.localRotation=Quaternion.Euler(pitch-kick+j*Mathf.Sin(clock*137),j*Mathf.Cos(clock*129),-strafe*.95f+j*.4f);
            sight.fieldOfView=Mathf.Lerp(66,44,ads)+lean*3.6f;
            float r=reload>0?1-reload/ReloadTime:0;
            float load=Mathf.Sin(Mathf.PI*r),toss=Mathf.Sin(Mathf.PI*throwTime/.48f);
            float holster=Mathf.Pow(draw/DrawTime,2);
            Vector3 sway=new Vector3(Mathf.Sin(bob)*movement*.012f+.004f*Mathf.Sin(clock*1.6f),.004f*Mathf.Sin(clock*2)+Mathf.Cos(bob*2)*movement*.009f,0);
            sway=(sway+Vector3.ClampMagnitude(drift,.024f))*(1-ads);
            float scale=.54f;
            if(Physics.Raycast(Eye,Aim,out var obstruction,1.05f,1))scale=Mathf.Clamp(obstruction.distance*.6f,.178f,.54f);
            if(sidearm){CometPose(sway,scale,r,load,toss,holster);Sleeve(dt,scale,r,toss);return;}
            var hand=Vector3.Lerp(new Vector3(.24f,-.254f,.494f),new Vector3(0,-.174f,.458f),ads);
            hand+=sway+new Vector3(.018f*load+.17f*toss,.085f*load-.26f*toss-.36f*holster-.07f*lean,-kick*.035f+.119f*load);
            gun.localScale=Vector3.one*scale;gun.localPosition=hand*scale;
            gun.localRotation=Quaternion.Euler(-2.9f*(1-ads)-kick*2.5f-load*15+lean*13+holster*29,-8*(1-ads)-load*5-lean*23,-3*(1-ads)-load*51+lean*23);
            cell.localPosition=new Vector3(-.028f,-.303f,.015f)*Mathf.Sin(Mathf.PI*Mathf.Clamp01((r-.23f)*1.9f));
            Sleeve(dt,scale,r,toss);
        }
    }
}
