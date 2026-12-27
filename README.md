# Unity Crown Controls

在本地 Android 游戏里使用 Moonlight V+ 的王冠菜单、布局编辑器和虚拟按键。页面、键盘、控件绘制、配置数据库都运行在 Unity 的 Android Activity 内。通过系统返回键或侧滑返回打开菜单，无需悬浮窗权限。包里没有串流客户端、录屏服务或游戏资源。

## 安装和试用

1. 在 Unity Package Manager 选择 **Add package from git URL**，填入 `https://github.com/dahaox3/unity-crown-controls.git#unity-v0.4.0`。已有项目升级时保留原来的存储标识。
2. Android 使用 **Activity** 入口，最低 API 26。示例使用 Input Manager 和 uGUI。请先移除同一项目里单独导入的旧版王冠 JAR、AAR 和脚本，避免类与资源重名。
3. 从包的 Samples 导入 **Input Demo**，打开 `InputDemo.unity`，构建到 Android。轻点右键，松手后立即在中央拖动。示例会报告按下、抬起和拖动事件。用系统返回打开王冠，再按返回逐层退出。
4. 进入编辑模式可添加、重绑、复制和删除控件。长按拖动和直接拖动沿用原编辑器的操作。需要持续按住时选择开关键，开启后按下色会保留到再次点击或输入被重置。暂时隐藏不删除布局。

包已带 `Runtime/Plugins/Android/MoonlightCrown.aar`。导出脚本在 Unity 的 Gradle 工程里补齐 AndroidX、Kotlin 运行库和 Gson 依赖。首次构建需要能访问 Google Maven、Maven Central 或对应的本地缓存。游戏运行期间王冠只在进程内传递输入。

## 0.4.0 编辑器

- 从王冠菜单进入编辑模式，使用浮动工具栏添加控件、连续快绑、撤销和重做。选中控件后可调整尺寸、圆角和透明度，也可以用样式刷复制外观。
- 多选后可以对齐、等距排列、镜像复制或批量改键。手柄、FPS / TPS、MOBA 和桌面四组模板可一次添加多个控件。不需要时可整组撤销。
- 质感菜单提供磨砂微光、极简隐匿、赛博霓虹和掌机拟物。旧布局保留原有样式。打开闲置自动淡化后，首次触碰控件会恢复显示并执行按键。
- 编辑时可显示安全区边界。窗口大小变化时，控件按保存的布局重新定位。配置页支持直接新建配置，数值设置支持精确输入。

本包同步了 Moonlight V+ 的离线编辑和输入功能。屏幕采集、AI 布局、在线市场和串流服务均未引入。已有 0.3.0 工程可沿用原来的 C# 调用和配置数据库。

## 接入一个游戏

在首次场景加载前给出预设。各参数依次为存储标识、常用键、水平轴、垂直轴和两组组合键。保持原有标识和按键顺序，方便从旧版迁移。

```csharp
using UnityCrown;
using UnityEngine;

static class Controls
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Setup()
    {
        TouchControls.Configure("my-game",
            new[] { KeyCode.Space, KeyCode.LeftShift, KeyCode.Mouse1 },
            true, true, new[] { KeyCode.W, KeyCode.D },
            new[] { KeyCode.LeftShift, KeyCode.W });
        TouchControls.Install();
    }
}
```

默认情况下，首场景加载完毕会挂载王冠。若希望初始收起控件，可在 `Configure` 的最后追加 `false, false`。第一个布尔值指定首次显示，第二个指定摇杆是否使用方向键绑定。用户保存过的配置优先。旧版 Unity 布局只在本地数据库为空时导入，原有 PlayerPrefs 保留。旧版专用自定义轴可能需要重新绑定。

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
- [Runtime](Runtime) 负责事件排序、Unity 输入适配和旧布局迁移。[Editor](Editor) 仅在 Android 导出时配置本地库依赖。
- [构建与验收](Documentation~/build.md) 说明如何编译 Android 库和重跑输入测试。使用前请查阅 [来源与许可](NOTICE.md) 和 [GPL v3](LICENSE.txt)。

自 0.3.0 起，旧 Unity 菜单、悬浮球和自定义双击入口已移除。升级项目若曾调用三参数的悬浮菜单扩展，请改用上面的两参数接口。原有分支与标签仍可用于旧工程。
