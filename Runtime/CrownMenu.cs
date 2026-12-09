using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace UnityCrown
{
    /// <summary>In-game Android Crown menu. Registers a single optional game-specific action.</summary>
    [Preserve]
    public sealed class CrownMenu : MonoBehaviour
    {
        private const string Owner = "UnityCrown.Menu";
        private static CrownMenu instance;
        private static string extensionLabel = "";
        private static Action extensionAction;
        private static Action extensionShortcut;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Install()
        {
            if (Application.platform != RuntimePlatform.Android || instance != null) return;
            var go = new GameObject(Owner);
            DontDestroyOnLoad(go);
            instance = go.AddComponent<CrownMenu>();
            instance.Refresh("status");
        }

        public static void SetExtension(string label, Action open)
        {
            SetExtension(label, open, null);
        }

        public static void SetExtension(string label, Action open, Action shortcut)
        {
            extensionLabel = open == null ? "" : label ?? "";
            extensionAction = open;
            extensionShortcut = open != null ? shortcut : null;
            if (instance != null) instance.Refresh("status");
        }

        [Preserve]
        public void Receive(string command)
        {
            if (command == "extension") { if (extensionAction != null) extensionAction(); return; }
            if (command == "extensionShortcut") { if (extensionShortcut != null) extensionShortcut(); return; }
            if (command == "editCombo0") { TouchControls.Crown("edit"); command = "selectCombo0"; }
            Refresh(command);
        }

        [Preserve]
        public void CanvasViewport(string message) { TouchControls.SetWindowMetrics(message); }
        [Preserve]
        public void CanvasTouch(string message) { TouchControls.WindowInput(message); }

        [Preserve]
        public void PointerMode(string value) { TouchControls.SetRelativeMode(value=="on"); }
        [Preserve]
        public void PointerInput(string value) { TouchControls.ReceivePointer(value); }

        private void Refresh(string command)
        {
            string state = TouchControls.Crown(command);
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var panel = new AndroidJavaClass("io.github.unitycrown.CrownPanel"))
                panel.CallStatic("attach",activity,state,extensionLabel,extensionShortcut != null);
        }

        internal static void RefreshState()
        {
            if(instance!=null)instance.Refresh("status");
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused && instance == this) Refresh("status");
        }
        private void OnDestroy() { if (instance == this) instance = null; }
    }
}
