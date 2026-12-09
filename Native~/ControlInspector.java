package io.github.unitycrown;

import android.app.AlertDialog;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.RectF;
import android.graphics.Typeface;
import android.text.InputFilter;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.view.inputmethod.EditorInfo;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.SeekBar;
import android.widget.TextView;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.LinkedHashSet;
import java.util.Locale;
import org.json.JSONArray;
import org.json.JSONObject;

final class ControlInspector {
    private final CrownPanel menu;
    private final CrownStyle s;
    ControlInspector(CrownPanel menu){this.menu=menu;s=menu.s;}
    private LinearLayout card(String title){
        LinearLayout box=s.column();s.bg(box,"crown_config_section_bg");s.pad(box,11,7);
        if(!title.isEmpty())box.addView(s.text(title,13,s.accent(),true));
        s.addFull(menu.body,box,6);return box;
    }
    void header(){
        LinearLayout row=menu.header;
        s.pad(row,4,3);
        android.widget.FrameLayout mark=new android.widget.FrameLayout(menu.activity);
        s.bg(mark,"crown_header_mark_bg");
        android.widget.ImageView crown=s.icon("phc_crown");
        crown.setImageTintList(android.content.res.ColorStateList.valueOf(s.accent()));
        mark.addView(crown,new android.widget.FrameLayout.LayoutParams(s.dp(20),s.dp(20),Gravity.CENTER));
        row.addView(mark,new LinearLayout.LayoutParams(s.dp(34),s.dp(34)));s.gap(row,10);
        ControlCatalog item=ControlCatalog.get(menu.selectedType());
        TextView title=s.text("类型："+(item==null?menu.selectedType():item.title),16,s.ink(),true);
        row.addView(title,s.weighted(-2));
        android.widget.ImageView trash=s.icon("ic_delete");s.pad(trash,9,9);s.bg(trash,"crown_danger_button_bg");
        trash.setImageTintList(android.content.res.ColorStateList.valueOf(s.danger()));
        row.addView(trash,new LinearLayout.LayoutParams(s.dp(40),s.dp(40)));
        s.activate(trash,"删除选中控件",()->menu.confirm("删除“"+menu.selectedLabel()+"”？",()->{menu.send("remove");menu.go(CrownPanel.Page.EDITOR);}));
    }
    void render(){
        if(menu.selected().isEmpty()){menu.line("ic_add","选择一个控件","","返回控件库",()->menu.go(CrownPanel.Page.EDITOR));return;}
        String label=menu.selectedLabel();
        Preview preview=new Preview();s.bg(preview,"crown_inspector_preview_bg");
        LinearLayout.LayoutParams previewLp=new LinearLayout.LayoutParams(-1,s.dp(84));previewLp.topMargin=s.dp(7);previewLp.bottomMargin=s.dp(4);menu.body.addView(preview,previewLp);
        LinearLayout properties=card("基础信息");
        s.addFull(properties,s.text("显示文本",13,s.ink(),true),4);
        TextView name=s.button(label.isEmpty()?"输入显示文本":label,"编辑显示文本","crown_config_input_bg",
            ()->menu.ask("显示文本","最多 16 个字符",label,16,v->menu.send("rename:"+v)));
        name.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);s.pad(name,8,4);s.addFull(properties,name,5);
        bindingRows();
        LinearLayout geo=card("位置和尺寸");
        pair(geo,"X","x",0,menu.state.optInt("canvasWidth",1920),"Y","y",0,menu.state.optInt("canvasHeight",1080));
        pair(geo,"宽度","width",24,Math.max(24,menu.state.optInt("canvasWidth",1920)),"高度","height",24,Math.max(24,menu.state.optInt("canvasHeight",1080)));
        s.addFull(geo,s.line("phc_action_edit","放到画布","点选画布位置","放到画布",menu::placeOnCanvas),4);
        LinearLayout looks=card("外观样式");
        pair(looks,"圆角","radius",0,100,"厚度","thickness",0,40);
        number(looks,"图层","layer",0,100,0);
        stepper(looks,"大小","size",menu.state.optInt("size",100));
        stepper(looks,"透明度","opacity",menu.state.optInt("opacity",65));
        String[][] colors={{"边框","normalColor"},{"按下边框","pressedColor"},{"填充","fillColor"},{"文字","textColor"},{"按下文字","pressedTextColor"}};
        for(String[] c:colors)colorRow(looks,c[0],c[1]);
        s.addFull(looks,s.line("phc_action_auto_color","自动配色","从控件下方取得背景色","自动配色",()->menu.send("autoColor")),4);
        s.addFull(looks,s.line("phc_action_auto_color","配色预设","应用一组配套颜色","配色预设",this::palette),4);
        menu.foot("复制","复制选中控件","crown_ghost_button_bg",()->menu.choose("duplicate"));
        menu.foot("完成","完成控件编辑","crown_primary_button_bg",()->menu.go(CrownPanel.Page.EDITOR));
    }
    private void palette(){
        String[] names={"樱花粉","薄荷绿","夜蓝"},fields={"normalColor","pressedColor","fillColor","textColor","pressedTextColor"};
        String[][] values={{"F4A8C6FF","FFF2F7FF","792E5266","FFF5FAFF","FFFFFFFF"},
            {"73E2C0FF","EBFFF9FF","204A4266","F4FFFCFF","FFFFFFFF"},{"93AAFFFF","F5D9FFFF","27385D77","F6F8FFFF","FFFFFFFF"}};
        s.dialog().setTitle("配色预设").setItems(names,(d,i)->{for(int n=0;n<fields.length;n++)menu.send("color:"+fields[n]+":"+values[i][n]);})
            .setNegativeButton("取消",null).show();
    }
    private void bindingRows(){
        String type=menu.selectedType();
        if(type.equals("keyboard")||type.equals("ime")||type.equals("performance"))return;
        if(type.equals("stick")||type.equals("invisibleStick")){
            String axisX=menu.state.optString("axisX","Horizontal"),axisY=menu.state.optString("axisY","Vertical");
            menu.line("phc_game_controller","输出轴",axisX+" / "+axisY,"选择摇杆输出轴",()->axes(axisX,axisY));
            boolean emitKeys=menu.flag("axisKeys",true);
            menu.line("phc_key","同时输出方向键",emitKeys?"已开启":"已关闭","切换摇杆方向键输出",()->menu.send("axisKeys:"+(emitKeys?"0":"1")));
        }
        if(type.equals("group")){
            JSONArray members=menu.state.optJSONArray("members");
            menu.line("phc_layers","分组成员",(members==null?0:members.length())+" 个控件","编辑分组成员",this::group);return;
        }
        JSONArray entries=menu.state.optJSONArray("bindings");
        if(type.equals("wheel")||type.equals("dpad")||type.equals("stick")||type.equals("digitalStick")||type.startsWith("invisible")){
            boolean wheel=type.equals("wheel");int count=wheel?(entries==null?8:entries.length()):4;String[] directions={"左","上","右","下"};
            menu.section(wheel?"轮盘分区":"方向绑定");
            if(wheel){
                menu.line("phc_stack","分区数量",String.valueOf(count),"设置轮盘分区数",()->{
                    String[] choices=new String[15];for(int n=0;n<15;n++)choices[n]=String.valueOf(n+2);
                    s.dialog().setTitle("轮盘分区数量").setSingleChoiceItems(choices,count-2,(d,i)->{menu.send("slots:"+(i+2));d.dismiss();})
                        .setNegativeButton("取消",null).show();
                });
            }
            for(int i=0;i<count;i++){
                int index=i;String label=wheel?"分区 "+(i+1):directions[i];String current=entries==null?"":entries.optString(i);
                menu.line(wheel?"phc_stack":"phc_game_controller",label,current.replace(","," + "),"编辑"+label,
                    ()->menu.picker(label+" · 按键绑定",current,wheel,v->menu.send("map:"+index+":"+v)));
            }
        }else{
            boolean multi=type.equals("combo")||menu.state.optBoolean("combo",false);
            String current=entries==null?menu.state.optString("binding",""):android.text.TextUtils.join(",",values(entries));
            String title=multi?"编辑组合键":"更改绑定";
            menu.line(multi?"phc_lightning":"phc_keyboard",title,current.replace(","," + "),"编辑选中按键绑定",
                ()->menu.picker(title,current,multi,v->menu.send((multi?"chord:":"bind:")+v)));
        }
    }
    private void axes(String x,String y){
        s.dialog().setTitle("摇杆输出轴").setItems(new String[]{"左摇杆   Horizontal / Vertical","右摇杆   RightStickX / RightStickY","自定义轴名称…"},(dialog,i)->{
            if(i<2){menu.send(i==0?"axes:Horizontal,Vertical":"axes:RightStickX,RightStickY");return;}
            LinearLayout box=s.column();s.pad(box,16,4);
            EditText a=axisField(box,"水平轴",x),b=axisField(box,"垂直轴",y);
            AlertDialog d=s.dialog().setTitle("自定义输出轴").setView(box).setNegativeButton("取消",null).setPositiveButton("应用",null).create();
            d.setOnShowListener(shown->d.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{
                for(EditText field:new EditText[]{a,b}){
                    String name=field.getText().toString().trim();
                    if(name.isEmpty()||name.contains(":")||name.contains(",")){field.setError("请输入不含逗号或冒号的轴名称");return;}
                }
                menu.send("axes:"+a.getText().toString().trim()+","+b.getText().toString().trim());d.dismiss();
            }));d.show();
        }).setNegativeButton("取消",null).show();
    }
    private EditText axisField(LinearLayout parent,String label,String current){
        parent.addView(s.text(label,13,s.muted(),true));EditText field=new EditText(menu.activity);
        field.setSingleLine(true);field.setText(current);field.setTextColor(s.ink());field.setSelectAllOnFocus(true);
        field.setFilters(new InputFilter[]{new InputFilter.LengthFilter(48)});parent.addView(field);return field;
    }
    private static ArrayList<String> values(JSONArray a){ArrayList<String> list=new ArrayList<>();for(int i=0;i<a.length();i++)list.add(a.optString(i));return list;}
    private void group(){
        JSONArray entries=menu.state.optJSONArray("elements"),members=menu.state.optJSONArray("members");
        ArrayList<String> ids=new ArrayList<>(),labels=new ArrayList<>();LinkedHashSet<String> selected=new LinkedHashSet<>();
        if(members!=null)selected.addAll(values(members));
        if(entries!=null)for(int i=0;i<entries.length();i++){JSONObject o=entries.optJSONObject(i);if(o==null)continue;
            String id=o.optString("id");if(id.equals(menu.selected()))continue;ids.add(id);labels.add(o.optString("label"));}
        if(ids.isEmpty()){menu.notice("请先添加其他控件");return;}
        boolean[] checked=new boolean[ids.size()];for(int i=0;i<checked.length;i++)checked[i]=selected.contains(ids.get(i));
        s.dialog().setTitle("分组成员").setMultiChoiceItems(labels.toArray(new String[0]),checked,(d,i,on)->{
            if(on)selected.add(ids.get(i));else selected.remove(ids.get(i));}).setNegativeButton("取消",null)
            .setPositiveButton("应用",(d,i)->menu.send("members:"+android.text.TextUtils.join(",",selected))).show();
    }
    private void pair(LinearLayout box,String a,String ka,int amin,int amax,String b,String kb,int bmin,int bmax){
        LinearLayout row=s.row();box.addView(row);LinearLayout left=s.column(),right=s.column();
        row.addView(left,s.weighted(-2));s.gap(row,10);row.addView(right,s.weighted(-2));
        number(left,a,ka,amin,amax,amin);number(right,b,kb,bmin,bmax,bmin);
    }
    private void number(LinearLayout box,String label,String key,int min,int max,int fallback){
        max=Math.max(min+1,max);final int limit=max;
        LinearLayout head=s.row();s.addFull(box,head,3);head.addView(s.text(label,12,s.muted(),true),s.weighted(-2));
        int val=menu.state.optInt(key,fallback);
        TextView value=s.button(""+val,"输入"+label,"crown_config_input_bg",()->numberDialog(label,key,min,limit,val));
        value.setMinHeight(s.dp(28));value.setTextSize(12);
        head.addView(value,new LinearLayout.LayoutParams(s.dp(51),s.dp(32)));
        SeekBar slider=new SeekBar(menu.activity);slider.setMax(max-min);slider.setProgress(Math.max(0,Math.min(max,val)-min));slider.setContentDescription(label+"滑块");
        android.content.res.ColorStateList tint=android.content.res.ColorStateList.valueOf(s.color("ui_shell_accent",0xfff878a2,0xffff8cb2));
        slider.setProgressTintList(tint);slider.setThumbTintList(tint);
        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,s.dp(29));box.addView(slider,lp);
        slider.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
            public void onStartTrackingTouch(SeekBar bar){}
            public void onProgressChanged(SeekBar bar,int n,boolean user){if(user)value.setText(""+(n+min));}
            public void onStopTrackingTouch(SeekBar bar){menu.send("appearance:"+key+":"+(min+bar.getProgress()));}
        });
    }
    private void numberDialog(String label,String key,int min,int max,int val){
        EditText input=new EditText(menu.activity);input.setSingleLine(true);input.setInputType(InputType.TYPE_CLASS_NUMBER);
        input.setText(Integer.toString(val));input.selectAll();input.setTextColor(s.ink());
        LinearLayout wrap=s.column();s.pad(wrap,18,4);wrap.addView(input);wrap.addView(s.text(min+" – "+max,12,s.muted(),false));
        AlertDialog d=s.dialog().setTitle(label).setView(wrap).setNegativeButton("取消",null).setPositiveButton("应用",null).create();
        d.setOnShowListener(v->d.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(b->{
            try{int n=Integer.parseInt(input.getText().toString());if(n<min||n>max)throw new NumberFormatException();
                menu.send("appearance:"+key+":"+n);d.dismiss();}catch(NumberFormatException ex){input.setError("请输入 "+min+" – "+max+" 的整数");}
        }));d.show();
    }
    private void stepper(LinearLayout box,String label,String key,int value){
        LinearLayout row=s.row();s.addFull(box,row,2);TextView title=s.text(label+"   "+value+"%",12,s.muted(),true);
        title.setContentDescription(label);row.addView(title,s.weighted(-2));
        row.addView(s.button("−","减小"+label,"crown_ghost_button_bg",()->menu.send(key+"-")),new LinearLayout.LayoutParams(s.dp(44),s.dp(32)));
        s.gap(row,4);row.addView(s.button("+","增大"+label,"crown_ghost_button_bg",()->menu.send(key+"+")),new LinearLayout.LayoutParams(s.dp(44),s.dp(32)));
    }
    static int rgba(String hex,int fallback){
        try{String raw=hex.replace("#","");if(raw.length()==6)raw+="FF";if(raw.length()!=8)return fallback;
            long n=Long.parseLong(raw,16);return (int)((n>>>8)|((n&255)<<24));}catch(RuntimeException bad){return fallback;}
    }
    private void colorRow(LinearLayout box,String label,String key){
        String value=menu.state.optString(key,"FFFFFFFF");
        LinearLayout row=s.row();s.bg(row,"crown_picker_row_normal_bg");s.pad(row,8,3);row.setMinimumHeight(s.dp(38));
        View swatch=new View(menu.activity);swatch.setBackgroundColor(rgba(value,s.accent()));row.addView(swatch,new LinearLayout.LayoutParams(s.dp(20),s.dp(20)));s.gap(row,7);
        row.addView(s.text(label,12,s.ink(),true),s.weighted(-2));row.addView(s.text("#"+value,11,s.muted(),false));
        s.activate(row,"更改"+label+"颜色",()->colorDialog(label,key,value));s.addFull(box,row,3);
    }
    private void colorDialog(String label,String key,String original){
        LinearLayout box=s.column();s.pad(box,18,5);View preview=new View(menu.activity);box.addView(preview,new LinearLayout.LayoutParams(-1,s.dp(28)));
        EditText hex=new EditText(menu.activity);hex.setSingleLine(true);hex.setText(original);hex.setHint("RRGGBB 或 RRGGBBAA");
        hex.setTextColor(s.ink());hex.setFilters(new InputFilter[]{new InputFilter.LengthFilter(9)});box.addView(hex);
        LinearLayout palette=s.row();s.addFull(box,palette,4);
        String[] options={"FFFFFFFF","232A3EFF","FF8FA3FF","FFB75CFF","BFAAFF","67DABFFF","00000000"};
        for(String color:options){TextView sw=s.button("●","#"+color,"crown_ghost_button_bg",()->hex.setText(color));
            sw.setTextColor(rgba(color,s.muted()));if(color.endsWith("00")){sw.setText("∅");sw.setTextColor(s.muted());}palette.addView(sw,s.weighted(35));}
        preview.setBackgroundColor(rgba(original,s.accent()));hex.addTextChangedListener(new android.text.TextWatcher(){
            public void beforeTextChanged(CharSequence x,int i,int c,int a){} public void afterTextChanged(android.text.Editable e){}
            public void onTextChanged(CharSequence x,int i,int b,int c){preview.setBackgroundColor(rgba(x.toString(),s.muted()));}});
        AlertDialog d=s.dialog().setTitle(label+"颜色").setView(box).setNegativeButton("取消",null).setPositiveButton("应用",null).create();
        d.setOnShowListener(v->d.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(b->{
            String raw=hex.getText().toString().trim().replace("#","").toUpperCase(Locale.ROOT);
            if(!raw.matches("([0-9A-F]{6}|[0-9A-F]{8})")){hex.setError("请输入六位或八位十六进制颜色");return;}
            menu.send("color:"+key+":"+raw);d.dismiss();
        }));d.show();
    }
    private final class Preview extends View {
        private final Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
        private boolean pressed;
        Preview(){super(menu.activity);setContentDescription("控件预览");setClickable(true);
            setOnTouchListener((v,event)->{int a=event.getActionMasked();pressed=a==0||a==2;invalidate();if(a==1)performClick();return true;});}
        @Override protected void onDraw(Canvas c){
            float w=getWidth(),h=getHeight(),cx=w/2,cy=h/2;
            float ow=Math.max(24,menu.state.optInt("width",120)),oh=Math.max(24,menu.state.optInt("height",120));
            float factor=Math.min(w*.72f/ow,h*.72f/oh);float hw=ow*factor*.5f,hh=oh*factor*.5f;
            RectF r=new RectF(cx-hw,cy-hh,cx+hw,cy+hh);
            p.setStyle(Paint.Style.FILL);p.setColor(rgba(menu.state.optString("fillColor"),0x99455265));
            float radius=menu.state.optInt("radius",24)*factor;c.drawRoundRect(r,radius,radius,p);
            int border=rgba(menu.state.optString(pressed?"pressedColor":"normalColor"),0xffdce4f2);
            p.setStyle(Paint.Style.STROKE);p.setStrokeWidth(Math.max(1,menu.state.optInt("thickness",2)*factor));p.setColor(border);c.drawRoundRect(r,radius,radius,p);
            String type=menu.selectedType();
            if(type.equals("stick")||type.equals("invisibleStick"))c.drawCircle(cx,cy,Math.min(hw,hh)*.42f,p);
            if(type.equals("wheel")){for(int i=0;i<8;i++){double a=Math.PI*i/4;c.drawLine(cx,cy,cx+hw*(float)Math.cos(a),cy+hh*(float)Math.sin(a),p);}}
            p.setStyle(Paint.Style.FILL);p.setColor(rgba(menu.state.optString(pressed?"pressedTextColor":"textColor"),0xfff6f6ff));
            p.setTypeface(Typeface.DEFAULT_BOLD);p.setTextAlign(Paint.Align.CENTER);p.setTextSize(Math.min(s.dp(17),Math.max(s.dp(10),hh*.8f)));
            c.drawText(menu.selectedLabel(),cx,cy-(p.ascent()+p.descent())*.5f,p);
            p.setColor(0xffff8fa3);p.setStrokeWidth(s.dp(2));float b=s.dp(7);
            for(int x:new int[]{-1,1})for(int y:new int[]{-1,1}){
                float px=cx+x*(hw+3),py=cy+y*(hh+3);c.drawLine(px,py,px-x*b,py,p);c.drawLine(px,py,px,py-y*b,p);}
        }
    }
}
