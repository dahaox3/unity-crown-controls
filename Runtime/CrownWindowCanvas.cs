using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace UnityCrown
{
    public sealed partial class TouchControls
    {
        const int AndroidFingerBase = 1 << 16;
        static string lastWindowMetrics;
        bool windowCanvas, replaceWindowLayout, windowStateDirty;
        Rect windowSafe, playerArea;
        int windowWidth, windowHeight, nativeFingerCount;
        CanvasGroup facesLayer;
        AndroidJavaClass canvasPanel;
        readonly HashSet<Face> changedFaces = new HashSet<Face>();
        readonly Queue<WindowEvent> windowEvents = new Queue<WindowEvent>(24);
        readonly List<int> disappearedFingers = new List<int>();
        readonly HashSet<int> ignoredWindowFingers = new HashSet<int>();
        struct WindowEvent { internal char phase; internal int finger; internal Vector2 point; internal long time; }

        [Serializable] sealed class WindowLayout
        {
            public bool replace,editing,visible,touchEnabled,captureWorld;
            public int width,height,opacity;
            public string selectedId;
            public WindowFace[] elements;
        }
        [Serializable] sealed class WindowFace
        {
            public string id,type,label,normalColor,pressedColor,fillColor,textColor,pressedTextColor;
            public string[] bindings;
            public float left,top,width,height,radius,thickness,dx,dy;
            public int layer,sector;
            public bool shown,active,invisible,horizontal,vertical,axisKeys,pointerMode;
        }

        internal static void SetWindowMetrics(string message)
        {
            lastWindowMetrics=message;
            var pad = Current();
            if (pad != null) pad.ApplyWindowMetrics(message);
        }
        internal static void WindowInput(string message)
        {
            var pad = instance;
            if (pad == null || !pad.windowCanvas || string.IsNullOrEmpty(message)) return;
            string[] s = message.Split(',');
            int id; float x,y; long timestamp;
            if (s.Length!=5 || s[0].Length!=1 || "dmuc".IndexOf(s[0][0])<0 ||
                !int.TryParse(s[1],out id) || id<0 || id>255 ||
                !float.TryParse(s[2],NumberStyles.Float,CultureInfo.InvariantCulture,out x) ||
                !float.TryParse(s[3],NumberStyles.Float,CultureInfo.InvariantCulture,out y) ||
                !long.TryParse(s[4],out timestamp) || float.IsNaN(x) || float.IsNaN(y)) return;
            pad.windowEvents.Enqueue(new WindowEvent {phase=s[0][0],finger=AndroidFingerBase+id,
                point=new Vector2(x,pad.windowHeight-y),time=timestamp});
        }
        void ApplyWindowMetrics(string message)
        {
            if (message=="off")
            {
                if (!windowCanvas) return;
                ReleaseAll(true); windowEvents.Clear();ignoredWindowFingers.Clear();
                windowCanvas=false;changedFaces.Clear();SetFaceLayer();Layout(true);CrownMenu.RefreshState();return;
            }
            string[] fields=(message??"").Split(',');
            if(fields.Length!=10)return;
            var n=new int[10];
            for(int i=0;i<n.Length;i++)if(!int.TryParse(fields[i],out n[i]))return;
            if(n[0]<=0 || n[1]<=0 || n[2]>=n[4] || n[3]>=n[5] || n[6]>=n[8] || n[7]>=n[9])return;
            Rect usable=Rect.MinMaxRect(Mathf.Max(0,n[2]),Mathf.Max(0,n[1]-n[5]),Mathf.Min(n[0],n[4]),Mathf.Min(n[1],n[1]-n[3]));
            Rect player=Rect.MinMaxRect(n[6],n[1]-n[9],n[8],n[1]-n[7]);
            if(usable.width<=0 || usable.height<=0)return;
            if(windowCanvas && windowWidth==n[0] && windowHeight==n[1] && usable==windowSafe && player==playerArea){
                replaceWindowLayout=true;return;
            }
            ReleaseAll(true);windowEvents.Clear();ignoredWindowFingers.Clear();
            windowCanvas=true;windowWidth=n[0];windowHeight=n[1];windowSafe=usable;playerArea=player;
            SetFaceLayer();Layout(true);replaceWindowLayout=true;CrownMenu.RefreshState();
        }
        void SetFaceLayer()
        {
            facesLayer.alpha=windowCanvas?0:1;
            facesLayer.blocksRaycasts=!windowCanvas;
            // The independent transparent Unity raycast shield still intercepts world UI in edit/right-click mode.
            Shield();
        }
        Vector2 GamePoint(Vector2 point)
        {
            return new Vector2((point.x-playerArea.xMin)*Screen.width/playerArea.width,
                               (point.y-playerArea.yMin)*Screen.height/playerArea.height);
        }
        Rect ElementArea(CrownElement element)
        {
            if(!windowCanvas || element.windowPosition || Screen.width<=0 || Screen.height<=0)return safe;
            // Legacy anchors belong to the old Unity surface. Project them without rewriting
            // PlayerPrefs; only a deliberate edit opts this element into full-window coordinates.
            Rect original=Screen.safeArea;
            if(original.width<=0 || original.height<=0)return playerArea;
            Vector2 scale=new Vector2(playerArea.width/Screen.width,playerArea.height/Screen.height);
            Vector2 min=Vector2.Max(windowSafe.min,playerArea.min+Vector2.Scale(original.min,scale));
            Vector2 max=Vector2.Min(windowSafe.max,playerArea.min+Vector2.Scale(original.max,scale));
            return max.x>min.x && max.y>min.y ? Rect.MinMaxRect(min.x,min.y,max.x,max.y):playerArea;
        }
        Vector2 GamePoint(Contact c,Vector2 point) { return c.external ? GamePoint(point) : point; }
        Vector2 GameDelta(Contact c,Vector2 delta)
        {
            return c.external ? new Vector2(delta.x*Screen.width/playerArea.width,delta.y*Screen.height/playerArea.height) : delta;
        }
        void MarkFace(Face f) { if(windowCanvas)changedFaces.Add(f); }
        WindowFace DescribeFace(Face f)
        {
            var e=f.element;Rect rect=f.rect;
            return new WindowFace{id=e.id,type=e.type,label=f.text.text,bindings=e.bindings,
                left=rect.xMin,top=windowHeight-rect.yMax,width=rect.width,height=rect.height,
                radius=e.radius*CanvasUnit,thickness=e.thickness*CanvasUnit,layer=e.layer,shown=f.image.gameObject.activeSelf,
                active=f.fingers>0 || f.latch || (draft!=null && editArmed && e.id==selected),
                invisible=e.Invisible && draft==null && f.fingers==0,horizontal=e.horizontal,vertical=e.vertical,axisKeys=e.axisKeys,pointerMode=e.pointerMode,
                dx=f.axis.x,dy=f.axis.y,normalColor=e.normalColor,pressedColor=e.pressedColor,fillColor=e.fillColor,
                textColor=e.textColor,pressedTextColor=e.pressedTextColor,sector=((CrownControlGraphic)f.image).ActiveSector};
        }
        void FlushWindowLayout()
        {
            if(!windowCanvas || !replaceWindowLayout && !windowStateDirty && changedFaces.Count==0 ||
               Application.platform!=RuntimePlatform.Android)return;
            if(canvasPanel==null)canvasPanel=new AndroidJavaClass("io.github.unitycrown.CrownPanel");
            var payload=new WindowLayout{replace=replaceWindowLayout,width=windowWidth,height=windowHeight,editing=draft!=null,
                visible=Active.visible,touchEnabled=Active.touchEnabled,captureWorld=rightModes>0||rightLatch,
                opacity=Active.opacity,selectedId=selected,elements=new WindowFace[replaceWindowLayout?faces.Count:changedFaces.Count]};
            int i=0;
            if(replaceWindowLayout)foreach(var f in faces)payload.elements[i++]=DescribeFace(f);
            else foreach(var f in changedFaces)payload.elements[i++]=DescribeFace(f);
            using(var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using(var activity=player.GetStatic<AndroidJavaObject>("currentActivity"))
                canvasPanel.CallStatic("setTouchLayout",activity,JsonUtility.ToJson(payload));
            changedFaces.Clear();replaceWindowLayout=false;windowStateDirty=false;
        }
        void PumpWindowEvents()
        {
            while(windowEvents.Count>0){
                WindowEvent e=windowEvents.Dequeue();
                bool end=e.phase=='u' || e.phase=='c';
                if(ignoredWindowFingers.Contains(e.finger)){
                    if(end)ignoredWindowFingers.Remove(e.finger);
                    if(e.phase!='d')continue;
                    ignoredWindowFingers.Remove(e.finger);
                }
                Contact c;
                if(e.phase=='d'){
                    if(contacts.TryGetValue(e.finger,out c)){
                        End(c,c.last,true);contacts.Remove(e.finger);contactPool.Push(c);nativeFingerCount--;
                    }
                    if(quarantine){ignoredWindowFingers.Add(e.finger);continue;}
                    c=contactPool.Count>0?contactPool.Pop():new Contact();c.Reset(e.finger,e.point);
                    c.external=true;c.eventStart=c.eventTime=e.time;contacts.Add(e.finger,c);nativeFingerCount++;
                    Begin(c,e.point);
                }else if(contacts.TryGetValue(e.finger,out c)){
                    c.eventTime=e.time;
                    if(e.phase=='m')Move(c,e.point);
                    else {
                        // Android may batch the final coordinate only on UP.
                        if(e.phase=='u' && (e.point-c.last).sqrMagnitude>.01f)Move(c,e.point);
                        End(c,e.point,e.phase=='c');contacts.Remove(e.finger);contactPool.Push(c);nativeFingerCount--;
                    }
                    c.last=e.point;
                }
            }
        }
        void DropMissingUnityContacts()
        {
            if(contacts.Count==nativeFingerCount)return;
            disappearedFingers.Clear();
            foreach(var entry in contacts)if(!entry.Value.external)disappearedFingers.Add(entry.Key);
            foreach(int id in disappearedFingers){
                Contact c=contacts[id];End(c,c.last,true);contacts.Remove(id);contactPool.Push(c);
            }
        }
    }
}
