// SPDX-License-Identifier: GPL-3.0-only
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
using UnityEngine;

namespace UnityCrown
{
    // A project with only the new Input System must not call the disabled legacy backend.
    // Physical devices stay with Input System. TouchControls returns the virtual state here.
    internal static class VirtualOnly
    {
        public static bool GetKey(KeyCode key) => false;
        public static bool GetKeyDown(KeyCode key) => false;
        public static bool GetKeyUp(KeyCode key) => false;
        public static bool GetMouseButton(int index) => false;
        public static bool GetMouseButtonDown(int index) => false;
        public static bool GetMouseButtonUp(int index) => false;
        public static float GetAxis(string name) => 0;
        public static float GetAxisRaw(string name) => 0;
        public static bool anyKey => false;
        public static bool anyKeyDown => false;
        public static int touchCount => 0;
        public static bool mousePresent => false;
        public static Vector3 mousePosition => Vector3.zero;
        public static Vector2 mouseScrollDelta => Vector2.zero;
        public static string inputString => "";
    }
}
#endif
