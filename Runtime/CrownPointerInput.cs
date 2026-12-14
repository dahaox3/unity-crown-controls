// SPDX-License-Identifier: GPL-3.0-only
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Scripting;

[assembly: InternalsVisibleTo("UnityCrown.InputSystem")]

namespace UnityCrown
{
    public sealed partial class TouchControls
    {
        CrownPointerInput pointerInput;
        StandaloneInputModule pointerModule;
        BaseInput originalInput;
        bool relativeMode => usePointer;

        internal static bool TrySampleRelativePointer(out Vector2 position, out Vector2 wheel, out int buttons)
        {
            bool active = TryGetPointer(out position);
            wheel = new Vector2(0, State?.Wheel ?? 0);
            buttons = virtualMouseButtons;
            if (!active && wheel.y != 0) position = mousePosition;
            return active || wheel.y != 0 || buttons != 0;
        }

        void SyncPointerModule()
        {
            if(!relativeMode&&pointerModule==null)return;
            var system=EventSystem.current;
            var module=relativeMode&&system!=null ? system.currentInputModule as StandaloneInputModule : null;
            if(module==null && relativeMode && system!=null)module=system.GetComponent<StandaloneInputModule>();
            if(pointerModule==module)return;
            if(pointerModule!=null&&pointerModule.inputOverride==pointerInput)pointerModule.inputOverride=originalInput;
            pointerModule=module;originalInput=null;
            if(module==null)return;
            if(pointerInput==null)pointerInput=gameObject.AddComponent<CrownPointerInput>();
            originalInput=module.inputOverride;pointerInput.Underlying=originalInput;module.inputOverride=pointerInput;
        }
    }
    [Preserve]
    public sealed class CrownPointerInput : BaseInput
    {
        internal BaseInput Underlying;
        public override bool mousePresent {get{return true;}}
        public override bool touchSupported {get{return false;}}
        public override int touchCount {get{return 0;}}
        public override Vector2 mousePosition {get{return TouchControls.mousePosition;}}
        public override Vector2 mouseScrollDelta {get{return TouchControls.mouseScrollDelta;}}
        public override bool GetMouseButton(int n){return TouchControls.GetMouseButton(n);}
        public override bool GetMouseButtonDown(int n){return TouchControls.GetMouseButtonDown(n);}
        public override bool GetMouseButtonUp(int n){return TouchControls.GetMouseButtonUp(n);}
        public override float GetAxisRaw(string n){return Underlying!=null?Underlying.GetAxisRaw(n):base.GetAxisRaw(n);}
        public override bool GetButtonDown(string n){return Underlying!=null?Underlying.GetButtonDown(n):base.GetButtonDown(n);}
        public override string compositionString {get{return Underlying!=null?Underlying.compositionString:base.compositionString;}}
        public override IMECompositionMode imeCompositionMode {
            get{return Underlying!=null?Underlying.imeCompositionMode:base.imeCompositionMode;}
            set{if(Underlying!=null)Underlying.imeCompositionMode=value;else base.imeCompositionMode=value;}
        }
        public override Vector2 compositionCursorPos {
            get{return Underlying!=null?Underlying.compositionCursorPos:base.compositionCursorPos;}
            set{if(Underlying!=null)Underlying.compositionCursorPos=value;else base.compositionCursorPos=value;}
        }
    }
}
