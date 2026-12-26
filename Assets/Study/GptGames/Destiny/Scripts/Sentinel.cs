using UnityEngine;

namespace Study.Meridian
{
    public sealed class Sentinel : MonoBehaviour
    {
        public int model;
        public Transform core;
        public Transform[] limbs,cannons;
        public Renderer casing;
        [System.NonSerialized] public float hp,maxHP,fire,wind,phase,flash,step,age,death,stagger;
        [System.NonSerialized] public int volley;
        [System.NonSerialized] public Vector3 anchor,aim,push;
        public bool Air=>model==0;
        public bool Boss=>model==2;
        public float Size=>transform.localScale.x;
        public float Radius=1;
        public Vector3 Center=>transform.position;
        public bool Alive=>hp>0;
        public float Ignition=>wind<=0?0:1-Mathf.Clamp01(wind/(Boss?1.1f:Air?.42f:.68f));
        public float Kick{get;private set;}
        public bool Landed{get;private set;}
        public Vector3 Contact{get;private set;}

        // Each pair alternates between a planted foot and a fixed world-space stride.
        sealed class Leg{
            public Transform thigh,shin,foot;
            public Vector3 home,from,to,pos;
            public float upper,lower,progress=1;
            public int pair;
        }
        Leg[] legs;
        Transform body,helmet,optic;
        readonly Transform[] arms=new Transform[2],elbows=new Transform[2],fins=new Transform[2];
        float tension,react,roll,lean,stride,stun;
        int pair;
        Transform Part(string id)=>System.Array.Find(limbs,t=>t.name==id);
        public void Setup(int index,int wave){
            maxHP=hp=Boss?1800:Air?105+15*wave:192+18*wave;
            anchor=Center;fire=.74f+.33f*(index%5);phase=1.37f*index;
            body=Part("Hull");helmet=Part("Helmet");optic=Part("Optic");
            for(int j=0;j<2;j++){
                arms[j]=Part((Air?"Wing":"Upper")+j);elbows[j]=Part("Lower"+j);fins[j]=Part("Fin"+j);
            }
            legs=new Leg[Air?0:Boss?2:4];
            for(int i=0;i<legs.Length;i++){
                var a=Part("Thigh"+i);var b=Part("Shin"+i);var c=Part("Foot"+i);
                legs[i]=new Leg{thigh=a,shin=b,foot=c,pos=c.position,home=Quaternion.Inverse(transform.rotation)*(c.position-Center),
                    upper=Vector3.Distance(a.position,b.position),lower=Vector3.Distance(b.position,c.position),pair=(i==0||i==3)?0:1};
            }
        }
        public void Discharge(){Kick=1;}
        public void Impact(Vector3 dir,bool critical){
            react=Mathf.Min(1,react+(critical?.8f:.4f));
            roll=Mathf.Clamp(roll+Vector3.Dot(transform.right,dir)*13,-9,9);
        }
        void Stride(float dt,Vector3 velocity){
            bool walking=false;
            foreach(var leg in legs)if(leg.progress<1)walking=true;
            float duration=Boss?.32f:.196f;
            if(!walking&&Alive){
                float largest=Boss?.24f:.21f;
                int group=-1;
                foreach(var leg in legs){
                    Vector3 neutral=Center+transform.rotation*leg.home;
                    neutral.y=anchor.y+leg.home.y;
                    float error=Vector3.Distance(leg.pos,neutral)+(leg.pair==pair?.08f:0);
                    if(error>largest){largest=error;group=leg.pair;}
                }
                if(group>=0){
                    foreach(var leg in legs)if(leg.pair==group){
                        leg.progress=0;leg.from=leg.pos;
                        leg.to=Center+transform.rotation*leg.home+Vector3.ClampMagnitude(velocity*duration*1.18f,.71f);
                        leg.to.y=anchor.y+leg.home.y;
                    }
                    pair=1-group;
                }
            }
            foreach(var leg in legs){
                if(leg.progress<1){
                    leg.progress=Mathf.Clamp01(leg.progress+dt/duration);
                    float t=leg.progress;
                    leg.pos=Vector3.Lerp(leg.from,leg.to,t*t*(3-2*t))+Vector3.up*(4*t*(1-t)*(Boss?.312f:.277f));
                    if(t>=1){Contact=leg.pos;Landed=true;}
                }
                var a=leg.thigh;var b=leg.shin;var c=leg.foot;
                a.localRotation=b.localRotation=Quaternion.identity;
                Vector3 axis=leg.pos-a.position;
                float dist=Mathf.Clamp(axis.magnitude,Mathf.Abs(leg.upper-leg.lower)+.001f,leg.upper+leg.lower-.001f);
                axis.Normalize();
                var pole=Boss?-transform.forward:Vector3.up;
                var bend=Vector3.ProjectOnPlane(pole,axis).normalized;
                float along=(leg.upper*leg.upper+dist*dist-leg.lower*leg.lower)/(2*dist);
                Vector3 knee=axis*along+bend*Mathf.Sqrt(Mathf.Max(.0001f,leg.upper*leg.upper-along*along));
                a.rotation=Quaternion.FromToRotation(b.position-a.position,knee)*a.rotation;
                b.rotation=Quaternion.FromToRotation(c.position-b.position,leg.pos-b.position)*b.rotation;
                c.rotation=transform.rotation*Quaternion.Euler(-14*Mathf.Sin(leg.progress*Mathf.PI*2),0,0);
            }
        }
        public void Pose(float dt,Vector3 velocity,Vector3 player){
            age+=dt;flash=Mathf.Max(0,flash-dt);Landed=false;
            float s=1-Mathf.Exp(-10*dt);
            lean=Mathf.Lerp(lean,Mathf.Clamp(Vector3.Dot(transform.right,velocity)/3,-1,1),s);
            stride=Mathf.Lerp(stride,Mathf.Clamp01(velocity.magnitude/2.4f),s);
            stun=Mathf.Lerp(stun,stagger>0?1:0,s);
            tension=Mathf.Lerp(tension,wind>0?.45f+.55f*Ignition:0,s);
            Kick*=Mathf.Exp(-dt*10);react*=Mathf.Exp(-dt*9);roll*=Mathf.Exp(-dt*8);
            step+=velocity.magnitude*dt*(Boss?4.31f:5.56f);
            float sway=Mathf.Sin(age*2.8f+phase);
            Vector3 to=transform.InverseTransformDirection(player-core.position);
            float pitch=Mathf.Clamp(Mathf.Atan2(to.y,Mathf.Max(.01f,-to.z))*Mathf.Rad2Deg,-31,23);
            float yaw=Mathf.Clamp(-Mathf.Atan2(to.x,Mathf.Max(.01f,-to.z))*Mathf.Rad2Deg,-29,29);
            body.localRotation=Quaternion.Euler(pitch*(Air?.86f:.46f)+react*8+Kick*7-stun*22-stride*4,
                yaw*.66f+Mathf.Sin(step)*stride*4,roll+lean*(Air?19:6)+sway*1.65f);
            if(optic)optic.localRotation=Quaternion.Euler(pitch*.36f,yaw*.3f,age*39+tension*82);
            if(helmet)helmet.localRotation=Quaternion.Euler(pitch*.6f-4+4*sway,yaw*.44f+4*sway,stun*12);
            for(int j=0;j<2;j++){
                float dir=j==0?-1:1;
                if(Air){
                    arms[j].localRotation=Quaternion.Euler(sway*9,-dir*(7+19*stride+21*tension),dir*(sway*8+11*tension+Kick*23-stun*36));
                }else if(Boss){
                    float lifted=volley%2==j?tension:0;
                    arms[j].localRotation=Quaternion.Euler(Mathf.Lerp(-5+Mathf.Sin(step)*dir*stride*14,pitch*.65f,lifted)+13*Kick,dir*7*(1-lifted),dir*(11+16*tension));
                    elbows[j].localRotation=Quaternion.Euler(8+22*tension+sway*7+stun*19,0,0);
                    fins[j].localRotation=Quaternion.Euler(3*sway,0,-dir*(tension*24+Kick*11+(hp<maxHP*.5f?13:0)));
                }
            }
            if(!Air)Stride(dt,velocity);
        }
        public void Collapse(float dt){
            float t=1-death/.88f;
            if(Air){
                transform.position+=dt*(push+Vector3.down*(5*t));transform.Rotate(0,dt*117,dt*213);return;
            }
            float drop=Mathf.SmoothStep(0,1,t*1.42f);
            body.localRotation=Quaternion.Euler(-52*drop,14*drop,9*drop);
            transform.position=new Vector3(Center.x,anchor.y-drop*(Boss?1.87f:.77f),Center.z);
            if(Boss)foreach(var arm in arms)arm.localRotation=Quaternion.Euler(51*drop,0,0);
            foreach(var leg in legs)leg.progress=1;
            Stride(0,Vector3.zero);
        }
    }
}