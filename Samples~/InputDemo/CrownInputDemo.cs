using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityCrown.Samples
{
    public sealed class CrownInputDemo : MonoBehaviour
    {
        private static readonly KeyCode[] Keys =
        {
            KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.Space, KeyCode.LeftShift
        };
        private string lastEvent = "Press a key or touch a control.";
        private static readonly string[] MouseButtons = { "Left", "Right", "Middle", "X1", "X2" };
        private Vector2 lastScroll;
        private GUIStyle title;
        private GUIStyle line;
        private GUIStyle active;

        private void Awake()
        {
            TouchControls.Configure("unity-crown-input-demo", new[] { KeyCode.Space, KeyCode.LeftShift },
                true, true, new[] { KeyCode.W, KeyCode.D }, new[] { KeyCode.LeftShift, KeyCode.W });
            TouchControls.Install();
            var camera = gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.1f, 0.15f);
            camera.cullingMask = 0;
            if (FindObjectOfType<EventSystem>() == null)
                new GameObject("Input demo events", typeof(EventSystem), typeof(StandaloneInputModule));
            var canvasObject = new GameObject("Pointer sample canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100;
            var target = new GameObject("Pointer sample surface", typeof(RectTransform), typeof(Image), typeof(CrownDemoPointerTarget));
            var rect = (RectTransform)target.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            target.GetComponent<Image>().color = camera.backgroundColor;
            target.GetComponent<CrownDemoPointerTarget>().Report = Record;
            Debug.Log("Crown input demo ready");
        }

        private void Update()
        {
            foreach (var key in Keys)
            {
                if (TouchControls.GetKeyDown(key))
                    Record(key + " pressed");
                if (TouchControls.GetKeyUp(key))
                    Record(key + " released");
            }
            for (int button = 0; button < MouseButtons.Length; button++)
            {
                if (TouchControls.GetMouseButtonDown(button)) Record(MouseButtons[button] + " pressed");
                if (TouchControls.GetMouseButtonUp(button)) Record(MouseButtons[button] + " released");
            }
            Vector2 scroll = TouchControls.mouseScrollDelta;
            if (scroll != Vector2.zero) lastScroll = scroll;
        }

        private void Record(string message)
        {
            lastEvent = message;
            Debug.Log("Crown input demo: " + lastEvent);
        }

        private void OnGUI()
        {
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
                line = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                active = new GUIStyle(line);
                active.normal.textColor = new Color(0.38f, 0.94f, 0.71f);
            }

            Rect safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0)
                safe = new Rect(0, 0, Screen.width, Screen.height);

            const float width = 350f;
            const float height = 123f;
            float scale = Mathf.Min(safe.width * 0.47f / width, safe.height * 0.23f / height);
            float left = safe.xMin + safe.width * 0.01f;
            float top = Screen.height - safe.yMax + safe.height * 0.01f;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(left, top, 0), Quaternion.identity, new Vector3(scale, scale, 1));

            GUI.Label(new Rect(0, 0, 103, 21), "Input demo", title);
            GUI.Label(new Rect(105, 0, 245, 21), string.Format("Horizontal {0:0.00}    Vertical {1:0.00}",
                TouchControls.GetAxis("Horizontal"), TouchControls.GetAxis("Vertical")), line);
            for (int i = 0; i < Keys.Length; i++)
            {
                KeyCode key = Keys[i];
                GUI.Label(new Rect(i * 48f, 20, 48, 20), key == KeyCode.LeftShift ? "Shift" : key.ToString(),
                    TouchControls.GetKey(key) ? active : line);
            }
            ShowCombo(new Rect(0, 40, 145, 20), "W+D", KeyCode.W, KeyCode.D);
            ShowCombo(new Rect(146, 40, 200, 20), "Shift+W", KeyCode.LeftShift, KeyCode.W);
            GUI.Label(new Rect(0, 60, width, 21), lastEvent, line);
            Vector3 pointer = TouchControls.mousePosition;
            GUI.Label(new Rect(0, 80, width, 21), string.Format("Pointer {0:0}, {1:0}   Scroll {2:0.##}, {3:0.##}",
                pointer.x, pointer.y, lastScroll.x, lastScroll.y), line);
            for (int i = 0; i < MouseButtons.Length; i++)
                GUI.Label(new Rect(i * 65f, 100, 65, 21), MouseButtons[i], TouchControls.GetMouseButton(i) ? active : line);
            GUI.matrix = previous;
        }

        private void ShowCombo(Rect bounds, string name, KeyCode first, KeyCode second)
        {
            bool pressed = TouchControls.GetKey(first) && TouchControls.GetKey(second);
            GUI.Label(bounds, name + (pressed ? "  held" : "  idle"), pressed ? active : line);
        }
    }
}
