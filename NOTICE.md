# 来源与许可证

Unity Crown Controls 从 qiin2333/moonlight-vplus 的版本 `59b946e59a13eb87ed062c4422a834766b2b7872` 建立，随附 GNU GPL v3 许可证。

- 四向数字摇杆参考上游方向绑定和按下、松开的切换逻辑。[DigitalStick.kt](https://github.com/qiin2333/moonlight-vplus/blob/59b946e59a13eb87ed062c4422a834766b2b7872/app/src/main/java/com/limelight/binding/input/advance_setting/element/DigitalStick.kt)
- 最多五键的组合沿用按序按下、逆序释放的语义，输出适配为本地 Unity 输入。[DigitalCombineButton.kt](https://github.com/qiin2333/moonlight-vplus/blob/59b946e59a13eb87ed062c4422a834766b2b7872/app/src/main/java/com/limelight/binding/input/advance_setting/element/DigitalCombineButton.kt)
- `Native~/EditGrid.java` 由 Moonlight V+ 的编辑网格移植，适配了 Unity Surface 的位置和缩放。[EditGridView.kt](https://github.com/qiin2333/moonlight-vplus/blob/59b946e59a13eb87ed062c4422a834766b2b7872/app/src/main/java/com/limelight/binding/input/advance_setting/element/EditGridView.kt)
- 配置切换、编辑和暂时隐藏按键的菜单依据上游王冠工作流重新接入 Android 与 Unity。[王冠功能说明](https://github.com/qiin2333/moonlight-vplus/blob/59b946e59a13eb87ed062c4422a834766b2b7872/docs/VPLUS_FEATURES.md)
