# Unity Crown Controls

在 Android 上为 Unity 游戏添加可拖动的王冠菜单、虚拟摇杆、自定义按键与一键组合。游戏在本机运行。移动、按键和鼠标状态交给 Unity 脚本读取，无需连接串流主机。

## 安装

在 Unity Package Manager 选择 **Add package from git URL**。使用含图示换键、触摸板和王冠双击入口的版本时，粘贴以下地址。

```text
https://github.com/dahaox3/unity-crown-controls.git#unity-v0.2.4-rc.1
```

`unity-v0.2.4-rc.1` 固定到本次验收的提交。需要原稳定版时可固定到 `unity-v0.2.3`。

包的最低 Unity 版本为 2022.3，使用 uGUI 与传统 Input Manager。v0.2.3 增加了 Unity 6000.0.77f1 的 Android Activity 视图定位，用于横屏留边时的王冠和虚拟按键。把 **Active Input Handling** 设为 **Input Manager (Old)** 或 **Both**。在包详情的 **Samples** 里导入 **Input Demo**，打开示例场景并构建到 Android 即可试用。

## 玩家操作

- 点王冠打开 **编辑按键布局**。新增普通按键后，在属性页打开 **更改绑定 → 鼠标**，直接点鼠标图上的左右键、滚轮或侧键，再点 **应用**。所选部位会高亮。键盘分为主键区、导航区、数字区，也可以切到手柄或搜索。组合键按点选顺序编号，长列表可横滑。
- 在 **触控输入 → 指针模式** 选择 **触摸板指针**。滑动移动光标，抬手换位置能接着移动。轻点左击、双指轻点右击、双指滑动滚动，长按约 650 毫秒后滑动可拖放。空白黑边也能用作触摸板，黑边上的虚拟键优先接收按压。选择 **直接触摸** 可恢复点按指尖落点。
- 触摸板页可调指针速度和滚动速度，也可选择 **仅移动指针**。打开 **双击按住拖动** 后可以调整双击间隔，默认为 125 毫秒。这些设置在下次启动时恢复。
- 控件库还提供开关、可移动按钮、十字键、数字和模拟摇杆、隐形摇杆、组合键、轮盘与分组按钮。组合键按顺序按下，抬起时逆序释放。分组可以控制一批按键的显隐。
- 在编辑画布上，开启 **长按移动按键** 后，按住控件再拖到目标位置。关闭后可以直接拖动。双指可缩放，也可以在属性页调整位置、尺寸、图层和颜色。完成后点 **保存布局**。
- 横屏游戏的 Unity 画面居中留边时，王冠和虚拟按键都可以放进两侧黑边。旧布局按原游戏画面定位，拖动过的按键会记住新的全屏位置。
- 在 **切换配置** 里新建、复制、命名和管理布局。支持用本地文件或剪贴板交换 Unity 王冠配置。旧版的单手、双手档案会迁移。Moonlight V+ 的社区配置使用另一套文件格式。

## 接入游戏

把脚本原来读取的键盘、轴和鼠标调用接到 `UnityCrown.TouchControls`。例如在原本处理移动的地方使用：

```csharp
using UnityCrown;
using UnityEngine;

// 在 Update 中，或在自己的输入适配器里读取。
float x = TouchControls.GetAxis("Horizontal");
float y = TouchControls.GetAxis("Vertical");
bool pressed = TouchControls.GetKeyDown(KeyCode.Space);
bool held = TouchControls.GetKey(KeyCode.LeftShift);
bool released = TouchControls.GetKeyUp(KeyCode.Space);
```

可在启动时先选定游戏要用的按键和方向，再安装控制器。例如一个使用 WASD 和冲刺的游戏可以这样初始化：

```csharp
TouchControls.Configure(
    "my-game-controls-v1",
    new[] { KeyCode.Space, KeyCode.LeftShift, KeyCode.Q, KeyCode.E, KeyCode.Escape },
    true, true,
    new[] { KeyCode.LeftShift, KeyCode.W },
    new[] { KeyCode.LeftShift, KeyCode.D });
TouchControls.Install();
CrownMenu.Install();
```

配置标识用来隔离不同游戏的本地偏好。`Configure` 中的方向、按键和组合只决定初始布局。玩家进入编辑器后可以放置其他控件和键位。实际响应取决于游戏脚本读取的输入。例如可以给横版游戏加 W 键，只有游戏处理 W 时才会产生对应动作。

用 `SetExtension` 接入游戏自己的工具面板。第二个参数绑定王冠主菜单中的入口，第三个参数绑定浮动王冠的双击操作。

```csharp
CrownMenu.SetExtension("游戏工具", OpenMyTools, OpenQuickPanel);
```

`OpenMyTools` 和 `OpenQuickPanel` 由游戏项目提供。使用两参数的 `SetExtension("游戏工具", OpenMyTools)` 可仅注册菜单入口。启用双击后，单击按 Android 的系统双击时限确认，拖动会取消本次点击。

### 使用 Input System 的 uGUI

可在 Unity Package Manager 使用下方 Git 地址试用适配器。

```text
https://github.com/dahaox3/unity-crown-controls.git#fix/input-system-relative-pointer-timing
```

项目装有 Input System 1.7.0 或更新版本时，可用 `CrownInputSystemPointer` 将王冠的相对指针接到 `InputSystemUIInputModule`。将 **Active Input Handling** 设为 **Both**，将 Input System 的 **Update Mode** 设为 **Process Events In Dynamic Update**，再把 **Unity Crown → Input System Pointer** 组件添加到场景的 EventSystem。自定义 UI 操作需要绑定虚拟鼠标可匹配的控件，例如 `<Mouse>/position` 和 `<Mouse>/leftButton`。

适配器在 Input System 处理动态帧前送入虚拟鼠标状态，`TouchControls` 的鼠标边沿与 uGUI 的按下和释放可以在同一帧读取。切回 **直接触摸** 时，触摸继续走项目自己的输入模块。传统 `StandaloneInputModule` 项目可直接使用包内已有的相对指针支持。

## 源码和来源

Unity 输入与 Android 菜单都附有源码，包内带编译好的 JAR 和 AAR。原生窗口以实际 Android Surface 缓冲区和游戏显示区域换算直接触点。相对指针同时接入 `TouchControls` 和传统 uGUI 的 `StandaloneInputModule`。切回直接触摸时恢复原有 uGUI 输入提供器。

在包含上游 `master` 历史的仓库中，使用 Python 3.9 或更高版本重建主题，再用 PowerShell 和 Unity Android 工具链编译 JAR。下例中的三个变量分别指向本机的 Android 平台 JAR、Unity Android Player 的 `Variations/il2cpp/Release/Classes/classes.jar` 以及 JDK 目录。

```powershell
python -B Native~/build_theme.py
& ./Native~/Build.ps1 -AndroidJar $androidJar -UnityClasses $unityClasses -Jdk $jdk
```

**Input Demo** 是纯色示例。它显示游戏读取的指针坐标、滚动量和鼠标键状态，并将标准 uGUI 收到的点击、拖动与滚动写入日志。可用以下操作回归。

1. 把一个普通按键改成鼠标图上的 X1，保存后按住它，检查示例中的 X1 状态。也可在 **发送组合键** 中跨主键区、导航区、小键盘、手柄和鼠标选择五个键，横滑核对编号。
2. 切到 **触摸板指针**，先滑动，再把手指换到别处轻点，核对点击落在刚停下的光标处。测双指轻点、滚动和长按拖动时，观察对应的 uGUI 日志。再按住一个虚拟键，同时用另一指操作指针。
3. 使用横屏留边的宿主时，可把王冠和虚拟键移进黑边。对比直接模式下的中央落点，以及触摸板模式下从空黑边起手的位移。隐藏或改绑后冷启动，再检查布局和指针模式。

本仓库是 Moonlight V+ 的 fork。`master` 保留上游，`unity-crown` 为独立 Unity 包。编辑页复用上游 XML 布局、图标、卡片和日夜主题，控件运行与持久化接入本地 Unity。仓库中执行 `python Native~/build_theme.py` 可从固定的上游提交重建资源 AAR。组件来源与许可证见 [NOTICE](NOTICE.md) 和 [LICENSE](LICENSE.txt)。
