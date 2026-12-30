using System;
using System.Collections.Generic;

namespace UnityEngine.InputSystem
{
    // حالة الأجهزة كما يبلغها المتصفح؛ الأفعال تُقيَّم عند كل حدث كي لا تضيع نقرة.
    internal static class Devices
    {
        internal static readonly HashSet<string> Down = new();
        internal static readonly HashSet<string> Pressed = new(); // هذا الإطار
        internal static readonly List<InputAction> Actions = new();
        internal static Vector2 Mouse, LeftStick, RightStick;

        internal static void Set(string path, bool down)
        {
            if (!(down ? Down.Add(path) : Down.Remove(path))) return;
            if (down) Pressed.Add(path);
            foreach (var action in Actions) action.Evaluate();
        }

        internal static void ReleaseAll()
        {
            Down.Clear();
            LeftStick = RightStick = Vector2.zero;
            foreach (var action in Actions) action.Evaluate();
        }

        internal static void EndFrame() { Pressed.Clear(); Mouse = Vector2.zero; }
    }

    public class Keyboard
    {
        public static Keyboard current { get; } = new();
        public Controls.KeyControl leftShiftKey { get; } = new("<Keyboard>/leftShift");
        public Controls.KeyControl leftArrowKey { get; } = new("<Keyboard>/leftArrow");
        public Controls.KeyControl rightArrowKey { get; } = new("<Keyboard>/rightArrow");
        public Controls.KeyControl nKey { get; } = new("<Keyboard>/n");
    }

    public class Gamepad
    {
        public static Gamepad current { get; } = new();
        public Controls.DpadControl dpad { get; } = new();
        public Controls.KeyControl buttonNorth { get; } = new("<Gamepad>/buttonNorth");
    }

    public enum InputActionType { Value, Button, PassThrough }

    public class InputActionMap
    {
        private readonly List<InputAction> actions = new();
        public InputActionMap(string name) { }
        public InputAction AddAction(string name, InputActionType type = InputActionType.Value)
        {
            var action = new InputAction();
            actions.Add(action);
            return action;
        }
        public void Enable() => Devices.Actions.AddRange(actions);
        public void Disable() => Devices.Actions.RemoveAll(actions.Contains);
    }

    public class InputAction
    {
        public struct CallbackContext
        {
            public bool performed;
            public T ReadValue<T>() => default;
        }

        public event Action<CallbackContext> started;
        public event Action<CallbackContext> performed;
        public event Action<CallbackContext> canceled;

        private readonly List<string> bindings = new();
        private readonly List<Dictionary<string, string>> composites = new();
        private bool pressed;

        internal void Evaluate()
        {
            bool now = Read();
            if (now == pressed) return;
            pressed = now;
            var context = new CallbackContext { performed = now };
            if (now) { started?.Invoke(context); performed?.Invoke(context); }
            else canceled?.Invoke(context);
        }

        private bool Read()
        {
            foreach (var path in bindings) if (Devices.Down.Contains(path)) return true;
            foreach (var c in composites)
                if (c.TryGetValue("Modifier", out var m) && Devices.Down.Contains(m) && Devices.Down.Contains(c["Binding"])) return true;
            return false;
        }

        public bool IsPressed() => pressed;
        public bool WasPressedThisFrame() => bindings.Exists(Devices.Pressed.Contains);

        public T ReadValue<T>()
        {
            var v = Vector2.zero;
            foreach (var path in bindings)
                v += path switch
                {
                    "<Mouse>/delta" => Devices.Mouse,
                    "<Gamepad>/leftStick" => Devices.LeftStick,
                    "<Gamepad>/rightStick" => Devices.RightStick,
                    _ => Vector2.zero
                };
            foreach (var c in composites)
                if (c.ContainsKey("Up"))
                {
                    float x = On(c["Right"]) - On(c["Left"]), y = On(c["Up"]) - On(c["Down"]);
                    var keys = new Vector2(x, y);
                    v += keys.magnitude > 1f ? keys * (1f / keys.magnitude) : keys;
                }
            return (T)(object)v;
        }
        private static float On(string path) => Devices.Down.Contains(path) ? 1f : 0f;

        public BindingSyntax AddBinding(string path) { bindings.Add(path); return default; }
        public CompositeSyntax AddCompositeBinding(string composite)
        {
            var parts = new Dictionary<string, string>();
            composites.Add(parts);
            return new CompositeSyntax { parts = parts };
        }
        public struct BindingSyntax { }
        public struct CompositeSyntax
        {
            internal Dictionary<string, string> parts;
            public CompositeSyntax With(string name, string path) { parts[name] = path; return this; }
        }
    }
}

namespace UnityEngine.InputSystem.Controls
{
    public class KeyControl
    {
        private readonly string path;
        public KeyControl(string path) => this.path = path;
        public bool isPressed => Devices.Down.Contains(path);
        public bool wasPressedThisFrame => Devices.Pressed.Contains(path);
    }
    public class DpadControl
    {
        public KeyControl left { get; } = new("<Gamepad>/dpad/left");
        public KeyControl right { get; } = new("<Gamepad>/dpad/right");
    }
}
