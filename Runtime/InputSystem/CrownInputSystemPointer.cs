using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace UnityCrown
{
    [AddComponentMenu("Unity Crown/Input System Pointer")]
    [DisallowMultipleComponent]
    public sealed class CrownInputSystemPointer : MonoBehaviour
    {
        // Crown lists its side buttons in the legacy X1/X2 order.
        static readonly MouseButton[] Buttons =
        {
            MouseButton.Left, MouseButton.Right, MouseButton.Middle, MouseButton.Back, MouseButton.Forward
        };

        Mouse mouse;
        MouseState lastState;

        void OnEnable()
        {
            InputSystem.onBeforeUpdate += QueuePointer;
        }

        void OnDisable()
        {
            InputSystem.onBeforeUpdate -= QueuePointer;
            RemoveMouse();
        }

        void QueuePointer()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (!TouchControls.TrySampleRelativePointer(out var position, out var wheel, out var buttons))
            {
                RemoveMouse();
                return;
            }

#if UNITY_CROWN_INPUT_SYSTEM_SCROLL_PIXELS
            // Input System 1.7 and 1.8 convert from pixels to uGUI scroll lines.
            wheel *= 20f;
#endif
            var state = new MouseState { position = position, scroll = wheel };
            for (int button = 0; button < Buttons.Length; ++button)
                if ((buttons & (1 << button)) != 0) state = state.WithButton(Buttons[button]);

            if (mouse == null || !mouse.added)
                mouse = (Mouse)InputSystem.AddDevice("Mouse", "UnityCrownPointer");
            else
            {
                state.delta = position - lastState.position;
                if (state.delta == Vector2.zero && wheel == Vector2.zero && state.buttons == lastState.buttons)
                    return;
            }

            // The legacy Crown snapshot and the uGUI mouse events now share one dynamic frame.
            InputSystem.QueueStateEvent(mouse, state);
            lastState = state;
        }

        void RemoveMouse()
        {
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            mouse = null;
        }
    }
}
