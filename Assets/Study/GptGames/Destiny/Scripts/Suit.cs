using UnityEngine;
using UnityEngine.InputSystem;

namespace Study.Meridian
{
    public sealed partial class Meridian
    {
        Transform suit,bracer,palm,capsule,visor,mantle,chest;
        readonly Transform[] fingers=new Transform[5],shoulder=new Transform[2],fore=new Transform[2];
        bool inspecting;
        float suitYaw,inspectTime,zoomSuit,freeTurn,handFlex;
        Vector3 saveEye;
        Quaternion saveAim;
        float saveFov;
        Transform RigPart(string id,Transform parent){
            return Instantiate(Resources.Load<GameObject>("Meridian07/"+id),parent,false).transform;
        }
        void FitSuit(){
            suit=RigPart("Vanguard",transform);
            var bones=suit.GetComponentInChildren<SkinnedMeshRenderer>().bones;
            foreach(var part in bones){
                switch(part.name){
                    case "Helmet":visor=part;break;
                    case "Mantle":mantle=part;break;
                    case "Hull":chest=part;break;
                    case "Upper0":shoulder[0]=part;break;
                    case "Upper1":shoulder[1]=part;break;
                    case "Lower0":fore[0]=part;break;
                    case "Lower1":fore[1]=part;break;
                }
            }
            suit.position=new Vector3(0,.009f,-10.83f);
            var fill=new GameObject("Suit softbox").AddComponent<Light>();
            fill.transform.SetParent(suit,false);fill.transform.localPosition=new Vector3(-.45f,1.91f,-1.23f);
            fill.range=3;fill.color=new Color(.74f,.89f,1);fill.intensity=2.15f;
            suit.gameObject.SetActive(false);
            glove.gameObject.SetActive(false);
            bracer=RigPart("Forearm",sight.transform);palm=RigPart("Palm",sight.transform);
            capsule=RigPart("Capsule",palm);capsule.gameObject.SetActive(false);
            var rig=palm.Find("Frame/PalmBase");
            for(int i=0;i<5;i++)fingers[i]=rig.Find(i<4?"Digit"+i:"Thumb");
        }
        bool Inspect(Keyboard k,Mouse m,float dt){
            if(k!=null&&(k.vKey.wasPressedThisFrame||(inspecting&&k.escapeKey.wasPressedThisFrame))){
                inspecting=!inspecting;
                suit.gameObject.SetActive(inspecting);effects.gameObject.SetActive(!inspecting);
                foreach(var e in foes)if(e)e.casing.enabled=!inspecting;
                cannon.gameObject.SetActive(!inspecting&&sidearm);gun.gameObject.SetActive(!inspecting&&!sidearm);
                palm.gameObject.SetActive(!inspecting);bracer.gameObject.SetActive(!inspecting);
                if(inspecting){
                    saveEye=Eye;saveAim=sight.transform.rotation;saveFov=sight.fieldOfView;
                    CursorState(false);suitYaw=-23;inspectTime=zoomSuit=0;freeTurn=1.6f;
                }else{
                    sight.transform.SetPositionAndRotation(saveEye,saveAim);sight.fieldOfView=saveFov;
                    CursorState(started&&!Won&&!Failed&&!paused);
                    return true;
                }
            }
            if(!inspecting)return false;
            inspectTime+=dt;freeTurn-=dt;
            if(m!=null){
                if(m.leftButton.isPressed){suitYaw-=m.delta.ReadValue().x*.46f;freeTurn=2;}
                zoomSuit=Mathf.Clamp01(zoomSuit+Mathf.Sign(m.scroll.ReadValue().y)*Mathf.Min(.14f,Mathf.Abs(m.scroll.ReadValue().y)));
            }
            if(freeTurn<=0)suitYaw+=dt*19;
            suit.rotation=Quaternion.Euler(0,suitYaw,0);
            sight.transform.SetPositionAndRotation(new Vector3(0,1.08f+.41f*zoomSuit,-14.15f),Quaternion.Euler(2.19f,0,0));
            sight.fieldOfView=Mathf.Lerp(37,17,zoomSuit);
            float breath=Mathf.Sin(inspectTime*2.25f);
            chest.localRotation=Quaternion.Euler(-2+breath*1.23f,3.7f*Mathf.Sin(inspectTime),-2);
            visor.localRotation=Quaternion.Euler(-5+breath,-13+8*Mathf.Sin(inspectTime*.87f),1.25f);
            mantle.localRotation=Quaternion.Euler(3+4*Mathf.Sin(inspectTime*2),2,4*Mathf.Cos(inspectTime*1.8f));
            shoulder[0].localRotation=Quaternion.Euler(14+breath,-9,-7);
            shoulder[1].localRotation=Quaternion.Euler(-9+breath,-4,5);
            fore[0].localRotation=Quaternion.Euler(28-2*breath,-24,15);
            fore[1].localRotation=Quaternion.Euler(9+breath,6,3);return true;
        }
        static float Window(float x,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        void Sleeve(float dt,float scale,float r,float toss){
            var item=sidearm?cannon:gun;
            float grab=Window(r,.018f,.213f)*(1-Window(r,.78f,.992f));
            var idle=sidearm?new Vector3(-.078f,-.171f,-.018f):new Vector3(-.133f,-.071f,.472f);
            var hold=sidearm?drum.localPosition+new Vector3(-.116f,-.112f,-.023f):
                cell.localPosition+new Vector3(-.117f,-.237f,.226f);
            Vector3 reach=Vector3.Lerp(idle,hold,grab);
            float transfer=4*grab*(1-grab);
            reach+=new Vector3(-.077f,-.076f,.012f)*transfer;
            Vector3 wrist=sight.transform.InverseTransformPoint(item.TransformPoint(reach))/scale;
            float throwPhase=1-throwTime/.48f;
            float extend=Window(throwPhase,.12f,.46f)*(1-Window(throwPhase,.49f,.96f));
            float release=Window(throwPhase,.255f,.476f)*(1-Window(throwPhase,.57f,.93f));
            var palmRoll=item.localRotation*Quaternion.Euler(-6*grab,-3-14*transfer,-12*grab);
            if(throwTime>0){
                var prep=new Vector3(-.344f,-.267f,.502f);
                var pass=new Vector3(-.171f,-.042f,.833f);
                float move=Window(throwPhase,0,.17f)*(1-Window(throwPhase,.74f,1));
                wrist=Vector3.Lerp(wrist,Vector3.Lerp(prep,pass,extend),move);
                palmRoll=Quaternion.Slerp(palmRoll,Quaternion.Euler(-28+36*extend,17,23-49*extend),move);
            }
            capsule.gameObject.SetActive(throwTime>0&&throwPhase>.079f&&throwPhase<.301f);
            palm.localPosition=wrist*scale;palm.localScale=Vector3.one*scale;palm.localRotation=palmRoll;
            handFlex=Mathf.Lerp(handFlex,transfer*.58f+release,1-Mathf.Exp(-31*dt));
            for(int i=0;i<5;i++)
                fingers[i].localRotation=Quaternion.Euler(0,handFlex*(i-2)*6,(i==4?23:-37+2*i)*handFlex);
            Vector3 elbow=new Vector3(-.46f-.032f*lean,-.437f-.06f*transfer-.074f*grab,.093f-.056f*grab);
            Vector3 to=wrist-elbow;
            bracer.localPosition=elbow*scale;
            bracer.localScale=new Vector3(1,1,(to.magnitude+.028f)/.54f)*scale;
            bracer.localRotation=Quaternion.LookRotation(to,Vector3.up)*Quaternion.Euler(0,0,-14+grab*32+22*toss);
        }
    }
}