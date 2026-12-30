using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    // نواة Unity المصغرة: دورة حياة الكائنات، التسلسل الهرمي، وحلقة الإطار.
    public class Object
    {
        public string name;
        internal bool destroyed;

        public static bool operator ==(Object a, Object b)
        {
            bool aNull = a is null || a.destroyed, bNull = b is null || b.destroyed;
            return aNull || bNull ? aNull && bNull : ReferenceEquals(a, b);
        }
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object other) => ReferenceEquals(this, other);
        public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

        public static void Destroy(Object target)
        {
            if (target is not null) Scene.PendingDestroy.Add(target);
        }
        public static void DestroyImmediate(Object target) => Scene.DestroyNow(target);
    }

    public class ScriptableObject : Object
    {
        public static T CreateInstance<T>() where T : ScriptableObject, new() => new T();
    }

    [AttributeUsage(AttributeTargets.All)]
    public class CreateAssetMenuAttribute : Attribute { public string menuName, fileName; public int order; }
    public class SerializeFieldAttribute : Attribute { }
    public class TooltipAttribute : Attribute { public TooltipAttribute(string text) { } }
    public class HeaderAttribute : Attribute { public HeaderAttribute(string text) { } }
    public class RangeAttribute : Attribute { public RangeAttribute(float min, float max) { } }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public class RequireComponentAttribute : Attribute
    {
        public readonly Type[] Types;
        public RequireComponentAttribute(Type a) => Types = new[] { a };
        public RequireComponentAttribute(Type a, Type b) => Types = new[] { a, b };
    }

    public class Component : Object
    {
        internal GameObject owner;
        internal bool awake;
        public GameObject gameObject => owner;
        public Transform transform => owner.transform;
        public T GetComponent<T>() => owner.GetComponent<T>();

        public T GetComponentInParent<T>()
        {
            for (var t = transform; t is not null; t = t.parent)
                if (t.owner.GetComponent<T>() is { } found) return found;
            return default;
        }

        public T GetComponentInChildren<T>() => FindIn<T>(transform);
        private static T FindIn<T>(Transform t)
        {
            if (t.owner.GetComponent<T>() is { } found) return found;
            for (int i = 0; i < t.childCount; i++)
                if (FindIn<T>(t.GetChild(i)) is { } inner) return inner;
            return default;
        }
        internal virtual void Attached() { }
        internal virtual void Detached() { }
    }

    public class Behaviour : Component
    {
        public bool enabled = true;
        public bool isActiveAndEnabled => enabled && owner.activeInHierarchy;
    }

    public class MonoBehaviour : Behaviour
    {
        internal Action update, lateUpdate, onEnable, onDisable, onDestroy;
        internal Action<Collider> onTriggerEnter;

        internal override void Attached()
        {
            update = Bind("Update"); lateUpdate = Bind("LateUpdate");
            onEnable = Bind("OnEnable"); onDisable = Bind("OnDisable"); onDestroy = Bind("OnDestroy");
            var enter = Find("OnTriggerEnter", typeof(Collider));
            if (enter is not null)
                onTriggerEnter = (Action<Collider>)Delegate.CreateDelegate(typeof(Action<Collider>), this, enter);
            Scene.Behaviours.Add(this);
        }

        internal override void Detached() => Scene.Behaviours.Remove(this);

        internal Action Bind(string method)
        {
            var info = Find(method);
            return info is null ? null : (Action)Delegate.CreateDelegate(typeof(Action), this, info);
        }

        private MethodInfo Find(string method, params Type[] args) => GetType().GetMethod(method,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, args, null);
    }

    public class Transform : Component
    {
        private Vector3 lp, ls = Vector3.one;
        private Quaternion lr = Quaternion.identity;
        private readonly List<Transform> children = new();
        internal bool dirty;

        public Transform parent { get; private set; }
        public int childCount => children.Count;
        public Transform GetChild(int i) => children[i];

        public Vector3 localPosition { get => lp; set { lp = value; Touch(); } }
        public Quaternion localRotation { get => lr; set { lr = value; Touch(); } }
        public Vector3 localScale { get => ls; set { ls = value; Touch(); } }

        public Vector3 position
        {
            get => parent is null ? lp
                : parent.position + parent.rotation * Vector3.Scale(parent.lossyScale, lp);
            set
            {
                if (parent is null) lp = value;
                else
                {
                    Vector3 local = Quaternion.Inverse(parent.rotation) * (value - parent.position), s = parent.lossyScale;
                    lp = new Vector3(local.x / s.x, local.y / s.y, local.z / s.z);
                }
                Touch();
            }
        }
        public Quaternion rotation
        {
            get => parent is null ? lr : parent.rotation * lr;
            set { lr = parent is null ? value : Quaternion.Inverse(parent.rotation) * value; Touch(); }
        }
        public Vector3 lossyScale => parent is null ? ls : Vector3.Scale(parent.lossyScale, ls);
        public Vector3 forward => rotation * Vector3.forward;
        public Vector3 right => rotation * Vector3.right;
        public Vector3 up => rotation * Vector3.up;

        // متجه محلي إلى العالم عبر السلسلة كلها (يشمل انحراف المقاييس غير المتساوية كما يرسمه Unity)
        internal Vector3 Carry(Vector3 v)
        {
            for (var t = this; t is not null; t = t.parent) v = t.lr * Vector3.Scale(t.ls, v);
            return v;
        }

        internal void Touch()
        {
            if (!dirty) { dirty = true; Scene.DirtyTransforms.Add(this); }
            for (int i = 0; i < children.Count; i++) children[i].Touch();
        }

        public void SetParent(Transform next) => SetParent(next, true);
        public void SetParent(Transform next, bool worldPositionStays)
        {
            Vector3 p = position, s = lossyScale;
            Quaternion r = rotation;
            bool was = owner.activeInHierarchy;
            parent?.children.Remove(this);
            parent = next;
            parent?.children.Add(this);
            if (worldPositionStays)
            {
                position = p;
                rotation = r;
                Vector3 ps = parent is null ? Vector3.one : parent.lossyScale;
                ls = new Vector3(s.x / ps.x, s.y / ps.y, s.z / ps.z);
            }
            Touch();
            Web.Bridge.HierarchyChanged(owner);
            if (was != owner.activeInHierarchy) owner.Propagate(owner.activeInHierarchy);
        }

        public void SetAsLastSibling()
        {
            if (parent is null) return;
            parent.children.Remove(this);
            parent.children.Add(this);
            Web.Bridge.HierarchyChanged(owner);
        }
        internal void Drop(Transform child) => children.Remove(child);
    }

    public class GameObject : Object
    {
        private readonly List<Component> components = new();
        internal readonly int id;
        private static int nextId = 1;
        private bool active = true;

        public Transform transform { get; private set; }
        public int layer;
        public string tag;
        public bool activeSelf => active;
        public bool activeInHierarchy
        {
            get
            {
                for (var t = transform; t is not null; t = t.parent)
                    if (!t.owner.active) return false;
                return true;
            }
        }

        public GameObject() : this("GameObject") { }
        public GameObject(string name)
        {
            this.name = name;
            id = nextId++;
            transform = new Transform { owner = this };
            components.Add(transform);
            Scene.Objects.Add(this);
        }

        public void SetActive(bool value)
        {
            if (active == value) return;
            bool was = activeInHierarchy;
            active = value;
            if (was != activeInHierarchy) Propagate(value);
            Web.Bridge.ActiveChanged(this);
        }

        internal void Propagate(bool on)
        {
            if (on && !activeInHierarchy) return;
            transform.Touch();
            foreach (var c in components.ToArray())
            {
                if (on) Wake(c);
                if (c is MonoBehaviour b && b.awake) (on ? b.onEnable : b.onDisable)?.Invoke();
            }
            for (int i = 0; i < transform.childCount; i++)
                if (transform.GetChild(i).owner.active) transform.GetChild(i).owner.Propagate(on);
        }

        private static void Wake(Component c)
        {
            if (c.awake) return;
            c.awake = true;
            if (c is MonoBehaviour b) b.Bind("Awake")?.Invoke();
        }

        public T AddComponent<T>() where T : Component, new()
        {
            foreach (RequireComponentAttribute need in typeof(T).GetCustomAttributes(typeof(RequireComponentAttribute), true))
                foreach (var type in need.Types)
                    if (!type.IsAbstract && !components.Exists(type.IsInstanceOfType) && type != typeof(Collider))
                        Attach((Component)Activator.CreateInstance(type));
            if (typeof(T) == typeof(RectTransform)) { UseRect(); return (T)(Component)transform; }
            if (typeof(UI.Graphic).IsAssignableFrom(typeof(T)) || typeof(T) == typeof(Canvas)) UseRect();
            var component = new T();
            Attach(component);
            return component;
        }

        private void UseRect()
        {
            if (transform is RectTransform) return;
            // RectTransform يحل محل Transform كما في Unity
            var old = transform;
            var rect = new RectTransform { owner = this };
            components[0] = rect;
            transform = rect;
            if (old.parent is { } p) { old.SetParent(null, false); rect.SetParent(p, false); }
            rect.Touch();
        }

        private void Attach(Component c)
        {
            c.owner = this;
            components.Add(c);
            c.Attached();
            if (!activeInHierarchy) return;
            Wake(c);
            if (c is MonoBehaviour b && activeInHierarchy) b.onEnable?.Invoke();
        }

        public T GetComponent<T>()
        {
            for (int i = 0; i < components.Count; i++)
                if (components[i] is T match && !components[i].destroyed) return match;
            return default;
        }

        internal void Remove(Component c)
        {
            components.Remove(c);
            c.destroyed = true;
            c.Detached();
        }

        internal void Dispose()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) transform.GetChild(i).owner.Dispose();
            if (activeInHierarchy)
                foreach (var c in components) (c as MonoBehaviour)?.onDisable?.Invoke();
            foreach (var c in components.ToArray())
            {
                (c as MonoBehaviour)?.onDestroy?.Invoke();
                Remove(c);
            }
            transform.parent?.Drop(transform);
            destroyed = true;
            Scene.Objects.Remove(this);
            Web.Bridge.Destroyed(this);
        }

        public static GameObject CreatePrimitive(PrimitiveType type)
        {
            var go = new GameObject(type.ToString());
            go.AddComponent<MeshRenderer>().primitive = type;
            if (type == PrimitiveType.Cube) go.AddComponent<BoxCollider>();
            else if (type == PrimitiveType.Sphere) go.AddComponent<CapsuleCollider>().height = 1f;
            else go.AddComponent<CapsuleCollider>();
            return go;
        }

        public static GameObject Find(string name) =>
            Scene.Objects.Find(o => o.name == name && o.activeInHierarchy);

        public static T FindObjectOfType<T>()
        {
            foreach (var o in Scene.Objects)
                if (o.GetComponent<T>() is { } found) return found;
            return default;
        }
    }

    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }

    public static class Application
    {
        public static bool isPlaying => true;
        public static string persistentDataPath => "/";
    }

    public static class Time
    {
        public static float deltaTime { get; internal set; }
        public static float unscaledDeltaTime { get; internal set; }
        public static float time { get; internal set; }
        public static float timeScale = 1f;
    }

    public static class Debug
    {
        public static void Log(object m) => Console.WriteLine(m);
        public static void LogWarning(object m) => Console.WriteLine("warn: " + m);
        public static void LogError(object m) => Console.WriteLine("error: " + m);
    }

    internal static class Scene
    {
        internal static readonly List<GameObject> Objects = new();
        internal static readonly List<MonoBehaviour> Behaviours = new();
        internal static readonly List<Transform> DirtyTransforms = new();
        internal static readonly List<Object> PendingDestroy = new();
        private static MonoBehaviour[] frame = Array.Empty<MonoBehaviour>();

        internal static void Step(float dt)
        {
            Time.unscaledDeltaTime = dt;
            Time.deltaTime = dt * Time.timeScale;
            Time.time += Time.deltaTime;

            if (frame.Length != Behaviours.Count || !Same()) frame = Behaviours.ToArray();
            foreach (var b in frame)
                if (b.update is not null && !b.destroyed && b.isActiveAndEnabled) b.update();
            Physics.StepTriggers();
            foreach (var b in frame)
                if (b.lateUpdate is not null && !b.destroyed && b.isActiveAndEnabled) b.lateUpdate();

            foreach (var o in PendingDestroy.ToArray()) DestroyNow(o);
            PendingDestroy.Clear();
            InputSystem.Devices.EndFrame();
        }

        private static bool Same()
        {
            for (int i = 0; i < frame.Length; i++)
                if (!ReferenceEquals(frame[i], Behaviours[i])) return false;
            return true;
        }

        internal static void DestroyNow(Object target)
        {
            if (target is null || target.destroyed) return;
            if (target is GameObject go) go.Dispose();
            else if (target is Component c) c.owner.Remove(c);
        }
    }
}
