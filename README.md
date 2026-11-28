# Unity Crown Controls

在 Android 上为 Unity 游戏添加可拖动的王冠菜单、虚拟摇杆、自定义按键与一键组合。游戏在本机运行。移动、按键和鼠标状态交给 Unity 脚本读取，无需连接串流主机。

## 安装

在 Unity Package Manager 选择 **Add package from git URL**，输入：

```text
https://github.com/dahaox3/unity-crown-controls.git#unity-v0.2.3
```

包的最低 Unity 版本为 2022.3，使用 uGUI 与传统 Input Manager。v0.2.3 增加了 Unity 6000.0.77f1 的 Android Activity 视图定位，用于横屏留边时的王冠和虚拟按键。把 **Active Input Handling** 设为 **Input Manager (Old)** 或 **Both**。在包详情的 **Samples** 里导入 **Input Demo**，打开示例场景并构建到 Android 即可试用。

## 玩家操作

- 点王冠打开菜单，进入 **编辑按键布局**。选择 **新增普通按钮**，点画布确定位置，打开属性页选择键盘、鼠标或手柄绑定。可以添加多个相同的键，也可以删光默认按键，从空白布局开始。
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

配置标识用来隔离不同游戏的本地偏好。`Configure` 中的方向、按键和组合只决定初始布局。玩家进入编辑器后可以放置其他控件和键位。实际响应取决于游戏脚本读取的输入。例如可以给横版游戏加 W 键，只有游戏处理 W 时才会产生对应动作。已有游戏可以通过 `CrownMenu.SetExtension("游戏工具", OpenMyTools)` 添加专用功能入口。

## 源码和来源

Unity 输入与 Android 菜单都附有源码。包自带编译好的 Java 插件。修改原生菜单后，可给 `Native~/Build.ps1` 传入本机的 `android.jar`、Unity Android Player 的 `classes.jar` 和 JDK 目录重新生成。

本仓库是 Moonlight V+ 的 fork。`master` 保留上游，`unity-crown` 为独立 Unity 包。编辑页复用上游 XML 布局、图标、卡片和日夜主题，控件运行与持久化接入本地 Unity。仓库中执行 `python Native~/build_theme.py` 可从固定的上游提交重建资源 AAR。组件来源与许可证见 [NOTICE](NOTICE.md) 和 [LICENSE](LICENSE.txt)。
