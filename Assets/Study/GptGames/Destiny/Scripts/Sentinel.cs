using UnityEngine;
namespace Study.Meridian
{
    // Both legs of each pair pivot independently. Local front points towards -Z.
    public sealed class Sentinel : MonoBehaviour
    {
        public int model;
        public Transform core;
        public Transform[] limbs;
        public Transform[] cannons;
        public Renderer casing;
        [System.NonSerialized] public float hp,maxHP,fire,wind,phase,flash,step,age,death,stagger;
        [System.NonSerialized] public int volley;
        [System.NonSerialized] public Vector3 anchor,aim,push;
        [System.NonSerialized] public bool charging;
        public bool Air=>model==0;
        public bool Boss=>model==2;
        public float Size=>transform.localScale.x;
        public float Radius=1;
        public Vector3 Center=>transform.position;
        public bool Alive=>hp>0;
        public void Setup(int index,int wave){
            maxHP=hp=Boss?1800:Air?105+15*wave:192+18*wave;
            anchor=Center;fire=.74f+.33f*(index%5);phase=1.37f*index;
            foreach(var child in limbs)child.localRotation=Quaternion.identity;
        }
        public void Pose(float dt,float speed,float clock){
            age+=dt;flash=Mathf.Max(0,flash-dt);
            step+=dt*(Air?3.8f:Boss?3.4f:5.1f)*speed;
            float gait=Mathf.Min(1,speed);
            for(int j=0;j<limbs.Length;j++){
                float s=Mathf.Sin(step+(j==0||j==3?0:Mathf.PI));
                if(Boss&&j>=2)limbs[j].localRotation=Quaternion.Euler(25+48*wind+.16f*Mathf.Sin(phase+clock*3)-s*8*gait,0,j==2?-6:6);
                else if(!Air)limbs[j].localRotation=Quaternion.Euler(s*gait*(Boss?17:21),0,(j%2==0?1:-1)*Mathf.Max(s,0)*11*gait);
            }
        }
    }
}