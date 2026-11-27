using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace UnityCrown
{
    public sealed class TouchControls : MonoBehaviour
    {
        const int World = -1, Secondary = -2, Ignore = -3;
        static readonly KeyCode[] Defaults = { KeyCode.Space,  KeyCode.Q,     KeyCode.E,
                                               KeyCode.C,      KeyCode.S,     KeyCode.LeftShift,
                                               KeyCode.Escape, KeyCode.Mouse1 };
        static KeyCode[] Codes;
        static string[] BindingNames, ChordNames;
        static Dictionary<KeyCode, int> keyIndices;
        static int[] defaultChord0, defaultChord1;
        static bool horizontalEnabled, verticalEnabled;
        static string Prefix, configId;
        static int A, D, W, S;
        static int Count
        {
            get {
                return Codes.Length + 3;
            }
        }
        static int Combo0
        {
            get {
                return Codes.Length + 1;
            }
        }
        static int Right
        {
            get {
                return Array.IndexOf(Codes, KeyCode.Mouse1);
            }
        }
        static int Shift
        {
            get {
                return Array.IndexOf(Codes, KeyCode.LeftShift);
            }
        }
        static string SlotName(int i)
        {
            return i == 0 ? "Stick" : i < Combo0 ? BindingNames[i - 1] : "Combo" + (i - Combo0);
        }
        static string KeyName(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.Mouse1:
                    return "RMB";
                case KeyCode.LeftShift:
                    return "Shift";
                case KeyCode.Escape:
                    return "Esc";
                default:
                    return k.ToString();
            }
        }

        public static void Configure(string settingsId, KeyCode[] actions, bool horizontal, bool vertical,
                                     KeyCode[] combo0, KeyCode[] combo1)
        {
            if (string.IsNullOrEmpty(settingsId))
                throw new ArgumentException("A settings identifier is required.", "settingsId");
            if (actions == null)
                throw new ArgumentNullException("actions");
            var unique = new HashSet<KeyCode>();
            foreach (var k in actions)
                if (k == KeyCode.None || !unique.Add(k))
                    throw new ArgumentException("Action keys must be distinct and nonempty.");
            combo0 = combo0 ?? new[] { KeyCode.LeftShift, KeyCode.A };
            combo1 = combo1 ?? new[] { KeyCode.LeftShift, KeyCode.D };
            foreach (var chord in new[] { combo0, combo1 })
            {
                if (chord.Length < 1 || chord.Length > 5)
                    throw new ArgumentException("A chord has one to five keyboard keys.");
                unique.Clear();
                foreach (var key in chord)
                    if (key == KeyCode.None || key == KeyCode.Mouse1 || !unique.Add(key))
                        throw new ArgumentException("A chord requires distinct keyboard keys.");
            }
            string layoutId = settingsId + "." + horizontal + "." + vertical + "." +
                              string.Join("-", Array.ConvertAll(actions, KeyName)) + "." +
                              string.Join("-", Array.ConvertAll(combo0, KeyName)) + "." +
                              string.Join("-", Array.ConvertAll(combo1, KeyName));
            if (layoutId == configId)
                return;
            bool installed = instance != null;
            if (installed)
            {
                instance.ReleaseAll(true);
                instance.gameObject.SetActive(false);
                Destroy(instance.gameObject);
                instance = null;
            }
            configId = layoutId;
            Prefix = "UnityCrown.v1." + layoutId + ".";
            horizontalEnabled = horizontal;
            verticalEnabled = vertical;
            Codes = (KeyCode[])actions.Clone();
            BindingNames = Array.ConvertAll(Codes, KeyName);
            var union
            = new List<KeyCode>(Codes);
            if (horizontal)
            {
                if (!union.Contains(KeyCode.A)) union.Add(KeyCode.A);
                if (!union.Contains(KeyCode.D)) union.Add(KeyCode.D);
            }
            if (vertical)
            {
                if (!union.Contains(KeyCode.W)) union.Add(KeyCode.W);
                if (!union.Contains(KeyCode.S)) union.Add(KeyCode.S);
            }
            foreach (var chord in new[] { combo0, combo1 })
                foreach (var key in chord)
                    if (!union.Contains(key)) union.Add(key);
            keyIndices = new Dictionary<KeyCode, int>();
            for (int i = 0; i < union.Count; i++)
                keyIndices.Add(union[i], i);
            ChordNames = Array.ConvertAll(union.ToArray(), KeyName);
            A = Index(KeyCode.A);
            D = Index(KeyCode.D);
            W = Index(KeyCode.W);
            S = Index(KeyCode.S);
            defaultChord0 = Array.ConvertAll(combo0, Index);
            defaultChord1 = Array.ConvertAll(combo1, Index);
            if (installed)
                Install();
        }

        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        static TouchControls instance;

        // Positions are center points normalized inside the movable region, excluding the
        // control's radius on each side. Resizing or rotating cannot strand it outside.
        sealed class Profile
        {
            public bool visible = true;
            public int opacity = 68;
            public readonly Vector2[] anchors = new Vector2[Count];
            public readonly int[] scales = new int[Count];
            public readonly int[] binds = new int[Count];
            public readonly int[][] chords = { (int[])defaultChord0.Clone(), (int[])defaultChord1.Clone() };

            public Profile()
            {
                for (int i = 0; i < Count; i++)
                {
                    anchors[i] = new Vector2(-1, -1);
                    scales[i] = 100;
                    binds[i] = i - 1;
                }
            }
            public Profile Copy()
            {
                var copy = new Profile { visible = visible, opacity = opacity };
                Array.Copy(anchors, copy.anchors, Count);
                Array.Copy(scales, copy.scales, Count);
                Array.Copy(binds, copy.binds, Count);
                for (int i = 0; i < 2; i++)
                    copy.chords[i] = (int[])chords[i].Clone();
                return copy;
            }
        }

        sealed class Face
        {
            public Image image;
            public Text text;
            public Rect rect;
        }

        sealed class Contact
        {
            public int target;
            public Vector2 start, offset;
            public float time;
            public bool used;
        }

        readonly Face[] faces = new Face[Count];
        readonly Dictionary<int, Contact> contacts = new Dictionary<int, Contact>(12);
        readonly Stack<Contact> pool = new Stack<Contact>(12);
        // Buttons, chords and stick directions share key reference counts.
        readonly int[] holds = new int[ChordNames.Length];
        readonly int[] chordHolds = new int[2];
        readonly bool[] down = new bool[ChordNames.Length], up = new bool[ChordNames.Length];
        readonly bool[] reportedDown = new bool[ChordNames.Length], reportedUp = new bool[ChordNames.Length];
        readonly bool[] pendingRelease = new bool[ChordNames.Length];
        readonly bool[] reportedChordDown = new bool[2], reportedChordUp = new bool[2];
        bool hasPendingRelease;
        readonly Profile[] profiles = new Profile[2];
        Profile edit;
        int profile, selected = 1, frame = -1, stickId = -1, editId = -1;
        int leftId = -1, rightId = -1, rightHolds;
        int stickDirection, verticalDirection;
        float axis, verticalAxis;
        bool rightLatch, rightReported, leftDown, rightDown, hadTouches, hasPosition, quarantine;
        bool dirtyEdges;
        bool heldShiftLatch;
        Vector2 position;
        Rect safe, reportedArea;
        Image blocker, cap;
        Text stickLeft, stickRight, stickUp, stickDown;
        Font font;
        bool chinese;
        Sprite roundSprite;
        Profile Active
        {
            get {
                return edit ?? profiles[profile];
            }
        }

        public static void Install()
        {
            if (instance != null || Application.platform != RuntimePlatform.Android)
                return;
            if (Codes == null)
                Configure("default", Defaults, true, true, null, null);
            DontDestroyOnLoad(new GameObject("Touch controls", typeof(RectTransform), typeof(Canvas),
                                             typeof(GraphicRaycaster), typeof(TouchControls)));
        }

        void Awake()
        {
            instance = this;
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            profiles[0] = ReadProfile(0);
            profiles[1] = ReadProfile(1);
            profile = Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "active", 0), 0, 1);
            font = LoadFont(out chinese);
            roundSprite = CreateRoundSprite();
            blocker = ImageChild("Input shield", transform, false, true);
            blocker.color = Color.clear;
            Stretch(blocker.rectTransform);
            for (int i = 0; i < Count; i++)
            {
                var face = new Face();
                face.image = ImageChild(SlotName(i), transform, true, true);
                face.image.gameObject.AddComponent<RoundPadHitArea>();
                face.text = TextChild(face.image.transform);
                faces[i] = face;
            }
            Transform stick = faces[0].image.transform;
            stickLeft = TextChild(stick);
            stickRight = TextChild(stick);
            stickLeft.text = horizontalEnabled ? "A" : "";
            stickRight.text = horizontalEnabled ? "D" : "";
            SetAnchor(stickLeft.rectTransform, .18f);
            SetAnchor(stickRight.rectTransform, .82f);
            stickUp = TextChild(stick);
            stickDown = TextChild(stick);
            stickUp.text = verticalEnabled ? "W" : "";
            stickDown.text = verticalEnabled ? "S" : "";
            stickUp.rectTransform.anchorMin = new Vector2(.35f, .68f);
            stickUp.rectTransform.anchorMax = new Vector2(.65f, 1f);
            stickDown.rectTransform.anchorMin = new Vector2(.35f, 0f);
            stickDown.rectTransform.anchorMax = new Vector2(.65f, .32f);
            cap = ImageChild("Stick thumb", stick, true, false);
            Layout(true);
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
        static void SetAnchor(RectTransform rt, float x)
        {
            rt.anchorMin = new Vector2(x - .12f, 0);
            rt.anchorMax = new Vector2(x + .12f, 1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        Profile ReadProfile(int id)
        {
            var data = new Profile();
            string p = Prefix + id + ".";
            if (!PlayerPrefs.HasKey(p + "version"))
                return data;
            data.visible = PlayerPrefs.GetInt(p + "visible", 1) != 0;
            data.opacity = Mathf.Clamp(PlayerPrefs.GetInt(p + "opacity", 68), 25, 95);
            var seen = new HashSet<int>();
            for (int i = 0; i < Count; i++)
            {
                string key = p + i + ".";
                float x = PlayerPrefs.GetFloat(key + "x", -1), y = PlayerPrefs.GetFloat(key + "y", -1);
                if (x >= 0 && x <= 1 && y >= 0 && y <= 1)
                    data.anchors[i] = new Vector2(x, y);
                data.scales[i] = Mathf.Clamp(PlayerPrefs.GetInt(key + "size", 100), 65, 155);
                if (IsAction(i))
                {
                    int binding = Mathf.Clamp(PlayerPrefs.GetInt(key + "bind", i - 1), 0, Codes.Length - 1);
                    data.binds[i] = binding;
                    seen.Add(binding);
                }
            }
            if (seen.Count != Codes.Length)
                for (int i = 1; i <= Codes.Length; i++)
                    data.binds[i] = i - 1;
            for (int i = 0; i < 2; i++)
            {
                int[] keys;
                if (TryChord(PlayerPrefs.GetString(p + "chord" + i, ""), out keys))
                    data.chords[i] = keys;
            }
            return data;
        }
        void SaveProfile()
        {
            var data = profiles[profile];
            string p = Prefix + profile + ".";
            PlayerPrefs.SetInt(Prefix + "active", profile);
            PlayerPrefs.SetInt(p + "version", 1);
            PlayerPrefs.SetInt(p + "visible", data.visible ? 1 : 0);
            PlayerPrefs.SetInt(p + "opacity", data.opacity);
            for (int i = 0; i < Count; i++)
            {
                string key = p + i + ".";
                PlayerPrefs.SetFloat(key + "x", data.anchors[i].x);
                PlayerPrefs.SetFloat(key + "y", data.anchors[i].y);
                PlayerPrefs.SetInt(key + "size", data.scales[i]);
                if (IsAction(i))
                    PlayerPrefs.SetInt(key + "bind", data.binds[i]);
            }
            for (int i = 0; i < 2; i++)
                PlayerPrefs.SetString(p + "chord" + i, ChordName(data.chords[i], ","));
            PlayerPrefs.Save();
        }

        void Layout(bool report)
        {
            safe = Screen.safeArea;
            if (safe.width < 1 || safe.height < 1)
                safe = new Rect(0, 0, Screen.width, Screen.height);
            for (int i = 0; i < Count; i++)
                Place(i);
            UpdateStick();
            Shield();
            if ((report || reportedArea != safe) && Screen.width > 0 && Screen.height > 0)
            {
                reportedArea = safe;
                Rect s = faces[0].rect;
                // Targets inside the stick travel for the two digital directions.
                string str = "[UnityCrown] Touch layout (top-left normalized) Stick=" + Norm(s.center) +
                             " A=" + Norm(new Vector2(s.xMin + s.width * .2f, s.center.y)) +
                             " D=" + Norm(new Vector2(s.xMax - s.width * .2f, s.center.y));
                for (int i = 1; i < Count; i++)
                    str += " " + (IsAction(i) ? BindingNames[Active.binds[i]] : SlotName(i)) + "=" +
                           Norm(faces[i].rect.center);
                Debug.Log(str + " profile=" + profile + " visible=" + Active.visible +
                          " editing=" + (edit != null) + " cjk=" + chinese);
            }
        }
        string Norm(Vector2 point)
        {
            return string.Format(Invariant, "{0:F4},{1:F4}", point.x / Screen.width,
                                 1f - point.y / Screen.height);
        }

        // Offsets are fractions of the usable height, anchored on the player's
        // corresponding side. This keeps thumb reach stable on ultrawide screens.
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

        void Place(int i)
        {
            var cfg = Active;
            var face = faces[i];
            bool stick = i == 0;
            float unit = Mathf.Min(safe.height, safe.width / 1.5f);
            float size = unit * (stick ? .16f : i == 1 ? .166f : .128f) * cfg.scales[i] * .01f;
            Vector2 dims = stick && verticalEnabled ? new Vector2(size * 1.7f, size * 1.7f)
                                                    : new Vector2(stick ? size * 2.0f : size, size);
            float margin = unit * .013f;
            Vector2 min = safe.min + dims * .5f + Vector2.one * margin,
                    max = safe.max - dims * .5f - Vector2.one * margin;
            Vector2 anchor = cfg.anchors[i], point;
            if (anchor.x < 0)
            {
                var locations = profile == 0 ? Two : One;
                int index = IsCombo(i) ? 9 + i - Combo0 : i;
                Vector2 offset = index < 9 || IsCombo(i)
                                     ? locations[index]
                                     : new Vector2(-.14f - ((i - 9) % 6) * .15f, .78f + ((i - 9) / 6) * .14f);
                point = new Vector2((offset.x < 0 ? safe.xMax : safe.xMin) + offset.x * unit,
                                    safe.yMin + offset.y * unit);
            }
            else
                point = new Vector2(Mathf.Lerp(min.x, max.x, anchor.x), Mathf.Lerp(min.y, max.y, anchor.y));
            point = new Vector2(Mathf.Clamp(point.x, min.x, max.x), Mathf.Clamp(point.y, min.y, max.y));
            face.rect = new Rect(point - dims * .5f, dims);
            var rt = face.image.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = Vector2.one * .5f;
            rt.sizeDelta = dims;
            rt.anchoredPosition = point;
            face.image.gameObject.SetActive((cfg.visible || edit != null) &&
                                            (!stick || horizontalEnabled || verticalEnabled));
            face.text.text = stick         ? ""
                             : IsAction(i) ? Caption(cfg.binds[i])
                                           : ChordName(cfg.chords[i - Combo0], "+");
            face.text.fontSize = Mathf.Max(11, Mathf.RoundToInt(size * (stick ? .24f : .29f)));
            face.text.resizeTextForBestFit = IsCombo(i);
            face.text.resizeTextMinSize = 6;
            face.text.resizeTextMaxSize = face.text.fontSize;
            if (stick)
            {
                stickLeft.fontSize = stickRight.fontSize = stickUp.fontSize = stickDown.fontSize =
                    Mathf.Max(11, Mathf.RoundToInt(size * .22f));
            }
            Tint(i);
        }

        string Caption(int binding)
        {
            if (!chinese)
                return BindingNames[binding];
            if (Codes[binding] == KeyCode.Space)
                return "空格";
            if (Codes[binding] == KeyCode.Mouse1)
                return "右键";
            return BindingNames[binding];
        }
        static bool IsAction(int i)
        {
            return i > 0 && i < Combo0;
        }
        static bool IsCombo(int i)
        {
            return i >= Combo0 && i < Count;
        }
        static string ChordName(int[] keys, string separator)
        {
            return string.Join(separator, Array.ConvertAll(keys, k => ChordNames[k]));
        }
        static bool TryChord(string list, out int[] keys)
        {
            keys = null;
            string[] tokens = list.Split(',');
            if (tokens.Length > 5)
                return false;
            var result = new int[tokens.Length];
            var seen = new HashSet<int>();
            for (int i = 0; i < tokens.Length; i++)
            {
                int k = Array.IndexOf(ChordNames, tokens[i]);
                if (k < 0 || k == Right || !seen.Add(k))
                    return false;
                result[i] = k;
            }
            keys = result;
            return true;
        }
        void Tint(int i)
        {
            int b = IsAction(i) ? Active.binds[i] : -1;
            bool active = i == 0       ? stickId != -1
                          : IsCombo(i) ? chordHolds[i - Combo0] > 0
                          : b == Right ? rightLatch || rightHolds > 0
                                       : holds[b] > 0;
            float alpha = Active.opacity * .01f;
            Color tint = edit != null && i == selected ? new Color(.05f, .6f, .71f, Mathf.Max(.8f, alpha))
                         : active ? new Color(.12f, .52f, .60f, Mathf.Min(1, alpha + .2f))
                                  : new Color(.09f, .15f, .20f, alpha);
            faces[i].image.color = tint;
            faces[i].text.color = new Color(.95f, .98f, 1f, Mathf.Min(1f, alpha + .19f));
        }
        void Shield()
        {
            blocker.gameObject.SetActive(edit != null || quarantine || rightLatch || rightHolds > 0);
        }
        void UpdateStick()
        {
            var size = faces[0].rect.size;
            var rt = cap.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.one * .5f;
            rt.sizeDelta = Vector2.one * size.y * (verticalEnabled ? .44f : .68f);
            rt.anchoredPosition = new Vector2(axis * (size.x - rt.sizeDelta.x) * .5f,
                                              verticalAxis * (size.y - rt.sizeDelta.y) * .5f);
            cap.color = stickId != -1 ? new Color(.43f, .95f, .85f, .90f)
                                      : new Color(.67f, .83f, .89f, Active.opacity * .007f);
        }
        int Hit(Vector2 point)
        {
            int best = -1;
            float distance = float.MaxValue;
            if (!Active.visible && edit == null)
                return best;
            for (int i = 0; i < Count; i++)
            {
                Rect r = faces[i].rect;
                Vector2 d = point - r.center;
                float norm =
                    d.x * d.x / (r.width * r.width * .25f) + d.y * d.y / (r.height * r.height * .25f);
                if ((i != 0 || horizontalEnabled || verticalEnabled) && norm <= 1 && norm < distance)
                {
                    distance = norm;
                    best = i;
                }
            }
            return best;
        }
        void Drag(int i, Vector2 center)
        {
            Rect r = faces[i].rect;
            float margin = Mathf.Min(safe.height, safe.width / 1.5f) * .013f;
            Vector2 min = safe.min + r.size * .5f + Vector2.one * margin,
                    max = safe.max - r.size * .5f - Vector2.one * margin;
            edit.anchors[i] = new Vector2(Mathf.InverseLerp(min.x, max.x, center.x),
                                          Mathf.InverseLerp(min.y, max.y, center.y));
            Place(i);
            if (i == 0)
                UpdateStick();
        }

        void SetKey(int i, bool value)
        {
            if (value)
            {
                if (holds[i]++ != 0)
                    return;
                down[i] = true;
                if (!reportedDown[i])
                {
                    reportedDown[i] = true;
                    ReportKey(i, true);
                }
            }
            else
            {
                if (holds[i] == 0 || --holds[i] != 0)
                    return;
                up[i] = true;
                if (!reportedUp[i])
                {
                    reportedUp[i] = true;
                    ReportKey(i, false);
                }
            }
            dirtyEdges = true;
        }
        void ReportKey(int i, bool value)
        {
            Debug.Log("[UnityCrown] Touch key " + (value ? "down " : "up ") + ChordNames[i]);
        }
        void SetDirection(ref int previous, float value, int negative, int positive)
        {
            int next = value < -.08f ? -1 : value > .08f ? 1 : 0;
            if (previous == next)
                return;
            if (previous != 0)
                SetKey(previous < 0 ? negative : positive, false);
            if (next != 0)
                SetKey(next < 0 ? negative : positive, true);
            previous = next;
        }
        void Stick(float x, float y)
        {
            if (Mathf.Abs(axis - x) < .0001f && Mathf.Abs(verticalAxis - y) < .0001f)
                return;
            axis = x;
            verticalAxis = y;
            SetDirection(ref stickDirection, x, A, D);
            SetDirection(ref verticalDirection, y, S, W);
            UpdateStick();
        }
        static float OutsideDeadzone(float delta)
        {
            const float dead = .18f;
            delta = Mathf.Clamp(delta, -1, 1);
            return Mathf.Abs(delta) <= dead ? 0 : Mathf.Sign(delta) * (Mathf.Abs(delta) - dead) / (1f - dead);
        }
        void MoveStick(Vector2 point)
        {
            Rect r = faces[0].rect;
            Stick(horizontalEnabled ? OutsideDeadzone((point.x - r.center.x) / (r.width * .40f)) : 0,
                  verticalEnabled ? OutsideDeadzone((point.y - r.center.y) / (r.height * .40f)) : 0);
        }

        void Begin(Touch t, Contact c)
        {
            c.start = t.position;
            c.time = Time.unscaledTime;
            c.used = false;
            int target = Hit(t.position);
            c.target = target;
            if (edit != null)
            {
                if (target >= 0 && editId < 0)
                {
                    editId = t.fingerId;
                    selected = target;
                    c.offset = faces[target].rect.center - t.position;
                    Layout(false);
                    Debug.Log("[UnityCrown] Touch edit selected=" + SlotName(target));
                }
                else
                    c.target = Ignore;
                return;
            }
            if (target == 0)
            {
                if (stickId != -1)
                {
                    c.target = Ignore;
                    return;
                }
                stickId = t.fingerId;
                MoveStick(t.position);
                UpdateStick();
                Tint(0);
                return;
            }
            if (IsCombo(target))
            {
                int slot = target - Combo0;
                chordHolds[slot]++;
                if (!reportedChordDown[slot])
                {
                    reportedChordDown[slot] = true;
                    Debug.Log("[UnityCrown] Chord " + slot + " down " + ChordName(Active.chords[slot], ","));
                }
                foreach (int k in Active.chords[slot])
                    SetKey(k, true);
                Tint(target);
                return;
            }
            if (IsAction(target))
            {
                int b = Active.binds[target];
                if (b == Right)
                {
                    rightHolds++;
                    Shield();
                }
                else if (b == Shift && profile == 1)
                {
                    heldShiftLatch = !heldShiftLatch;
                    SetKey(b, heldShiftLatch);
                }
                else
                    SetKey(b, true);
                Tint(target);
                return;
            }
            if (rightHolds > 0 || rightLatch)
            {
                if (rightId >= 0)
                {
                    c.target = Ignore;
                    return;
                }
                foreach (var pair in contacts)
                    if (IsAction(pair.Value.target) && Active.binds[pair.Value.target] == Right)
                        pair.Value.used = true;
                c.target = Secondary;
                RightPointer(t.fingerId, t.position);
            }
            else if (leftId < 0)
            {
                c.target = World;
                leftId = t.fingerId;
                leftDown = true;
                Position(t.position);
            }
            else
                c.target = Ignore;
        }

        void RightPointer(int id, Vector2 pos)
        {
            rightId = id;
            rightDown = true;
            Position(pos);
            if (!rightReported)
            {
                rightReported = true;
                Debug.Log("[UnityCrown] Touch right pointer down");
            }
        }
        void Position(Vector2 p)
        {
            position = p;
            hasPosition = true;
        }
        void Move(Touch t, Contact c)
        {
            if (edit != null)
            {
                if (t.fingerId == editId)
                    Drag(c.target, t.position + c.offset);
                return;
            }
            if (t.fingerId == stickId)
            {
                MoveStick(t.position);
                return;
            }
            if (t.fingerId == leftId || t.fingerId == rightId)
            {
                Position(t.position);
                return;
            }
            if (IsAction(c.target) && Active.binds[c.target] == Right && rightId < 0 && !c.used &&
                (t.position - c.start).sqrMagnitude >
                    faces[c.target].rect.width * faces[c.target].rect.width * .12f)
            {
                c.used = true;
                RightPointer(t.fingerId, t.position);
            }
        }
        void End(Touch t, Contact c)
        {
            int id = t.fingerId;
            if (edit != null)
            {
                if (editId == id)
                    editId = -1;
                return;
            }
            if (stickId == id)
            {
                stickId = -1;
                Stick(0, 0);
                UpdateStick();
                Tint(0);
            }
            if (leftId == id)
                leftId = -1;
            if (rightId == id)
                rightId = -1;
            if (c.target <= 0)
                return;
            if (IsCombo(c.target))
            {
                ReleaseChord(c.target);
                Tint(c.target);
                return;
            }
            int b = Active.binds[c.target];
            if (b == Right)
            {
                rightHolds = Mathf.Max(0, rightHolds - 1);
                if (!c.used && t.phase != TouchPhase.Canceled && Time.unscaledTime - c.time < .42f)
                {
                    rightLatch = !rightLatch;
                    Debug.Log("[UnityCrown] Touch right mode=" + rightLatch);
                }
                Shield();
            }
            else if (!(b == Shift && profile == 1))
                SetKey(b, false);
            Tint(c.target);
        }
        void ReleaseChord(int pad)
        {
            int slot = pad - Combo0;
            if (chordHolds[slot] <= 0)
                return;
            chordHolds[slot]--;
            int[] keys = Active.chords[slot];
            for (int i = keys.Length - 1; i >= 0; i--)
                SetKey(keys[i], false);
            if (!reportedChordUp[slot])
            {
                reportedChordUp[slot] = true;
                var reverse = (int[])keys.Clone();
                Array.Reverse(reverse);
                Debug.Log("[UnityCrown] Chord " + slot + " up " + ChordName(reverse, ","));
            }
        }

        void Sample()
        {
            if (frame == Time.frameCount)
                return;
            frame = Time.frameCount;
            if (dirtyEdges)
            {
                Array.Clear(down, 0, down.Length);
                Array.Clear(up, 0, up.Length);
                dirtyEdges = false;
            }
            if (hasPendingRelease && edit == null && !quarantine)
            {
                Array.Copy(pendingRelease, up, up.Length);
                Array.Clear(pendingRelease, 0, pendingRelease.Length);
                hasPendingRelease = false;
                dirtyEdges = true;
            }
            leftDown = rightDown = false;
            if (Screen.safeArea != safe && Screen.safeArea.width > 0)
                Layout(true);
            int n = Input.touchCount;
            hadTouches = n > 0;
            if (quarantine)
            {
                if (n == 0)
                {
                    quarantine = false;
                    Shield();
                }
                return;
            }
            if (n == 0)
            {
                if (contacts.Count > 0)
                    ReleaseAll(false);
                return;
            }
            for (int i = 0; i < n; i++)
            {
                Touch t = Input.GetTouch(i);
                Contact c;
                bool ending = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                if (!contacts.TryGetValue(t.fingerId, out c))
                {
                    if (ending)
                        continue;
                    c = pool.Count > 0 ? pool.Pop() : new Contact();
                    contacts.Add(t.fingerId, c);
                    Begin(t, c);
                }
                else if (t.phase == TouchPhase.Moved)
                    Move(t, c);
                if (ending)
                {
                    End(t, c);
                    contacts.Remove(t.fingerId);
                    pool.Push(c);
                }
            }
        }
        void ReleaseAll(bool suppress)
        {
            for (int i = 0; i < holds.Length; i++)
                if (holds[i] > 0)
                {
                    pendingRelease[i] = true;
                    hasPendingRelease = true;
                }
            foreach (var c in contacts.Values)
            {
                if (IsCombo(c.target))
                    ReleaseChord(c.target);
                pool.Push(c);
            }
            contacts.Clear();
            Array.Clear(holds, 0, holds.Length);
            Array.Clear(down, 0, down.Length);
            Array.Clear(up, 0, up.Length);
            leftId = rightId = stickId = editId = -1;
            stickDirection = verticalDirection = rightHolds = 0;
            axis = verticalAxis = 0;
            leftDown = rightDown = rightLatch = heldShiftLatch = false;
            quarantine = suppress && Input.touchCount > 0;
            for (int i = 0; i < Count; i++)
                Tint(i);
            UpdateStick();
            Shield();
        }
        void Update()
        {
            Sample();
        }
        void OnApplicationFocus(bool focus)
        {
            if (!focus)
                ReleaseAll(true);
        }
        void OnApplicationPause(bool pause)
        {
            if (pause)
                ReleaseAll(true);
        }
        void OnDestroy()
        {
            if (instance == this)
                instance = null;
            if (roundSprite != null)
            {
                Destroy(roundSprite.texture);
                Destroy(roundSprite);
            }
            if (chinese && font != null)
                Destroy(font);
        }

        static TouchControls Current()
        {
            if (instance == null)
                Install();
            if (instance != null)
                instance.Sample();
            return instance;
        }

        public static string Crown(string cmd)
        {
            var pad = Current();
            return pad == null ? "{}" : pad.Command(cmd);
        }

        string Command(string cmd)
        {
            if (cmd == "edit" && edit == null)
            {
                ReleaseAll(true);
                var events = UnityEngine.EventSystems.EventSystem.current;
                if (events != null)
                    events.SetSelectedGameObject(null);
                edit = Active.Copy();
                Layout(true);
            }
            else if (cmd == "save" && edit != null)
            {
                ReleaseAll(true);
                profiles[profile] = edit;
                edit = null;
                SaveProfile();
                Layout(true);
            }
            else if (cmd == "cancel" && edit != null)
            {
                ReleaseAll(true);
                edit = null;
                Layout(true);
            }
            else if (cmd == "profile0" || cmd == "profile1")
            {
                int next = cmd == "profile1" ? 1 : 0;
                if (next != profile)
                {
                    ReleaseAll(true);
                    edit = null;
                    profile = next;
                    selected = 1;
                    PlayerPrefs.SetInt(Prefix + "active", profile);
                    PlayerPrefs.Save();
                    Layout(true);
                }
            }
            else if (cmd == "toggle" && edit == null)
            {
                ReleaseAll(true);
                Active.visible = !Active.visible;
                SaveProfile();
                Layout(true);
                Debug.Log("[UnityCrown] Touch keys expanded=" + Active.visible);
            }
            else if (edit != null)
            {
                if (cmd == "selectCombo0" || cmd == "selectCombo1")
                {
                    selected = cmd == "selectCombo0" ? Combo0 : (Combo0 + 1);
                    Layout(false);
                }
                else if (cmd.StartsWith("chord:", StringComparison.Ordinal) && IsCombo(selected))
                {
                    int[] keys;
                    if (TryChord(cmd.Substring(6), out keys))
                    {
                        edit.chords[selected - Combo0] = keys;
                        Layout(true);
                    }
                }
                else if (cmd.StartsWith("bind:", StringComparison.Ordinal) && IsAction(selected))
                {
                    int b = Array.IndexOf(BindingNames, cmd.Substring(5));
                    if (b >= 0)
                        SwapBinding(b);
                }
                switch (cmd)
                {
                    case "size+":
                    case "size-":
                        edit.scales[selected] =
                            Mathf.Clamp(edit.scales[selected] + (cmd == "size+" ? 10 : -10), 65, 155);
                        Layout(true);
                        break;
                    case "opacity+":
                    case "opacity-":
                        edit.opacity = Mathf.Clamp(edit.opacity + (cmd == "opacity+" ? 10 : -10), 25, 95);
                        Layout(false);
                        break;
                    case "reset":
                        edit = new Profile { visible = edit.visible };
                        Layout(true);
                        break;
                    case "bindNext":
                        if (IsAction(selected))
                            SwapBinding((edit.binds[selected] + 1) % Codes.Length);
                        break;
                }
            }
            var p = Active;
            string binding = selected == 0        ? (horizontalEnabled && verticalEnabled ? "W/A/S/D"
                                                     : horizontalEnabled                  ? "A/D"
                                                                                          : "W/S")
                             : IsAction(selected) ? BindingNames[p.binds[selected]]
                                                  : ChordName(p.chords[selected - Combo0], ",");
            string selection = selected == 0       ? "摇杆"
                               : IsCombo(selected) ? "组合" + (selected - Combo0 + 1)
                                                   : SlotName(selected);
            return string.Format(Invariant,
                                 "{{\"profile\":{0},\"visible\":{1},\"editing\":{2},\"selected\":\"{3}\"," +
                                 "\"size\":{4},\"opacity\":" +
                                     "{5},\"binding\":\"{6}\",\"combo\":{7},\"bindable\":{8},\"keys\":[{9}]" +
                                     ",\"actionKeys\":[{10}]}}",
                                 profile, p.visible ? "true" : "false", edit != null ? "true" : "false",
                                 selection, p.scales[selected], p.opacity, binding,
                                 IsCombo(selected) ? "true" : "false", selected != 0 ? "true" : "false",
                                 JsonKeys(IsCombo(selected) ? Array.FindAll(ChordNames, key => key != "RMB") : BindingNames),
                                 JsonKeys(BindingNames));
        }
        void SwapBinding(int next)
        {
            int old = edit.binds[selected], other = Array.IndexOf(edit.binds, next);
            edit.binds[selected] = next;
            edit.binds[other] = old;
            Layout(true);
        }

        static string JsonKeys(string[] names)
        {
            return string.Join(",", Array.ConvertAll(names, k => "\"" + k + "\""));
        }
        static int Index(KeyCode key)
        {
            int value;
            return keyIndices.TryGetValue(key, out value) ? value : -1;
        }
        bool Mask
        {
            get {
                return edit != null || quarantine;
            }
        }
        public static bool GetKey(KeyCode key)
        {
            var p = Current();
            if (p == null)
                return Input.GetKey(key);
            int k = Index(key);
            return !p.Mask && (Input.GetKey(key) || (k >= 0 && p.holds[k] > 0));
        }
        public static bool GetKeyDown(KeyCode key)
        {
            var p = Current();
            if (p == null)
                return Input.GetKeyDown(key);
            int k = Index(key);
            return !p.Mask && (Input.GetKeyDown(key) || (k >= 0 && p.down[k]));
        }
        public static bool GetKeyUp(KeyCode key)
        {
            var p = Current();
            if (p == null)
                return Input.GetKeyUp(key);
            int k = Index(key);
            return !p.Mask && (Input.GetKeyUp(key) || (k >= 0 && p.up[k]));
        }
        public static bool anyKeyDown
        {
            get {
                var p = Current();
                if (p == null)
                    return Input.anyKeyDown;
                return !p.Mask && (Input.anyKeyDown || Array.IndexOf(p.down, true) >= 0);
            }
        }
        public static float GetAxis(string name)
        {
            var p = Current();
            if (p != null)
            {
                if (p.Mask)
                    return 0f;
                if (name == "Horizontal" && horizontalEnabled &&
                    (p.stickId >= 0 || p.holds[A] > 0 || p.holds[D] > 0))
                    return p.CombineAxis(p.axis, p.stickDirection, A, D);
                if (name == "Vertical" && verticalEnabled &&
                    (p.stickId >= 0 || p.holds[W] > 0 || p.holds[S] > 0))
                    return p.CombineAxis(p.verticalAxis, p.verticalDirection, S, W);
            }
            return Input.GetAxis(name);
        }
        float CombineAxis(float value, int direction, int negative, int positive)
        {
            bool pos = holds[positive] > (direction == 1 ? 1 : 0),
                 neg = holds[negative] > (direction == -1 ? 1 : 0);
            return Mathf.Clamp(value + (pos ? 1 : 0) - (neg ? 1 : 0), -1f, 1f);
        }
        public static bool GetMouseButton(int b)
        {
            var p = Current();
            if (p != null)
            {
                if (p.Mask)
                    return false;
                if (p.hadTouches && (b == 0 || b == 1))
                    return b == 0 ? p.leftId >= 0 : p.rightId >= 0;
            }
            return Input.GetMouseButton(b);
        }
        public static bool GetMouseButtonDown(int b)
        {
            var p = Current();
            if (p != null)
            {
                if (p.Mask)
                    return false;
                if (p.hadTouches && (b == 0 || b == 1))
                    return b == 0 ? p.leftDown : p.rightDown;
            }
            return Input.GetMouseButtonDown(b);
        }
        public static Vector3 mousePosition
        {
            get {
                var p = Current();
                if (p != null && (p.Mask || p.hadTouches))
                    return p.hasPosition ? (Vector3)p.position : new Vector3(-1, -1);
                return Input.mousePosition;
            }
        }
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
