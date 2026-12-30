using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace GhostOf
{
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class GosakuStudio : MonoBehaviour
    {
        public enum Shot { Inventory, Character, Jinbaori, Shoulder, Helmet, Leggings }
        public enum View { Matched, Relit, Albedo, WorldNormal, Material, Occlusion, DepthAndSection, UV, WeaveRegions }
        public enum Fabric { Jinbaori, Sleeves, Trousers, Armour, Cords }
        [HideInInspector] public Transform actor;
        [HideInInspector] public GameObject interfaceArt;
        [HideInInspector] public Transform backdrop;
        [HideInInspector] public Renderer tabard, carpet;
        [HideInInspector] public Renderer[] pieces;
        [HideInInspector] public Light key;
        [HideInInspector] public RawImage output;
        [HideInInspector] public Material presentation, channelDisplay;
        [HideInInspector] public Shader resolve;
        [SerializeField, HideInInspector] Shot shot;
        [SerializeField, HideInInspector] View mode;
        [SerializeField, HideInInspector] float yaw;
        [SerializeField, HideInInspector] bool hideInterface, hideTabard;
        [SerializeField, Range(0,1)] float transfer = 1;
        [SerializeField, Range(-2,2)] float exposure;
        [SerializeField] bool unfilteredMaples;
        [SerializeField] bool antialias = true;
        [SerializeField] bool keyboardAndMouse = true;
        [SerializeField] bool editFabric;
        [SerializeField] Fabric selection;
        [SerializeField] Color dye = Color.white;
        [SerializeField] Color patternDye = Color.white;
        [SerializeField, Range(0,2)] float threadNormal = 1;
        [SerializeField, Range(0,2)] float microContrast = 1;
        [SerializeField, Range(0,2)] float normalIntensity = 1;
        [SerializeField, Range(-.4f,.4f)] float roughness;
        [SerializeField, Range(0,2)] float specular = 1;
        [SerializeField, Range(0,2)] float sheen = 1;
        MaterialPropertyBlock custom;

        public Shot CurrentShot => shot;
        public View CurrentView => mode;
        public bool InterfaceHidden => hideInterface;
        public bool TabardHidden => hideTabard;
        public float Angle => yaw;
        public Camera Studio => cameraRig;
        const float BaseFov = 23.31938435f;
        const float Aspect = 16f / 9f;
        static readonly Vector3 Eye = new(.282f, 1.22164f, -6.7f);
        static readonly Vector3[] Centre = {
            new(0,.99f,0), new(0,.985f,0), new(0,1.09f,0),
            new(-.205f,1.395f,-.04f), new(0,1.702f,0), new(0,.407f,0)
        };
        static readonly float[] Heights = {2.76f,2.15f,1.095f,.57f,.61f,.905f};
        static readonly int StudioId=Shader.PropertyToID("_GosakuStudio");
        static readonly int ModeId=Shader.PropertyToID("_GosakuMode");
        static readonly int Registration=Shader.PropertyToID("_GosakuRegistration");
        static readonly int RawMaples=Shader.PropertyToID("_GosakuRawMaples");
        static readonly int Lamp=Shader.PropertyToID("_GosakuKey");
        static readonly int LampColour=Shader.PropertyToID("_GosakuKeyColour");
        static readonly int Options=Shader.PropertyToID("_GosakuControl");
        static readonly int Offset=Shader.PropertyToID("_GosakuJitter");
        static readonly int Weight=Shader.PropertyToID("_Weight");
        static readonly Vector2[] Samples={new(-.125f,-.375f),new(.375f,-.125f),new(.125f,.375f),new(-.375f,.125f)};
        Camera cameraRig;
        int sampleCount, sequence, lastState;
        CameraType originalCameraType;
        RenderTexture history;
        Material filter;
        bool accumulating;

        void OnEnable()
        {
            cameraRig=GetComponent<Camera>();
            // A dedicated 4K inventory preview keeps native texel density independent
            // of the project's main Game camera and its URP render scale.
            originalCameraType=cameraRig.cameraType;
            cameraRig.cameraType=CameraType.Preview;
            if (editFabric) ApplyFabric();
            RenderPipelineManager.beginCameraRendering+=BeginView;
            RenderPipelineManager.endCameraRendering+=EndView;
            ResetSamples();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall+=RefreshView;
            UnityEditor.Undo.undoRedoPerformed+=RefreshView;
#endif
        }

#if UNITY_EDITOR
        void RefreshView()
        {
            if (!this || !isActiveAndEnabled || !cameraRig || !cameraRig.targetTexture ||
                UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (editFabric || custom!=null) ApplyFabric();
            ResetSamples();
            Canvas.ForceUpdateCanvases();
            for (int j=0; j<(antialias?4:1); ++j) cameraRig.Render();
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }
#endif
        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall-=RefreshView;
            UnityEditor.Undo.undoRedoPerformed-=RefreshView;
#endif
            if (cameraRig) cameraRig.cameraType=originalCameraType;
            if (editFabric && pieces!=null)
                foreach (var p in pieces) if (p && IsSelected(p)) p.SetPropertyBlock(null);
            RenderPipelineManager.beginCameraRendering-=BeginView;
            RenderPipelineManager.endCameraRendering-=EndView;
            ReleaseHistory();
            if (filter) Dispose(filter);
        }
        static void Dispose(Object obj)
        {
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }
        void ReleaseHistory()
        {
            if (!history) return;
            history.Release();
            Dispose(history);
            history=null;
        }
        public void ResetSamples() => sampleCount=sequence=0;

        public void SetShot(Shot value)
        {
            shot=value;
            if (!cameraRig) cameraRig=GetComponent<Camera>();
            transform.position=Eye;
            if (shot==Shot.Inventory)
            {
                transform.rotation=Quaternion.Euler(1.08862f,0,0);
                cameraRig.fieldOfView=BaseFov;
            }
            else
            {
                Vector3 look=Centre[(int)value]-Eye;
                transform.rotation=Quaternion.LookRotation(look,Vector3.up);
                cameraRig.fieldOfView=2*Mathf.Atan(.5f*Heights[(int)value]/look.magnitude)*Mathf.Rad2Deg;
            }
            SyncLayers();
        }
        public void SetView(View value) { mode=value; SyncLayers(); }
        public void ToggleInterface() { hideInterface=!hideInterface; SyncLayers(); }
        public void ToggleTabard() { hideTabard=!hideTabard; SyncLayers(); }
        public void SetAngle(float degrees)
        {
            yaw=Mathf.DeltaAngle(0,degrees);
            if (actor) actor.localRotation=Quaternion.Euler(0,yaw,0);
            ResetSamples();
        }
        bool IsSelected(Renderer r)
        {
            switch (selection)
            {
                case Fabric.Jinbaori: return r==tabard;
                case Fabric.Sleeves: return r.name=="BrocadeSleeves";
                case Fabric.Trousers: return r.name=="Hakama";
                case Fabric.Armour: return r.name is "Sode" or "Kusazuri" or "Brass" or "DoAndKote" or "Suneate";
                case Fabric.Cords: return r.name is "OchreBraid" or "Tassels" or "HelmetLace" or "CollarFringe";
                default: return false;
            }
        }
        public Renderer SelectedPiece
        {
            get
            {
                if (pieces!=null)
                    foreach(var piece in pieces) if (piece && IsSelected(piece)) return piece;
                return tabard;
            }
        }
        public void ApplyFabric()
        {
            if (pieces==null) return;
            custom??=new MaterialPropertyBlock();
            foreach (var r in pieces)
            {
                if (!r || !r.sharedMaterial) continue;
                Material m=r.sharedMaterial;
                if (!m.HasProperty("_WeaveStrength")) continue;
                if (!editFabric || !IsSelected(r))
                {
                    if (r.HasPropertyBlock()) r.SetPropertyBlock(null);
                    continue;
                }
                custom.Clear();
                custom.SetVector("_Dye",Vector4.Scale(m.GetVector("_Dye"),dye.linear));
                custom.SetVector("_MotifDye",Vector4.Scale(m.GetVector("_MotifDye"),patternDye.linear));
                custom.SetFloat("_WeaveStrength",m.GetFloat("_WeaveStrength")*threadNormal);
                custom.SetFloat("_Pattern",m.GetFloat("_Pattern")*microContrast);
                custom.SetFloat("_NormalScale",m.GetFloat("_NormalScale")*normalIntensity);
                custom.SetFloat("_Sheen",m.GetFloat("_Sheen")*sheen);
                custom.SetFloat("_Glint",m.GetFloat("_Glint")*specular);
                custom.SetFloat("_Roughness",Mathf.Clamp(m.GetFloat("_Roughness")+roughness,.12f,.95f));
                r.SetPropertyBlock(custom);
            }
            ResetSamples();
        }
        public void ClearOverrides()
        {
            editFabric=false;
            dye=patternDye=Color.white;
            threadNormal=microContrast=normalIntensity=specular=sheen=1;
            roughness=0;
            ApplyFabric();
        }
        public void ResetView()
        {
            hideInterface=hideTabard=unfilteredMaples=false;
            if (editFabric || custom!=null) ClearOverrides();
            mode=View.Matched;
            transfer=1; exposure=0;
            SetAngle(0);
            SetShot(Shot.Inventory);
        }
        public void SyncLayers()
        {
            if (!cameraRig) return;
            if (interfaceArt) interfaceArt.SetActive(!hideInterface && shot==Shot.Inventory && mode<=View.Relit);
            if (output && presentation && channelDisplay)
                output.material=mode<=View.Relit?presentation:channelDisplay;
            if (tabard) tabard.enabled=!hideTabard;
            if (carpet) carpet.enabled=mode<=View.Relit && (shot==Shot.Inventory || shot==Shot.Character || shot==Shot.Leggings);
            FitPlanes();
            ResetSamples();
        }
        void FitPlanes()
        {
            float unit=2*Mathf.Tan(.5f*cameraRig.fieldOfView*Mathf.Deg2Rad);
            if (backdrop)
            {
                float height=backdrop.localPosition.z*unit;
                backdrop.localScale=new Vector3(height*Aspect,height,1);
            }
            if (interfaceArt)
            {
                var tr=interfaceArt.transform;
                tr.localScale=Vector3.one*(tr.localPosition.z*unit/2160f);
            }
        }

#if ENABLE_INPUT_SYSTEM
        void Update()
        {
            if (!Application.IsPlaying(gameObject) || !keyboardAndMouse) return;
            var keys=Keyboard.current;
            if (keys!=null)
            {
                if (keys.digit1Key.wasPressedThisFrame) ResetView();
                if (keys.digit2Key.wasPressedThisFrame) SetShot(Shot.Character);
                if (keys.digit3Key.wasPressedThisFrame) SetShot(Shot.Jinbaori);
                if (keys.digit4Key.wasPressedThisFrame) SetShot(Shot.Shoulder);
                if (keys.digit5Key.wasPressedThisFrame) SetShot(Shot.Helmet);
                if (keys.digit6Key.wasPressedThisFrame) SetShot(Shot.Leggings);
                if (keys.tabKey.wasPressedThisFrame)
                {
                    var next=(View)((int)mode+1);
                    if (next==View.DepthAndSection) next=View.UV;
                    SetView(next>View.WeaveRegions?View.Matched:next);
                }
                if (keys.uKey.wasPressedThisFrame) ToggleInterface();
                if (keys.jKey.wasPressedThisFrame) ToggleTabard();
                if (keys.fKey.wasPressedThisFrame) SetAngle(yaw+180);
                if (keys.mKey.wasPressedThisFrame) {unfilteredMaples=!unfilteredMaples;ResetSamples();}
                int spin=(keys.aKey.isPressed?1:0)-(keys.dKey.isPressed?1:0);
                if (spin!=0) SetAngle(yaw+spin*Time.unscaledDeltaTime*66);
            }
            var mouse=Mouse.current;
            if (mouse==null) return;
            if (mouse.leftButton.isPressed)
            {
                float dx=mouse.delta.ReadValue().x;
                if (Mathf.Abs(dx)>.01f) SetAngle(yaw-dx*2400f/Mathf.Max(640,Screen.width)*.23f);
            }
            float scroll=mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll)>0)
            {
                if (shot==Shot.Inventory) SetShot(Shot.Character);
                cameraRig.fieldOfView=Mathf.Clamp(cameraRig.fieldOfView*Mathf.Exp(-Mathf.Clamp(scroll/120f,-4,4)*.087f),3.5f,BaseFov);
                FitPlanes();
                ResetSamples();
            }
        }
#endif
        int State()
        {
            unchecked
            {
                int r=cameraRig.worldToCameraMatrix.GetHashCode()*31+cameraRig.fieldOfView.GetHashCode();
                r=r*31+(int)mode+(hideInterface?18:0)+(unfilteredMaples?56:0);
                r=r*31+transfer.GetHashCode(); r=r*31+exposure.GetHashCode();
                if (key)
                {
                    r=r*31+key.transform.rotation.GetHashCode();
                    r=r*31+key.color.GetHashCode();
                    r=r*31+(key.isActiveAndEnabled?key.intensity.GetHashCode():0);
                }
                if (pieces!=null) foreach (var p in pieces)
                {
                    if (!p || !p.enabled || !p.gameObject.activeInHierarchy || p.forceRenderingOff) continue;
                    r=r*31+p.localToWorldMatrix.GetHashCode();
                    if (p.sharedMaterial) r=r*31+p.sharedMaterial.ComputeCRC();
                }
                return r;
            }
        }

        void BeginView(ScriptableRenderContext context, Camera cam)
        {
            if (cam!=cameraRig) return;
            Shader.SetGlobalFloat(StudioId,1);
            Shader.SetGlobalFloat(ModeId,(float)mode);
            float spin=actor?Quaternion.Angle(Quaternion.identity,actor.localRotation):0;
            float angle=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,57,spin));
            float shift=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.05f,1.15f,Vector3.Distance(Eye,cam.transform.position)));
            Shader.SetGlobalFloat(Registration,transfer*angle*shift);
            Shader.SetGlobalFloat(RawMaples,unfilteredMaples?1:0);
            Shader.SetGlobalVector(Lamp,key?-key.transform.forward:new Vector3(-.706f,.544f,-.45f));
            Shader.SetGlobalColor(LampColour,key&&key.isActiveAndEnabled?key.color.linear*key.intensity:Color.black);
            Shader.SetGlobalVector(Options,new Vector4(Mathf.Pow(2,exposure),0,0,0));
            Shader.SetGlobalVector(Offset,Vector4.zero);
            var source=cam.targetTexture;
            accumulating=antialias && source && resolve && mode!=View.DepthAndSection;
            if (!accumulating) { ResetSamples();return; }
            if (!history || !history.IsCreated() || history.width!=source.width || history.height!=source.height)
            {
                ReleaseHistory();
                var desc=source.descriptor;
                desc.depthBufferBits=0;
                desc.useMipMap=desc.autoGenerateMips=false;
                desc.msaaSamples=desc.mipCount=1;
                history=new RenderTexture(desc){name="Gosaku samples",hideFlags=HideFlags.HideAndDontSave};
                history.Create();
                ResetSamples();
            }
            if (!filter) filter=new Material(resolve){hideFlags=HideFlags.HideAndDontSave};
            int k=State();
            if (lastState!=k) ResetSamples();
            lastState=k;
            Vector2 jitter=Samples[sequence];
            Shader.SetGlobalVector(Offset,new Vector4(2*jitter.x/source.width,2*jitter.y/source.height,0,0));
        }
        void EndView(ScriptableRenderContext context, Camera cam)
        {
            if (cam!=cameraRig) return;
            Shader.SetGlobalFloat(StudioId,0);
            Shader.SetGlobalFloat(ModeId,0);
            Shader.SetGlobalVector(Offset,Vector4.zero);
            var target=cam.targetTexture;
            if (!accumulating || !history || !filter || !target) return;
            var current=RenderTexture.active;
            try
            {
                sequence=(sequence+1)&3;
                sampleCount=Mathf.Min(16,sampleCount+1);
                filter.SetFloat(Weight,1f/sampleCount);
                Graphics.Blit(target,history,filter);
                Graphics.CopyTexture(history,0,0,target,0,0);
                if (target.useMipMap && !target.autoGenerateMips) target.GenerateMips();
            }
            finally {RenderTexture.active=current;}
#if UNITY_EDITOR
            if (!Application.isPlaying && sampleCount<4) UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
#endif
        }
    }
}
