// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using Input = UnityCrown.VirtualOnly;
#endif

namespace UnityCrown
{
    // Unity polls one in-process event stream. The Android View hierarchy owns all controls.
    [Preserve, DefaultExecutionOrder(-32000)]
    public sealed partial class TouchControls : MonoBehaviour
    {
        const string Bridge = "com.limelight.local.CrownBridge";
        static TouchControls instance;
        static string defaults;
        static readonly KeyCode[] DefaultKeys = {
            KeyCode.Space,KeyCode.Q,KeyCode.E,KeyCode.C,KeyCode.S,KeyCode.LeftShift,KeyCode.Escape,KeyCode.Mouse1
        };
        AndroidJavaClass bridge;
        readonly VirtualInput events = new VirtualInput();
        int seenFrame = -1, frameCounter;
        double since;
        Vector2 lastPhysical;
        bool usePointer;
        bool attached;
        static readonly object[] NoArgs = Array.Empty<object>();

        public static void Configure(string settingsId, KeyCode[] actions, bool horizontal, bool vertical,
                                     KeyCode[] combo0, KeyCode[] combo1)
        {
            Configure(settingsId, actions, horizontal, vertical, combo0, combo1, true, false);
        }
        public static void Configure(string settingsId, KeyCode[] actions, bool horizontal, bool vertical,
                                     KeyCode[] combo0, KeyCode[] combo1, bool initiallyVisible, bool arrows)
        {
            // Keep calls with a project name source-compatible. Layouts are per Android app.
            Configure(actions, horizontal, vertical, combo0, combo1, initiallyVisible, arrows);
        }

        public static void Configure(KeyCode[] actions, bool horizontal = false, bool vertical = false,
                                     KeyCode[] combo0 = null, KeyCode[] combo1 = null,
                                     bool initiallyVisible = true, bool arrows = false)
        {
            defaults = JsonUtility.ToJson(new CrownDefaults(actions, horizontal, vertical,
                combo0, combo1, initiallyVisible, arrows));
        }
        public static void Install()
        {
            if (instance != null || Application.platform != RuntimePlatform.Android) return;
            if (defaults == null) Configure(DefaultKeys, true, true);
            var container = new GameObject("UnityCrown.Input");
            DontDestroyOnLoad(container);
            instance = container.AddComponent<TouchControls>();
        }
        void Awake()
        {
            instance = this;
            bridge = new AndroidJavaClass(Bridge);
            since = Time.realtimeSinceStartupAsDouble;
        }
        internal static void Attach(string title)
        {
            Install();
            if (instance == null) return;
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                instance.bridge.CallStatic("install",activity,defaults,title ?? "");
            instance.attached = true;
        }
        public static string Crown(string command)
        {
            if (instance != null && (command == "toggle" || command == "menu" || command == "release"))
                instance.bridge.CallStatic("command",command);
            return "";
        }
        public static void Pump()
        {
            var p = instance;
            if (p == null || !p.attached || p.seenFrame == Time.frameCount) return;
            p.seenFrame = Time.frameCount;
            p.events.Advance(p.bridge.CallStatic<int[]>("poll",NoArgs));
            Vector2 mouse = Input.mousePosition;
            if (p.events.Moved) { p.usePointer = true; p.lastPhysical = mouse; }
            if (p.events.Direct || Input.touchCount != 0 || (p.usePointer && Input.mousePresent &&
                ((p.lastPhysical - mouse).sqrMagnitude > .0625f || Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))))
                p.usePointer = false;
            if (p.events.ShowExtension) CrownMenu.OpenExtension();
        }
        void Update()
        {
            Pump();
            SyncPointerModule();
            frameCounter++;
            var now = Time.realtimeSinceStartupAsDouble;
            if (now - since < 1d) return;
            if (attached) bridge.CallStatic("performance",Mathf.RoundToInt((float)(frameCounter / (now-since))),Screen.width,Screen.height);
            since = now;
            frameCounter = 0;
        }
        void OnApplicationFocus(bool focused)
        {
            if (focused) {
                if (attached) Attach(CrownMenu.Title);
            } else {
                events.Clear();
                usePointer = false;
                if (attached) Crown("release");
            }
        }
        void OnDestroy()
        {
            if (instance != this) return;
            if (attached) bridge.CallStatic("command","detach");
            usePointer = false;
            SyncPointerModule();
            bridge?.Dispose();
            instance = null;
        }
        public static bool TryGetPointer(out Vector2 position)
        {
            Pump();
            var p = instance;
            if (p == null || !p.usePointer) { position = default; return false; }
            position = Vector2.Scale(p.events.Position, new Vector2(Screen.width,Screen.height));
            return true;
        }
        static VirtualInput State { get { Pump(); return instance?.events; } }
        public static bool GetKey(KeyCode key) => State?.Held.Contains(UnityKeys.Legacy(key)) == true || Input.GetKey(key);
        public static bool GetKeyDown(KeyCode key) => State?.Down.Contains(UnityKeys.Legacy(key)) == true || Input.GetKeyDown(key);
        public static bool GetKeyUp(KeyCode key) => State?.Up.Contains(UnityKeys.Legacy(key)) == true || Input.GetKeyUp(key);
        public static bool anyKey => (State?.Held.Count ?? 0)>0 || Input.anyKey;
        public static bool anyKeyDown => (State?.Down.Count ?? 0)>0 || Input.anyKeyDown;
        static KeyCode Mouse(int i) => i>=0 && i<7 ? (KeyCode)((int)KeyCode.Mouse0+i) : KeyCode.None;
        public static int virtualMouseButtons
        {
            get {
                var current = State;
                if (current == null) return 0;
                int mask = 0;
                for (int i = 0; i < 5; i++) if (current.Held.Contains(Mouse(i))) mask |= 1 << i;
                return mask;
            }
        }
        public static bool GetMouseButton(int button) => State?.Held.Contains(Mouse(button)) == true || Input.GetMouseButton(button);
        public static bool GetMouseButtonDown(int button) => State?.Down.Contains(Mouse(button)) == true || Input.GetMouseButtonDown(button);
        public static bool GetMouseButtonUp(int button) => State?.Up.Contains(Mouse(button)) == true || Input.GetMouseButtonUp(button);
        public static Vector3 mousePosition => TryGetPointer(out var value) ? (Vector3)value : Input.mousePosition;
        public static Vector2 mouseScrollDelta => Input.mouseScrollDelta + new Vector2(0,State?.Wheel ?? 0f);
        public static string inputString => (State?.Text ?? "") + Input.inputString;
        public static Vector2 leftStick => State?.Left ?? Vector2.zero;
        public static Vector2 rightStick => State?.Right ?? Vector2.zero;
        public static Vector2 triggers => State?.Triggers ?? Vector2.zero;
        public static int controllerButtons => State?.Mask ?? 0;
        public static float GetAxis(string name) => ReadAxis(name, false);
        public static float GetAxisRaw(string name) => ReadAxis(name, true);
        static float ReadAxis(string name, bool raw)
        {
            var p = State;
            float value = raw ? Input.GetAxisRaw(name) : Input.GetAxis(name);
            if (p == null) return value;
            if (name == "Mouse ScrollWheel") return value + .1f * p.Wheel;
            if (name == "Mouse X" && p.Moved) return p.Delta.x * Screen.width;
            if (name == "Mouse Y" && p.Moved) return p.Delta.y * Screen.height;
            float extra;
            if (name == "Horizontal") extra = p.Left.x + p.Pair(KeyCode.D, KeyCode.A) + p.Pair(KeyCode.RightArrow,KeyCode.LeftArrow);
            else if (name == "Vertical") extra = p.Left.y + p.Pair(KeyCode.W, KeyCode.S) + p.Pair(KeyCode.UpArrow,KeyCode.DownArrow);
            else return value;
            return Mathf.Clamp(value + extra, -1, 1);
        }
    }
}
