using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityCrown
{
    [Serializable]
    internal sealed class CrownElement
    {
        public string id, type, label = "";
        public float x = .5f, y = .5f;
        public int size = 100, home = -1;
        public int width, height, radius, thickness = 5, layer = 50;
        public string normalColor = "888888F0", pressedColor = "FF6B9DFF", fillColor = "FFFFFF00";
        public string textColor = "FFFFFFFF", pressedTextColor = "FFFFFFFF";
        public bool horizontal = true, vertical = true, pointerMode;
        public bool windowPosition;
        public string axisX="Horizontal", axisY="Vertical";
        public bool axisKeys=true;
        public string[] bindings, members = new string[0];

        internal bool Directional { get { return type == "stick" || type=="digitalStick" || type == "dpad" || type == "invisibleStick" || type == "invisibleDpad"; } }
        internal bool Invisible { get { return type == "invisibleStick" || type == "invisibleDpad"; } }
        internal bool Analog { get { return type == "stick" || type == "invisibleStick"; } }
        internal bool Unbound { get { return type=="keyboard" || type=="ime" || type=="performance" || type=="group"; } }
        internal static bool ValidAxis(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && value.Length<=48 && value.IndexOf(',')<0 &&
                   !Array.Exists(value.ToCharArray(),char.IsControl);
        }
        internal string Title { get { return !string.IsNullOrEmpty(label) ? label : type == "combo" ? string.Join("+",bindings) :
            Directional ? (horizontal && vertical ? "Stick" : horizontal ? "A/D" : "W/S") :
            type=="keyboard"?"Keyboard":type=="ime"?"IME":type == "performance" ? "FPS" : type == "group" ? "Group" : type == "wheel" ? "Wheel" : type == "trackpad" ? "Trackpad" : bindings[0]; } }

        internal static readonly string[] Types = { "key","toggle","combo","stick","digitalStick","dpad","mouse","trackpad","move","group","wheel","invisibleStick","invisibleDpad","performance","keyboard","ime" };
        internal static CrownElement New(string kind, string identifier)
        {
            if (Array.IndexOf(Types,kind)<0) return null;
            var e = new CrownElement { type = kind, id = identifier };
            if (e.Directional) e.bindings = new[] {"A","W","D","S"};
            else if (kind == "wheel") e.bindings = new[] {"Alpha1","Alpha2","Alpha3","Alpha4","Alpha5","Alpha6","Alpha7","Alpha8"};
            else if (kind == "combo") e.bindings = new[] {"Shift","A"};
            else if (kind == "performance") {
                e.bindings=new string[0]; e.width=300; e.height=64; e.radius=32; e.thickness=0; e.fillColor="191B26D0";
            }
            else if (e.Unbound) e.bindings = new string[0];
            else e.bindings = new[] {kind == "mouse" || kind == "trackpad" || kind == "move" ? "LMB" : "Space"};
            if(kind=="key"){e.bindings[0]="A";e.width=e.height=100;}
            return e;
        }
        internal CrownElement Copy()
        {
            var e = (CrownElement)MemberwiseClone();
            e.bindings = (string[])bindings.Clone();
            e.members = (string[])members.Clone();
            return e;
        }
    }

    internal static class CrownKeys
    {
        internal const KeyCode WheelUp=(KeyCode)2000,WheelDown=(KeyCode)2001,WheelLeft=(KeyCode)2002,WheelRight=(KeyCode)2003;
        internal static readonly Dictionary<string,KeyCode> Codes = new Dictionary<string,KeyCode>(StringComparer.OrdinalIgnoreCase);
        internal static readonly string[] Names;
        static CrownKeys()
        {
            var names = new List<string>();
            var seen = new HashSet<KeyCode>();
            foreach (string enumName in Enum.GetNames(typeof(KeyCode)))
            {
                var key = (KeyCode)Enum.Parse(typeof(KeyCode),enumName);
                if (key == KeyCode.None) continue;
                string n = Name(key);
                Codes[enumName] = Codes[n] = key;
                if (seen.Add(key)) names.Add(n);
            }
            foreach(var key in new[]{WheelUp,WheelDown,WheelLeft,WheelRight}){string n=Name(key);Codes[n]=key;names.Add(n);}
            Names = names.ToArray();
        }
        internal static string Name(KeyCode key)
        {
            switch(key) {
                case WheelUp:return "ScrollUp";
                case WheelDown:return "ScrollDown";
                case WheelLeft:return "ScrollLeft";
                case WheelRight:return "ScrollRight";
                case KeyCode.Mouse0: return "LMB";
                case KeyCode.Mouse1: return "RMB";
                case KeyCode.Mouse2: return "MMB";
                case KeyCode.LeftShift: return "Shift";
                case KeyCode.Escape: return "Esc";
                default: return key.ToString();
            }
        }
        internal static bool Parse(string text, out string canonical)
        {
            KeyCode code;
            bool ok = Codes.TryGetValue((text ?? "").Trim(),out code);
            canonical = ok ? Name(code) : "";
            return ok;
        }
        internal static bool Chord(string input, out string[] values)
        {
            values = (input ?? "").Split(',');
            if (values.Length < 1 || values.Length > 5) return false;
            var seen = new HashSet<string>();
            for (int i=0; i<values.Length; i++)
                if (!Parse(values[i],out values[i]) || !seen.Add(values[i])) return false;
            return true;
        }
    }

    [Serializable]
    internal sealed class CrownLayout
    {
        public int version = 2, opacity = 68;
        public bool visible = true;
        public bool touchEnabled = true, vibration, longPressMove = true, snap = true;
        public int gridWidth = 1;
        public List<CrownElement> elements = new List<CrownElement>();
        internal CrownLayout Copy()
        {
            var p = (CrownLayout)MemberwiseClone();
            p.elements = new List<CrownElement>();
            foreach (var e in elements) p.elements.Add(e.Copy());
            return p;
        }
        internal CrownElement Find(string id) { return elements.Find(e => e.id == id); }
        internal bool Reaches(string from,string to,HashSet<string> visited)
        {
            if (from == to) return true;
            var e = Find(from);
            if (e == null || e.type != "group" || !visited.Add(from)) return false;
            foreach (var child in e.members) if (Reaches(child,to,visited)) return true;
            return false;
        }
        internal bool Valid(out string error)
        {
            error = "Invalid layout";
            if (version!=2 || elements==null || elements.Count>256 || opacity<25 || opacity>100 || gridWidth<1 || gridWidth>100) return false;
            var ids=new HashSet<string>();
            foreach(var e in elements)
            {
                if (e==null || !TouchControls.ValidAppearance(e) || string.IsNullOrEmpty(e.id) || e.id.Length>64 || !ids.Add(e.id) ||
                    e.id.IndexOfAny(new[]{',',':'})>=0 || Array.IndexOf(CrownElement.Types,e.type)<0 ||
                    e.label==null || e.label.Length>16 || e.size<30 || e.size>300 ||
                    float.IsNaN(e.x) || float.IsNaN(e.y) || e.x < -1 || e.y < -1 || e.x>1 || e.y>1 ||
                    (e.x<0)!=(e.y<0) || e.home < -1 || e.home > 1024 || e.bindings==null || e.members==null) return false;
                int n=e.bindings.Length;
                if(e.Analog){
                    if(string.IsNullOrEmpty(e.axisX) && string.IsNullOrEmpty(e.axisY)){
                        e.axisX="Horizontal";e.axisY="Vertical";e.axisKeys=true;
                    }
                    if(!CrownElement.ValidAxis(e.axisX) || !CrownElement.ValidAxis(e.axisY) || e.axisX==e.axisY)return false;
                }
                if(e.Unbound ? n!=0 : e.type=="combo" ? n<1 || n>5 :
                    e.type=="wheel" ? n<2 || n>16 : e.Directional ? n!=4 : n!=1) return false;
                if(e.type=="combo")
                {
                    string[] chord;
                    if (!CrownKeys.Chord(string.Join(",",e.bindings),out chord)) return false;
                    e.bindings=chord;
                }
                else for(int i=0;i<n;i++)
                {
                    if(e.type=="wheel")
                    {
                        string[] chord;
                        if(!CrownKeys.Chord(e.bindings[i],out chord)) return false;
                        e.bindings[i]=string.Join(",",chord);
                    }
                    else if(!CrownKeys.Parse(e.bindings[i],out e.bindings[i])) return false;
                }
            }
            foreach(var e in elements)
            {
                if(e.members.Length>elements.Count || (e.type!="group" && e.members.Length!=0)) return false;
                var children=new HashSet<string>();
                foreach(string member in e.members)
                    if(!ids.Contains(member) || !children.Add(member) || Reaches(member,e.id,new HashSet<string>())) return false;
            }
            error=""; return true;
        }
    }
}
