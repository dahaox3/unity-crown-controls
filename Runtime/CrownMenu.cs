// SPDX-License-Identifier: GPL-3.0-only
using System;
using UnityEngine;
using UnityEngine.Scripting;

namespace UnityCrown
{
    [Preserve]
    public sealed class CrownMenu : MonoBehaviour
    {
        static CrownMenu instance;
        static Action open;
        internal static string Title { get; private set; } = "";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Install()
        {
            if (Application.platform != RuntimePlatform.Android || instance != null) return;
            var owner = new GameObject("UnityCrown.Menu");
            DontDestroyOnLoad(owner);
            instance = owner.AddComponent<CrownMenu>();
            TouchControls.Attach(Title);
        }
        public static void SetExtension(string title, Action callback)
        {
            Title = callback == null ? "" : (title ?? "");
            open = callback;
            if (instance != null) TouchControls.Attach(Title);
        }
        internal static void OpenExtension() => open?.Invoke();
        [Preserve] public void Receive(string command)
        {
            if (command == "extension") OpenExtension();
            else TouchControls.Crown(command);
        }
        void OnDestroy() { if (instance == this) instance = null; }
    }
}
