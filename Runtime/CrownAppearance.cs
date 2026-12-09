using System;
using System.Collections;
using UnityEngine;

namespace UnityCrown
{
    internal sealed partial class CrownState
    {
        public string[] profileNames;
        public int[] profileIds;
        public string profileJson;
        public int x, y, width, height, radius, thickness, layer, canvasWidth, canvasHeight;
        public int gridWidth, snap, longPressMove, touchEnabled, vibration;
        public string normalColor, pressedColor, fillColor, textColor, pressedTextColor;
    }

    public sealed partial class TouchControls
    {
        float CanvasUnit { get { return Mathf.Max(1, safe.height) / 1080f; } }
        bool samplingPalette;
        static bool HexColor(string value)
        {
            return value != null && (value.Length == 6 || value.Length == 8) && Array.TrueForAll(value.ToCharArray(), Uri.IsHexDigit);
        }
        internal static Color ReadColor(string hex, Color fallback)
        {
            Color color;
            return ColorUtility.TryParseHtmlString("#" + hex, out color) ? color : fallback;
        }
        internal static bool ValidAppearance(CrownElement e)
        {
            return e.width >= 0 && e.width <= 8192 && e.height >= 0 && e.height <= 8192 &&
                   e.radius >= 0 && e.radius <= 100 && e.thickness >= 0 && e.thickness <= 40 &&
                   e.layer >= 0 && e.layer <= 100 && HexColor(e.normalColor) && HexColor(e.pressedColor) &&
                   HexColor(e.fillColor) && HexColor(e.textColor) && HexColor(e.pressedTextColor);
        }

        void ResizeFace(Face face, Vector2 initialDimensionsPx, float factor)
        {
            float unit = Mathf.Max(1f, ElementArea(face.element).height) / 1080f;
            var dims = initialDimensionsPx * (factor / unit);
            face.element.width = Mathf.Clamp(Mathf.RoundToInt(dims.x), 24, 8192);
            face.element.height = Mathf.Clamp(Mathf.RoundToInt(dims.y), 24, 8192);
            Place(face);
        }

        Vector2 SnapCenter(Face face, Vector2 point)
        {
            float step = Active.gridWidth * CanvasUnit;
            point = safe.min + new Vector2(Mathf.Round((point.x-safe.xMin)/step), Mathf.Round((point.y-safe.yMin)/step)) * step;
            var nearest = Vector2.one * (CanvasUnit * 12);
            var offset = Vector2.zero;
            SnapRect(face.rect.size, point, safe, ref nearest, ref offset);
            foreach (var other in faces)
                if (other != face && other.image.gameObject.activeSelf)
                    SnapRect(face.rect.size, point, other.rect, ref nearest, ref offset);
            return point + offset;
        }
        static void SnapRect(Vector2 size, Vector2 point, Rect target, ref Vector2 closest, ref Vector2 offset)
        {
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                {
                    Vector2 diff = target.center + target.size*(a*.5f) - point - size*(b*.5f);
                    if (Mathf.Abs(diff.x) < closest.x) { closest.x = Mathf.Abs(diff.x); offset.x = diff.x; }
                    if (Mathf.Abs(diff.y) < closest.y) { closest.y = Mathf.Abs(diff.y); offset.y = diff.y; }
                }
        }
        bool AppearanceCommand(string command, ref string error)
        {
            if (command == "autoColor" || command == "autoColorAll")
            {
                if (draft == null) error = "请先编辑布局";
                else if (!samplingPalette) StartCoroutine(SamplePalette(command == "autoColorAll"));
                return true;
            }
            if (!command.StartsWith("appearance:", StringComparison.Ordinal) && !command.StartsWith("color:", StringComparison.Ordinal)) return false;
            string[] parts = command.Split(':');
            if (parts.Length != 3) { error = "无效的属性"; return true; }
            string field = parts[1], arg = parts[2];
            int n;
            if (!int.TryParse(arg, out n) && parts[0] != "color") { error = "请输入数字"; return true; }
            bool on = n != 0;
            if (field == "touchEnabled" || field == "vibration")
            {
                if (field == "touchEnabled") { ReleaseAll(true); Active.touchEnabled = on; Visibility(); }
                else Active.vibration = on;
                if (draft == null) Persist();
                return true;
            }
            if (draft == null) { error = "请先编辑布局"; return true; }
            switch (field)
            {
                case "gridWidth": draft.gridWidth = Mathf.Clamp(n,1,100); return true;
                case "longPressMove": draft.longPressMove = on; return true;
                case "snap": draft.snap = on; return true;
            }
            var f = faces.Find(item => item.element.id == selected);
            if (f == null) { error = "请先选择控件"; return true; }
            var element = f.element;
            if (parts[0] == "color")
            {
                arg = arg.TrimStart('#');
                if (!HexColor(arg)) { error = "请使用 RRGGBB 或 RRGGBBAA"; return true; }
                switch (field)
                {
                    case "normalColor": element.normalColor = arg; break;
                    case "pressedColor": element.pressedColor = arg; break;
                    case "fillColor": element.fillColor = arg; break;
                    case "textColor": element.textColor = arg; break;
                    case "pressedTextColor": element.pressedTextColor = arg; break;
                    default: error = "未知颜色"; return true;
                }
            }
            else switch (field)
            {
                case "layer": element.layer = Mathf.Clamp(n,0,100); Rebuild(); return true;
                case "radius": element.radius = Mathf.Clamp(n,0,100); break;
                case "thickness": element.thickness = Mathf.Clamp(n,0,40); break;
                case "width": element.width = Mathf.Clamp(n,24,8192); break;
                case "height": element.height = Mathf.Clamp(n,24,8192); break;
                case "x":
                case "y":
                    var point = f.rect.center;
                    if (field == "x") point.x = safe.xMin + n * CanvasUnit;
                    else point.y = safe.yMax - n * CanvasUnit;
                    SetFacePosition(f,point);
                    return true;
                default: error = "未知属性"; return true;
            }
            Place(f);
            return true;
        }

        IEnumerator SamplePalette(bool all)
        {
            // Only a player's explicit wand action reaches this method. Sample small patches beneath
            // the selected controls; no screenshot is retained, sent or written to the filesystem.
            var target = draft;
            string selectedId = selected;
            var canvas = GetComponent<Canvas>();
            bool enabledBefore = canvas.enabled;
            samplingPalette = true;
            canvas.enabled = false;
            Texture2D patch = null;
            try
            {
                yield return new WaitForEndOfFrame();
                if (target == null || target != draft || Screen.width < 3 || Screen.height < 3) yield break;
                patch = new Texture2D(3,3,TextureFormat.RGB24,false);
                foreach (var face in faces)
                {
                    var element = face.element;
                    if (!all && element.id != selectedId) continue;
                    var centre = windowCanvas ? GamePoint(face.rect.center) : face.rect.center;
                    int x = Mathf.Clamp(Mathf.RoundToInt(centre.x)-1,0,Screen.width-3);
                    int y = Mathf.Clamp(Mathf.RoundToInt(centre.y)-1,0,Screen.height-3);
                    float luminance = 0;
                    if(!windowCanvas || playerArea.Contains(face.rect.center)){
                        patch.ReadPixels(new Rect(x,y,3,3),0,0,false);
                        foreach (var pixel in patch.GetPixels()) luminance += pixel.grayscale;
                    }
                    bool light = luminance/9f > .48f;
                    element.normalColor = light ? "28232CFF" : "F8F4F9FF";
                    element.textColor = light ? "231F26FF" : "FFFFFFFF";
                    element.fillColor = light ? "FFFFFF72" : "10111B72";
                    element.pressedColor = light ? "A91E5DFF" : "FF93BCFF";
                    element.pressedTextColor = element.textColor;
                    Paint(face);
                }
            }
            finally
            {
                if (patch != null) Destroy(patch);
                if (canvas != null) canvas.enabled = enabledBefore;
                samplingPalette = false;
                CrownMenu.RefreshState();
            }
        }
        void FillAppearance(CrownState state)
        {
            state.canvasWidth = Mathf.RoundToInt(safe.width/CanvasUnit);
            state.canvasHeight = 1080;
            state.gridWidth = Active.gridWidth;
            state.snap = Active.snap ? 1 : 0;
            state.longPressMove = Active.longPressMove ? 1 : 0;
            state.touchEnabled = Active.touchEnabled ? 1 : 0;
            state.vibration = Active.vibration ? 1 : 0;
            var f = faces.Find(item => item.element.id == selected);
            if (f == null) return;
            var e = f.element;
            state.x = Mathf.RoundToInt((f.rect.center.x-safe.xMin)/CanvasUnit);
            state.y = Mathf.RoundToInt((safe.yMax-f.rect.center.y)/CanvasUnit);
            state.width = Mathf.RoundToInt(f.rect.width/CanvasUnit);
            state.height = Mathf.RoundToInt(f.rect.height/CanvasUnit);
            state.radius = e.radius;
            state.thickness = e.thickness;
            state.layer = e.layer;
            state.normalColor=e.normalColor; state.pressedColor=e.pressedColor; state.fillColor=e.fillColor;
            state.textColor=e.textColor; state.pressedTextColor=e.pressedTextColor;
        }
    }
}
