"""Build the resource-only Android library from the Crown revision in this fork's history."""

import re
import subprocess
import xml.etree.ElementTree as ET
from pathlib import Path
from build_archive import zip_bytes

ROOT = Path(__file__).resolve().parents[1]
REVISION = "59b946e59a13eb87ed062c4422a834766b2b7872"
RES = "app/src/main/res"
DRAWABLES = """
ic_super_crown ic_keyboard_cute ic_mouse_cute ic_controller_cute ic_copy ic_delete ic_add
ic_visibility ic_visibility_off ic_send_keys_cute ic_pan_zoom_cute ic_rumble_cute
phc_crown phc_caret_right phc_hand_tap phc_keyboard phc_game_controller phc_stack
phc_action_edit phc_action_reset phc_action_check phc_action_copy phc_action_plus phc_action_trash
phc_action_auto_color phc_action_exit ic_arrow_right app_switch_thumb
phc_key phc_lightning phc_layers phc_settings phc_vibrate phc_palette phc_list phc_perf_gauge
crown_config_panel_bg crown_config_section_bg crown_config_input_bg crown_config_action_button_bg
crown_inspector_preview_bg crown_picker_row_normal_bg crown_picker_row_selected_bg
crown_primary_button_bg crown_danger_button_bg crown_ghost_button_bg crown_header_mark_bg
crown_segment_selected_bg crown_segment_unselected_bg crown_panel_footer_bg
crown_gamepad_body_bg crown_gamepad_key_selector crown_gamepad_stick_selector crown_gamepad_face_selector
mouse_left mouse_right mouse_bottom keyboard_key_refined_selector keyboard_key_accent_selector
keyboard_modifier_refined_selector keyboard_modifier_single_selector keyboard_modifier_locked_selector
""".split()
ATTR_COLORS = {"colorControlNormal": "crown_text_primary", "appAccent": "ui_shell_accent",
               "appAccent20": "you_accent_20", "appAccent27": "you_accent_27"}
LOCAL_REF = re.compile(r"@(\+?id|color|dimen|drawable|string)/(\w+)")


def upstream(path):
    data = subprocess.check_output(["git", "show", f"{REVISION}:{path}"], cwd=ROOT)
    return data.decode("utf-8-sig").replace("\r\n", "\n")


def qualify(text):
    text = re.sub(r"\?attr/(\w+)", lambda m: "@color/" + ATTR_COLORS[m[1]], text)
    return LOCAL_REF.sub(r"@\1/uc_\2", text)


def values_files(files):
    # Track transitive color aliases in both themes. Leave framework @android resources alone.
    defaults = {}
    for resource_file in ("advance_setting_colors", "dimens", "colors", "you_bg_accent"):
        for node in ET.fromstring(upstream(f"{RES}/values/{resource_file}.xml")):
            if node.tag in ("dimen", "color"):
                defaults[(node.tag, node.attrib["name"])] = node.text
    night = {(node.tag, node.attrib["name"]): node.text
             for node in ET.fromstring(upstream(f"{RES}/values-night/advance_setting_colors.xml"))
             if node.tag == "color"}
    defaults[("string", "game_menu_crown_function")] = "王冠"
    for folder in ("values","values-zh-rCN"):
        for node in ET.fromstring(upstream(f"{RES}/{folder}/strings.xml")):
            if node.tag == "string":
                defaults[("string", node.attrib["name"])] = "".join(node.itertext()).replace("串流画布", "游戏画布")
    colors = {key for key in defaults if key[0] == "color" and key[1].startswith("crown_")}
    needed = set(colors)
    for text in files.values():
        needed.update((kind, name[3:]) for kind, name in LOCAL_REF.findall(text)
                      if kind in ("color", "dimen", "string"))
    queue = list(needed)
    while queue:
        key = queue.pop()
        for text in (defaults[key], night.get(key, "")):
            for ref in LOCAL_REF.findall(text):
                if ref not in needed:
                    queue.append(ref)
                    needed.add(ref)
    for folder, values in (("values", defaults), ("values-night", night)):
        doc = ET.Element("resources")
        for kind, name in sorted(needed & values.keys()):
            ET.SubElement(doc, kind, {"name": "uc_" + name}).text = qualify(values[(kind, name)])
        ET.indent(doc)
        files[f"res/{folder}/uc_theme.xml"] = ET.tostring(doc, encoding="unicode")


def edit_palette():
    # Use the actual 380dp editor's scrolling canvas card, grouped rows, dimensions and labels.
    # Replace the host's two custom widget classes with an Android Switch and a local numeric input.
    ns = "http://schemas.android.com/apk/res/android"
    ET.register_namespace("android", ns)
    android = "{" + ns + "}"
    layout = ET.fromstring(upstream(f"{RES}/layout/page_edit.xml")).find(".//ScrollView/LinearLayout")
    layout.remove(layout.find("include"))  # Title is inflated once by the shared page header.
    styles = {n.attrib["name"]: n for n in ET.fromstring(upstream(f"{RES}/values/styles.xml")) if n.tag == "style"}

    def attributes(name):
        if name == "CrownSwitchRowControl":
            return {android + "layout_width": "wrap_content", android + "layout_height": "wrap_content"}
        result = {}
        if "." in name:
            result.update(attributes(name.rsplit(".", 1)[0]))
        for item in styles[name].findall("item"):
            if item.attrib["name"].startswith("android:"):
                result[android + item.attrib["name"].split(":")[1]] = item.text
        return result

    for element in layout.iter():
        if "style" in element.attrib:
            style = element.attrib.pop("style").split("/")[1]
            element.attrib = {**attributes(style), **element.attrib}
        if element.tag.endswith(".AppSwitchView"):
            element.tag = "Switch"
        if element.tag.endswith(".NumberSeekbar"):
            element.tag = "LinearLayout"
            element.set(android+"orientation","vertical")
            element.set(android+"layout_height","wrap_content")
            element.attrib = {k:v for k,v in element.attrib.items() if "res-auto" not in k}
    return qualify(ET.tostring(layout, encoding="unicode"))


def device_layouts():
    """Extract the actual device drawings without the streaming app's custom container."""
    android = "{http://schemas.android.com/apk/res/android}"
    doc = ET.fromstring(upstream(f"{RES}/layout/page_device.xml"))
    styles = {s.get("name"): s for s in ET.fromstring(upstream(f"{RES}/values/styles.xml")) if s.tag == "style"}
    roots = {e.get(android+"id","").split("/")[-1]: e for e in doc.iter()
             if e.get(android+"id","").split("/")[-1] in ("mouse_drawing","gamepad_drawing")}
    for label in ("main","nav","numpad"):
        roots["keyboard_"+label] = ET.fromstring(upstream(f"{RES}/layout/layout_keyboard_{label}.xml"))

    def style_attrs(name):
        result = {}
        base = styles[name].get("parent",name.rpartition(".")[0]).removeprefix("@style/")
        if base in styles:
            result.update(style_attrs(base))
        for item in styles[name].findall("item"):
            key = item.get("name","")
            if key.startswith("android:"):
                result[android+key[8:]] = item.text
        return result

    result = {}
    for name, root in roots.items():
        root.attrib.pop(android+"visibility",None)
        for node in root.iter():
            style = node.attrib.pop("style","")
            if style:
                node.attrib = {**style_attrs(style.split("/")[-1]), **node.attrib}
            if node.tag == "TextView" and node.get(android+"tag"):
                node.set(android+"textColor","@color/crown_text_primary")
        result[f"res/layout/uc_{name}.xml"] = qualify(ET.tostring(root,encoding="unicode"))
    return result


def main():
    files = {f"res/drawable/uc_{name}.xml": qualify(upstream(f"{RES}/drawable/{name}.xml"))
             for name in DRAWABLES}
    title = upstream(f"{RES}/layout/crown_page_title.xml")
    title = title.replace("androidx.appcompat.widget.AppCompatImageView", "ImageView").replace("app:tint=", "android:tint=")
    files["res/layout/uc_crown_page_title.xml"] = qualify(title)
    files["res/layout/uc_edit_palette.xml"] = edit_palette()
    files.update(device_layouts())
    values_files(files)
    files["AndroidManifest.xml"] = ('<manifest xmlns:android="http://schemas.android.com/apk/res/android" '
                                    'package="io.github.unitycrown.theme"><uses-sdk android:minSdkVersion="21"/></manifest>')
    files["classes.jar"] = zip_bytes({"META-INF/MANIFEST.MF": "Manifest-Version: 1.0\r\n\r\n"})
    files["assets/unitycrown/phosphor-LICENSE.txt"] = upstream(
        "app/src/main/assets/open_source_notices/phosphor-icons-LICENSE.txt")
    dest = ROOT / "Runtime/Plugins/Android/UnityCrownTheme.aar"
    dest.write_bytes(zip_bytes(files))
    print(f"{dest.name}: {len(DRAWABLES)} drawables, {dest.stat().st_size} bytes")


if __name__ == "__main__":
    main()
