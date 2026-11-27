# Unity Crown Controls

在 Android 上为 Unity 游戏添加可拖动的王冠菜单、虚拟摇杆、自定义按键与一键组合。游戏在本机运行。移动、按键和鼠标状态交给 Unity 脚本读取，无需连接串流主机。

## 安装

在 Unity Package Manager 选择 **Add package from git URL**，输入：

```text
https://github.com/dahaox3/unity-crown-controls.git#unity-crown
```

目标环境为 Unity 2022.3 LTS 和 Android，使用 uGUI 与传统 Input Manager。把 **Active Input Handling** 设为 **Input Manager (Old)** 或 **Both**。在包详情的 **Samples** 里导入 **Input Demo**，打开示例场景并构建到 Android 即可试用。

## 玩家操作

- 点 **♛ 王冠** 打开菜单。拖动王冠可以让它避开游戏按钮。
- 选择双手或单手配置。可暂时隐藏屏幕按键，保留原本的触摸操作。
- 进入 **编辑布局**，在游戏上点选或拖动控件。再点王冠，可调整选中控件的大小、按键绑定和配置的透明度，保存、取消或还原布局。
- **组合键**有两个快捷槽。每个槽可以绑定一到五个按键。按下时依次触发，抬起时按相反顺序释放。一个键也能单独作为快捷操作。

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

配置标识用来隔离不同游戏或不同方案的本地偏好。横版游戏可关闭纵轴。已有游戏也可以通过 `CrownMenu.SetExtension("游戏工具", OpenMyTools)` 在王冠中添加入口。把游戏自己的函数传给第二个参数。

## 源码和来源

Unity 输入与 Android 菜单都附有源码。包自带编译好的 Java 插件。修改原生菜单后，可给 `Native~/Build.ps1` 传入本机的 `android.jar`、Unity Android Player 的 `classes.jar` 和 JDK 目录重新生成。

本仓库是 Moonlight V+ 的 fork。`master` 保留上游，`unity-crown` 为独立 Unity 包。此移植针对本地键位、布局、快速隐藏与组合输入。Moonlight 社区商店的档案格式、串流协议和远端输入服务属于上游应用。组件来源与许可证见 [NOTICE](NOTICE.md) 和 [LICENSE](LICENSE.txt)。
