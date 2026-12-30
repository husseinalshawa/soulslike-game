using System;
using System.Collections.Generic;
using System.Runtime.InteropServices.JavaScript;
using UnityEngine;
using UnityEngine.UI;

namespace Web
{
    // جسر العرض: يرسل إلى JavaScript ما تغير فقط كل إطار.
    internal static partial class Bridge
    {
        internal static readonly List<Renderer> Renderers = new();
        internal static readonly HashSet<Renderer> Recolor = new();
        internal static readonly List<Graphic> Graphics = new();
        private static readonly HashSet<GameObject> uiSeen = new();
        private static readonly List<double> batch = new();

        [JSImport("create", "host")] internal static partial void JsCreate(int id, string kind, string name);
        [JSImport("mesh", "host")] internal static partial void JsMesh(int id, double[] vertices, int[] triangles, double[] colors);
        [JSImport("move", "host")] internal static partial void JsMove(double[] rows);
        [JSImport("tint", "host")] internal static partial void JsTint(int id, double r, double g, double b, double a, bool transparent);
        [JSImport("remove", "host")] internal static partial void JsRemove(int id);
        [JSImport("env", "host")] internal static partial void JsEnv(double[] values);
        [JSImport("label", "host")] internal static partial void JsLabel(int id, string text, double x, double y, double z, double alpha);
        [JSImport("uiRect", "host")] internal static partial void JsUiRect(int id, int parent, double[] rect, bool active, bool world, int order);
        [JSImport("uiStyle", "host")] internal static partial void JsUiStyle(int id, string text, double[] color, int size, int anchor, int button);

        [JSImport("save", "host")] internal static partial bool JsSave(string text);
        [JSImport("sound", "host")] internal static partial void JsSound(string name);

        internal static void ActiveChanged(GameObject go) { if (go.transform is RectTransform) go.transform.Touch(); }
        internal static void HierarchyChanged(GameObject go) { if (go.transform is RectTransform) go.transform.Touch(); }

        internal static void Destroyed(GameObject go)
        {
            JsRemove(go.id);
            uiSeen.Remove(go);
        }

        internal static void Sync()
        {
            batch.Clear();
            var dirty = Scene.DirtyTransforms;
            for (int i = 0; i < dirty.Count; i++)
            {
                var t = dirty[i];
                t.dirty = false;
                var go = t.gameObject;
                if (go.destroyed || !ReferenceEquals(go.transform, t)) continue;
                if (t is RectTransform rect) { SendRect(go, rect); continue; }
                var r = go.GetComponent<Renderer>();
                if (r is null || go.GetComponent<TextMesh>() is not null) continue;
                if (!r.created) Create(go, r);
                bool visible = r.enabled && go.activeInHierarchy;
                batch.Add(go.id);
                Push(visible ? t.Carry(Vector3.right) : Vector3.zero);
                Push(visible ? t.Carry(Vector3.up) : Vector3.zero);
                Push(visible ? t.Carry(Vector3.forward) : Vector3.zero);
                Push(t.position);
            }
            dirty.Clear();
            if (batch.Count > 0) JsMove(batch.ToArray());

            foreach (var r in Recolor)
                if (!r.destroyed && r.created) Tint(r);
            Recolor.Clear();

            foreach (var g in Graphics)
                if (g.changed) { g.changed = false; SendStyle(g); }

            foreach (var label in TextMesh.All)
            {
                Vector3 p = label.transform.position;
                JsLabel(label.gameObject.id, label.text, p.x, p.y, p.z, label.color.a);
            }
            SendEnvironment();
        }

        private static void Push(Vector3 v) { batch.Add(v.x); batch.Add(v.y); batch.Add(v.z); }

        private static void Create(GameObject go, Renderer r)
        {
            r.created = true;
            JsCreate(go.id, r.primitive?.ToString() ?? "Mesh", go.name);
            if (r.primitive is null && go.GetComponent<MeshFilter>()?.sharedMesh is { } mesh)
            {
                var v = new double[mesh.vertices.Length * 3];
                for (int i = 0; i < mesh.vertices.Length; i++)
                    (v[i * 3], v[i * 3 + 1], v[i * 3 + 2]) = (mesh.vertices[i].x, mesh.vertices[i].y, mesh.vertices[i].z);
                var c = new double[(mesh.colors?.Length ?? 0) * 3];
                for (int i = 0; i < c.Length / 3; i++)
                    (c[i * 3], c[i * 3 + 1], c[i * 3 + 2]) = (mesh.colors[i].r, mesh.colors[i].g, mesh.colors[i].b);
                JsMesh(go.id, v, mesh.triangles, c);
            }
            Tint(r);
        }

        private static void Tint(Renderer r)
        {
            var c = r.material.color;
            JsTint(r.gameObject.id, c.r, c.g, c.b, c.a, r.material.transparent);
        }

        private static void SendRect(GameObject go, RectTransform t)
        {
            var parent = t.parent as RectTransform;
            var canvas = go.GetComponent<Canvas>();
            bool world = canvas is not null && canvas.renderMode == RenderMode.WorldSpace;
            Vector3 p = world ? t.position : Vector3.zero, s = t.localScale;
            int order = 0;
            if (t.parent is not null)
                for (int i = 0; i < t.parent.childCount; i++)
                    if (ReferenceEquals(t.parent.GetChild(i), t)) order = i;
            JsUiRect(go.id, parent is null ? 0 : parent.gameObject.id, new double[]
            {
                t.anchorMin.x, t.anchorMin.y, t.anchorMax.x, t.anchorMax.y, t.pivot.x, t.pivot.y,
                t.anchoredPosition.x, t.anchoredPosition.y, t.sizeDelta.x, t.sizeDelta.y, s.x, s.y, p.x, p.y, p.z
            }, go.activeSelf, world, order);
            uiSeen.Add(go);
        }

        private static void SendStyle(Graphic g)
        {
            var go = g.gameObject;
            if (!uiSeen.Contains(go)) SendRect(go, (RectTransform)go.transform);
            var c = g.color;
            var button = go.GetComponent<Button>();
            var text = g as Text;
            JsUiStyle(go.id, text?.text, new double[] { c.r, c.g, c.b, c.a }, text?.fontSize ?? 0,
                (int)(text?.alignment ?? 0), button is null ? 0 : button.interactable ? 1 : 2);
        }

        private static void SendEnvironment()
        {
            Light sun = null;
            foreach (var l in Light.All) if (l.type == LightType.Directional) sun = l;
            var camera = Camera.main;
            if (camera is null || sun is null) return;
            Vector3 d = sun.transform.forward, p = camera.transform.position, f = camera.transform.forward;
            Color sc = sun.color, fc = RenderSettings.fogColor, a = RenderSettings.ambientLight, sky = camera.backgroundColor;
            JsEnv(new double[]
            {
                p.x, p.y, p.z, f.x, f.y, f.z, d.x, d.y, d.z, sc.r, sc.g, sc.b, sun.intensity,
                fc.r, fc.g, fc.b, RenderSettings.fogDensity, a.r, a.g, a.b, sky.r, sky.g, sky.b,
                camera.fieldOfView, camera.nearClipPlane
            });
        }

        internal static void Click(int id)
        {
            foreach (var go in uiSeen)
                if (go.id == id && go.activeInHierarchy && go.GetComponent<Button>() is { interactable: true } button)
                {
                    button.onClick.Invoke();
                    return;
                }
        }
    }
}
