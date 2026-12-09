package io.github.unitycrown;

import android.content.res.ColorStateList;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.StateListDrawable;
import android.text.InputType;
import android.view.View;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.SeekBar;
import android.widget.Switch;
import android.widget.TextView;

/** Bind the original Moonlight V+ page_edit rows to the local Unity editor. */
final class LayoutPalette {
    private static final String[][] ROWS = {
        {"digital_common_button","key"}, {"digital_switch_button","toggle"}, {"digital_movable_button","move"},
        {"pad","dpad"}, {"analog_stick","stick"}, {"digital_stick","digitalStick"},
        {"invisible_analog_stick","invisibleStick"}, {"invisible_digital_stick","invisibleDpad"},
        {"simplify_performance","performance"}, {"digital_combine_button","combo"}, {"wheel_pad","wheel"},
        {"group_button","group"}
    };

    static void populate(CrownPanel menu) {
        CrownStyle style = menu.s;
        View palette = menu.activity.getLayoutInflater().inflate(style.id("layout","edit_palette"),menu.body,false);
        menu.body.addView(palette);
        bindSwitch(menu,palette,"page_edit_drag_edit_switch","longPressMove");
        bindSwitch(menu,palette,"page_edit_alignment_snap_switch","snap");
        LinearLayout grid = palette.findViewById(style.id("id","page_edit_edit_grid_width"));
        bindGrid(menu,grid);
        for (String[] row : ROWS) {
            View add = palette.findViewById(style.id("id","page_edit_add_"+row[0]));
            add.setOnClickListener(view -> menu.choose("add:"+row[1]));
        }
        menu.section("键盘与鼠标");
        for (String control : new String[]{"mouse","trackpad","keyboard","ime"}) {
            ControlCatalog item = ControlCatalog.get(control);
            if (item != null) menu.line(item.icon,"新增"+item.title,item.detail,"新增"+item.title,()->menu.choose("add:"+control));
        }
    }

    private static void bindSwitch(CrownPanel menu,View host,String name,String field) {
        Switch button = host.findViewById(menu.s.id("id",name));
        button.setChecked(menu.state.optInt(field,1)!=0);
        int accent = menu.s.color("ui_shell_accent",0xffff6b9d,0xffff8bb4);
        StateListDrawable track = new StateListDrawable();
        track.addState(new int[]{android.R.attr.state_checked},track(menu.s,(accent&0x00ffffff)|0xd1000000));
        track.addState(new int[0],track(menu.s,(accent&0x00ffffff)|0x28000000));
        button.setShowText(false);
        button.setSplitTrack(false);
        button.setThumbTextPadding(0);
        button.setSwitchMinWidth(menu.s.dp(36));
        button.setTrackTintList(null);
        button.setThumbTintList(null);
        button.setThumbResource(menu.s.id("drawable","app_switch_thumb"));
        button.setTrackDrawable(track);
        button.setOnCheckedChangeListener((v,on)->menu.send("appearance:"+field+":"+(on?1:0)));
    }

    private static GradientDrawable track(CrownStyle s,int fill) {
        GradientDrawable shape = new GradientDrawable();
        shape.setSize(s.dp(36),s.dp(26));
        shape.setCornerRadius(s.dp(13));
        shape.setStroke(Math.max(1,s.dp(.75f)),(fill&0x00ffffff)|0x75000000);
        shape.setColor(fill);
        return shape;
    }

    private static void bindGrid(CrownPanel menu,LinearLayout group) {
        CrownStyle s = menu.s;
        int current = menu.state.optInt("gridWidth",1);
        LinearLayout row = s.row();
        group.addView(row);
        row.addView(s.text("网格宽度",12,s.muted(),false),s.weighted(-2));
        TextView minus = s.button("−","减小网格宽度","crown_ghost_button_bg",()->setGrid(menu,current-1));
        row.addView(minus,new LinearLayout.LayoutParams(s.dp(34),s.dp(34)));
        TextView number = s.button(Integer.toString(current),"输入网格宽度","crown_config_input_bg",()->{
            EditText input = new EditText(menu.activity);
            input.setSingleLine(true);
            input.setInputType(InputType.TYPE_CLASS_NUMBER);
            input.setText(Integer.toString(current));
            input.selectAll();
            s.dialog().setTitle("网格宽度（1–100）").setView(input).setNegativeButton("取消",null)
                .setPositiveButton("应用",(dialog,which)->{
                    try { setGrid(menu,Integer.parseInt(input.getText().toString())); }
                    catch (NumberFormatException ex) { menu.notice("请输入有效的整数"); }
                }).show();
        });
        row.addView(number,new LinearLayout.LayoutParams(s.dp(48),s.dp(32)));
        TextView plus = s.button("+","增加网格宽度","crown_ghost_button_bg",()->setGrid(menu,current+1));
        row.addView(plus,new LinearLayout.LayoutParams(s.dp(34),s.dp(34)));
        SeekBar slider = new SeekBar(menu.activity);
        int accent = s.color("ui_shell_accent",0xffff6b9d,0xffff8bb4);
        slider.setProgressTintList(ColorStateList.valueOf(accent));
        slider.setThumbTintList(ColorStateList.valueOf(accent));
        slider.setMax(99);
        slider.setProgress(current-1);
        slider.setContentDescription("网格宽度滑块");
        group.addView(slider,new LinearLayout.LayoutParams(-1,s.dp(26)));
        slider.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
            public void onStartTrackingTouch(SeekBar v) {}
            public void onProgressChanged(SeekBar v,int value,boolean user) { if(user) number.setText(Integer.toString(value+1)); }
            public void onStopTrackingTouch(SeekBar v) { setGrid(menu,v.getProgress()+1); }
        });
    }

    private static void setGrid(CrownPanel menu,int value) {
        menu.send("appearance:gridWidth:"+Math.max(1,Math.min(100,value)));
    }
}
