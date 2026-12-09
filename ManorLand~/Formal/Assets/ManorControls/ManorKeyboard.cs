using System;
using System.Collections.Generic;
using UnityCrown;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace ManorControls
{
    internal sealed class ManorKeyboard : MonoBehaviour
    {
        sealed class Slot {
            public KeyControl button;
            public KeyCode code;
            public bool physical, injected, requested;
        }
        readonly List<Slot> slots = new List<Slot>();
        Keyboard target, fallback;
        bool focused = true, paused;
        void OnEnable()
        {
            InputSystem.onEvent += NativeEvent;
            InputSystem.onAfterUpdate += AfterInput;
            InputSystem.onDeviceChange += DeviceChanged;
            SelectKeyboard();
        }
        void OnDisable()
        {
            InputSystem.onEvent -= NativeEvent;
            InputSystem.onAfterUpdate -= AfterInput;
            InputSystem.onDeviceChange -= DeviceChanged;
            Apply(false);
            slots.Clear();
            target = null;
            if (fallback != null && fallback.added) InputSystem.RemoveDevice(fallback);
            fallback = null;
        }
        void OnApplicationFocus(bool value) { focused = value; if (!value) Apply(false); }
        void OnApplicationPause(bool value) { paused = value; if (value) Apply(false); }
        void DeviceChanged(InputDevice d, InputDeviceChange change)
        {
            if (d != target) return;
            if (change == InputDeviceChange.SoftReset || change == InputDeviceChange.HardReset ||
                change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected)
                foreach (var slot in slots) { slot.injected = false; slot.physical = false; }
        }
        void SelectKeyboard()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.added || !keyboard.enabled) {
                keyboard = null;
                foreach (var dev in InputSystem.devices)
                    if (dev is Keyboard available && available.enabled) { keyboard = available; break; }
                if (keyboard == null) {
                    if (fallback == null || !fallback.added) fallback = InputSystem.AddDevice<Keyboard>("ManorLandTouchKeyboard");
                    keyboard = fallback;
                }
                keyboard.MakeCurrent();
            }
            if (keyboard == target) return;
            Apply(false);
            slots.Clear();
            target = keyboard;
            foreach (var k in keyboard.allKeys)
                if (TryMap(k.keyCode, out var code)) slots.Add(new Slot { button=k, code=code });
        }
        void NativeEvent(InputEventPtr evt, InputDevice device)
        {
            if (device != target || (!evt.IsA<StateEvent>() && !evt.IsA<DeltaStateEvent>())) return;
            foreach (var s in slots) {
                if (!s.injected || !s.button.ReadValueFromEvent(evt,out float raw)) continue;
                s.physical = raw >= 0.5f;
                if (!s.physical) s.button.WriteValueIntoEvent(1f,evt);
            }
        }
        void AfterInput()
        {
            var type = InputState.currentUpdateType;
            if (type != InputUpdateType.Dynamic && type != InputUpdateType.Fixed && type != InputUpdateType.Manual) return;
            SelectKeyboard();
            Apply(focused && !paused && !ManorTools.IsOpen);
        }
        void Apply(bool sample)
        {
            if (target == null || !target.added || !target.enabled) return;
            bool dirty = false;
            foreach (var s in slots) {
                s.requested = sample && (TouchControls.GetTouchKey(s.code) || TouchControls.GetTouchKeyDown(s.code));
                if (s.requested != s.injected || (s.requested && !s.button.isPressed)) dirty = true;
            }
            if (!dirty) return;
            using (StateEvent.From(target,out var state)) {
                bool changed = false;
                foreach (var s in slots) {
                    if (!s.requested && !s.injected) continue;
                    if (s.requested && !s.injected) s.physical = s.button.isPressed;
                    bool value = s.requested || s.physical;
                    if (s.button.isPressed != value) {
                        s.button.WriteValueIntoEvent(value ? 1f : 0f,state);
                        changed = true;
                    }
                    s.injected = s.requested;
                }
                if (changed) InputState.Change(target,state);
            }
        }
        static bool TryMap(Key key, out KeyCode code)
        {
            string name = key.ToString();
            if (name.StartsWith("Digit",StringComparison.Ordinal)) name = "Alpha"+name.Substring(5);
            else if (name.StartsWith("Numpad",StringComparison.Ordinal)) name = "Keypad"+name.Substring(6);
            else switch (name) {
                case "Enter": name = "Return"; break;
                case "LeftCtrl": name = "LeftControl"; break;
                case "RightCtrl": name = "RightControl"; break;
                case "AltGr": name = "RightAlt"; break;
                case "LeftMeta": case "LeftApple": name = "LeftCommand"; break;
                case "RightMeta": case "RightApple": name = "RightCommand"; break;
                case "ContextMenu": name = "Menu"; break;
            }
            return Enum.TryParse(name,true,out code) && code != KeyCode.None;
        }
    }
}
