using UnityEngine;
using UnityEngine.InputSystem;

namespace LayerLab
{
    // 比较时保持正交投影、同步旋转、相同参数与平行主光。三颗球只有编译分支不同。
    [DisallowMultipleComponent]
    public sealed class LayerBench : MonoBehaviour
    {
        public Camera lens;
        public Light key;
        public Renderer backdrop;
        public Renderer[] subjects;
        public LayerGraph[] examples;
        [Min(0)] public int startIndex = 2;
        public bool followQualityOnMobile = true;

        public int Sample { get; private set; }
        public int Focus { get; private set; } = -1;
        public Channel View { get; private set; }
        public LayerGraph Graph => examples[Sample];
        public bool Spinning { get; private set; }
        public bool Hidden { get; private set; }
        public bool FoldOnly { get; private set; }
        public float Blend { get; private set; }
        public float Varnish { get; private set; }
        public float Shift { get; private set; }
        public float Angle { get; private set; }
        public int VisibleIndex => Focus == 3 ? autoIndex : Focus;
        public float Radius { get; private set; }
        public float CenterY { get; private set; }
        public float Interval { get; private set; }
        public float Scale { get; private set; }
        public bool Narrow => Screen.width < 1.24f*Screen.height;

        int autoIndex;
        int width, height, lastQuality = -1;
        float yaw, pitch;
        LabOverlay overlay;
        Material room, originalRoom;
        readonly Material[] materials = new Material[3];
        readonly Material[] originals = new Material[3];
        Vector2 press;
        bool dragging, moved, dirty;
        int picked = -1;
        float originalYaw, originalPitch;

        void OnEnable()
        {
            if (!lens || !key || !backdrop || subjects == null || subjects.Length != 3 || examples == null || examples.Length == 0)
            {
                Debug.LogError("Layer Lab 需要一部相机、一盏主光、背景和三个样本位置。",this);
                enabled=false; return;
            }
            foreach (var example in examples)
                if (!example || !example.compiled || example.costs == null || example.costs.Length != 3)
                {
                    Debug.LogError("请先编译场景中的全部 LayerGraph。",this); enabled=false; return;
                }
            originalRoom=backdrop.sharedMaterial;
            room=new Material(originalRoom) {hideFlags=HideFlags.DontSave};
            backdrop.sharedMaterial=room;
            for(int i=0;i<3;i++) originals[i]=subjects[i].sharedMaterial;
            overlay=new LabOverlay(this);
            Focus=Application.isMobilePlatform && followQualityOnMobile ? 3 : -1;
            Sample=Mathf.Clamp(startIndex,0,examples.Length-1);
            RefreshQuality();
            Choose(Sample);
            Layout();
            RenderState();
        }

        void RefreshQuality()
        {
            lastQuality=QualitySettings.GetQualityLevel();
            autoIndex=(int)LayerQuality.Resolve(Tier.Auto);
        }

        public void Choose(int index)
        {
            if (index<0 || index>=examples.Length) return;
            Sample=index;
            for (int i=0;i<3;i++)
            {
                if(materials[i]) Destroy(materials[i]);
                var instance=new Material(Graph.compiled) { hideFlags=HideFlags.DontSave, name=Graph.name+" / "+(Tier)i };
                instance.SetFloat("_Presentation",1);
                subjects[i].sharedMaterial=materials[i]=instance;
            }
            ResetValues();
        }

        public void ResetValues()
        {
            Blend=Graph.initialBlend;
            Varnish=Graph.initialVarnish;
            Shift=Angle=yaw=pitch=0;
            Spinning=FoldOnly=false;
            ShowChannel(Channel.Beauty);
        }

        public void ShowChannel(Channel mode)
        {
            View=mode;
            for(int i=0;i<3;i++) LayerQuality.Configure(materials[i],i==2 && FoldOnly?Tier.FoldOnly:(Tier)i,mode);
            dirty=true;
        }

        public void ShowTier(int index)
        {
            if (index==3 && FoldOnly){ FoldOnly=false;ShowChannel(View); }
            Focus=Mathf.Clamp(index,-1,3);
            Layout();
        }

        public void ToggleFold()
        {
            FoldOnly=!FoldOnly;
            if(Focus==0 || Focus==1)ShowTier(2);
            if (Focus==3)ShowTier(-1);
            ShowChannel(View);
        }

        public void ToggleLight() { Spinning=!Spinning;dirty=true; }
        public void ToggleOverlay() { Hidden=!Hidden;Layout(); }

        public void Adjust(int slider, float fraction)
        {
            float t=Mathf.Clamp01(fraction);
            if(slider==0) Blend=t;
            if(slider==1) Varnish=t;
            if(slider==2) Shift=Mathf.Lerp(-.32f,.32f,t);
            if(slider==3){ Angle=t*360-180;Spinning=false; }
            dirty=true;
        }

        public float PositionX(int index) => width*.5f+(Focus<0?index-1:0)*Interval;

        void Layout()
        {
            width=Mathf.Max(1,Screen.width); height=Mathf.Max(1,Screen.height);
            float aspect=(float)width/height;
            float s=Scale=Mathf.Clamp(Mathf.Min(width/1360f,height/765f),.52f,2.5f);
            if(Narrow) s=Scale=Mathf.Clamp(width/675f,.56f,2.5f);
            bool solo=Focus>=0;
            // Screen 的原点在左下，覆盖层按左上原点布局。只在这里做一次变换。
            float top=Hidden?.045f*height:Narrow?125*s:95*s;
            float bottom=Hidden?.045f*height:Narrow?height-285*s:height-228*s;
            if(Hidden) bottom=height-top;
            float available=Mathf.Max(20,bottom-top);
            Radius=Mathf.Max(8,Mathf.Min(width*(solo?.435f:.1395f),available*(solo?.48f:.46f)));
            CenterY=top+available*.5f;
            Interval=width*(Narrow?.326f:.315f);

            lens.orthographic=true;
            lens.orthographicSize=1;
            for (int i=0;i<3;i++)
            {
                subjects[i].enabled=!solo || i==VisibleIndex;
                subjects[i].transform.position=new Vector3((PositionX(i)-width*.5f)*2/height,1-2*CenterY/height,0);
                subjects[i].transform.localScale=Vector3.one*(4*Radius/height);
            }
            backdrop.transform.localScale=new Vector3(aspect*2,2,1);
            room.SetVector("_Layout",new Vector4(1-CenterY/height,Radius/height,Interval/width,aspect));
            room.SetFloat("_Count",solo?1:3);
            dirty=true;
        }

        void Update()
        {
            if (QualitySettings.GetQualityLevel()!=lastQuality){ RefreshQuality();Layout(); }
            if (width!=Screen.width || height!=Screen.height) Layout();
            ReadKeyboard();
            ReadPointer();
            if (Spinning)
            {
                Angle=Mathf.Repeat(Angle+Time.unscaledDeltaTime*23f+180,360)-180;
                if(!dirty)
                {
                    RotateLights();
                    if(!Hidden)overlay.UpdateLight();
                }
            }
            if (dirty) RenderState();
        }

        void ReadKeyboard()
        {
            var k=Keyboard.current;
            if(k==null)return;
            if(k.digit1Key.wasPressedThisFrame)ShowTier(0);
            if(k.digit2Key.wasPressedThisFrame)ShowTier(1);
            if(k.digit3Key.wasPressedThisFrame)ShowTier(2);
            if(k.digit0Key.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame)ShowTier(-1);
            if(k.aKey.wasPressedThisFrame)ShowTier(Focus==3?-1:3);
            if(k.tabKey.wasPressedThisFrame)Choose((Sample+1)%examples.Length);
            if(k.spaceKey.wasPressedThisFrame)ToggleLight();
            if(k.hKey.wasPressedThisFrame)ToggleOverlay();
            if(k.fKey.wasPressedThisFrame)ToggleFold();
            if(k.eKey.wasPressedThisFrame)ShowChannel(View==Channel.Error?Channel.Beauty:Channel.Error);
            if(k.rKey.wasPressedThisFrame)ResetValues();
        }

        void ReadPointer()
        {
            var pointer = Pointer.current;
            if (pointer==null) return;
            Vector2 p=pointer.position.ReadValue();
            p.y=height-p.y;
            bool down=pointer.press.wasPressedThisFrame, held=pointer.press.isPressed, up=pointer.press.wasReleasedThisFrame;
            if(down)
            {
                dragging=false;
                if(!Hidden && overlay.Press(p)) return;
                picked=-1;
                for(int i=0;i<3;i++)
                    if(subjects[i].enabled && Vector2.Distance(p,new Vector2(PositionX(i),CenterY))<=Radius) picked=i;
                press=p; originalYaw=yaw; originalPitch=pitch;
                dragging=true;moved=false;
            }
            if(!dragging) { if(held) overlay.Drag(p);if(up)overlay.Release();return; }
            Vector2 delta=p-press;
            moved |= delta.sqrMagnitude>20;
            if(held && moved)
            {
                yaw=originalYaw-delta.x*105/Radius;
                pitch=Mathf.Clamp(originalPitch+delta.y*78/Radius,-88,88);
                SyncRotation();
            }
            if(up)
            {
                dragging=false;
                if(!moved && picked!=-1) ShowTier(Focus<0?picked:-1);
            }
        }

        void SyncRotation()
        {
            var rotation=Quaternion.Euler(pitch,yaw,0);
            for(int i=0;i<3;i++)subjects[i].transform.rotation=rotation;
        }

        void RenderState()
        {
            dirty=false;
            SyncRotation();
            RotateLights();
            for(int i=0;i<3;i++)
            {
                var m=materials[i];
                m.SetFloat("_Blend",Blend);
                m.SetFloat("_Varnish",Varnish);
                m.SetFloat("_RoughnessShift",Shift);
            }
            overlay.Refresh();
        }

        void RotateLights()
        {
            key.transform.rotation=Quaternion.Euler(0,Angle,0)*Quaternion.LookRotation(new Vector3(.58f,-.66f,.79f));
            float theta=Angle*Mathf.Deg2Rad;
            var cs=new Vector4(Mathf.Cos(theta),Mathf.Sin(theta),0,0);
            for(int i=0;i<3;i++)materials[i].SetVector("_EnvRotation",cs);
        }

        void OnDisable()
        {
            if(overlay==null)return;
            overlay.Dispose();overlay=null;
            if (backdrop) backdrop.sharedMaterial=originalRoom;
            Destroy(room);
            for(int i=0;i<3;i++)
            {
                if(subjects[i]) { subjects[i].enabled=true;subjects[i].sharedMaterial=originals[i]; }
                if(materials[i]) Destroy(materials[i]);
            }
        }
    }
}
