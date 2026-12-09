# ManorLand 王冠适配

仓库根目录是 ManorLand 在 Unity 6000.3.11f1 中使用的王冠 UPM 包，基线标签为 `unity-v0.2.4-rc.1`。此目录保留游戏侧接入文件的原相对路径。

在已有的 ManorLand 移植工程中使用仓库根目录作为本地 UPM 包，将本目录的 `Formal/Assets` 内容合并到工程对应位置。已有 link.xml 时合并其中的保留项。游戏侧程序集引用本作的 `ManorLand.Game.dll` 和 `ManorLand.Legacy.dll`。首次编译王冠后，可用 `tools/Connect-ManorInput.ps1` 将原游戏输入与显示设置接到王冠。

`controls/android/GamePanel.java` 对应随附的 `ManorGamePanel.jar`。游戏工具使用 `Resources/ManorPort/ToolsIndex.json` 中的标识与上限；需要从原工程重新生成时，运行 `tools/tools-index.py` 并提供工程的脚本类型映射。
