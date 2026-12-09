using System;
using UnityEngine;

namespace UnityCrown
{
    public sealed partial class TouchControls
    {
        public static System.Collections.IEnumerator ApplyManorDisplay(int w, int h)
        {
            Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var game = new AndroidJavaClass("com.pangpangsoft.manorport.GamePanel"))
                game.CallStatic("viewport", activity, w, h);
            yield return null;
            Debug.Log("MANOR_DISPLAY requested=" + w + "x" + h + " buffer=" + Screen.width + "x" + Screen.height);
        }
        public static Func<bool> ExternalModalIsOpen { get; set; }
        public static bool GetTouchKey(KeyCode key)
        {
            var controls = Current();
            return controls != null && !controls.Mask && controls.held.ContainsKey(key);
        }
        public static bool GetTouchKeyDown(KeyCode key)
        {
            var controls = Current();
            return controls != null && !controls.Mask && controls.pressed.Contains(key);
        }
        public static bool GetTouchKeyUp(KeyCode key)
        {
            var controls = Current();
            return controls != null && !controls.Mask && controls.released.Contains(key);
        }
        public static bool TrySampleRelativePointer(out Vector2 position, out Vector2 wheel, out int buttons)
        {
            position = wheel = Vector2.zero;
            buttons = 0;
            var controls = instance;
            if (controls == null || !controls.relativeMode) return false;
            controls.Sample();
            if (controls.Mask) return false;
            position = controls.pointer;
            wheel = controls.scroll;
            for (int i = 0; i < 5; i++) {
                var key = KeyCode.Mouse0 + i;
                if (controls.held.ContainsKey(key) || controls.pressed.Contains(key)) buttons |= 1 << i;
            }
            return true;
        }
    }
}
