// SPDX-License-Identifier: GPL-3.0-only
// Compile this file into the same test assembly as the unmodified runtime files.
using System;
using UnityEngine;
using UnityCrown;
using K = UnityEngine.KeyCode;

public static class VirtualInputContract
{
    const int Key=1, Button=2, Position=3, Wheel=4, Pad=5, Sticks=6,
              Extension=7, Reset=8, Text=9, Direct=10;
    static int tests, errors, checks;
    static void Must(bool condition, string id)
    {
        ++checks;
        if(!condition) throw new InvalidOperationException(id);
    }
    static void Scenario(string name, Action test)
    {
        ++tests;
        try {
            test();
            Console.WriteLine("PASS " + name);
        } catch(Exception ex) {
            ++errors;
            Console.WriteLine("FAIL " + name + " " + ex.GetType().Name + " " + ex.Message);
        }
    }
    static void Vector(Vector2 value, float x, float y, string id)
    {
        Must(Math.Abs(value.x-x)<0.00001f && Math.Abs(value.y-y)<0.00001f, id);
    }
    static void State(VirtualInput v, K k, bool held, bool down, bool up)
    {
        Must(v.Held.Contains(k)==held, "held-" + (int)k);
        Must(v.Down.Contains(k)==down, "down-" + (int)k);
        Must(v.Up.Contains(k)==up, "up-" + (int)k);
    }
    static void Idle(VirtualInput v)
    {
        v.Advance(null); // This is Kotlin poll() returning null, never an implicit Reset.
        Must(v.Held.Count==0 && v.Down.Count==0 && v.Up.Count==0,"idle-edges");
        Must(!v.Moved && !v.ShowExtension && !v.Direct && v.Text.Length==0 && v.Wheel==0,"idle-events");
        Vector(v.Delta,0,0,"idle-delta");
    }
    static int Pack(int x, int y) { return (x & 65535) | (y << 16); }

    static void QuickKey()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Key,66,1,0, Key,66,0,0});
        State(v,K.Return,true,true,false);
        v.Advance(null);
        State(v,K.Return,false,false,true);
        Idle(v);
    }
    static void MouseProtocol()
    {
        // Game.mouseButtonEvent converts upstream numbers before BUTTON crosses JNI.
        int[] local={0,2,1,3,4};
        for(int i=0;i<local.Length;i++) {
            int id=local[i];
            K key=(K)((int)K.Mouse0+id);
            Must(UnityKeys.Mouse(i+1)==key, "wire-mouse");
            var v=new VirtualInput();
            v.Advance(new[]{Position,250000,750000,0, Button,id,1,0, Button,id,0,0});
            State(v,key,true,true,false);
            Must(v.Held.Count==1 && v.Down.Count==1 && v.Up.Count==0,"mouse-down-exact");
            if(id!=0) State(v,K.Mouse0,false,false,false);
            Vector(v.Position,.25f,.25f,"mouse-origin");
            v.Advance(null);
            State(v,key,false,false,true);
            Must(v.Held.Count==0 && v.Up.Count==1 && v.Down.Count==0,"mouse-up-exact");
            if(id!=0) State(v,K.Mouse0,false,false,false);
            Idle(v);
        }
    }
    static void RightDoubleClick()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Position,100000,200000,0, Button,1,1,0, Button,1,0,0,
                        Position,700000,900000,0, Button,1,1,0, Button,1,0,0});
        for(int frame=0;frame<4;frame++) {
            if(frame!=0) v.Advance(null);
            bool down=(frame&1)==0;
            State(v,K.Mouse1,down,down,!down);
            State(v,K.Mouse0,false,false,false);
            Vector(v.Position,frame < 2 ? .1f : .7f,frame < 2 ? .8f : .1f,"click-coordinate");
            Must(v.Moved==down,"click-motion");
        }
        Idle(v);
    }
    static void Adjacent()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Key,29,1,0, Key,32,1,0, Key,29,0,0});
        State(v,K.A,true,true,false);
        State(v,K.D,true,true,false);
        Must(v.Pair(K.D,K.A)==0,"opposite");
        v.Advance(null);
        State(v,K.A,false,false,true);
        State(v,K.D,true,false,false);
        Must(v.Pair(K.D,K.A)==1,"right");
        v.Advance(null);
        State(v,K.D,true,false,false);
        v.Advance(new[]{Key,32,0,0, Key,29,1,0});
        State(v,K.D,false,false,true);
        State(v,K.A,true,true,false);
        Must(v.Pair(K.D,K.A)==-1,"left");
        v.Advance(new[]{Key,29,0,0});
        State(v,K.A,false,false,true);
        Idle(v);
    }
    static void NewEventsDuringDelay()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Key,59,1,0, Key,59,0,0});
        v.Advance(new[]{Key,59,1,0, Key,57,1,0});
        State(v,K.LeftShift,false,false,true);
        State(v,K.LeftAlt,false,false,false);
        v.Advance(null);
        State(v,K.LeftShift,true,true,false);
        State(v,K.LeftAlt,true,true,false);
        v.Advance(new[]{Key,57,0,0, Key,59,0,0});
        State(v,K.LeftShift,false,false,true);
        State(v,K.LeftAlt,false,false,true);
        Idle(v);
    }
    static void WheelAndPointer()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Position,250000,250000,0});
        Vector(v.Position,.25f,.75f,"origin"); Vector(v.Delta,0,0,"first-zero");
        v.Advance(new[]{Key,57,1,0, Position,375000,500000,0, Wheel,1000,0,0,
                        Position,625000,750000,0, Wheel,-250,0,0, Key,57,0,0});
        State(v,K.LeftAlt,true,true,false); State(v,K.Mouse0,false,false,false);
        Vector(v.Position,.625f,.25f,"destination");
        Vector(v.Delta,.375f,-.5f,"integrated-delta");
        Must(v.Moved && !v.Direct && Math.Abs(v.Wheel-.75f)<.00001f,"wheel-plus-alt");
        v.Advance(null);
        State(v,K.LeftAlt,false,false,true);
        Must(v.Wheel==0 && !v.Moved,"wheel-cleared");
        Vector(v.Delta,0,0,"delta-cleared");
        v.Advance(new[]{Key,57,1,0, Wheel,-1000,0,0, Key,57,0,0});
        State(v,K.LeftAlt,true,true,false);
        Must(Math.Abs(v.Wheel+1)<.00001f,"wheel-negative");
        v.Advance(null);
        State(v,K.LeftAlt,false,false,true);
        Idle(v);
    }
    static void DirectTransition()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Position,750000,500000,0});
        v.Advance(new[]{Direct,0,0,0});
        Must(v.Direct && !v.Moved,"direct");
        State(v,K.Mouse0,false,false,false);
        v.Advance(new[]{Position,0,1000000,0, Button,1,1,0});
        Must(!v.Direct && v.Moved,"new-origin");
        Vector(v.Delta,0,0,"origin-after-direct");
        State(v,K.Mouse1,true,true,false); State(v,K.Mouse0,false,false,false);
        v.Advance(new[]{Button,1,0,0});
        State(v,K.Mouse1,false,false,true);
        Idle(v);
    }
    static void ResetHeldAndPending()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Key,59,1,0, Position,900000,0,0, Button,1,1,0,
                        Sticks,32767,0,Pack(-32767,32767), Pad,4096,255,128,
                        Text,65,0,0, Wheel,1000,0,0, Extension,1,0,0,
                        Key,59,0,0, Key,29,1,0});
        Must(v.Held.Count==3 && v.Text.Length==1 && v.ShowExtension,"before-reset");
        v.Advance(new[]{Reset,0,0,0});
        Must(v.Held.Count==0 && v.Down.Count==0 && v.Up.Count==3,"reset-edges");
        State(v,K.Mouse1,false,false,true); State(v,K.LeftShift,false,false,true);
        State(v,K.JoystickButton0,false,false,true); State(v,K.A,false,false,false);
        Must(v.Mask==0 && v.Direct && !v.Moved && !v.ShowExtension && v.Text=="" && v.Wheel==0,"reset-state");
        Vector(v.Left,0,0,"reset-left"); Vector(v.Right,0,0,"reset-right");
        Vector(v.Triggers,0,0,"reset-triggers");
        Idle(v);
        v.Advance(new[]{Position,125000,125000,0});
        Vector(v.Delta,0,0,"reset-pointer");
        Idle(v);
    }
    static void ResetThenRepress()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Key,66,1,0});
        v.Advance(new[]{Reset,0,0,0, Key,66,1,0, Key,66,0,0});
        State(v,K.Return,false,false,true);
        v.Advance(null);
        State(v,K.Return,true,true,false);
        v.Advance(null);
        State(v,K.Return,false,false,true);
        Idle(v);
    }
    static void ControllerBits()
    {
        int[] slots={11,12,13,14,7,6,8,9,4,5,10,-1,0,1,2,3};
        for(int bit=0;bit<16;bit++) {
            var v=new VirtualInput();
            K k=slots[bit]<0 ? K.None : (K)((int)K.JoystickButton0+slots[bit]);
            Must(UnityKeys.Gamepad(bit)==k,"pad-map");
            v.Advance(new[]{Pad,1<<bit,0,0, Pad,0,0,0});
            Must(v.Mask==(1<<bit),"pad-raw");
            State(v,k,k!=K.None,k!=K.None,false);
            if(k!=K.None)
                Must(UnityKeys.Legacy((K)((int)K.Joystick1Button0 + slots[bit]))==k,"pad-slot-one");
            v.Advance(null);
            State(v,k,false,false,k!=K.None);
            Must(v.Mask==0,"pad-release");
            Idle(v);
        }
        Must(UnityKeys.Legacy(K.Joystick2Button0)==K.Joystick2Button0,"slot-two-unchanged");
    }
    static void ControllerMotion()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Sticks,-32767,16384,Pack(-12345,-23456), Pad,4097,255,128});
        State(v,K.JoystickButton0,true,true,false); State(v,K.JoystickButton11,true,true,false);
        Vector(v.Left,-1,16384/32767f,"pad-left");
        Vector(v.Right,-12345/32767f,-23456/32767f,"pad-packed");
        Vector(v.Triggers,1,128/255f,"pad-triggers");
        v.Advance(null);
        State(v,K.JoystickButton0,true,false,false);
        Vector(v.Right,-12345/32767f,-23456/32767f,"pad-persist");
        v.Advance(new[]{Sticks,0,0,0, Pad,0,0,0});
        State(v,K.JoystickButton0,false,false,true);
        Vector(v.Triggers,0,0,"pad-triggers-off"); Idle(v);
    }
    static void ControllerFrameBoundary()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Sticks,32767,0,Pack(0,-32767), Pad,4096,1,0,
                        Sticks,0,0,0, Pad,0,0,0});
        State(v,K.JoystickButton0,true,true,false);
        Vector(v.Left,1,0,"first-sample-left");
        Vector(v.Right,0,-1,"first-sample-right");
        Vector(v.Triggers,1/255f,0,"first-trigger");
        v.Advance(null);
        State(v,K.JoystickButton0,false,false,true);
        Vector(v.Left,0,0,"second-sample-left");
        Vector(v.Right,0,0,"second-sample-right");
        Vector(v.Triggers,0,0,"second-trigger"); Idle(v);
    }
    static void TextEvents()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Text,0x41,0,0, Text,0xD83D,0,0, Text,0xDE00,0,0,
                        Text,0x03A9,0,0, Extension,1,0,0, Key,62,1,0});
        Must(v.Text=="\u0041\ud83d\ude00\u03a9" && v.ShowExtension,"text-and-menu");
        State(v,K.Space,true,true,false);
        v.Advance(new[]{Key,62,0,0});
        State(v,K.Space,false,false,true);
        Must(v.Text.Length==0 && !v.ShowExtension,"transients-cleared"); Idle(v);
    }
    static void InitialBindings()
    {
        var defaults = new CrownDefaults(new[]{K.Space},false,false,null,Array.Empty<K>(),true,false);
        Must(defaults.actions.Length == 1 && defaults.actions[0].tag == "k62","one-action");
        Must(defaults.combo0.Length == 0 && defaults.combo1.Length == 0,"no-implicit-shortcuts");
        for (int i = 0; i < 15; ++i) {
            var key = (K)((int)K.JoystickButton0 + i);
            var slot = (K)((int)K.Joystick1Button0 + i);
            var tag = CrownBinding.Encode(new[]{key}, "actions")[0].tag;
            Must(tag == CrownBinding.Encode(new[]{slot}, "actions")[0].tag, "slot-one-alias");
            int mask = int.Parse(tag.Substring(1));
            var input = new VirtualInput();
            input.Advance(new[]{Pad, mask, 0, 0});
            State(input,key,true,true,false);
            input.Advance(new[]{Pad, 0, 0, 0});
            State(input,key,false,false,true);
        }
        for (int i=0;i<3;i++) {
            var key = (K)((int)K.F13 + i);
            var tag = CrownBinding.Encode(new[]{key},"actions")[0].tag;
            Must(tag=="k"+(326+i) && UnityKeys.Mouse(326+i)==K.None, "extended-function-tag");
            var input = new VirtualInput();
            input.Advance(new[]{Key,326+i,1,0});
            State(input,key,true,true,false);
            input.Advance(new[]{Key,326+i,0,0});
            State(input,key,false,false,true);
        }
        var chord = new CrownDefaults(new[]{K.Delete,K.Backspace},true,true,null,
            new[]{K.LeftControl,K.F13},true,false);
        Must(chord.actions[0].tag=="k112" && chord.actions[1].tag=="k67","delete-tags");
        Must(chord.combo0.Length==0 && chord.combo1[1].tag=="k326","second-chord-only");
    }

    static void InvalidBindings()
    {
        void Reject(Action run, string name, string detail)
        {
            try { run(); }
            catch(ArgumentException ex) {
                Must(ex.ParamName == name && ex.Message.Contains(detail), "specific-error");
                return;
            }
            Must(false,"accepted-invalid-binding");
        }
        foreach (var key in new[]{K.None, K.JoystickButton15, K.Joystick2Button0, K.Mouse5})
            Reject(()=>CrownBinding.Encode(new[]{K.A,key},"actions"),"actions",key.ToString());
        Reject(()=>CrownBinding.Encode(new[]{K.JoystickButton0,K.Joystick1Button0},"combo0"),"combo0","[1]");
        Reject(()=>new CrownDefaults(new K[0],false,false,null,
            new[]{K.A,K.B,K.C,K.D,K.E,K.F},false,false), "combo1", "five");
    }

    static void UnknownKeys()
    {
        var v=new VirtualInput();
        foreach(int n in new[]{-1,0,323,324,325,329,65535}) {
            Must(UnityKeys.Android(n)==K.None && UnityKeys.Mouse(n)==K.None,"unknown-key");
            v.Advance(new[]{Key,n,1,0, Key,n,0,0, 1001,0,0,0});
            Must(v.Held.Count==0 && v.Down.Count==0 && v.Up.Count==0,"unknown-edges");
        }
        v.Advance(new[]{Key,29,1,0, Button,1,1}); // truncated final record
        State(v,K.A,true,true,false); State(v,K.Mouse1,false,false,false);
        v.Advance(new[]{Key,29,0,0}); Idle(v);
        Must(UnityKeys.Legacy(K.AltGr)==K.RightAlt && UnityKeys.Legacy(K.Break)==K.Pause,"aliases");
        Must(UnityKeys.Android(67)==K.Backspace && UnityKeys.Android(112)==K.Delete,"delete");
    }
    static void UnknownMouse()
    {
        var v=new VirtualInput();
        v.Advance(new[]{Button,5,1,0, Button,5,0,0, Position,500000,500000,0, Key,29,1,0});
        Must(v.Moved,"unknown-mouse-blocked-position");
        State(v,K.A,true,true,false);
        State(v,K.Mouse0,false,false,false);
        v.Advance(new[]{Key,29,0,0}); Idle(v);
    }
    static void Overflow()
    {
        var v=new VirtualInput();
        var full=new int[4096];
        for(int i=0;i<1024;i++) { full[4*i]=Key; full[4*i+1]=29; full[4*i+2]=1-i%2; }
        v.Advance(full);
        State(v,K.A,true,true,false);
        v.Advance(new[]{Key,57,1,0, Key,32,1,0});
        State(v,K.A,false,false,true); State(v,K.LeftAlt,false,false,false);
        State(v,K.D,true,true,false);
        v.Advance(new[]{Key,32,0,0});
        State(v,K.D,false,false,true); Idle(v);
    }
    static void DragBurst()
    {
        var v = new VirtualInput();
        v.Advance(new[] { Position,120000,140000,0, Button,1,1,0, Position,360000,480000,0, Button,1,0,0, Position,550000,600000,0 });
        State(v,K.Mouse1,true,true,false); Vector(v.Position,.12f,.86f,"drag-start");
        v.Advance(null);
        State(v,K.Mouse1,true,false,false); Vector(v.Position,.36f,.52f,"drag-end");
        Vector(v.Delta,.24f,-.34f,"drag-travel");
        v.Advance(null);
        State(v,K.Mouse1,false,false,true); Vector(v.Position,.36f,.52f,"drag-release");
        v.Advance(null);
        State(v,K.Mouse1,false,false,false); Vector(v.Position,.55f,.4f,"free-move");
        State(v,K.Mouse0,false,false,false); Idle(v);
    }
    static void ContactAfterClick()
    {
        var v = new VirtualInput();
        v.Advance(new[]{Position,100000,100000,0,Button,1,1,0,Button,1,0,0,Direct,0,0,0});
        State(v,K.Mouse1,true,true,false); Must(!v.Direct,"down-first");
        v.Advance(null); State(v,K.Mouse1,false,false,true);
        Must(v.Direct && !v.Moved,"stand-down"); Idle(v);
    }
    public static int Run()
    {
        Scenario("quick_key",QuickKey);
        Scenario("mouse_protocol",MouseProtocol);
        Scenario("right_double_click",RightDoubleClick);
        Scenario("adjacent_keys",Adjacent);
        Scenario("pending_repress",NewEventsDuringDelay);
        Scenario("wheel_and_position",WheelAndPointer);
        Scenario("direct_transition",DirectTransition);
        Scenario("reset_pending",ResetHeldAndPending);
        Scenario("reset_repress",ResetThenRepress);
        Scenario("controller_bits",ControllerBits);
        Scenario("controller_motion",ControllerMotion);
        Scenario("controller_frame_boundary",ControllerFrameBoundary);
        Scenario("utf16_and_extension",TextEvents);
        Scenario("initial_bindings",InitialBindings);
        Scenario("invalid_bindings",InvalidBindings);
        Scenario("unknown_keys",UnknownKeys);
        Scenario("unknown_mouse",UnknownMouse);
        Scenario("queue_overflow",Overflow);
        Scenario("right_drag_burst",DragBurst);
        Scenario("right_to_direct",ContactAfterClick);
        Console.WriteLine("RESULT cases={0} failures={1} checks={2}",tests,errors,checks);
        return errors==0 ? 0 : 1;
    }
}
