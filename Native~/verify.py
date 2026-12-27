# SPDX-License-Identifier: GPL-3.0-only
"""Inspect the packaged Android library without running an Android player."""
from pathlib import Path
import hashlib
import io
import re
from xml.etree import ElementTree as ET
from zipfile import ZipFile

base = Path(__file__).resolve().parent
root = base.parent
aar = root / "Runtime/Plugins/Android/MoonlightCrown.aar"


def check(condition, message):
    if not condition:
        raise ValueError(message)


with ZipFile(aar) as z:
    check(not z.testzip() and len(z.namelist()) == len(set(z.namelist())), "damaged archive")
    manifest = ET.fromstring(z.read("AndroidManifest.xml"))
    check(manifest.get("package") == "com.limelight", "wrong namespace")
    check(not any(node.tag.startswith("uses-permission") for node in manifest), "unexpected permissions")
    check(not any(node.tag in ("activity", "service", "receiver", "provider") for node in manifest.iter()), "unexpected component")
    for key in ["LICENSE.txt", "phosphor-LICENSE.txt", "NOTICE.txt"]:
        entry = "assets/unitycrown/" + key
        check(z.read(entry).replace(b"\r\n", b"\n") ==
              (base/"src/main"/entry).read_bytes().replace(b"\r\n", b"\n"), entry)
    for path in ["layout/crown_overlay", "layout/page_edit", "layout/page_super_menu",
                 "layout/page_device", "layout/layer_6_keyboard", "layout/dialog_crown_profile_name",
                 "drawable/crown_floating_bar_bg", "drawable/crown_inspector_panel_bg"]:
        check("res/" + path + ".xml" in z.namelist(), path)
    check(b"com.limelight.local.CrownBridge" in z.read("proguard.txt"), "consumer keep rules")
    with ZipFile(io.BytesIO(z.read("classes.jar"))) as classes:
        actual = {name for name in classes.namelist() if name.endswith(".class")}
        check(all(name.startswith("com/limelight/") for name in actual), "foreign classes")
        for key in ("Game", "local/CrownBridge", "local/LocalMenu", "local/PlayerTouch",
                    "local/InitialControls", "local/InitialPlacement", "binding/input/advance_setting/element/ElementController",
                    "binding/input/advance_setting/element/DigitalSwitchButton",
                    "binding/input/advance_setting/element/CrownBatchOps",
                    "binding/input/advance_setting/element/CrownEditHistoryManager",
                    "binding/input/advance_setting/element/CrownFloatingToolbarController",
                    "binding/input/advance_setting/element/CrownSurfaceRenderer",
                    "binding/input/advance_setting/element/CrownTemplateBundles"):
            check("com/limelight/" + key + ".class" in actual, key)
        check("com/limelight/local/ProfileImporter.class" not in actual, "old importer packaged")
        check(not any(name.startswith("com/limelight/nvstream/") for name in actual), "unexpected stream code")
        check(not any("/advance_setting/ai/" in name or name.endswith("Test.class")
                      for name in actual), "unexpected AI or test code")

editor = (root/"Editor/CrownGradle.cs").read_text(encoding="utf-8-sig")
gradle = (base/"build.gradle").read_text(encoding="utf-8-sig")
for dependency in re.findall(r"implementation '([^']+)'", gradle):
    check(dependency in editor, "missing dependency " + dependency)
print("OK", len(actual), "classes", hashlib.sha256(aar.read_bytes()).hexdigest())
