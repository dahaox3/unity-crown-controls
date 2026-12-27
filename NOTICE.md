# 来源与许可证

本项目基于 [qiin2333/moonlight-vplus](https://github.com/qiin2333/moonlight-vplus/tree/ea5c87ef6bcf73c8d670ae93141e9c7e78870d3c) 的 `ea5c87ef6bcf73c8d670ae93141e9c7e78870d3c`，按仓库所附 [GNU GPL v3](LICENSE.txt) 提供。原作者和贡献者保留各自的版权与署名。

- [王冠上游源码](https://github.com/qiin2333/moonlight-vplus/tree/ea5c87ef6bcf73c8d670ae93141e9c7e78870d3c/app/src/main/java/com/limelight/binding/input/advance_setting) 包括配置数据库、设备选择、编辑器、控件、键盘及页面栈。原生源码与引用的 XML 资源放在 [Native~/src/main](Native~/src/main)。
- 2026 年 12 月 27 日，Unity 0.4.0 在 0.3.0 的本地适配基础上同步编辑器、配置页、控件样式与触控板滚动，修正离线模板和画布尺寸变更后的触点位置。主要改动有 Android 宿主和生命周期、本地输入事件、配置导入、手势分流、取消和焦点清理、离线菜单与通用扩展入口。原样复用的上游文件保留原文，修改过的部分可用上游提交对照。
- 2026 年 12 月 27 日，Unity 0.5.0 将初始布局生成移到 Android 端，移除对旧 Unity 布局的读取，调整按键映射、编辑历史、窗口变化后的定位、闲置淡化和模板重复添加提示。上游基线保持不变。
- [Phosphor 图标的 MIT 许可](Native~/src/main/assets/unitycrown/phosphor-LICENSE.txt) 随库放在 `assets/unitycrown`。
- C# 的配置模型、输入示例和可选指针适配器承接原 Unity 分支。其余运行桥接和构建导出代码见 [Runtime](Runtime) 与 [Editor](Editor)。
- AndroidX、Kotlin 标准库和 Gson 由使用项目的 Gradle 解析。具体依赖版本见 [原生构建文件](Native~/build.gradle) 和 [导出脚本](Editor/CrownGradle.cs)。
