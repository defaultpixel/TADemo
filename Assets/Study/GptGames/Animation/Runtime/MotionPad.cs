using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GptGames.MotionAtlas
{
    // Use the same pointer gestures with mouse and touch.
    public sealed class MotionPad : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        IPointerClickHandler, IPointerDownHandler, IPointerUpHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public enum Command { Pick, Category, ToggleLibrary, Dismiss, Character, View, InPlace, Travel, Play, Repeat,
            Rate, Previous, Next, StepBack, StepNext, Visibility, Surface, Progress, Reset, Independent, Synchronize }
        public MotionConsole console;
        public Command command;
        public int argument;
        public Graphic feedback;
        public string hint;
        bool dragging, hovering;

        public void OnPointerEnter(PointerEventData data)
        {
            hovering = true;
            if (feedback) feedback.canvasRenderer.SetAlpha(.055f);
            if (!string.IsNullOrEmpty(hint)) console.Hint(hint);
        }
        public void OnPointerExit(PointerEventData data)
        {
            hovering = false;
            if (feedback) feedback.canvasRenderer.SetAlpha(0);
            if (!string.IsNullOrEmpty(hint)) console.Hint(null);
        }
        void Awake()
        {
            if (feedback || command == Command.Surface || command == Command.Progress ||
                command == Command.Dismiss) return;
            var overlay = new GameObject("Highlight", typeof(RectTransform), typeof(AtlasMark));
            var rect = (RectTransform)overlay.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var mark = overlay.GetComponent<AtlasMark>();
            mark.radius = command == Command.Play ? 50 : command == Command.Character ? 27 : 9;
            mark.raycastTarget = false;
            feedback = mark;
        }

        void OnEnable() { if (feedback) feedback.canvasRenderer.SetAlpha(0); }
        void OnDisable() { dragging = hovering = false; }
        public void OnPointerDown(PointerEventData data)
        {
            dragging = false;
            if (feedback) feedback.canvasRenderer.SetAlpha(.24f);
            if (command == Command.Progress)
            {
                console.BeginScrub();
                Scrub(data);
            }
        }
        public void OnPointerUp(PointerEventData data)
        {
            if (feedback) feedback.canvasRenderer.SetAlpha(hovering ? .055f : 0);
            if (command == Command.Progress) console.EndScrub();
        }
        public void OnBeginDrag(PointerEventData data) => dragging = true;
        public void OnDrag(PointerEventData data)
        {
            if (command == Command.Progress) Scrub(data);
            if (command == Command.Surface) console.Drag(320f*data.delta.x/Screen.width);
        }
        public void OnEndDrag(PointerEventData data) { if (command == Command.Progress) console.EndScrub(); }
        void Scrub(PointerEventData data)
        {
            var rect = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,data.position,data.pressEventCamera,out var p))
                console.Scrub(Mathf.InverseLerp(rect.rect.xMin,rect.rect.xMax,p.x));
        }
        public void OnPointerClick(PointerEventData data)
        {
            if (!dragging) console.Activate(command,argument,data.clickCount);
        }
    }
}

