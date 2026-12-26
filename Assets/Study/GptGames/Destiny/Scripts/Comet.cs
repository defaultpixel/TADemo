using UnityEngine;
using UnityEngine.InputSystem;

namespace Study.Meridian
{
    public sealed partial class Meridian
    {
        const int RifleCapacity=32,CometCapacity=8;
        const float DrawTime=.23f,CometInterval=.34f;
        static readonly Color Amber=new Color(3.7f,1.31f,.2f);
        Transform cannon,drum,indicators,cometBore;
        Light cometLight;
        Vector3 drumRest;
        bool sidearm;
        int rifleRounds,cometRounds;
        float draw,triggerBuffer,hammer;
        int Mag=>sidearm?CometCapacity:RifleCapacity;
        float ReloadTime=>sidearm?1.68f:1.46f;
        int ammo{
            get=>sidearm?cometRounds:rifleRounds;
            set{if(sidearm)cometRounds=value;else rifleRounds=value;}
        }
        Transform ActiveBore=>sidearm?cometBore:bore;
        Color ShotTint=>sidearm?Amber:Ion;

        void LoadComet(){
            foreach(var c in Resources.LoadAll<AudioClip>("Meridian07"))bank[c.name]=c;
            var prefab=Resources.Load<GameObject>("Meridian07/Comet");
            if(!prefab){Debug.LogError("Missing Meridian07/Comet prefab");return;}
            cannon=Instantiate(prefab,sight.transform,false).transform;
            drum=cannon.Find("Comet Cylinder");drumRest=drum.localPosition;
            indicators=cannon.Find("Charge");
            cometBore=cannon.Find("Bore");cometLight=cometBore.GetComponent<Light>();
        }
        void ResetWeapons(){
            rifleRounds=RifleCapacity;cometRounds=CometCapacity;
            Equip(false);draw=0;
        }
        void Equip(bool useComet){
            sidearm=useComet;
            gun.gameObject.SetActive(!useComet);
            if(cannon)cannon.gameObject.SetActive(useComet);
            draw=DrawTime;heat=ads=reload=hammer=triggerBuffer=0;
            muzzleLight.intensity=0;
            if(cometLight)cometLight.intensity=0;
        }
        void SelectWeapon(Keyboard keys,Mouse mouse,float dt){
            draw=Down(draw,dt);hammer=Down(hammer,dt);triggerBuffer=Down(triggerBuffer,dt);
            bool next=sidearm;
            if(keys!=null&&keys.digit1Key.wasPressedThisFrame)next=false;
            else if(keys!=null&&keys.digit2Key.wasPressedThisFrame)next=true;
            else if(mouse!=null&&Mathf.Abs(mouse.scroll.ReadValue().y)>.01f)next=!sidearm;
            if(next!=sidearm&&cannon){
                Equip(next);
                Sound(sidearm?"CometLock":"Close",.38f,1.24f);
            }
        }
        void Trigger(bool held,bool pressed,bool manualReload){
            if(sidearm&&pressed)triggerBuffer=.135f;
            if(throwTime>=.21f||reload>0||draw>0)return;
            if((manualReload&&ammo<Mag)||(ammo==0&&automatic<=0)){
                reload=ReloadTime;triggerBuffer=0;
                Sound(sidearm?"CometSpin":"Loading",.59f,.93f);
            }else if(automatic<=0&&(sidearm?triggerBuffer>0:held)){
                triggerBuffer=0;
                Shoot();
            }
        }
        void Reload(float dt){
            if(reload<=0)return;
            float latch=sidearm?.36f:.52f;
            if(reload>latch&&reload-dt<=latch)Sound(sidearm?"CometLock":"Close",.58f,1,.14f);
            reload=Down(reload,dt);
            if(reload<=0)ammo=Mag;
        }
        void CometPose(Vector3 sway,float scale,float r,float load,float toss,float holster){
            float t=1-hammer/CometInterval;
            float recoil=Mathf.Sin(Mathf.PI*Mathf.Pow(t,.64f))*Mathf.Exp(-t*2.6f)*2.35f;
            var hand=Vector3.Lerp(new Vector3(.19f,-.219f,.446f),new Vector3(0,-.115f,.44f),ads);
            hand+=sway+new Vector3(.058f*load+.12f*toss,.042f*recoil-.039f*load-.3f*toss-.091f*lean-.35f*holster,-.063f*recoil+.06f*load);
            cannon.localScale=Vector3.one*scale;cannon.localPosition=hand*scale;
            cannon.localRotation=Quaternion.Euler(-4*(1-ads)-(16-8*ads)*recoil-26*load+lean*12+holster*31,
                -11*(1-ads)-24*load-19*lean+2*recoil,-8*(1-ads)+48*load+26*lean-6*recoil-16*holster);
            float slide=Mathf.SmoothStep(0,1,(r-.15f)*6)*Mathf.SmoothStep(0,1,(.81f-r)*7);
            drum.localPosition=drumRest+new Vector3(-.154f,-.008f,-.034f)*slide;
            float advance=Mathf.SmoothStep(0,1,t*2.1f);
            float spin=Mathf.SmoothStep(0,1,(r-.21f)*1.93f);
            drum.localRotation=Quaternion.Euler(0,slide*18,45*(CometCapacity-cometRounds-1+advance)+spin*720);
            int lit=r>.79f?CometCapacity:cometRounds;
            for(int i=0;i<indicators.childCount;i++){
                var bar=indicators.GetChild(i).gameObject;
                if(bar.activeSelf!=(i<lit))bar.SetActive(i<lit);
            }
        }
    }
}
