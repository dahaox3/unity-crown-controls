using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ManorControls
{
    [Preserve]
    internal sealed class ManorTools : MonoBehaviour
    {
        [Serializable] sealed class UnitLimit { public string id; public int max; }
        [Serializable] sealed class Index
        {
            public string[] stages, scenarios, relics;
            public UnitLimit[] units;
            public int lastPage;
        }
        [Serializable] sealed class State
        {
            public bool savedGame, battle, protectedPlayer, mana, cost, story, gallery, busy;
            public int gold, points, width, height, currentQuality, unitCount;
            public int[] attributes, unitLevels, unitLimits;
            public string[] qualityNames;
            public string feedback;
        }
        const string JavaName = "com.pangpangsoft.manorport.GamePanel";
        const string QualityKey = "ManorAndroid.Quality";
        const string ScaleKey = "ManorAndroid.RenderScale";
        static readonly string[] AttributeNames = {"HP","ATK","SPD","GoldEarn","Cost","Mana"};
        public static bool IsOpen { get; private set; }
        Index index;
        Player player;
        StatComponent protector;
        bool protect, mana, cost, writing;
        float nextPlayerSearch;
        string status = "";
        AndroidJavaClass bridge;
        void Awake()
        {
            var asset = Resources.Load<TextAsset>("ManorPort/ToolsIndex");
            if (asset != null) index = JsonUtility.FromJson<Index>(asset.text);
            bridge = new AndroidJavaClass(JavaName);
            protect = PlayerPrefs.GetInt("ManorTools.Protect",0) != 0;
            mana = PlayerPrefs.GetInt("ManorTools.Mana",0) != 0;
            cost = PlayerPrefs.GetInt("ManorTools.Cost",0) != 0;
            ApplyGraphicsPreferences();
            SceneManager.sceneLoaded += SceneLoaded;
        }
        void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            nextPlayerSearch = 0;
            player = null;
            ApplyGraphicsPreferences();
        }
        void ApplyGraphicsPreferences()
        {
            if (PlayerPrefs.HasKey(QualityKey)) {
                var quality = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey),0,QualitySettings.names.Length-1);
                if (QualitySettings.GetQualityLevel() != quality) QualitySettings.SetQualityLevel(quality,true);
            }
            if (PlayerPrefs.HasKey(ScaleKey) && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
                urp.renderScale = Mathf.Clamp(PlayerPrefs.GetFloat(ScaleKey),0.5f,1f);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
        }
        void Update()
        {
            if (protect || mana || cost) {
                if (protect && player == null && Time.unscaledTime >= nextPlayerSearch) {
                    nextPlayerSearch = Time.unscaledTime + 1;
                    player = FindFirstObjectByType<Player>();
                }
                SetProtection(protect && player != null ? player.stat : null);
                var resources = global::ResourceManager.Instance;
                if (resources != null) {
                    if (mana && resources.currentMana < resources.maxMana) resources.RecoverMana(resources.maxMana-resources.currentMana);
                    if (cost && resources.currentCost < resources.maxCost) resources.RecoverCost(resources.maxCost-resources.currentCost);
                }
            }
        }
        void SetProtection(StatComponent target)
        {
            if (target == protector) return;
            if (protector != null) protector.SetInvulnerability(this,false);
            protector = target;
            if (protector != null) protector.SetInvulnerability(this,true);
        }
        void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            SetProtection(null);
            IsOpen=false;
            bridge?.Dispose();
        }
        public void Toggle() { if (IsOpen) bridge.CallStatic("close"); else Show(); }
        public void Show()
        {
            IsOpen = true;
            try {
                using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                    bridge.CallStatic("open",activity,Snapshot());
            } catch { IsOpen = false; throw; }
        }
        string Snapshot()
        {
            var save = GameDataManager.Instance?.currentData;
            var settings = GameSettingsManager.Instance;
            player = player != null ? player : FindFirstObjectByType<Player>();
            return JsonUtility.ToJson(new State {
                savedGame=save!=null,battle=player!=null || global::ResourceManager.Instance!=null,
                protectedPlayer=protect,mana=mana,cost=cost,story=ManorSetup.StoryProfile,
                gallery=save!=null && save.isGalleryAllUnlocked,busy=writing,
                gold=save?.totalGold??0,points=save?.totalStatPoint??0,attributes=save?.statLevels??Array.Empty<int>(),
                width=settings!=null ? settings.GetWidth() : Screen.width,height=settings!=null ? settings.GetHeight() : Screen.height,
                currentQuality=QualitySettings.GetQualityLevel(),qualityNames=QualitySettings.names,unitCount=index?.units?.Length??0,
                unitLevels=index?.units?.Select(u=>save==null?0:GameDataManager.Instance.GetUnitLevel(u.id)).ToArray(),
                unitLimits=index?.units?.Select(u=>u.max).ToArray(),feedback=status
            });
        }
        [Preserve] public void Closed(string ignored) { IsOpen=false; }
        [Preserve] public async void Command(string command)
        {
            if (!IsOpen || writing) return;
            try {
                var parts=command.Split(':');
                string op=parts[0];
                int a=parts.Length>1 && int.TryParse(parts[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out var first) ? first : -1;
                int b=parts.Length>2 && int.TryParse(parts[2],NumberStyles.Integer,CultureInfo.InvariantCulture,out var second) ? second : -1;
                status="";
                var settings=GameSettingsManager.Instance;
                if (op=="story" || op=="battle") ManorSetup.SelectProfile(op=="story");
                else if (op=="resolution" && settings!=null && a>=320 && a<=8192 && b>=180 && b<=8192)
                    settings.SetResolution(a,b,parts.Length==4 && parts[3]=="1");
                else if (op=="quality" && a>=0 && a<QualitySettings.names.Length) {
                    PlayerPrefs.SetInt(QualityKey,a); PlayerPrefs.Save(); ApplyGraphicsPreferences();
                } else if (op=="scale" && a>=50 && a<=100) {
                    PlayerPrefs.SetFloat(ScaleKey,a/100f); PlayerPrefs.Save(); ApplyGraphicsPreferences();
                } else if (op=="protect" || op=="mana" || op=="cost") {
                    if (op=="protect") { protect=!protect; if (!protect) SetProtection(null); }
                    if (op=="mana") mana=!mana;
                    if (op=="cost") cost=!cost;
                    PlayerPrefs.SetInt("ManorTools.Protect",protect?1:0);
                    PlayerPrefs.SetInt("ManorTools.Mana",mana?1:0);
                    PlayerPrefs.SetInt("ManorTools.Cost",cost?1:0);
                    PlayerPrefs.Save();
                } else if (op=="speed" && GameTimeManager.Instance!=null) GameTimeManager.Instance.ToggleGameSpeed();
                else if (op=="heal" && player!=null && player.stat!=null) player.stat.Heal(player.stat.maxHp);
                else if (op=="skills" && player!=null) {
                    foreach (PlayerSkillSlot s in Enum.GetValues(typeof(PlayerSkillSlot))) {
                        player.SetSkillUnlocked(s,true); player.TryUnlockUpgradedSkill(s);
                    }
                } else if (op=="battleGold" && global::ResourceManager.Instance!=null && a>=1 && a<=1000000)
                    global::ResourceManager.Instance.AddGold(Math.Min(a,int.MaxValue-Math.Max(0,global::ResourceManager.Instance.earnedGold)));
                else {
                    var mgr=GameDataManager.Instance;
                    if (mgr==null || mgr.currentData==null || index==null) throw new InvalidOperationException("存档或设置尚未就绪");
                    var save=mgr.currentData;
                    switch(op) {
                        case "gold": if (a<0 || a>1000000000) throw new ArgumentOutOfRangeException(); save.totalGold=a; break;
                        case "points": if (a<0 || a>1000000000) throw new ArgumentOutOfRangeException(); save.totalStatPoint=a; break;
                        case "attribute":
                            if (a<0 || a>=AttributeNames.Length || b<0 || b>PlayerStatUpgradeData.MaxLevel) throw new ArgumentOutOfRangeException();
                            if (save.statLevels==null || save.statLevels.Length<AttributeNames.Length) Array.Resize(ref save.statLevels,AttributeNames.Length);
                            save.statLevels[a]=b; break;
                        case "units":
                        case "unit":
                            if (op=="unit" && (a<0 || a>=index.units.Length || b<1 || b>index.units[a].max)) throw new ArgumentOutOfRangeException();
                            if (save.unitLevelDatas==null) save.unitLevelDatas=new List<UnitLevelInfo>();
                            foreach (var u in op=="unit" ? new[]{index.units[a]} : index.units) {
                                int pos=save.unitLevelDatas.FindIndex(v=>v.unitID==u.id);
                                int level=op=="unit" ? b : u.max;
                                var item=new UnitLevelInfo(u.id,level);
                                if (pos<0) save.unitLevelDatas.Add(item); else save.unitLevelDatas[pos]=item;
                            }
                            break;
                        case "stages":
                            AddMissing(ref save.clearedStageIDs,index.stages);
                            save.currentUnlockedPage=Math.Max(save.currentUnlockedPage,index.lastPage); break;
                        case "relics": AddMissing(ref save.unlockedRelicIDs,index.relics); mgr.RebuildOwnedRelicStats(); break;
                        case "scenarios": AddMissing(ref save.viewedScenarioIDs,index.scenarios); break;
                        case "gallery": save.isGalleryAllUnlocked=!save.isGalleryAllUnlocked; break;
                        default: throw new InvalidOperationException("这项功能在当前场景不可用");
                    }
                    writing=true;
                    await SaveSystem.SaveAsync(save);
                    if (MapUIManager.Instance!=null) MapUIManager.Instance.RefreshAllNodes();
                    status="已写入游戏存档";
                }
                Debug.Log("MANOR_TOOL " + op);
            } catch(Exception e) { status="未完成（"+e.GetType().Name+"）"; Debug.LogWarning("MANOR_TOOL_FAILED "+e.GetType().Name); }
            finally { writing=false; if (IsOpen) bridge.CallStatic("update",Snapshot()); }
        }
        static void AddMissing(ref List<string> values, IEnumerable<string> additions)
        {
            if (values==null) values=new List<string>();
            var known=new HashSet<string>(values,StringComparer.Ordinal);
            foreach (string id in additions) if (!string.IsNullOrEmpty(id) && known.Add(id)) values.Add(id);
        }
    }
}
