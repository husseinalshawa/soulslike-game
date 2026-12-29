using System;

namespace UnityEngine
{
    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public class Canvas : Behaviour { public RenderMode renderMode; public Camera worldCamera; public int sortingOrder; }
    public class CanvasGroup : Behaviour { public float alpha = 1f; }

    public class RectTransform : Transform
    {
        private Vector2 size = new(100, 100), min = new(0.5f, 0.5f), max = new(0.5f, 0.5f), piv = new(0.5f, 0.5f), pos;
        public Vector2 sizeDelta { get => size; set { size = value; Touch(); } }
        public Vector2 anchorMin { get => min; set { min = value; Touch(); } }
        public Vector2 anchorMax { get => max; set { max = value; Touch(); } }
        public Vector2 pivot { get => piv; set { piv = value; Touch(); } }
        public Vector2 anchoredPosition { get => pos; set { pos = value; Touch(); } }
    }

    public class Font : Object { public Material material = new(); }
    public enum TextAnchor
    {
        UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight
    }

    public static class Resources
    {
        private static readonly Font font = new();
        public static T GetBuiltinResource<T>(string path) where T : Object => font as T;
        public static T Load<T>(string path) where T : Object => null;
    }
}

namespace UnityEngine.EventSystems { public class EventSystem : Behaviour { } }
namespace UnityEngine.InputSystem.UI { public class InputSystemUIInputModule : Behaviour { } }

namespace UnityEngine.UI
{
    public class CanvasScaler : Behaviour { public Vector2 referenceResolution; }
    public class GraphicRaycaster : Behaviour { }

    public class Graphic : Behaviour
    {
        private Color tint = Color.white;
        internal bool changed = true;
        public bool raycastTarget = true;
        public Color color { get => tint; set { if (tint.Same(value)) return; tint = value; changed = true; } }
        public RectTransform rectTransform => (RectTransform)transform;
        internal override void Attached() => Web.Bridge.Graphics.Add(this);
        internal override void Detached() => Web.Bridge.Graphics.Remove(this);
    }

    public class Image : Graphic { }

    public class Text : Graphic
    {
        private string value = "";
        private int points = 14;
        private TextAnchor anchor;
        public Font font;
        public string text { get => value; set { if (this.value == value) return; this.value = value; changed = true; } }
        public int fontSize { get => points; set { points = value; changed = true; } }
        public TextAnchor alignment { get => anchor; set { anchor = value; changed = true; } }
    }

    public class Button : Behaviour
    {
        public class ButtonClickedEvent
        {
            private Action calls;
            public void AddListener(Action call) => calls += call;
            public void Invoke() => calls?.Invoke();
        }
        public ButtonClickedEvent onClick = new();
        private bool usable = true;
        public bool interactable
        {
            get => usable;
            set { usable = value; if (GetComponent<Graphic>() is { } g) g.changed = true; }
        }
    }
}
