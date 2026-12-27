# Unity Crown Controls

在本地 Android 游戏里使用 Moonlight V+ 的王冠菜单、布局编辑器和虚拟按键。页面、键盘、控件绘制、配置数据库都运行在 Unity 的 Android Activity 内。通过系统返回键或侧滑返回打开菜单，无需悬浮窗权限。包里没有串流客户端、录屏服务或游戏资源。

## 安装和试用

1. 在 Unity Package Manager 选择 **Add package from git URL**，填入 `https://github.com/dahaox3/unity-crown-controls.git#unity-v0.5.0`。
2. Android 使用 **Activity** 入口，最低 API 26。示例使用 Input Manager 和 uGUI。请先移除同一项目里单独导入的旧版王冠 JAR、AAR 和脚本，避免类与资源重名。
3. 从包的 Samples 导入 **Input Demo**，打开 `InputDemo.unity`，构建到 Android。轻点右键，松手后立即在中央拖动。示例会报告按下、抬起和拖动事件。用系统返回打开王冠，再按返回逐层退出。
4. 进入编辑模式可添加、重绑、复制和删除控件。长按拖动和直接拖动沿用原编辑器的操作。需要持续按住时选择开关键，开启后按下色会保留到再次点击或输入被重置。暂时隐藏不删除布局。

包已带 `Runtime/Plugins/Android/MoonlightCrown.aar`。导出脚本在 Unity 的 Gradle 工程里补齐 AndroidX、Kotlin 运行库和 Gson 依赖。首次构建需要能访问 Google Maven、Maven Central 或对应的本地缓存。游戏运行期间王冠只在进程内传递输入。

## 0.5.0 编辑器

- 使用浮动工具栏添加控件、连续快绑、撤销和重做。选中控件后可调整尺寸、圆角和透明度，也可以用样式刷复制外观。拖动边角或精确输入位置后，旋转屏幕再转回，保留最新编辑的尺寸和位置。
- 多选后可以对齐、等距排列、镜像复制或批量改键。手柄、FPS / TPS、MOBA 和桌面模板可整组添加、撤销和重做。同一配置里还留有这个模板的控件时，再次添加需要确认。确认后两组位置可能重合。桌面模板的 `DEL` 向前删除，退格请绑定 `Backspace`。
- 质感菜单提供磨砂微光、极简隐匿、赛博霓虹和掌机拟物。开启闲置淡化后，持续按住或锁定的控件保持亮起。轻触已经淡化的按键会立即执行按键动作。
- 编辑时可显示安全区边界。配置页支持直接新建配置，数值设置支持精确输入。

本包同步了 Moonlight V+ 的离线编辑和输入功能。屏幕采集、AI 布局、在线市场和串流服务均未引入。

## 接入一个游戏

在第一次挂载王冠前调用 `Configure`。只需要一个空格键时，使用 `TouchControls.Configure(new[] { KeyCode.Space });` 即可。下面的示例还启用了双轴摇杆、左 Shift、鼠标右键和两组组合键。

```csharp
using UnityCrown;
using UnityEngine;

static class Controls
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup()
    {
        TouchControls.Configure(
            new[] { KeyCode.Space, KeyCode.LeftShift, KeyCode.Mouse1 },
            horizontal: true, vertical: true,
            combo0: new[] { KeyCode.W, KeyCode.D },
            combo1: new[] { KeyCode.LeftShift, KeyCode.W });
        TouchControls.Install();
    }
}
```

首场景加载完毕时王冠会自动挂载。Android 本地数据库为空时，按可用画面生成双手和单手两套布局，另保留一个空白配置。默认选中双手布局，单手布局中的左 Shift 为开关键。后续启动沿用本应用的原生配置，修改代码中的预设不会重置已保存的布局。

- `actions` 按顺序生成按键。`combo0` 和 `combo1` 各最多 5 个键，省略、传 `null` 或空数组均不创建对应按钮。组合键与普通键分别占位。
- `horizontal` 和 `vertical` 控制摇杆的两个轴。默认用 A/D、W/S，传 `arrows: true` 可换成方向键。传 `initiallyVisible: false` 可在首次运行时隐藏控件。
- 支持常用键盘键（含 F1 至 F15）、`Mouse0` 至 `Mouse4`、`JoystickButton0` 至 `JoystickButton14` 及相应的 `Joystick1Button` 别名。传入不支持的键、在同一数组内重复绑定或组合键超长时，`Configure` 会抛出 `ArgumentException`，保留上一次有效预设。具体映射见 [UnityKeys.cs](Runtime/UnityKeys.cs)。
- 带 `settingsId` 的两个旧重载会转发到新接口。该字符串不再参与存储，王冠也不再读取 Unity `PlayerPrefs` 中的旧布局。

| 读取目标 | 接口 |
| --- | --- |
| 按键与组合键 | `TouchControls.GetKey`、`GetKeyDown`、`GetKeyUp` |
| 指针和滚轮 | `mousePosition`、`mouseScrollDelta`、`GetMouseButton`、`GetMouseButtonDown`、`GetMouseButtonUp` |
| 方向和模拟输入 | `GetAxis`、`GetAxisRaw`、`leftStick`、`rightStick`、`triggers`、`controllerButtons` |
| 虚拟设备状态 | `virtualMouseButtons`、`TryGetPointer`、`inputString` |

使用 Input Manager 时把需要虚拟按键参与的脚本读取点接到上表的接口。已有物理键盘和鼠标仍由 Unity 读取。默认直接触摸优先经 Unity Player 的本地接口进入触摸系统，该接口不可用时使用单指指针路径。触控板使用相对位移。按住虚拟右键后，中央拖动仅移动指针，避免附带左击。

对于使用 `StandaloneInputModule` 的 uGUI，虚拟指针接管期间会临时替换输入来源并在恢复直触时归还。使用 Input System 1.7+ 的项目可在需要的场景添加 `CrownInputSystemPointer`，它在动态更新前向 Input System 发送虚拟鼠标事件。避免在同一个项目内另设一条重复发送鼠标事件的桥。仅启用新输入系统时，脚本接口返回虚拟状态，实体设备由项目自己的 Input System 处理。键盘和手柄动作需由项目按自己的绑定读取。

## 扩展菜单

调用 `CrownMenu.SetExtension("工具", OpenTools)` 注册唯一的扩展入口。回调由 Unity 主线程执行。调用 `CrownMenu.SetExtension("", null)` 可移除入口。由游戏自行管理设置和存档。沿用原生页面时，在 Android 主线程调用 `CrownBridge.host(activity)`，用 `Game.presentExtension(page)` 打开 `SuperPageLayout`，返回行为交给原页面栈。

## 源码与验证

- [Native~](Native~) 包含原生库源码、资源及 Gradle 工程。源自 [Moonlight V+ 的固定提交](https://github.com/qiin2333/moonlight-vplus/tree/ea5c87ef6bcf73c8d670ae93141e9c7e78870d3c)。主菜单保留配置、编辑与本地选项，隐藏断开串流和本地无对应设备的命令。原版依赖屏幕取色的场景使用主题色。
- [Runtime](Runtime) 负责初始键位校验、事件排序和 Unity 输入适配。[Editor](Editor) 仅在 Android 导出时配置本地库依赖。
- [构建与验收](Documentation~/build.md) 说明如何编译 Android 库和重跑输入测试。使用前请查阅 [来源与许可](NOTICE.md) 和 [GPL v3](LICENSE.txt)。
