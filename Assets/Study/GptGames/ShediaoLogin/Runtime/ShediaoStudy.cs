using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ShediaoLogin
{
    /// <summary>Study controls for this single captured pose. All material variations use per-renderer overrides.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class ShediaoStudy : MonoBehaviour
    {
        public enum Shot { Login, Character, Costume, Bodice, Sleeve, Skirt }
        public enum SurfaceView { Lit, BaseColour, WorldNormal, Embroidery, Roughness, WeaveRegions }

        [SerializeField, HideInInspector] Camera studio;
        [SerializeField, HideInInspector] GameObject interfaceArt;
        [SerializeField, HideInInspector] Renderer[] garments, portrait, cranes, decoration;
        [SerializeField, HideInInspector] RawImage screen;
        [SerializeField, HideInInspector] Material studioGrade, ungraded;
        [SerializeField, HideInInspector] Renderer paper;
        [SerializeField, HideInInspector] Color savedClear;
        [SerializeField, HideInInspector] Material brocade;
        [SerializeField, HideInInspector] Texture2D isolatedBrocadeLight;
        [SerializeField, HideInInspector] Shot shot;
        [SerializeField, HideInInspector] float yaw;
        [SerializeField] SurfaceView display;
        [SerializeField] bool hideInterface;
        [SerializeField] bool overrideMaterial;
        [SerializeField] Color silkTint = Color.white;
        [SerializeField] Color threadTint = Color.white;
        [SerializeField, Range(0, 1)] float embroidery = 1;
        [SerializeField, Range(0, 2)] float weave = 1;
        [SerializeField, Range(0, 2)] float lustre = 1;
        [SerializeField, Range(-.5f, .5f)] float roughness;
        [SerializeField, Range(0, 1)] float gauze = 1;
        [SerializeField, Range(0, 1)] float poseLighting = 1;
        [SerializeField, Range(0, 1)] float beforeSimulation;
        [SerializeField] bool keyboardShortcuts = true;

        public Shot CurrentShot => shot;
        public float Angle => yaw;
        public bool CanRotate => shot == Shot.Character || shot == Shot.Costume;
        public Renderer[] Garments => garments;
        public Camera Studio => studio;
        public GameObject InterfaceArt => interfaceArt;
        public RawImage DisplayImage => screen;
        public SurfaceView CurrentSurface => display;
        const float FovScale = 6.568144f;
        const float Aspect = 3840f / 2035;
        MaterialPropertyBlock block;

        void OnEnable()
        {
            // Renderer overrides are not serialized. Rebuild them without resetting a manually edited camera.
            SyncVisibility();
            if (shot != Shot.Login || overrideMaterial || display != SurfaceView.Lit || beforeSimulation > 0) ApplySurface();
#if UNITY_EDITOR
            UnityEditor.Undo.undoRedoPerformed += OnUndo;
#endif
        }

#if UNITY_EDITOR
        void OnDisable() => UnityEditor.Undo.undoRedoPerformed -= OnUndo;

        void OnUndo()
        {
            if (!this || Application.isPlaying) return;
            SyncVisibility();
            ApplySurface();
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }
#endif

#if ENABLE_INPUT_SYSTEM
        void Update()
        {
            if (!Application.IsPlaying(gameObject)) return;
            var kb = Keyboard.current;
            if (!keyboardShortcuts) return;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) Restore();
                else if (kb.digit2Key.wasPressedThisFrame) SetShot(Shot.Character);
                else if (kb.digit3Key.wasPressedThisFrame) SetShot(Shot.Costume);
                else if (kb.digit4Key.wasPressedThisFrame) SetShot(Shot.Bodice);
                else if (kb.digit5Key.wasPressedThisFrame) SetShot(Shot.Sleeve);
                else if (kb.digit6Key.wasPressedThisFrame) SetShot(Shot.Skirt);
                else if (kb.fKey.wasPressedThisFrame) SetAngle(yaw + 180);
                else if (kb.tabKey.wasPressedThisFrame)
                    SetSurface((SurfaceView)(((int)display + 1) % ((int)SurfaceView.WeaveRegions + 1)));
                else if (kb.uKey.wasPressedThisFrame && shot == Shot.Login && display == SurfaceView.Lit)
                {
                    hideInterface = !hideInterface;
                    SyncVisibility();
                }
                int spin = (kb.aKey.isPressed ? 1 : 0) - (kb.dKey.isPressed ? 1 : 0);
                if (spin != 0) SetAngle(yaw + 66 * spin * Time.unscaledDeltaTime);
            }
            var mouse = Mouse.current;
            if (mouse == null || !studio || !CanRotate) return;
            if (mouse.leftButton.isPressed)
            {
                float dx = mouse.delta.ReadValue().x;
                if (Mathf.Abs(dx) > .01f) SetAngle(yaw - dx * 552 / Mathf.Max(640, Screen.width));
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0)
            {
                float baseFov = 2 * Mathf.Atan(1 / FovScale) * Mathf.Rad2Deg;
                studio.fieldOfView = Mathf.Clamp(studio.fieldOfView *
                    Mathf.Exp(-Mathf.Clamp(scroll / 120, -4, 4) * .087f), baseFov * .29f, baseFov);
                ResetSampling();
            }
        }
#endif
        static void Hide(Renderer[] renderers, bool hide)
        {
            if (renderers == null) return;
            foreach (var r in renderers)
                if (r) r.forceRenderingOff = hide;
        }

        public void SyncVisibility()
        {
            bool data = display != SurfaceView.Lit;
            bool login = !data && shot == Shot.Login;
            if (paper) paper.forceRenderingOff = data;
            if (screen && studioGrade && ungraded)
            {
                var target = data ? ungraded : studioGrade;
                if (screen.material != target)
                {
                    if (studio && data)
                    {
                        savedClear = studio.backgroundColor;
                        studio.backgroundColor = new Color(.31f, .31f, .31f, 1);
                    }
                    else if (studio && screen.material == ungraded) studio.backgroundColor = savedClear;
                    screen.material = target;
                }
            }
            bool ui = login && !hideInterface;
            if (interfaceArt && interfaceArt.activeSelf != ui) interfaceArt.SetActive(ui);
            Hide(cranes, !login);
            Hide(portrait, data || shot == Shot.Costume);
            Hide(decoration, !login);
        }

        public void SetSurface(SurfaceView mode)
        {
            display = mode;
            SyncVisibility();
            ApplySurface();
        }

        // The meshes are stored in the capture's world coordinates. Revolve around the
        // standing pose, leaving the paper, cameras and cranes in their original space.
        public void SetAngle(float degrees)
        {
            if (!CanRotate) SetShot(Shot.Character);
            RotatePortrait(degrees);
            ResetSampling();
        }

        void RotatePortrait(float degrees)
        {
            yaw = Mathf.DeltaAngle(0, degrees);
            Vector3 centre = new(-.1f, 0, 0);
            Quaternion rotation = Quaternion.Euler(0, yaw, 0);
            transform.localRotation = rotation;
            transform.localPosition = centre - rotation * centre;
        }

        public void SetShot(Shot selection)
        {
            if (!studio || !interfaceArt) return;
            shot = selection;
            if (!CanRotate) RotatePortrait(0);
            SyncVisibility();

            // Reframe optically from the original camera centre. The silk is rendered again at the new size.
            Vector3 framing = shot switch
            {
                Shot.Bodice => new Vector3(.462f, .433f, 4.25f),
                Shot.Sleeve => new Vector3(.505f, .249f, 3.63f),
                Shot.Skirt => new Vector3(.464f, .721f, 2.08f),
                _ => new Vector3(.5f, .5f, 1f)
            };
            Vector3 aim = new Vector3((2 * framing.x - 1) * Aspect, 1 - 2 * framing.y, FovScale);
            studio.transform.SetPositionAndRotation(new Vector3(0, 1.3819921875f, -8.06231506f),
                Quaternion.Euler(2.5f, 0, 0) * Quaternion.LookRotation(aim));
            studio.fieldOfView = 2 * Mathf.Atan(1 / (FovScale * framing.z)) * Mathf.Rad2Deg;
            ApplySurface();
        }

        void ConfigureOverrides(Renderer subject)
        {
            block ??= new MaterialPropertyBlock();
            block.Clear();
            // The cranes cast a wing shadow across the skirt. Remove that caster in isolated shots.
            if (shot != Shot.Login && isolatedBrocadeLight && brocade && subject.sharedMaterial == brocade)
                block.SetTexture("_Irradiance", isolatedBrocadeLight);
            // 3 and 4 are reserved for coverage and depth during light calibration.
            int channel = (int)display;
            if (channel > 0) block.SetFloat("_Probe", channel < 3 ? channel : channel + 2);
            if (overrideMaterial)
            {
                block.SetColor("_Tint", silkTint);
                block.SetColor("_ThreadTint", threadTint);
                block.SetFloat("_EmbroideryWeight", embroidery);
                block.SetFloat("_Weave", weave);
                block.SetFloat("_Lustre", lustre);
                block.SetFloat("_Roughness", roughness);
                block.SetFloat("_Opacity", gauze);
                block.SetFloat("_CaptureLight", poseLighting);
            }
        }

        public void ApplySurface()
        {
            if (garments == null) return;
            foreach (var r in garments)
            {
                if (!r) continue;
                ConfigureOverrides(r);
                r.SetPropertyBlock(block.isEmpty ? null : block);
                if (r is SkinnedMeshRenderer sk && sk.sharedMesh && sk.sharedMesh.blendShapeCount > 0 &&
                    !Mathf.Approximately(sk.GetBlendShapeWeight(0), beforeSimulation * 100))
                    sk.SetBlendShapeWeight(0, beforeSimulation * 100);
            }
            ResetSampling();
        }

        void ResetSampling()
        {
            if (studio && studio.TryGetComponent(out ShediaoSampling sampling)) sampling.ResetHistory();
        }

        [ContextMenu("还原截帧参数")]
        public void Restore()
        {
            hideInterface = overrideMaterial = false;
            silkTint = threadTint = Color.white;
            embroidery = weave = lustre = gauze = poseLighting = 1;
            roughness = beforeSimulation = 0;
            display = SurfaceView.Lit;
            SetShot(Shot.Login);
        }
    }
}
