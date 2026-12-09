using UnityEngine;
using UnityEngine.SceneManagement;
using UnityCrown;

namespace ManorControls
{
    internal static class ManorSetup
    {
        const string ProfileKey = "ManorControls.KeyboardProfile";
        static readonly KeyCode[] Battle = { KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4,
            KeyCode.Alpha5, KeyCode.Q, KeyCode.W, KeyCode.E };
        static readonly KeyCode[] Story = { KeyCode.Space, KeyCode.Return, KeyCode.Escape, KeyCode.Z,
            KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftAlt, KeyCode.RightAlt };
        static ManorTools tools;
        internal static bool StoryProfile { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            if (Application.platform != RuntimePlatform.Android || tools != null) return;
            ApplyProfile(PlayerPrefs.GetInt(ProfileKey,0) == 1);
            var host = new GameObject("ManorLand controls");
            Object.DontDestroyOnLoad(host);
            tools = host.AddComponent<ManorTools>();
            if (ManorChecks.Requested()) host.AddComponent<ManorChecks>();
            TouchControls.ExternalModalIsOpen = () => ManorTools.IsOpen;
            host.AddComponent<ManorKeyboard>();
            host.AddComponent<CrownInputSystemPointer>();
            CrownMenu.SetExtension("游戏工具", tools.Show, tools.Toggle);
            CrownMenu.Install();
            SetFrameRate();
            SceneManager.sceneLoaded += OnSceneLoaded;
            Debug.Log("MANOR_CONTROLS installed");
        }

        static void ApplyProfile(bool story)
        {
            var first = story ? new[] { KeyCode.LeftAlt, KeyCode.Return } : new[] { KeyCode.R };
            var second = new[] { story ? KeyCode.Space : KeyCode.Escape };
            TouchControls.Configure(story ? "ManorLand.Story" : "ManorLand.Battle", story ? Story : Battle, true, false, first, second);
            TouchControls.Install();
            StoryProfile = story;
        }

        internal static void SelectProfile(bool story)
        {
            if (story == StoryProfile) return;
            ApplyProfile(story);
            PlayerPrefs.SetInt(ProfileKey, story ? 1 : 0);
            PlayerPrefs.Save();
        }
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => SetFrameRate();
        static void SetFrameRate()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
        }
    }
}
