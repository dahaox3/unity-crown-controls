using System.Reflection;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ManorControls
{
    // A read-only acceptance launch can expose settings control geometry without reading any game text.
    internal sealed class ManorChecks : MonoBehaviour
    {
        float next;
        string last;
        int scene = -1;

        internal static bool Requested()
        {
            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                return intent != null && intent.Call<bool>("getBooleanExtra", "manorAcceptance", false);
        }

        static T Field<T>(object obj, string field) where T : class =>
            obj?.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(obj) as T;

        static void Control(StringBuilder report, string label, Component component)
        {
            if (component == null || !component.gameObject.activeInHierarchy || !(component.transform is RectTransform rect)) return;
            var canvas = component.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            report.Append(" ").Append(label).Append("=").Append(Mathf.RoundToInt(point.x))
                  .Append(",").Append(Mathf.RoundToInt(Screen.height - point.y));
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1;
            int active = SceneManager.GetActiveScene().buildIndex;
            if (scene != active) { scene = active; Debug.Log("MANOR_SCENE index=" + active); }
            var quality = QualitySettings.GetQualityLevel();
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var state = new StringBuilder("MANOR_METRICS buffer=").Append(Screen.width).Append("x").Append(Screen.height)
                .Append(" hz=").Append(Screen.currentResolution.refreshRateRatio.value.ToString("F2"))
                .Append(" quality=").Append(quality).Append(" scale=").Append(urp == null ? 1f : urp.renderScale)
                .Append(" speed=").Append(GameTimeManager.Instance == null ? 1 : GameTimeManager.Instance.CurrentTimeScale);
            state.Append(" threading=").Append(SystemInfo.renderingThreadingMode);
            var settings = GameSettingsManager.Instance;
            if (settings != null) state.Append(" pref=").Append(settings.GetWidth()).Append("x").Append(settings.GetHeight());
            Control(state,"settings",Field<Button>(MapUIManager.Instance,"settingsBtn"));
            if (FindFirstObjectByType<TitleUIManager>() != null) {
                foreach (var button in FindObjectsByType<Button>(FindObjectsSortMode.None)) {
                    for (int i=0;i<button.onClick.GetPersistentEventCount();i++) {
                        if (!(button.onClick.GetPersistentTarget(i) is TitleUIManager)) continue;
                        var method=button.onClick.GetPersistentMethodName(i);
                        if(method=="OnClickSettings") Control(state,"titleSettings",button);
                        if(method=="OnClickStart") Control(state,"titleStart",button);
                    }
                }
            }
            if (EventSystem.current!=null && EventSystem.current.currentInputModule!=null)
                state.Append(" uiInput=").Append(EventSystem.current.currentInputModule.GetType().Name);
            var ui = FindFirstObjectByType<SettingsUI>();
            if (ui != null) {
                var drop = Field<TMP_Dropdown>(ui,"resolutionDropdown");
                Control(state,"resolutions",drop);
                Control(state,"apply",Field<Button>(ui,"applyButton"));
                if (drop != null && drop.IsExpanded) {
                    // Use sibling order, without reading the localized option labels.
                    foreach (var t in FindObjectsByType<Toggle>(FindObjectsSortMode.None)) {
                        if (t.transform.parent != null && t.transform.parent.name == "Content" &&
                            t.GetComponentInParent<ScrollRect>() != null)
                            Control(state,"item"+t.transform.GetSiblingIndex(),t);
                    }
                }
            }
            int playing=0, prepared=0;
            foreach (var v in FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None)) {
                if (v.isPrepared) prepared++;
                if (v.isPlaying && v.frame>0) playing++;
            }
            state.Append(" videoPrepared=").Append(prepared).Append(" videoAdvancing=").Append(playing);
            string summary=state.ToString();
            if (summary != last) { last=summary; Debug.Log(summary); }
        }
    }
}
