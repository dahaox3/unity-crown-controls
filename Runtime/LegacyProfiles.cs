// Unity Crown 593c94f. Read-only migration of CrownInput, CrownProfiles and CrownAppearance.
// CrownLayout.Valid should call LegacyProfiles.ValidAppearance in the standalone importer.
using System;
using System.Collections.Generic;
using UnityEngine;
using PlayerPrefs = UnityEngine.PlayerPrefs;

namespace UnityCrown
{
    internal static class LegacyProfiles
    {
        [Serializable] sealed class ProfileEntry
        {
            public int id;
            public string name;
        }
        [Serializable] sealed class ProfileIndex
        {
            public List<ProfileEntry> entries = new List<ProfileEntry>();
        }

        [Serializable] sealed class ExportedProfile
        {
            public int id;
            public string name;
            public CrownLayout layout;
        }

        [Serializable] sealed class ExportedProfiles
        {
            public int version = 1;
            public int active;
            public List<ExportedProfile> profiles = new List<ExportedProfile>();
        }

        // Use the original Configure arguments, in the original order. The final two
        // arguments affect defaults only and must never change the PlayerPrefs key.
        internal static string Export(string settingsId, KeyCode[] actions, bool horizontal,
            bool vertical, KeyCode[] combo0, KeyCode[] combo1, bool initiallyVisible, bool arrows)
        {
            if(string.IsNullOrEmpty(settingsId)) throw new ArgumentException("A settings identifier is required.","settingsId");
            if(actions==null) throw new ArgumentNullException("actions");
            var unique=new HashSet<KeyCode>();
            foreach(var k in actions)
                if(!CrownKeys.Codes.ContainsValue(k) || !unique.Add(k)) throw new ArgumentException("Invalid or duplicate action key.");
            combo0=combo0 ?? new[]{KeyCode.LeftShift,KeyCode.A};
            combo1=combo1 ?? new[]{KeyCode.LeftShift,KeyCode.D};
            foreach(var chord in new[]{combo0,combo1})
            {
                unique.Clear();
                if(chord.Length<1 || chord.Length>5) throw new ArgumentException("Use one to five chord inputs.");
                foreach(var k in chord)
                    if(!CrownKeys.Codes.ContainsValue(k) || !unique.Add(k)) throw new ArgumentException("Invalid or duplicate chord key.");
            }
            // Keep the original v1 preference name, including its old Mouse0/Mouse2 spellings.
            string id=settingsId+"."+horizontal+"."+vertical+"."+LegacyNames(actions)+"."+LegacyNames(combo0)+"."+LegacyNames(combo1);
            string preference = "UnityCrown.v1." + id + ".";
            var entries = ReadIndex(preference);
            int active = PlayerPrefs.GetInt(preference + "active", 0);
            if (!entries.Exists(e => e.id == active)) active = entries[0].id;
            var result = new ExportedProfiles { active = active };
            var reader = new Reader(preference, actions, horizontal, vertical, combo0, combo1,
                                    initiallyVisible, arrows);
            foreach (var entry in entries)
            {
                result.profiles.Add(new ExportedProfile {
                    id = entry.id, name = entry.name, layout = reader.LoadProfile(entry.id)
                });
            }
            return JsonUtility.ToJson(result, false);
        }

        static string LegacyNames(KeyCode[] keys)
        {
            return string.Join("-",Array.ConvertAll(keys,k=>k==KeyCode.Mouse0 || k==KeyCode.Mouse2 ? k.ToString() : CrownKeys.Name(k)));
        }

        static List<ProfileEntry> ReadIndex(string preference)
        {
            ProfileIndex profileIndex = null;
            string json = PlayerPrefs.GetString(preference + "profiles", "");
            if (json.Length > 0)
            {
                try { profileIndex = JsonUtility.FromJson<ProfileIndex>(json); }
                catch (ArgumentException) { profileIndex = null; }
            }
            if (profileIndex == null || profileIndex.entries == null) profileIndex = new ProfileIndex();
            var known = new HashSet<int>();
            profileIndex.entries.RemoveAll(e => e == null || e.id < 0 || !known.Add(e.id) || !ValidName(e.name));
            if (profileIndex.entries.Count == 0)
            {
                profileIndex.entries.Add(new ProfileEntry {id = 0, name = "双手布局"});
                profileIndex.entries.Add(new ProfileEntry {id = 1, name = "单手布局"});
            }
            return profileIndex.entries;
        }

        static bool ValidName(string name)
        {
            return !string.IsNullOrEmpty(name) && name.Trim().Length != 0 && name.Length <= 48 &&
                   !Array.Exists(name.ToCharArray(), char.IsControl);
        }

        static bool HexColor(string value)
        {
            return value != null && (value.Length == 6 || value.Length == 8) && Array.TrueForAll(value.ToCharArray(), Uri.IsHexDigit);
        }
        internal static bool ValidAppearance(CrownElement e)
        {
            return e.width >= 0 && e.width <= 8192 && e.height >= 0 && e.height <= 8192 &&
                   e.radius >= 0 && e.radius <= 100 && e.thickness >= 0 && e.thickness <= 40 &&
                   e.layer >= 0 && e.layer <= 100 && HexColor(e.normalColor) && HexColor(e.pressedColor) &&
                   HexColor(e.fillColor) && HexColor(e.textColor) && HexColor(e.pressedTextColor);
        }

        static bool ParseLayout(string json,out CrownLayout layout,out string error)
        {
            layout=null; error="Invalid layout";
            if(string.IsNullOrEmpty(json) || json.Length>262144) return false;
            try {
                var parsed=new CrownLayout {version=-1,opacity=-1,elements=null};
                JsonUtility.FromJsonOverwrite(json,parsed);
                if(!parsed.Valid(out error))return false;
                layout=parsed;return true;
            }
            catch(ArgumentException){return false;}
        }

        // An export has no shared state, even if several presets are migrated.
        sealed class Reader
        {
            readonly string preference;
            readonly KeyCode[] actions, firstChord, secondChord;
            readonly bool horizontal, vertical, initiallyVisible, arrows;

            internal Reader(string preference, KeyCode[] actions, bool horizontal, bool vertical,
                KeyCode[] combo0, KeyCode[] combo1, bool initiallyVisible, bool arrows)
            {
                this.preference = preference;
                this.actions = actions;
                this.horizontal = horizontal;
                this.vertical = vertical;
                this.firstChord = combo0;
                this.secondChord = combo1;
                this.initiallyVisible = initiallyVisible;
                this.arrows = arrows;
            }

            CrownLayout Defaults(int id)
            {
                var p=new CrownLayout { visible = initiallyVisible };
                if(horizontal || vertical) {
                    var s=CrownElement.New("stick","Stick");
                    if (arrows) s.bindings = new[] {"LeftArrow", "UpArrow", "RightArrow", "DownArrow"};
                    s.home=0; s.x=s.y=-1; s.horizontal=horizontal; s.vertical=vertical; p.elements.Add(s);
                }
                for(int i=0;i<actions.Length;i++) {
                    var k=actions[i]; string kind=k==KeyCode.Mouse1 ? "mouse" : id==1 && k==KeyCode.LeftShift ? "toggle" : "key";
                    var e=CrownElement.New(kind,"Key"+i); e.home=i+1; e.x=e.y=-1;
                    e.width=e.height=0;
                    e.pointerMode=k==KeyCode.Mouse1; e.bindings[0]=CrownKeys.Name(k); p.elements.Add(e);
                }
                for(int i=0;i<2;i++) {
                    var e=CrownElement.New("combo","Combo"+i); e.home=9+i; e.x=e.y=-1;
                    e.bindings=Array.ConvertAll(i==0 ? firstChord:secondChord,CrownKeys.Name); p.elements.Add(e);
                }
                return p;
            }
            internal CrownLayout LoadProfile(int id)
            {
                string path=preference+id+".";
                string json=PlayerPrefs.GetString(path+"layout","");
                CrownLayout p; string error;
                if(ParseLayout(json,out p,out error)) return p;
                p=Defaults(id);
                if(!PlayerPrefs.HasKey(path+"version"))return p;
                p.opacity=Mathf.Clamp(PlayerPrefs.GetInt(path+"opacity",68),25,95);
                p.visible=PlayerPrefs.GetInt(path+"visible",1)!=0;
                foreach(var e in p.elements)
                {
                    bool combo=e.type=="combo";
                    int i=combo ? actions.Length+1+(e.id=="Combo0"?0:1) : e.home;
                    string old=path+i+".";
                    e.x=PlayerPrefs.GetFloat(old+"x",-1); e.y=PlayerPrefs.GetFloat(old+"y",-1);
                    if(!(e.x>=0 && e.x<=1 && e.y>=0 && e.y<=1))e.x=e.y=-1;
                    e.size=Mathf.Clamp(PlayerPrefs.GetInt(old+"size",100),65,155);
                    if(combo) {
                        string[] chord;
                        if(CrownKeys.Chord(PlayerPrefs.GetString(path+"chord"+(e.id=="Combo0"?0:1),""),out chord))e.bindings=chord;
                    } else if(i>0) {
                        int n=Mathf.Clamp(PlayerPrefs.GetInt(old+"bind",i-1),0,actions.Length-1);
                        var key=actions[n]; e.bindings[0]=CrownKeys.Name(key);
                        e.type=key==KeyCode.Mouse1?"mouse":id==1 && key==KeyCode.LeftShift?"toggle":"key"; e.pointerMode=key==KeyCode.Mouse1;
                    }
                }
                return p;
            }
        }
    }
}
