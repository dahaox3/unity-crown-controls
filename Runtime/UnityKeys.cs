// Maps Moonlight V+ Crown binding tags to Unity's KeyCode API.
// Source conventions: ElementController, ControllerPacket and layout_keyboard_*.xml.
using UnityEngine;

namespace UnityCrown
{
    public static class UnityKeys
    {
        // kNN: Android KeyEvent code. This is a physical key, not a Unicode character,
        // Windows VK, mouse number or Unity KeyCode. Shift is a separate key event.
        public static KeyCode Android(int keyCode)
        {
            if (keyCode >= 7 && keyCode <= 16)
                return (KeyCode)((int)KeyCode.Alpha0 + keyCode - 7);
            if (keyCode >= 29 && keyCode <= 54)
                return (KeyCode)((int)KeyCode.A + keyCode - 29);
            if (keyCode >= 131 && keyCode <= 142)
                return (KeyCode)((int)KeyCode.F1 + keyCode - 131);
            if (keyCode >= 144 && keyCode <= 153)
                return (KeyCode)((int)KeyCode.Keypad0 + keyCode - 144);

            switch (keyCode)
            {
                case 17: return KeyCode.Asterisk;
                case 18: return KeyCode.Hash;
                case 19: return KeyCode.UpArrow;
                case 20: return KeyCode.DownArrow;
                case 21: return KeyCode.LeftArrow;
                case 22: return KeyCode.RightArrow;
                case 28: return KeyCode.Clear;
                case 55: return KeyCode.Comma;
                case 56: return KeyCode.Period;
                case 57: return KeyCode.LeftAlt;
                case 58: return KeyCode.RightAlt;
                case 59: return KeyCode.LeftShift;
                case 60: return KeyCode.RightShift;
                case 61: return KeyCode.Tab;
                case 62: return KeyCode.Space;
                case 66: return KeyCode.Return;
                case 67: return KeyCode.Backspace; // Android DEL
                case 68: return KeyCode.BackQuote;
                case 69: return KeyCode.Minus;
                case 70: return KeyCode.Equals;
                case 71: return KeyCode.LeftBracket;
                case 72: return KeyCode.RightBracket;
                case 73: return KeyCode.Backslash;
                case 74: return KeyCode.Semicolon;
                case 75: return KeyCode.Quote;
                case 76: return KeyCode.Slash;
                case 77: return KeyCode.At;
                case 81: return KeyCode.Plus;
                case 82: return KeyCode.Menu;
                case 92: return KeyCode.PageUp;
                case 93: return KeyCode.PageDown;
                case 111: return KeyCode.Escape;
                case 112: return KeyCode.Delete; // Android FORWARD_DEL
                case 113: return KeyCode.LeftControl;
                case 114: return KeyCode.RightControl;
                case 115: return KeyCode.CapsLock;
                case 116: return KeyCode.ScrollLock;
                case 117: return KeyCode.LeftWindows;
                case 118: return KeyCode.RightWindows;
                case 120: return KeyCode.Print; // Android SYSRQ
                case 121: return KeyCode.Pause; // Android BREAK
                case 122: return KeyCode.Home;
                case 123: return KeyCode.End;
                case 124: return KeyCode.Insert;
                case 143: return KeyCode.Numlock;
                case 154: return KeyCode.KeypadDivide;
                case 155: return KeyCode.KeypadMultiply;
                case 156: return KeyCode.KeypadMinus;
                case 157: return KeyCode.KeypadPlus;
                case 158: return KeyCode.KeypadPeriod;
                case 159: return KeyCode.Comma; // Unity lacks a separate keypad comma.
                case 160: return KeyCode.KeypadEnter;
                case 161: return KeyCode.KeypadEquals;
                case 162: return KeyCode.LeftParen;
                case 163: return KeyCode.RightParen;
                // Android API 36 codes. These are local KEY records, never mouse indices.
                case 326: return KeyCode.F13;
                case 327: return KeyCode.F14;
                case 328: return KeyCode.F15;
                default: return KeyCode.None;
            }
        }

        // mN: upstream EvdevListener numbers. LocalTouch.Sink.button already uses
        // Unity's zero-based order and must not be passed through this method.
        public static KeyCode Mouse(int code)
        {
            switch (code)
            {
                case 1: return KeyCode.Mouse0;
                case 2: return KeyCode.Mouse2;
                case 3: return KeyCode.Mouse1;
                case 4: return KeyCode.Mouse3;
                case 5: return KeyCode.Mouse4;
                default: return KeyCode.None;
            }
        }

        // gNN is a ControllerPacket mask. Pass the index of ONE bit, never the mask.
        // Local legacy convention: Xbox face, shoulders, Back/Start, L3/R3, Guide,
        // then D-pad Up/Down/Left/Right. Triggers and stick axes travel separately.
        public static KeyCode Gamepad(int bit)
        {
            switch (bit)
            {
                case 0: return KeyCode.JoystickButton11; // Up
                case 1: return KeyCode.JoystickButton12; // Down
                case 2: return KeyCode.JoystickButton13; // Left
                case 3: return KeyCode.JoystickButton14; // Right
                case 4: return KeyCode.JoystickButton7;  // Start
                case 5: return KeyCode.JoystickButton6;  // Back
                case 6: return KeyCode.JoystickButton8;  // L3
                case 7: return KeyCode.JoystickButton9;  // R3
                case 8: return KeyCode.JoystickButton4;  // LB
                case 9: return KeyCode.JoystickButton5;  // RB
                case 10: return KeyCode.JoystickButton10; // Guide
                // 11 (0x0800) has no ControllerPacket button.
                case 12: return KeyCode.JoystickButton0; // A
                case 13: return KeyCode.JoystickButton1; // B
                case 14: return KeyCode.JoystickButton2; // X
                case 15: return KeyCode.JoystickButton3; // Y
                default: return KeyCode.None;
            }
        }

        // Optional lookup normalization for the local virtual device only.
        // Leave physical Input.GetKey* queries and other joystick slots unchanged.
        public static KeyCode Legacy(KeyCode key)
        {
            int index = (int)key - (int)KeyCode.Joystick1Button0;
            if (index >= 0 && index <= 19)
                return (KeyCode)((int)KeyCode.JoystickButton0 + index);
            switch (key)
            {
                case KeyCode.LeftMeta: return KeyCode.LeftWindows;
                case KeyCode.RightMeta: return KeyCode.RightWindows;
                case KeyCode.AltGr: return KeyCode.RightAlt;
                case KeyCode.SysReq: return KeyCode.Print;
                case KeyCode.Break: return KeyCode.Pause;
                default: return key;
            }
        }
    }
}
