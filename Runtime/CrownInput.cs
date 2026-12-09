using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace UnityCrown
{
    public sealed partial class TouchControls : MonoBehaviour
    {
        static readonly KeyCode[] DefaultActions={KeyCode.Space,KeyCode.Q,KeyCode.E,KeyCode.C,KeyCode.S,KeyCode.LeftShift,KeyCode.Escape,KeyCode.Mouse1};
        static KeyCode[] actions, firstChord, secondChord;
        static bool horizontal, vertical;
        static string presetId, preference;
        static TouchControls instance;
        readonly Dictionary<int,CrownLayout> profiles = new Dictionary<int,CrownLayout>();
        CrownLayout draft;
        CrownLayout Active { get { return draft ?? profiles[profile]; } }
        int profile;
        string selected="", pendingPlace="";
        readonly List<Face> faces=new List<Face>();
        readonly List<Face> performanceLabels = new List<Face>();
        float performanceSince;
        int performanceFrames;
        readonly HashSet<string> closedGroups=new HashSet<string>();
        readonly HashSet<string> hidden=new HashSet<string>();
        Rect safe;
        Image blocker;
        Font font;
        Sprite roundSprite;
        bool chinese;

        sealed class Face
        {
            internal CrownElement element;
            internal Image image, thumb;
            internal Text text;
            internal Text[] labels;
            internal Rect rect;
            internal KeyCode[][] outputs;
            internal Vector2 axis;
            internal bool latch;
            internal int fingers;
        }

        public static void Configure(string settingsId,KeyCode[] actions,bool horizontal,bool vertical,KeyCode[] combo0,KeyCode[] combo1)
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
            if(id==presetId) return;
            bool reinstall=instance!=null;
            if(reinstall) { instance.ReleaseAll(true); instance.gameObject.SetActive(false); Destroy(instance.gameObject); instance=null; }
            presetId=id; preference="UnityCrown.v1."+id+".";
            TouchControls.actions=(KeyCode[])actions.Clone();
            TouchControls.horizontal=horizontal; TouchControls.vertical=vertical;
            firstChord=(KeyCode[])combo0.Clone(); secondChord=(KeyCode[])combo1.Clone();
            if(reinstall) Install();
        }
        static string LegacyNames(KeyCode[] keys)
        {
            return string.Join("-",Array.ConvertAll(keys,k=>k==KeyCode.Mouse0 || k==KeyCode.Mouse2 ? k.ToString() : CrownKeys.Name(k)));
        }
        public static void Install()
        {
            if(instance!=null || Application.platform!=RuntimePlatform.Android) return;
            if(actions==null) Configure("default",DefaultActions,true,true,null,null);
            DontDestroyOnLoad(new GameObject("Touch controls",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster),typeof(TouchControls)));
        }
        void Awake()
        {
            instance=this;
            var canvas=GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=short.MaxValue;
            InitializeProfiles();
            font=LoadFont(out chinese); roundSprite=CreateRoundSprite();
            blocker=ImageChild("Input shield",transform,false,true); blocker.color=Color.clear; Stretch(blocker.rectTransform);
            var layer=new GameObject("Crown faces",typeof(RectTransform),typeof(CanvasGroup));
            layer.transform.SetParent(transform,false);Stretch((RectTransform)layer.transform);
            facesLayer=layer.GetComponent<CanvasGroup>();
            Rebuild();
            if(!string.IsNullOrEmpty(lastWindowMetrics))ApplyWindowMetrics(lastWindowMetrics);
        }
        static CrownLayout Defaults(int id)
        {
            var p=new CrownLayout();
            if(horizontal || vertical) {
                var s=CrownElement.New("stick","Stick"); s.home=0; s.x=s.y=-1; s.horizontal=horizontal; s.vertical=vertical; p.elements.Add(s);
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
        CrownLayout LoadProfile(int id)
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
        void Persist()
        {
            PlayerPrefs.SetString(preference+profile+".layout",JsonUtility.ToJson(profiles[profile]));
            PlayerPrefs.SetInt(preference+"active",profile); PlayerPrefs.Save();
        }
        void Rebuild()
        {
            changedFaces.Clear();replaceWindowLayout=true;
            foreach(var f in faces) { f.image.gameObject.SetActive(false); Destroy(f.image.gameObject); }
            faces.Clear();
            virtualAxisNames.Clear();
            performanceLabels.Clear();
            performanceSince = Time.realtimeSinceStartup;
            performanceFrames = 0;
            foreach(var e in Active.elements)
            {
                if(e.Analog) {virtualAxisNames.Add(e.axisX);virtualAxisNames.Add(e.axisY);}
                var go = new GameObject(e.id, typeof(RectTransform), typeof(CanvasRenderer), typeof(CrownControlGraphic));
                go.transform.SetParent(facesLayer.transform,false);
                var f=new Face{element=e,image=go.GetComponent<CrownControlGraphic>()};
                f.text=TextChild(f.image.transform);
                f.text.resizeTextForBestFit=true; f.text.resizeTextMinSize=5;
                string[] slots=e.type=="combo"? new[]{string.Join(",",e.bindings)}:e.bindings;
                f.outputs=Array.ConvertAll(slots,value=>Array.ConvertAll(value.Split(','),name=>CrownKeys.Codes[name]));
                if(e.Directional || e.type=="wheel")
                {
                    f.labels=new Text[e.bindings.Length];
                    for(int i=0;i<f.labels.Length;i++) {
                        var t=TextChild(f.image.transform); f.labels[i]=t; t.resizeTextForBestFit=true; t.resizeTextMinSize=5;
                        float angle=e.Directional ? Mathf.PI-i*Mathf.PI*.5f : Mathf.PI*.5f-i*2*Mathf.PI/f.labels.Length;
                        var center=new Vector2(.5f+.33f*Mathf.Cos(angle),.5f+.33f*Mathf.Sin(angle));
                        t.rectTransform.anchorMin=center-new Vector2(.16f,.11f); t.rectTransform.anchorMax=center+new Vector2(.16f,.11f);
                        t.text=e.Directional && ((i%2==0 && !e.horizontal)||(i%2==1 && !e.vertical)) ? "" :
                            e.Analog && !e.axisKeys ? new[]{"<","^",">","v"}[i] : e.bindings[i].Replace(",","+");
                    }
                    if(e.Directional && e.type!="dpad") { f.thumb=ImageChild("Stick thumb",f.image.transform,true,false); var rt=f.thumb.rectTransform; rt.anchorMin=rt.anchorMax=Vector2.one*.5f; }
                }
                faces.Add(f);
                if (e.type == "performance") performanceLabels.Add(f);
            }
            // List.Sort is unstable for equal layers. Existing order resolves ties, including hit testing.
            faces.Sort((a,b) => a.element.layer == b.element.layer
                ? Active.elements.IndexOf(a.element).CompareTo(Active.elements.IndexOf(b.element))
                : a.element.layer.CompareTo(b.element.layer));
            foreach (var face in faces) face.image.transform.SetAsLastSibling();
            if(Active.Find(selected)==null) selected=faces.Count>0?faces[0].element.id:"";
            Visibility(); Layout(true); Shield();
        }
        void Visibility()
        {
            replaceWindowLayout=true;
            hidden.Clear();
            foreach(var id in closedGroups) HideChildren(Active.Find(id));
            foreach(var f in faces)
            {
                f.image.raycastTarget = draft != null || (Active.touchEnabled && f.element.type != "performance");
                f.image.gameObject.SetActive(draft!=null || (Active.visible && !hidden.Contains(f.element.id)));
            }
        }
        void HideChildren(CrownElement group)
        {
            if(group==null)return;
            foreach(var id in group.members) if(hidden.Add(id)) HideChildren(Active.Find(id));
        }
        void LateUpdate()
        {
            FlushWindowLayout();
            if (performanceLabels.Count == 0 || !Active.visible || draft != null)
            {
                performanceFrames = 0;
                return;
            }
            float now = Time.realtimeSinceStartup;
            if (performanceFrames++ == 0) { performanceSince = now; return; }
            float interval = now-performanceSince;
            if (interval < .75f) return;
            float fps = (performanceFrames-1)/interval;
            string label = string.Format(CultureInfo.InvariantCulture,"{0:0} FPS · {1:0.0} ms",fps,1000f/fps);
            foreach (var face in performanceLabels){face.text.text=label;MarkFace(face);}
            performanceFrames=0;
        }
        void Layout(bool report)
        {
            safe=windowCanvas?windowSafe:Screen.safeArea;
            if(safe.width<1 || safe.height<1)safe=new Rect(0,0,Screen.width,Screen.height);
            foreach(var f in faces) Place(f);
            if(!report || Screen.width<=0 || Screen.height<=0)return;
            var output=new System.Text.StringBuilder("[UnityCrown] Touch layout (top-left normalized)");
            foreach(var f in faces) {
                var e=f.element; Rect r=f.rect;
                string name=e.id.StartsWith("Key",StringComparison.Ordinal)&&e.bindings.Length==1?e.bindings[0]:e.id;
                output.Append(" ").Append(name).Append("=").Append(Norm(r.center));
                if(e.id=="Stick" && e.horizontal) output.Append(" A=").Append(Norm(r.center-new Vector2(.30f*r.width,0))).Append(" D=").Append(Norm(r.center+new Vector2(.30f*r.width,0)));
            }
            Debug.Log(output+" profile="+profile+" visible="+Active.visible+" editing="+(draft!=null)+" cjk="+chinese);
        }
        string Norm(Vector2 p){return string.Format(CultureInfo.InvariantCulture,"{0:F4},{1:F4}",p.x/(windowCanvas?windowWidth:Screen.width),1f-p.y/(windowCanvas?windowHeight:Screen.height));}
        void Place(Face f)
        {
            var e=f.element;
            Rect bounds=ElementArea(e);
            float unit=Mathf.Min(bounds.height,bounds.width/1.5f),size=unit*(e.Directional?.16f:e.home==1?.166f:.128f)*e.size*.01f;
            Vector2 dims=e.Directional?new Vector2(size*(e.vertical?1.7f:2f),size*(e.vertical?1.7f:1f)):
                e.type=="trackpad"?new Vector2(size*2.8f,size*1.9f):Vector2.one*(e.type=="wheel"?size*2.4f:size);
            float sizeUnit=bounds.height/1080f;
            if(e.width>0) dims.x=e.width*sizeUnit;
            if(e.height>0) dims.y=e.height*sizeUnit;
            dims=Vector2.Min(dims,bounds.size*.92f);
            float margin=unit*.013f;
            Vector2 min=bounds.min+dims*.5f+Vector2.one*margin,max=bounds.max-dims*.5f-Vector2.one*margin;
            Vector2 point;
            if(e.x<0 && e.home>=0) {
                var locations=profile==0?Two:One;
                var o=e.home<locations.Length?locations[e.home]:new Vector2(-.14f-((e.home-9)%6)*.15f,.78f+((e.home-9)/6)*.14f);
                point=new Vector2((o.x<0?bounds.xMax:bounds.xMin)+o.x*unit,bounds.yMin+o.y*unit);
            } else point=new Vector2(Mathf.Lerp(min.x,max.x,e.x),Mathf.Lerp(min.y,max.y,e.y));
            point=Vector2.Min(max,Vector2.Max(min,point)); f.rect=new Rect(point-dims*.5f,dims);
            var rt=f.image.rectTransform;rt.anchorMin=rt.anchorMax=Vector2.zero;rt.pivot=Vector2.one*.5f;rt.sizeDelta=dims;rt.anchoredPosition=point;
            f.text.text=e.Directional || e.type=="wheel" ? e.label : e.Title;
            f.text.resizeTextMaxSize=Mathf.Max(11,Mathf.RoundToInt(size*.29f));f.text.fontSize=f.text.resizeTextMaxSize;
            if(f.labels!=null)foreach(var label in f.labels){label.fontSize=label.resizeTextMaxSize=Mathf.Max(11,Mathf.RoundToInt(size*.22f));}
            Paint(f);
        }
        void Paint(Face f)
        {
            MarkFace(f);
            var e=f.element;
            bool invisible=e.Invisible && draft==null && f.fingers==0;
            float alpha=invisible?0f:Active.opacity*.01f;
            bool active=f.fingers>0 || f.latch || (draft!=null && editArmed && selected==e.id);
            var shape=(CrownControlGraphic)f.image;
            shape.Apply(e, active, alpha, CanvasUnit, draft!=null, draft!=null && e.id==selected);
            var ink=ReadColor(active?e.pressedTextColor:e.textColor,Color.white); ink.a*=alpha;
            f.text.color=ink;
            if(f.labels!=null)foreach(var t in f.labels)t.color=f.text.color;
            if(f.thumb!=null){var r=f.thumb.rectTransform; r.sizeDelta=Vector2.one*f.rect.height*(e.vertical?.44f:.68f);
                r.anchoredPosition=Vector2.Scale(f.axis,(f.rect.size-r.sizeDelta)*.5f); var thumbInk=ReadColor(e.normalColor,Color.gray); thumbInk.a*=alpha*.75f; f.thumb.color=thumbInk;}
        }
        void PositionFace(Face f,Vector2 point)
        {
            if(draft!=null && draft.snap) point=SnapCenter(f,point);
            SetFacePosition(f,point);
        }
        void SetFacePosition(Face f,Vector2 point)
        {
            if(windowCanvas && !f.element.windowPosition){
                f.element.windowPosition=true;
                if(Mathf.Abs(playerArea.height-windowSafe.height)>.5f){
                    f.element.width=Mathf.Max(1,Mathf.RoundToInt(f.rect.width/CanvasUnit));
                    f.element.height=Mathf.Max(1,Mathf.RoundToInt(f.rect.height/CanvasUnit));
                }
            }
            var padding=f.rect.size*.5f+Vector2.one*(Mathf.Min(safe.height,safe.width/1.5f)*.013f);
            f.element.x=Mathf.InverseLerp(safe.xMin+padding.x,safe.xMax-padding.x,point.x);
            f.element.y=Mathf.InverseLerp(safe.yMin+padding.y,safe.yMax-padding.y,point.y);
            Place(f);
        }
        static Font LoadFont(out bool localized)
        {
            localized = false;
            string[] candidates = { "/system/fonts/NotoSansCJK-Regular.ttc",
                                    "/system/fonts/NotoSansCJKsc-Regular.otf",
                                    "/system/fonts/DroidSansFallback.ttf" };
            foreach (string path in candidates)
            {
                if (!File.Exists(path))
                    continue;
                var candidate = new Font(path);
                if (candidate.HasCharacter('空') && candidate.HasCharacter('格') &&
                    candidate.HasCharacter('右') && candidate.HasCharacter('键'))
                {
                    localized = true;
                    return candidate;
                }
                Destroy(candidate);
            }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static Sprite CreateRoundSprite()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = new Vector2(x + .5f - size * .5f, y + .5f - size * .5f).magnitude;
                    byte alpha = (byte)(Mathf.Clamp01(size * .5f - distance) * 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            texture.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100);
        }

        Image ImageChild(string name, Transform parent, bool rounded, bool raycast)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            obj.transform.SetParent(parent, false);
            var image = obj.GetComponent<Image>();
            image.raycastTarget = raycast;
            if (rounded)
                image.sprite = roundSprite;
            return image;
        }
        Text TextChild(Transform parent)
        {
            var obj = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            obj.transform.SetParent(parent, false);
            var label = obj.GetComponent<Text>();
            label.font = font;
            label.raycastTarget = false;
            label.alignment = TextAnchor.MiddleCenter;
            Stretch(label.rectTransform);
            return label;
        }
        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
        static readonly Vector2[] Two = { new Vector2(.25f, .24f),  new Vector2(-.24f, .20f),
                                          new Vector2(-.43f, .29f), new Vector2(-.15f, .40f),
                                          new Vector2(-.34f, .48f), new Vector2(.49f, .17f),
                                          new Vector2(.29f, .46f),  new Vector2(-.62f, .49f),
                                          new Vector2(-.62f, .17f), new Vector2(.14f, .61f),
                                          new Vector2(.45f, .61f) };
        static readonly Vector2[] One = { new Vector2(-.63f, .20f), new Vector2(-.19f, .18f),
                                          new Vector2(-.38f, .27f), new Vector2(-.12f, .37f),
                                          new Vector2(-.31f, .46f), new Vector2(-.43f, .12f),
                                          new Vector2(-.60f, .40f), new Vector2(-.57f, .59f),
                                          new Vector2(-.16f, .57f), new Vector2(-.78f, .46f),
                                          new Vector2(-.38f, .65f) };

    }
    public sealed class RoundPadHitArea : MonoBehaviour, ICanvasRaycastFilter
    {
        public bool IsRaycastLocationValid(Vector2 screen, Camera camera)
        {
            var rt = (RectTransform)transform;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, camera, out local))
                return false;
            Rect r = rt.rect;
            Vector2 d = local - r.center;
            return d.x * d.x / (.25f * r.width * r.width) + d.y * d.y / (.25f * r.height * r.height) <= 1;
        }
    }
}
