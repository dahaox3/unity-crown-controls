# 构建与验证

## 原生库

使用 JDK 17、Android SDK 36、Build Tools 36.0.0 和 Gradle 8.13。Android Gradle Plugin 为 8.10.0，Kotlin 插件为 2.1.0。设置 `ANDROID_HOME` 或在 `Native~/local.properties` 配置本地 SDK 路径。该文件由 Git 忽略。

在仓库根目录用 PowerShell 构建并更新包内 AAR。

```powershell
gradle -p "Native~" assembleRelease testReleaseUnitTest
if ($LASTEXITCODE) { throw "Gradle failed" }
Copy-Item -LiteralPath 'Native~/build/outputs/aar/moonlight-crown-release.aar' -Destination 'Runtime/Plugins/Android/MoonlightCrown.aar'
python "Native~/verify.py"
```

原生单元测试覆盖多选布局的批量计算。检查器会验证 AAR 的清单、Java 类、许可文件、资源和本地接入点。源码放在以 `~` 结尾的目录，Unity 只导入包内已编译的 AAR。改动依赖版本时，记得让 `Editor/CrownGradle.cs` 和 `Native~/build.gradle` 保持一致。

## 输入协议测试

Windows 上需要 Python 3.10+、.NET Framework 4.8 和带 Android Build Support 的 Unity 6。将 `UNITY_EDITOR_DATA` 设为 Unity 安装中 `Editor/Data` 的绝对路径，也可显式指定 `--editor-data`。测试与两个运行时文件一同编译，引用 Unity Android 的实际托管模块。运行产物留在被忽略的 `Tests~/runs` 目录。

```powershell
python "Tests~/run.py"
```

本轮 18 组测试、612 个断言，覆盖按键短按、连续按下和抬起、五个鼠标键、按住拖动、直接触摸接管、滚轮、文字、组合键、手柄、溢出保护和失焦清理。

## 安卓样例

1. 导入 **Input Demo**，选中场景，使用 Android Activity 入口、API 26+、ARM64、IL2CPP 和 OpenGL ES 3。菜单通过系统返回打开。虚拟控件只在 Android Player 中创建。
2. 用普通右键点一下，日志应各有一次 `Right pressed` 和 `Right released`。不应产生左键事件。直接在中央拖动，第一次触摸就应移动指针。再次按右键，应使用刚才停留的坐标。
3. 配置一个绑定右键的开关键。第一次点击后按下色应保留，移动指针只拖动。再次点击后熄灭并抬起。按住独立的键盘键时，另一根手指仍可在中央操作。隐藏按键、切换配置或切出应用后检查有没有卡键。
4. 验证系统返回、嵌套页面返回、控件新建、改绑、复制、删除、显隐和冷启动。检查插件清单没有申请悬浮窗和网络权限。
5. 导出 Gradle 工程时，`unityLibrary/libs` 应带有 `MoonlightCrown.aar`，库模块的构建脚本应只有一段依赖声明。可运行 `gradle :launcher:assembleDebug` 构建独立样例。

## 从 0.3.0 升级的回归检查

使用独立测试应用，在 0.3.0 上保存布局。保持包名、签名和存储标识，用 0.4.0 覆盖安装，保留应用数据。

1. 检查原配置、按键和外观。验证两指先后按下、先按下的手指先离开、触摸取消和锁定键解锁时的输入顺序。
2. 依次添加四种模板，检查整组撤销和重做。复制、删除、多选对齐和连续快绑后再撤销。更换主题、改键后结束编辑。
3. 新建配置时先尝试空名称，再输入有效名称。验证精确输入拒绝越界值并保存有效值。切回原配置，结束进程再启动，核对主题、键值及配置列表。
4. 开启闲置淡化，等控件淡化后轻点一次，检查是否立即收到完整的按下和抬起。再测试隐藏、恢复和直接拖动。
5. 横屏转竖屏再转回，并连续两次调整画布大小。等待布局完成后比较控件的实际触摸位置和预期位置，确认竖屏底部可用、横屏位置恢复、持久化布局未被临时尺寸覆盖。

不同播放器的本地触摸入口可能不同，升级 Unity 时建议重跑这些检查。
