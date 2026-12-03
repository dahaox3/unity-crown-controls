using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Scripting;

[assembly: InternalsVisibleTo("UnityCrown.InputSystem")]

namespace UnityCrown
{
    public sealed partial class TouchControls
    {
        struct PadEvent
        {
            internal char edge;
            internal int button;
            internal Vector2 normalized;
            internal float wheel;
        }
        readonly Queue<PadEvent> pointerEvents=new Queue<PadEvent>();
        readonly HashSet<KeyCode> padHeld=new HashSet<KeyCode>();
        bool relativeMode;
        Vector2 normalizedPointer=new Vector2(.5f,.5f);
        CrownPointerInput pointerInput;
        StandaloneInputModule pointerModule;
        BaseInput originalInput;

        internal static bool TrySampleRelativePointer(out Vector2 position, out Vector2 wheel, out int buttons)
        {
            position = wheel = Vector2.zero;
            buttons = 0;
            var controls = instance;
            if (controls == null || !controls.relativeMode) return false;

            controls.Sample();
            if (controls.Mask) return false;

            position = controls.pointer;
            wheel = controls.scroll;
            for (int button = 0; button < 5; ++button)
            {
                var key = KeyCode.Mouse0 + button;
                if (controls.held.ContainsKey(key) || controls.pressed.Contains(key))
                    buttons |= 1 << button;
            }
            return true;
        }

        internal static void SetRelativeMode(bool enabled)
        {
            if(instance==null)Install();
            if(instance==null || instance.relativeMode==enabled)return;
            var p=instance;
            p.ReleaseAll(false);
            p.relativeMode=enabled;
            if(enabled){
                p.pointer=Vector2.Scale(p.normalizedPointer,new Vector2(Screen.width-1,Screen.height-1));p.hasPosition=true;
            }else{p.holdPointer=false;p.hasPosition=false;}
            p.SyncPointerModule();
        }
        internal static void ReceivePointer(string value)
        {
            if(instance==null||!instance.relativeMode||string.IsNullOrEmpty(value))return;
            var parts=value.Split(',');
            int button;
            float x,y,wheel;
            if(parts.Length!=5 || parts[0].Length!=1 || !int.TryParse(parts[1],out button) || button<0 || button>4 ||
               !ParseFloat(parts[2],out x)||!ParseFloat(parts[3],out y)||!ParseFloat(parts[4],out wheel))return;
            instance.pointerEvents.Enqueue(new PadEvent{edge=parts[0][0],button=button,normalized=new Vector2(Mathf.Clamp01(x),1-Mathf.Clamp01(y)),wheel=wheel});
        }
        static bool ParseFloat(string value,out float number)
        {
            return float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out number)&&!float.IsNaN(number)&&!float.IsInfinity(number);
        }
        void PumpPointer()
        {
            if(!relativeMode)return;
            bool justPressed=false,movedWhileHeld=false;
            while(pointerEvents.Count>0){
                PadEvent e=pointerEvents.Peek();var key=(KeyCode)((int)KeyCode.Mouse0+e.button);
                // uGUI captures its press position on one Update and tests for dragging while
                // the button is still held on another. Preserve both when Android batches moves.
                if(e.edge=='p'&&justPressed || e.edge=='u'&&movedWhileHeld)break;
                if(e.edge=='d'&&released.Contains(key)||e.edge=='u'&&pressed.Contains(key))break;
                pointerEvents.Dequeue();normalizedPointer=e.normalized;
                Vector2 target=Vector2.Scale(normalizedPointer,new Vector2(Mathf.Max(1,Screen.width-1),Mathf.Max(1,Screen.height-1)));
                if(e.edge=='p' && hasPosition){
                    if(padHeld.Count>0 && (target-pointer).sqrMagnitude>.0001f)movedWhileHeld=true;
                    mouseMove+=target-pointer;
                }
                pointer=target;hasPosition=true;holdPointer=true;
                if(e.edge=='d'&&padHeld.Add(key)){Key(key,true);justPressed=true;}
                else if(e.edge=='u'&&padHeld.Remove(key))Key(key,false);
                else if(e.edge=='s')scroll.y+=e.wheel;
            }
            if(pointerEvents.Count==0 && hasPosition)
                pointer=Vector2.Scale(normalizedPointer,new Vector2(Mathf.Max(1,Screen.width-1),Mathf.Max(1,Screen.height-1)));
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
