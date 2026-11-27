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
                title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
                line = new GUIStyle(GUI.skin.label) { fontSize = 16 };
                active = new GUIStyle(line);
                active.normal.textColor = new Color(0.38f, 0.94f, 0.71f);
            }

            float scale = Mathf.Clamp(Mathf.Min(Screen.width / 700f, Screen.height / 390f), 0.65f, 2.5f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            const float width = 430;
            float x = Mathf.Max(4f, (Screen.width / scale - width) / 2f);
            GUILayout.BeginArea(new Rect(x, 8, width, 200));
            GUILayout.Label("Crown Input Demo", title);
            GUILayout.Label(string.Format("Horizontal  {0:0.00}       Vertical  {1:0.00}",
                TouchControls.GetAxis("Horizontal"), TouchControls.GetAxis("Vertical")), line);
            GUILayout.BeginHorizontal();
            foreach (var key in Keys)
                GUILayout.Label(key == KeyCode.LeftShift ? "Shift" : key.ToString(), TouchControls.GetKey(key) ? active : line);
            GUILayout.EndHorizontal();
            ShowCombo("W + D", KeyCode.W, KeyCode.D);
            ShowCombo("Shift + W", KeyCode.LeftShift, KeyCode.W);
            GUILayout.Label(lastEvent, line);
            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        private void ShowCombo(string name, KeyCode first, KeyCode second)
        {
            bool pressed = TouchControls.GetKey(first) && TouchControls.GetKey(second);
            GUILayout.Label(name + (pressed ? "   held" : "   idle"), pressed ? active : line);
        }
    }
}
