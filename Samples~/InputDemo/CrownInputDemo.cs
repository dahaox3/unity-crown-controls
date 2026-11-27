using UnityEngine;

namespace UnityCrown.Samples
{
    public sealed class CrownInputDemo : MonoBehaviour
    {
        private static readonly KeyCode[] Keys =
        {
            KeyCode.W, KeyCode.A, KeyCode.S, KeyCode.D, KeyCode.Space, KeyCode.LeftShift
        };
        private string lastEvent = "Press a key or touch a control.";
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
            Debug.Log("Crown input demo ready");
        }

        private void Update()
        {
            foreach (var key in Keys)
            {
                if (TouchControls.GetKeyDown(key))
                    Record(key, "pressed");
                if (TouchControls.GetKeyUp(key))
                    Record(key, "released");
            }
        }

        private void Record(KeyCode key, string state)
        {
            lastEvent = key + " " + state;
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
            const float height = 83f;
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
            GUI.matrix = previous;
        }

        private void ShowCombo(Rect bounds, string name, KeyCode first, KeyCode second)
        {
            bool pressed = TouchControls.GetKey(first) && TouchControls.GetKey(second);
            GUI.Label(bounds, name + (pressed ? "  held" : "  idle"), pressed ? active : line);
        }
    }
}
