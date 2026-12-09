package io.github.unitycrown;

/** Distinct local controls offered by the Crown runtime. */
final class ControlCatalog {
    final String id,title,icon,detail,section;
    ControlCatalog(String id,String title,String icon,String detail,String section){
        this.id=id;this.title=title;this.icon=icon;this.detail=detail;this.section=section;
    }
    static final ControlCatalog[] ALL={
        new ControlCatalog("key","普通按键","ic_keyboard_cute","按下触发，抬起释放","按键"),
        new ControlCatalog("toggle","开关按键","phc_key","点按切换按住和松开","按键"),
        new ControlCatalog("combo","组合键","phc_lightning","按顺序触发最多五个键","按键"),
        new ControlCatalog("move","可移动按键","ic_pan_zoom_cute","按住并移动触点","按键"),
        new ControlCatalog("dpad","十字键","phc_game_controller","四个独立方向绑定","按键"),
        new ControlCatalog("stick","模拟摇杆","ic_controller_cute","拖动控制移动方向","方向"),
        new ControlCatalog("digitalStick","数字摇杆","ic_controller_cute","四向或斜向触发按键","方向"),
        new ControlCatalog("invisibleStick","隐形摇杆","phc_hand_tap","隐藏摇杆外观","方向"),
        new ControlCatalog("invisibleDpad","隐形数字摇杆","phc_hand_tap","隐藏数字摇杆外观","方向"),
        new ControlCatalog("mouse","鼠标按键","ic_mouse_cute","映射本地鼠标输入","指针"),
        new ControlCatalog("trackpad","触控板","ic_pan_zoom_cute","滑动指针，轻点点击","指针"),
        new ControlCatalog("group","分组开关","phc_layers","切换一组控件的显隐","组合控件"),
        new ControlCatalog("wheel","快捷轮盘","phc_stack","给每个分区绑定按键或组合","组合控件"),
        new ControlCatalog("keyboard","电脑键盘","ic_keyboard_cute","打开全屏实体键盘面板","本地工具"),
        new ControlCatalog("ime","安卓键盘","phc_keyboard","调出系统输入法","本地工具"),
        new ControlCatalog("performance","性能指示器","phc_perf_gauge","显示本地帧率和帧间隔","本地工具")
    };
    static ControlCatalog get(String id){for(ControlCatalog c:ALL)if(c.id.equals(id))return c;return null;}
}
