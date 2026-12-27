// SPDX-License-Identifier: GPL-3.0-only
using System;
using UnityEngine;

namespace UnityCrown
{
    // Only the initial inputs cross JNI. Android owns positions, edits and persistence.
    [Serializable]
    internal sealed class CrownDefaults
    {
        public CrownBinding[] actions, combo0, combo1;
        public bool horizontal, vertical, initiallyVisible, arrows;

        internal CrownDefaults(KeyCode[] actions, bool horizontal, bool vertical,
            KeyCode[] combo0, KeyCode[] combo1, bool initiallyVisible, bool arrows)
        {
            if (actions == null) throw new ArgumentNullException(nameof(actions));
            this.actions = CrownBinding.Encode(actions, nameof(actions));
            this.combo0 = Chord(combo0, nameof(combo0));
            this.combo1 = Chord(combo1, nameof(combo1));
            this.horizontal = horizontal;
            this.vertical = vertical;
            this.initiallyVisible = initiallyVisible;
            this.arrows = arrows;
        }

        static CrownBinding[] Chord(KeyCode[] keys, string parameter)
        {
            if (keys != null && keys.Length > 5)
                throw new ArgumentException("A Crown chord supports up to five keys.", parameter);
            return CrownBinding.Encode(keys, parameter);
        }
    }
}
