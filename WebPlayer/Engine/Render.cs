using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class Shader : Object
    {
        public static Shader Find(string name) => new Shader { name = name };
    }

    public class Material : Object
    {
        private Color tint = Color.white;
        internal Renderer user;
        internal bool transparent;
        public int renderQueue;
        public Material() { }
        public Material(Shader shader) { }
        public Color color
        {
            get => tint;
            set { if (tint.Same(value)) return; tint = value; if (user is not null) Web.Bridge.Recolor.Add(user); }
        }
        public void SetFloat(string property, float value) { if (property == "_Surface") transparent = value > 0f; }
        public void SetColor(string property, Color value) => color = value;
        public void SetOverrideTag(string tag, string value) { }
        public void EnableKeyword(string keyword) { }
    }

    public class Renderer : Component
    {
        private Material mat;
        private bool on = true;
        internal PrimitiveType? primitive;
        internal bool created;

        public Renderer() => mat = new Material { user = this };
        public Material material
        {
            get => mat;
            set { mat = value; mat.user = this; Web.Bridge.Recolor.Add(this); }
        }
        public bool forceRenderingOff;
        public Rendering.ShadowCastingMode shadowCastingMode; // الظل تقرره دفعات game.js
        public bool enabled { get => on; set { if (on != value) { on = value; transform.Touch(); } } }
        internal override void Attached() { Web.Bridge.Renderers.Add(this); transform.Touch(); }
        internal override void Detached() { Web.Bridge.Renderers.Remove(this); }
    }

    public class MeshRenderer : Renderer { }
    public enum LightType { Directional, Point, Spot, Area }

    public class Light : Behaviour
    {
        internal static readonly List<Light> All = new();
        public LightType type;
        public float intensity = 1f;
        public float range = 10f;
        public Color color = Color.white;
        internal override void Attached() => All.Add(this);
        internal override void Detached() => All.Remove(this);
    }

    public static class RenderSettings
    {
        public static bool fog;
        public static Color fogColor;
        public static float fogDensity;
        public static Color ambientLight;
    }

    public enum CameraClearFlags { Skybox, SolidColor, Depth, Nothing }

    public class Camera : Behaviour
    {
        public static Camera main { get; private set; }
        public float fieldOfView = 60f;
        public float nearClipPlane = 0.3f;
        public CameraClearFlags clearFlags;
        public Color backgroundColor;
        internal override void Attached() => main = this;
    }

    public class AudioListener : Behaviour { }

    public class Mesh : Object
    {
        public Vector3[] vertices;
        public int[] triangles;
        public Color[] colors;
        public Vector2[] uv;
        public void RecalculateNormals() { }
        public void RecalculateBounds() { }
    }

    public class MeshFilter : Component
    {
        private Mesh data;
        public Mesh mesh { get => data; set => data = value; }
        public Mesh sharedMesh { get => data; set => data = value; }
    }

    public class TextMesh : Component
    {
        public string text;
        public Color color = Color.white;
        public int fontSize;
        public float characterSize = 1f;
        public TextAnchor anchor;
        public Font font;
        internal string sent;
        internal static readonly List<TextMesh> All = new();
        internal override void Attached() => All.Add(this);
        internal override void Detached() { All.Remove(this); Web.Bridge.JsLabel(owner.id, null, 0, 0, 0, 0); }
    }
}

namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly }
}
