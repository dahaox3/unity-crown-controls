using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityCrown
{
    public sealed partial class TouchControls
    {
        sealed class Contact
        {
            internal Face face;
            internal int finger, partition;
            internal bool worldLeft,worldRight,used,editOwner,external;
            internal long eventStart,eventTime;
            internal float started;
            internal bool dragging,dragCancelled;
            internal Vector2 start,last,offset;
            internal int dx,dy;
            internal void Reset(int id,Vector2 p)
            {
                face=null;finger=id;partition=-1;worldLeft=worldRight=used=editOwner=external=false;
                eventStart=eventTime=0;
                start=last=p;offset=Vector2.zero;dx=dy=0;started=Time.unscaledTime;dragging=dragCancelled=false;
            }
        }
        readonly Dictionary<int,Contact> contacts=new Dictionary<int,Contact>(12);
        readonly Stack<Contact> contactPool=new Stack<Contact>(12);
        readonly Dictionary<KeyCode,int> held=new Dictionary<KeyCode,int>();
        readonly HashSet<KeyCode> pressed=new HashSet<KeyCode>(),released=new HashSet<KeyCode>(),pendingUp=new HashSet<KeyCode>();
        readonly HashSet<KeyCode> loggedDown=new HashSet<KeyCode>(),loggedUp=new HashSet<KeyCode>();
        readonly HashSet<string> reportedChords=new HashSet<string>();
        readonly HashSet<string> virtualAxisNames=new HashSet<string>(),missingPhysicalAxes=new HashSet<string>();
        readonly Queue<KeyCode[]> queuedTaps=new Queue<KeyCode[]>();
        readonly List<KeyCode[]> pulses=new List<KeyCode[]>();
        struct HostKey {internal KeyCode key;internal bool down;}
        readonly Queue<HostKey> keyboardEvents=new Queue<HostKey>();
        readonly Dictionary<KeyCode,int> keyboardHeld=new Dictionary<KeyCode,int>();
        int frame=-1, editFinger=-1, leftFinger=-1, rightFinger=-1, rightModes;
        bool quarantine,hadTouches,rightLatch,hasPosition,rightReported;
        bool leftDown,rightDown,leftUp,rightUp;
        Vector2 pointer,mouseMove,scroll;
        int pinchFinger=-1;
        bool editArmed;
        float pinchDistance;
        Vector2 pinchSize;
        bool usedHaptic;
        AndroidJavaObject hapticView;
        bool Mask {get{return draft!=null || quarantine || (ExternalModalIsOpen != null && ExternalModalIsOpen());}}

        void Key(KeyCode k,bool on)
        {
            int n;held.TryGetValue(k,out n);
            if(on){
                held[k]=n+1;
                if(k==CrownKeys.WheelUp)scroll.y++;else if(k==CrownKeys.WheelDown)scroll.y--;
                else if(k==CrownKeys.WheelLeft)scroll.x--;else if(k==CrownKeys.WheelRight)scroll.x++;
                if(n==0) {pressed.Add(k);if(loggedDown.Add(k)) Debug.Log("[UnityCrown] Touch key down "+CrownKeys.Name(k));}
            } else if(n>1)held[k]=n-1;
            else if(n==1){
                held.Remove(k);released.Add(k);if(loggedUp.Add(k))Debug.Log("[UnityCrown] Touch key up "+CrownKeys.Name(k));
            }
        }
        void Sequence(KeyCode[] sequence,bool on)
        {
            if(on){for(int i=0;i<sequence.Length;i++) Key(sequence[i],true);}
            else {for(int i=sequence.Length-1;i>=0;i--) Key(sequence[i],false);}
        }
        void Chord(Face f,bool on)
        {
            Sequence(f.outputs[0],on);
            string id=f.element.id;
            if((id=="Combo0" || id=="Combo1") && reportedChords.Add(id+on)){
                var keys=(string[])f.element.bindings.Clone();if(!on)Array.Reverse(keys);
                Debug.Log("[UnityCrown] Chord "+(id=="Combo0"?"0":"1")+(on?" down ":" up ")+string.Join(",",keys));
            }
        }
        void Pulse(KeyCode[] keys){Sequence(keys,true);pulses.Add(keys);}
        void ClearKeyboard()
        {
            keyboardEvents.Clear();
            foreach(var pair in keyboardHeld)for(int i=0;i<pair.Value;i++)Key(pair.Key,false);
            keyboardHeld.Clear();
        }
        void KeyboardFrame()
        {
            while(keyboardEvents.Count>0){
                HostKey e=keyboardEvents.Peek();
                if(e.down && released.Contains(e.key) || !e.down && pressed.Contains(e.key))break;
                keyboardEvents.Dequeue();int n;keyboardHeld.TryGetValue(e.key,out n);
                if(e.down){keyboardHeld[e.key]=n+1;Key(e.key,true);}
                else if(n>0){if(n==1)keyboardHeld.Remove(e.key);else keyboardHeld[e.key]=n-1;Key(e.key,false);}
            }
        }
        Face Hit(Vector2 point)
        {
            if(draft==null && (!Active.visible || !Active.touchEnabled))return null;
            Face best=null;float nearest=float.PositiveInfinity;int layer=int.MinValue;
            for(int i=faces.Count-1;i>=0;i--){
                var f=faces[i];if(!f.image.gameObject.activeSelf || draft==null && f.element.type=="performance")continue;
                var r=f.rect;var d=point-r.center;
                if(f.element.layer<layer || !((CrownControlGraphic)f.image).ContainsPoint(r,point))continue;
                float normalized=4*(d.x*d.x/(r.width*r.width)+d.y*d.y/(r.height*r.height));
                if(f.element.layer>layer || normalized<nearest){layer=f.element.layer;nearest=normalized;best=f;}
            }
            return best;
        }
        static float Outside(float v){v=Mathf.Clamp(v,-1,1);return Mathf.Abs(v)<=.18f?0:Mathf.Sign(v)*(Mathf.Abs(v)-.18f)/.82f;}
        static int Direction(float v){return v>.08f?1:v<-.08f?-1:0;}
        void AxisKey(Face f,ref int previous,int next,int minus,int plus)
        {
            if(previous==next)return;
            if(previous!=0)Sequence(f.outputs[previous<0?minus:plus],false);
            previous=next;
            if(next!=0)Sequence(f.outputs[next<0?minus:plus],true);
        }
        void MoveStick(Contact c,Vector2 position)
        {
            Face f=c.face;var e=f.element;
            var displacement=position-(e.Invisible?c.start:f.rect.center);
            var axis=new Vector2(e.horizontal?Outside(displacement.x/(f.rect.width*.4f)):0,e.vertical?Outside(displacement.y/(f.rect.height*.4f)):0);
            if(e.type=="dpad"){
                // A cross-pad has a stable central dead area and broad cardinal arms.
                if(Mathf.Abs(axis.x)<.45f*Mathf.Abs(axis.y))axis.x=0;
                if(Mathf.Abs(axis.y)<.45f*Mathf.Abs(axis.x))axis.y=0;
            }
            if(!e.Analog || e.axisKeys){
                AxisKey(f,ref c.dx,Direction(axis.x),0,2);AxisKey(f,ref c.dy,Direction(axis.y),3,1);
            }else {c.dx=Direction(axis.x);c.dy=Direction(axis.y);}
            f.axis=e.Analog?axis:new Vector2(c.dx,c.dy);Paint(f);
        }
        int Sector(Face f,Vector2 pos)
        {
            var delta=pos-f.rect.center;
            if(delta.sqrMagnitude<.025f*f.rect.width*f.rect.width)return -1;
            return Mathf.FloorToInt(Mathf.Repeat(Mathf.Atan2(delta.x,delta.y)/(2*Mathf.PI)+.5f/f.outputs.Length,1)*f.outputs.Length)%f.outputs.Length;
        }
        void SetRight(Contact c,Vector2 p)
        {
            if(rightFinger>=0)return;
            c.worldRight=true;rightFinger=c.finger;rightDown=true;SetPointer(GamePoint(c,p));
            if(!rightReported){rightReported=true;Debug.Log("[UnityCrown] Touch right pointer down");}
        }
        void SetPointer(Vector2 p)
        {
            if(hasPosition)mouseMove+=p-pointer;
            pointer=new Vector2(Mathf.Clamp(p.x,0,Screen.width),Mathf.Clamp(p.y,0,Screen.height));hasPosition=true;holdPointer=false;
        }
        void Relative(Vector2 delta)
        {
            if(!hasPosition){pointer=new Vector2(Screen.width,Screen.height)*.5f;hasPosition=true;}
            SetPointer(pointer+delta);holdPointer=true;physicalAtRelative=Input.mousePosition;
        }
        void Begin(Contact c,Vector2 p)
        {
            // The Android compositor owns all control touches when a separate window canvas is active.
            var f=windowCanvas && !c.external?null:Hit(p);c.face=f;
            if(draft!=null)
            {
                if(windowCanvas && !c.external)return;
                if(editFinger>=0){
                    Contact first;
                    if(pinchFinger<0 && contacts.TryGetValue(editFinger,out first) && first.face!=null){
                        pinchFinger=c.finger;c.face=first.face;pinchSize=first.face.rect.size;
                        pinchDistance=Mathf.Max(1,Vector2.Distance(first.last,p));first.dragCancelled=true;
                    }
                    return;
                }
                if(f==null && pendingPlace!=""){f=faces.Find(face=>face.element.id==pendingPlace);c.face=f;if(f!=null)PositionFace(f,p);}
                pendingPlace="";
                if(f!=null){
                    editFinger=c.finger;c.editOwner=true;c.offset=f.rect.center-p;selected=f.element.id;editArmed=!draft.longPressMove;
                    foreach(var face in faces)Paint(face);
                    // Replacing the native inspector under a live pointer can cancel the captured gesture.
                    // Notify it after UP; the active canvas shows the selection immediately.
                }
                return;
            }
            if(f==null){
                if(rightModes>0 || rightLatch){
                    foreach(var other in contacts.Values)if(other.face!=null && other.face.element.pointerMode)other.used=true;
                    SetRight(c,p);
                }else if(leftFinger<0){leftFinger=c.finger;c.worldLeft=true;leftDown=true;SetPointer(GamePoint(c,p));}
                return;
            }
            var e=f.element;
            if((e.Directional || e.type=="wheel") && f.fingers>0){c.face=null;return;}
            Haptic();
            f.fingers++;
            if(e.Directional)MoveStick(c,p);
            else switch(e.type){
                case "ime":case "keyboard":case "performance":break;
                case "group":
                    if(!closedGroups.Add(e.id))closedGroups.Remove(e.id);
                    Visibility();
                    // End hidden children's synthetic input before removing their hit targets.
                    foreach(var other in contacts.Values)if(other!=c && other.face!=null && hidden.Contains(other.face.element.id)){End(other,other.last,true);other.face=null;}
                    foreach(var face in faces)if(face.latch && hidden.Contains(face.element.id)){Sequence(face.outputs[0],false);face.latch=false;Paint(face);}
                    break;
                case "wheel":c.partition=Sector(f,p);((CrownControlGraphic)f.image).PreviewSector(c.partition);break;
                case "combo":Chord(f,true);break;
                case "toggle":f.latch=!f.latch;Sequence(f.outputs[0],f.latch);break;
                case "trackpad":Relative(Vector2.zero);break;
                case "move":Relative(Vector2.zero);Sequence(f.outputs[0],true);break;
                case "mouse":
                    if(e.pointerMode&&!relativeMode){rightModes++;Shield();break;}
                    Relative(Vector2.zero);
                    Sequence(f.outputs[0],true);break;
                default:Sequence(f.outputs[0],true);break;
            }
            Paint(f);
        }
        void Move(Contact c,Vector2 p)
        {
            var f=c.face;
            if(draft!=null){
                if(f==null)return;
                if(pinchFinger>=0 && (c.finger==editFinger || c.finger==pinchFinger)){
                    Contact other;
                    if(contacts.TryGetValue(c.finger==pinchFinger?editFinger:pinchFinger,out other))
                        ResizeFace(f,pinchSize,Vector2.Distance(p,other.last)/pinchDistance);
                } else if(c.editOwner && !c.dragCancelled){
                    ArmEdit(c);
                    if(editArmed && (c.dragging || (p-c.start).sqrMagnitude>1f)){
                        c.dragging=true;PositionFace(f,p+c.offset);
                    }
                }
                return;
            }
            if(c.worldLeft || c.worldRight){SetPointer(GamePoint(c,p));return;}
            if(f==null)return;
            var e=f.element;
            if(e.Directional){MoveStick(c,p);return;}
            if(e.type=="wheel"){
                int sector=Sector(f,p);
                if(sector!=c.partition){c.partition=sector;((CrownControlGraphic)f.image).PreviewSector(sector);MarkFace(f);}
                return;
            }
            if(e.type=="move" || e.type=="trackpad"){
                if((p-c.start).sqrMagnitude>36f)c.used=true;
                if(e.type=="move" || c.used || c.dragging)Relative(GameDelta(c,p-c.last));
            }
            if(!relativeMode && e.pointerMode && !c.used && (p-c.start).sqrMagnitude>f.rect.width*f.rect.width*.12f){c.used=true;SetRight(c,p);}
        }
        void End(Contact c,Vector2 p,bool cancelled)
        {
            if(draft!=null){
                if(c.finger==pinchFinger)pinchFinger=-1;
                if(c.editOwner){
                    editFinger=-1;pinchFinger=-1;editArmed=false;
                    if(!cancelled && !c.dragging && !c.dragCancelled)selectionVersion++;
                    if(c.face!=null)Paint(c.face);
                    if(!cancelled)CrownMenu.RefreshState();
                }
                return;
            }
            if(c.worldLeft){leftFinger=-1;leftUp=true;c.worldLeft=false;}
            if(c.worldRight){rightFinger=-1;rightUp=true;c.worldRight=false;}
            var f=c.face;if(f==null || draft!=null)return;
            f.fingers=Mathf.Max(0,f.fingers-1);
            var e=f.element;
            if(holdPointer && (e.type=="move" || e.type=="trackpad"))physicalAtRelative=Input.mousePosition;
            if(e.Directional){
                if(!e.Analog || e.axisKeys){AxisKey(f,ref c.dx,0,0,2);AxisKey(f,ref c.dy,0,3,1);}
                c.dx=c.dy=0;f.axis=Vector2.zero;
            }
            else switch(e.type){
                case "group":case "toggle":case "performance":break;
                case "ime":case "keyboard":
                    if(!cancelled && (p-c.start).sqrMagnitude<f.rect.width*f.rect.width*.12f){
                        bool system=e.type=="ime";if(system)RememberInput();
                        using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
                        using(var panel=new AndroidJavaClass("io.github.unitycrown.CrownPanel"))
                            panel.CallStatic("openKeyboard",activity,system);
                    }
                    break;
                case "trackpad":
                    if(c.dragging)Sequence(f.outputs[0],false);
                    else if(!cancelled && !c.used)Pulse(f.outputs[0]);
                    break;
                case "wheel":
                    ((CrownControlGraphic)f.image).PreviewSector(-1);
                    int part=Sector(f,p);if(!cancelled && part>=0)Pulse(f.outputs[part]);break;
                case "combo":Chord(f,false);break;
                case "mouse":
                    if(e.pointerMode&&!relativeMode){
                        rightModes=Mathf.Max(0,rightModes-1);
                        if(!c.used && !cancelled){rightLatch=!rightLatch;Debug.Log("[UnityCrown] Touch right mode="+rightLatch);}
                        Shield();break;
                    }
                    Sequence(f.outputs[0],false);break;
                default:Sequence(f.outputs[0],false);break;
            }
            Paint(f);
        }
        void Shield(){windowStateDirty=true;if(blocker!=null)blocker.gameObject.SetActive(draft!=null || quarantine || rightModes>0 || rightLatch);}
        void ArmEdit(Contact c)
        {
            if(editArmed || !c.editOwner || c.dragCancelled || draft==null)return;
            float elapsed=Time.unscaledTime-c.started;
            if(c.external)elapsed=Mathf.Max(elapsed,(c.eventTime-c.eventStart)*.001f);
            if(draft.longPressMove && elapsed<.25f)return;
            editArmed=true;Paint(c.face);
        }
        void TrackpadHold(Contact c)
        {
            if(draft!=null || c.face==null || c.face.element.type!="trackpad" || c.dragging || c.used)return;
            float elapsed=Time.unscaledTime-c.started;
            if(c.external)elapsed=Mathf.Max(elapsed,(c.eventTime-c.eventStart)*.001f);
            if(elapsed>=.30f){c.dragging=true;Sequence(c.face.outputs[0],true);}
        }
        void Sample()
        {
            if(frame==Time.frameCount)return;frame=Time.frameCount;
            textThisFrame=queuedText;queuedText="";
            if(pressed.Count>0)pressed.Clear();if(released.Count>0)released.Clear();
            leftDown=rightDown=leftUp=rightUp=false;mouseMove=scroll=Vector2.zero;
            if(pendingUp.Count>0 && !Mask){released.UnionWith(pendingUp);pendingUp.Clear();}
            foreach(var keys in pulses)Sequence(keys,false);pulses.Clear();
            KeyboardFrame();
            PumpPointer();
            while(queuedTaps.Count>0)Pulse(queuedTaps.Dequeue());
            if(!windowCanvas && Screen.safeArea.width>0 && Screen.safeArea!=safe)Layout(true);
            PumpWindowEvents();
            if(nativeFingerCount>0)foreach(var e in contacts.Values)if(e.external)TrackpadHold(e);
            Contact editContact;
            if(editFinger>=0 && contacts.TryGetValue(editFinger,out editContact))ArmEdit(editContact);
            int count=Input.touchCount;hadTouches=count>0 || nativeFingerCount>0 || leftDown || rightDown || leftUp || rightUp;
            if(quarantine){if(count==0){quarantine=false;Shield();}return;}
            if(count==0){
                DropMissingUnityContacts();
                return;
            }
            for(int i=0;i<count;i++){
                Touch t=Input.GetTouch(i);Contact c;
                bool end=t.phase==TouchPhase.Canceled || t.phase==TouchPhase.Ended;
                if(!contacts.TryGetValue(t.fingerId,out c)){
                    if(end)continue;
                    c=contactPool.Count>0?contactPool.Pop():new Contact();c.Reset(t.fingerId,t.position);contacts.Add(t.fingerId,c);Begin(c,t.position);
                }else if(t.phase==TouchPhase.Moved)Move(c,t.position);
                if(!end)TrackpadHold(c);
                c.last=t.position;
                if(end){
                    if(t.phase==TouchPhase.Ended && c.editOwner)Move(c,t.position);
                    End(c,t.position,t.phase==TouchPhase.Canceled);contacts.Remove(t.fingerId);contactPool.Push(c);
                }
            }
        }
        void ReleaseAll(bool suppress)
        {
            pointerEvents.Clear();padHeld.Clear();
            foreach(var pair in held)pendingUp.Add(pair.Key);
            held.Clear();pressed.Clear();released.Clear();pulses.Clear();queuedTaps.Clear();keyboardEvents.Clear();keyboardHeld.Clear();
            foreach(var c in contacts.Values){if(c.external)ignoredWindowFingers.Add(c.finger);contactPool.Push(c);}contacts.Clear();
            while(windowEvents.Count>0){
                var pending=windowEvents.Dequeue();
                if(pending.phase=='d')ignoredWindowFingers.Add(pending.finger);
                if(pending.phase=='u' || pending.phase=='c')ignoredWindowFingers.Remove(pending.finger);
            }
            nativeFingerCount=0;editArmed=false;
            leftFinger=rightFinger=editFinger=pinchFinger=-1;rightModes=0;leftDown=rightDown=rightLatch=false;
            foreach(var f in faces){f.axis=Vector2.zero;f.latch=false;f.fingers=0;if(f.element.type=="wheel")((CrownControlGraphic)f.image).PreviewSector(-1);Paint(f);}
            quarantine=suppress && Input.touchCount>0;Shield();
        }
        void Update(){SyncPointerModule();Sample();}
        void OnApplicationFocus(bool focused){if(!focused)ReleaseAll(true);}
        void OnApplicationPause(bool paused){if(paused)ReleaseAll(true);}
        void OnDestroy()
        {
            if(instance==this)instance=null;
            if(roundSprite!=null){Destroy(roundSprite.texture);Destroy(roundSprite);}
            if(chinese && font!=null)Destroy(font);
            if(hapticView!=null)hapticView.Dispose();
            if(canvasPanel!=null)canvasPanel.Dispose();
        }
        static TouchControls Current(){if(instance==null)Install();if(instance!=null)instance.Sample();return instance;}
        static bool IsMouse(KeyCode k){return k>=KeyCode.Mouse0 && k<=KeyCode.Mouse6;}
        public static bool GetKey(KeyCode k){if(IsMouse(k))return GetMouseButton((int)k-(int)KeyCode.Mouse0);var p=Current();return p==null?Input.GetKey(k):!p.Mask&&(p.held.ContainsKey(k)||Input.GetKey(k));}
        public static bool GetKeyDown(KeyCode k){if(IsMouse(k))return GetMouseButtonDown((int)k-(int)KeyCode.Mouse0);var p=Current();return p==null?Input.GetKeyDown(k):!p.Mask&&(p.pressed.Contains(k)||Input.GetKeyDown(k));}
        public static bool GetKeyUp(KeyCode k){if(IsMouse(k))return GetMouseButtonUp((int)k-(int)KeyCode.Mouse0);var p=Current();return p==null?Input.GetKeyUp(k):!p.Mask&&(p.released.Contains(k)||Input.GetKeyUp(k));}
        public static bool anyKeyDown {get{var p=Current();return p==null?Input.anyKeyDown:!p.Mask&&(p.pressed.Count>0||p.leftDown||p.rightDown||(!p.hadTouches&&Input.anyKeyDown));}}
        public static bool anyKey {get{var p=Current();return p==null?Input.anyKey:!p.Mask&&(p.held.Count>0||p.leftFinger>=0||p.rightFinger>=0||(!p.hadTouches&&Input.anyKey));}}
        public static bool GetMouseButton(int b){var p=Current();if(p==null)return Input.GetMouseButton(b);return !p.Mask && (p.held.ContainsKey((KeyCode)((int)KeyCode.Mouse0+b)) || b==0&&p.leftFinger>=0 || b==1&&p.rightFinger>=0 || (b!=0||!p.hadTouches)&&Input.GetMouseButton(b));}
        public static bool GetMouseButtonDown(int b){var p=Current();if(p==null)return Input.GetMouseButtonDown(b);return !p.Mask && (p.pressed.Contains((KeyCode)((int)KeyCode.Mouse0+b)) || b==0&&p.leftDown || b==1&&p.rightDown || (b!=0||!p.hadTouches)&&Input.GetMouseButtonDown(b));}
        public static bool GetMouseButtonUp(int b){var p=Current();if(p==null)return Input.GetMouseButtonUp(b);return !p.Mask && (p.released.Contains((KeyCode)((int)KeyCode.Mouse0+b)) || b==0&&p.leftUp || b==1&&p.rightUp || (b!=0||!p.hadTouches)&&Input.GetMouseButtonUp(b));}
        public static Vector3 mousePosition
        {
            get {
                var p=Current();Vector3 physical=Input.mousePosition;
                if(p==null)return physical;
                return p.PointerPosition(physical,Input.mousePresent,Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1));
            }
        }
        bool holdPointer;
        Vector2 physicalAtRelative;
        Vector3 PointerPosition(Vector3 physical,bool mousePresent,bool mousePressed)
        {
            if(relativeMode && hasPosition)return pointer;
            if(holdPointer && !hadTouches && mousePresent &&
               (((Vector2)physical-physicalAtRelative).sqrMagnitude>.0625f || mousePressed))holdPointer=false;
            if(!Mask && !hadTouches && !holdPointer)return physical;
            return hasPosition?(Vector3)pointer:new Vector3(-1,-1);
        }
        void Haptic()
        {
            if(!Active.vibration)return;
            if(!usedHaptic){
                usedHaptic=true;
                using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
                using(var win=activity.Call<AndroidJavaObject>("getWindow"))
                    hapticView=win.Call<AndroidJavaObject>("getDecorView");
            }
            if(hapticView!=null) hapticView.Call<bool>("performHapticFeedback",3);
        }
        float Axis(string name,float physical)
        {
            if(Mask)return 0;
            if(name=="Mouse ScrollWheel" && scroll.y!=0)return physical+.1f*scroll.y;
            if(name=="Mouse X" || name=="Mouse Y"){float v=name=="Mouse X"?mouseMove.x:mouseMove.y;return v!=0?v:physical;}
            bool standard=name=="Horizontal" || name=="Vertical";
            if(!standard && !virtualAxisNames.Contains(name))return physical;
            float current=0;var plus=name=="Horizontal"?KeyCode.D:KeyCode.W;var minus=name=="Horizontal"?KeyCode.A:KeyCode.S;
            int plusStick=0,minusStick=0;
            foreach(var c in contacts.Values){
                if(c.face==null || !c.face.element.Directional)continue;
                var f=c.face;var e=f.element;
                bool x=name==(e.Analog?e.axisX:"Horizontal");
                if(!x && name!=(e.Analog?e.axisY:"Vertical"))continue;
                if(x?!e.horizontal:!e.vertical)continue;
                float v=x?f.axis.x:f.axis.y;
                if(Mathf.Abs(v)>Mathf.Abs(current))current=v;
                int sign=x?c.dx:c.dy;
                if(standard && (!e.Analog || e.axisKeys) && sign!=0){var k=f.outputs[x?(sign<0?0:2):(sign<0?3:1)][0];if(k==plus)plusStick++;if(k==minus)minusStick++;}
            }
            int n, m;held.TryGetValue(plus,out n);held.TryGetValue(minus,out m);
            float added=standard?Mathf.Clamp(current+(n>plusStick?1:0)-(m>minusStick?1:0),-1f,1f):current;
            return Mathf.Abs(added)>Mathf.Abs(physical)?added:physical;
        }
        float ReadAxis(string name,bool raw)
        {
            if(Mask)return 0;
            float physical=0;
            if(!virtualAxisNames.Contains(name))physical=raw?Input.GetAxisRaw(name):Input.GetAxis(name);
            else if(!missingPhysicalAxes.Contains(name)){
                try {physical=raw?Input.GetAxisRaw(name):Input.GetAxis(name);}
                catch(ArgumentException){missingPhysicalAxes.Add(name);}
                catch(UnityException){missingPhysicalAxes.Add(name);}
            }
            return Axis(name,physical);
        }
        public static float GetAxis(string name){var p=Current();return p==null?Input.GetAxis(name):p.ReadAxis(name,false);}
        public static float GetAxisRaw(string name){var p=Current();return p==null?Input.GetAxisRaw(name):p.ReadAxis(name,true);}
        public static Vector2 mouseScrollDelta {get{var p=Current();return p==null?Input.mouseScrollDelta:p.Mask?Vector2.zero:Input.mouseScrollDelta+p.scroll;}}
    }
}
