// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace UnityCrown
{
    // Build the reverse lookup from the exact same tables used by VirtualInput.
    // A key is accepted only when the local input path can deliver it back.
    [Serializable]
    internal struct CrownBinding
    {
        public string tag;
        public string label;
        static readonly Dictionary<KeyCode,CrownBinding> Supported = Build();

        static Dictionary<KeyCode,CrownBinding> Build()
        {
            var map = new Dictionary<KeyCode,CrownBinding>();
            void Add(KeyCode key, string prefix, int code, string name = null)
            {
                if (key == KeyCode.None || map.ContainsKey(key)) return;
                map.Add(key, new CrownBinding {
                    tag = prefix + code.ToString(CultureInfo.InvariantCulture),
                    label = name ?? ShortName(key)
                });
            }
            for (int code = 1; code <= 163; code++) Add(UnityKeys.Android(code), "k", code);
            for (int code = 326; code <= 328; code++) Add(UnityKeys.Android(code), "k", code);
            string[] mouse = { "LMB", "MMB", "RMB", "X1", "X2" };
            for (int i = 0; i < mouse.Length; i++) Add(UnityKeys.Mouse(i+1), "m", i+1, mouse[i]);
            string[] pad = { "↑", "↓", "←", "→", "Start", "Back", "L3", "R3",
                             "LB", "RB", "Guide", null, "A", "B", "X", "Y" };
            for (int bit = 0; bit < pad.Length; bit++) Add(UnityKeys.Gamepad(bit), "g", 1 << bit, pad[bit]);
            return map;
        }

        static string ShortName(KeyCode key)
        {
            if ((int)key >= (int)KeyCode.Alpha0 && (int)key <= (int)KeyCode.Alpha9)
                return ((int)key - (int)KeyCode.Alpha0).ToString(CultureInfo.InvariantCulture);
            switch (key) {
                case KeyCode.UpArrow: return "↑";
                case KeyCode.DownArrow: return "↓";
                case KeyCode.LeftArrow: return "←";
                case KeyCode.RightArrow: return "→";
                case KeyCode.LeftControl: return "Ctrl";
                case KeyCode.RightControl: return "RCtrl";
                case KeyCode.LeftShift: return "Shift";
                case KeyCode.RightShift: return "RShift";
                case KeyCode.LeftAlt: return "Alt";
                case KeyCode.RightAlt: return "RAlt";
                case KeyCode.Backspace: return "Bksp";
                case KeyCode.Delete: return "Del";
                case KeyCode.Return: return "Enter";
                case KeyCode.Escape: return "Esc";
                case KeyCode.PageUp: return "PgUp";
                case KeyCode.PageDown: return "PgDn";
                case KeyCode.LeftWindows: return "Win";
                case KeyCode.RightWindows: return "RWin";
                default: return key.ToString().Replace("Keypad", "Num");
            }
        }

        internal static CrownBinding[] Encode(KeyCode[] keys, string parameter)
        {
            if (keys == null || keys.Length == 0) return Array.Empty<CrownBinding>();
            var result = new CrownBinding[keys.Length];
            var seen = new HashSet<KeyCode>();
            for (int i = 0; i < keys.Length; i++) {
                var key = UnityKeys.Legacy(keys[i]);
                if (!Supported.TryGetValue(key, out result[i]))
                    throw new ArgumentException($"Unsupported Crown key {keys[i]} at {parameter}[{i}].", parameter);
                if (!seen.Add(key))
                    throw new ArgumentException($"Duplicate Crown key {keys[i]} at {parameter}[{i}].", parameter);
            }
            return result;
        }
    }
}
