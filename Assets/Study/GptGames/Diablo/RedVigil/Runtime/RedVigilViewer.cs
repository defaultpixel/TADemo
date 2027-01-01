using UnityEngine;
using UnityEngine.InputSystem;

namespace RedVigil
{
    /// <summary>驱动展台而非重新导入的模型。场景在编辑模式下也可以直接观看。</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class RedVigilViewer : MonoBehaviour
    {
        [SerializeField] Transform turntable;
        [SerializeField, Range(0, 1)] float dragSensitivity = .26f;
        [SerializeField] float degreesPerSecond = 18f;
        [SerializeField] bool turn;
        Camera lens;
        float heading, elevation = 3f, focus = .98f, radius = 1.09f;
        float lastSpan;
        int screenWidth, screenHeight;

        public void Bind(Transform root)
        {
            turntable = root;
            Show(1);
        }

        public void Frame(float yaw, float height, float extent, float pitch = 3f)
        {
            if (!lens) lens = GetComponent<Camera>();
            heading = yaw;
            focus = Mathf.Clamp(height, .06f, 1.98f);
            radius = Mathf.Clamp(extent, .16f, 1.42f);
            elevation = Mathf.Clamp(pitch, -16f, 29f);
            if (turntable) turntable.localRotation = Quaternion.Euler(0f, heading, 0f);
            lens.orthographic = true;
            lens.orthographicSize = radius * Mathf.Max(1f, .451f / Mathf.Max(.1f, lens.aspect));
            Quaternion facing = Quaternion.Euler(elevation, 0, 0);
            transform.SetPositionAndRotation(Vector3.up * focus - facing * Vector3.forward * 4.2f, facing);
        }

        public void Show(int preset)
        {
            turn = false;
            switch (preset)
            {
                case 2: Frame(90, .98f, 1.09f); break;
                case 3: Frame(180, .98f, 1.09f); break;
                case 4: Frame(270, .98f, 1.09f); break;
                case 5: Frame(12, 1.727f, .294f, 1); break;
                case 6: Frame(0, 1.045f, .565f, 2); break;
                case 7: Frame(159, 1.18f, .803f, 4); break;
                default: Frame(0, .98f, 1.09f); break;
            }
        }

        void Awake()
        {
            lens = GetComponent<Camera>();
            if (turntable) heading = turntable.localEulerAngles.y;
            Frame(heading, focus, radius, elevation);
        }

        void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.digit1Key.wasPressedThisFrame || keyboard.homeKey.wasPressedThisFrame) Show(1);
                if (keyboard.digit2Key.wasPressedThisFrame) Show(2);
                if (keyboard.digit3Key.wasPressedThisFrame) Show(3);
                if (keyboard.digit4Key.wasPressedThisFrame) Show(4);
                if (keyboard.digit5Key.wasPressedThisFrame) Show(5);
                if (keyboard.digit6Key.wasPressedThisFrame) Show(6);
                if (keyboard.digit7Key.wasPressedThisFrame) Show(7);
                if (keyboard.spaceKey.wasPressedThisFrame) turn = !turn;
            }

            Vector2 drag = Vector2.zero;
            float lift = 0, zoom = 1;
            var touch = Touchscreen.current;
            if (touch != null && touch.primaryTouch.press.isPressed)
            {
                if (touch.touches.Count > 1 && touch.touches[1].press.isPressed)
                {
                    var a = touch.touches[0];
                    var b = touch.touches[1];
                    float span = Vector2.Distance(a.position.ReadValue(), b.position.ReadValue());
                    if (lastSpan > 20 && span > 20) zoom = Mathf.Clamp(lastSpan / span, .68f, 1.4f);
                    lastSpan = span;
                    lift = (a.delta.ReadValue().y + b.delta.ReadValue().y) * .5f;
                }
                else
                {
                    lastSpan = 0;
                    drag = touch.primaryTouch.delta.ReadValue();
                }
            }
            else
            {
                lastSpan = 0;
                Mouse mouse = Mouse.current;
                if (mouse != null)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    if (mouse.leftButton.isPressed) drag = delta;
                    if (mouse.rightButton.isPressed || mouse.middleButton.isPressed) lift = delta.y;
                    float wheel = mouse.scroll.ReadValue().y;
                    if (wheel != 0)
                    {
                        float steps = Mathf.Abs(wheel) > 8 ? wheel / 120f : wheel;
                        zoom = Mathf.Exp(-.13f * Mathf.Clamp(steps, -6, 6));
                        // 缩放时尽可能保留鼠标指向的纵向观察位置。
                        float height = mouse.position.ReadValue().y / Mathf.Max(1, Screen.height) - .5f;
                        float next = Mathf.Clamp(radius * zoom, .16f, 1.42f);
                        lift -= height * Screen.height * (1 - next / radius);
                    }
                }
            }
            if (drag.sqrMagnitude > 0) turn = false;
            if (!turn && drag == Vector2.zero && zoom == 1 && lift == 0 &&
                screenWidth == Screen.width && screenHeight == Screen.height) return;
            screenWidth = Screen.width;
            screenHeight = Screen.height;
            float yaw = heading - drag.x * dragSensitivity + (turn ? degreesPerSecond * Time.unscaledDeltaTime : 0);
            Frame(Mathf.Repeat(yaw, 360f), focus - lift * 2 * radius / Mathf.Max(1, screenHeight),
                radius * zoom, elevation + drag.y * dragSensitivity * .45f);
        }
    }
}
