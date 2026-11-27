package io.github.unitycrown;

import android.app.AlertDialog;
import android.text.Editable;
import android.text.TextWatcher;
import android.view.Gravity;
import android.view.View;
import android.widget.EditText;
import android.widget.HorizontalScrollView;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import android.widget.Toast;
import java.util.ArrayList;
import java.util.LinkedHashSet;
import java.util.Locale;
import org.json.JSONArray;

/** Searchable device/key pages. The order of the numbered caps is the chord order. */
final class BindingPicker {
    interface Done { void accept(String binding); }
    private final CrownStyle s;
    private final boolean multi;
    private final Done done;
    private final ArrayList<String> keys=new ArrayList<>(),selected=new ArrayList<>();
    private final String[] tabs={"常用","字母","数字","功能","鼠标","手柄","全部"};
    private final ArrayList<TextView> tabButtons=new ArrayList<>();
    private final LinearLayout chosen,grid;
    private final EditText search;
    private final ScrollView results;
    private final AlertDialog dialog;
    private int tab;

    BindingPicker(CrownStyle style,String title,JSONArray available,String initial,boolean multi,Done done){
        this.s=style;this.multi=multi;this.done=done;
        LinkedHashSet<String> unique=new LinkedHashSet<>();
        if(available!=null)for(int i=0;i<available.length();i++){String key=available.optString(i);if(!key.isEmpty())unique.add(key);}
        keys.addAll(unique);
        for(String k:initial.split(","))if(!k.isEmpty() && keys.contains(k)&&!selected.contains(k))selected.add(k);
        LinearLayout page=s.column();s.pad(page,12,5);
        chosen=s.row();chosen.setMinimumHeight(s.dp(38));
        HorizontalScrollView selectedScroll=new HorizontalScrollView(s.activity);selectedScroll.setHorizontalScrollBarEnabled(false);
        selectedScroll.addView(chosen);page.addView(selectedScroll,new LinearLayout.LayoutParams(-1,-2));
        search=new EditText(s.activity);search.setSingleLine(true);search.setTextColor(s.ink());search.setHintTextColor(s.muted());
        search.setHint("搜索按键");search.setContentDescription("搜索按键");search.setTextSize(14);s.pad(search,10,4);
        s.bg(search,"crown_config_input_bg");page.addView(search,new LinearLayout.LayoutParams(-1,s.dp(40)));
        HorizontalScrollView scroller=new HorizontalScrollView(s.activity);scroller.setHorizontalScrollBarEnabled(false);
        LinearLayout categories=s.row();scroller.addView(categories);s.addFull(page,scroller,5);
        for(int i=0;i<tabs.length;i++){final int n=i;TextView button=s.button(tabs[i],"按键分类"+tabs[i],"crown_segment_unselected_bg",()->{
            tab=n;if(search.length()!=0)search.setText("");refresh();});categories.addView(button,new LinearLayout.LayoutParams(s.dp(51),s.dp(36)));s.gap(categories,3);tabButtons.add(button);}
        grid=s.column();results=new ScrollView(s.activity);results.addView(grid);
        int availableHeight=Math.round(s.activity.getResources().getDisplayMetrics().heightPixels*.31f);
        page.addView(results,new LinearLayout.LayoutParams(-1,Math.min(s.dp(285),Math.max(s.dp(68),availableHeight))));
        search.addTextChangedListener(new TextWatcher(){public void beforeTextChanged(CharSequence a,int st,int c,int f){}
            public void afterTextChanged(Editable e){refresh();} public void onTextChanged(CharSequence a,int st,int b,int c){}});
        dialog=s.dialog().setTitle(title).setView(page).setNegativeButton("取消",null).setPositiveButton("应用",null).create();
        dialog.setOnShowListener(d->{dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v->{
            if(selected.isEmpty()){Toast.makeText(s.activity,"请选择按键",Toast.LENGTH_SHORT).show();return;}
            done.accept(android.text.TextUtils.join(",",selected));dialog.dismiss();
        });});
        page.setFocusableInTouchMode(true);page.requestFocus();refresh();dialog.show();
    }
    private boolean matches(String key){
        String k=key.toLowerCase(Locale.ROOT),query=search.getText().toString().trim().toLowerCase(Locale.ROOT);
        if(!query.isEmpty())return k.contains(query);
        switch(tab){
            case 0:return ",w,a,s,d,q,e,c,esc,escape,space,shift,leftshift,ctrl,leftcontrol,tab,enter,return,lmb,rmb,mouse0,mouse1,".contains(","+k+",");
            case 1:return k.matches("[a-z]");
            case 2:return k.matches("(alpha|keypad|num)?[0-9]")||k.startsWith("keypad");
            case 3:return !k.matches("[a-z0-9]")&&!isMouse(k)&&!isPad(k)&&!k.startsWith("alpha")&&!k.startsWith("keypad");
            case 4:return isMouse(k);
            case 5:return isPad(k);
            default:return true;
        }
    }
    private static boolean isMouse(String k){return k.startsWith("mouse")||k.startsWith("scroll")||k.contains("wheel")||k.matches("[lrm]mb");}
    private static boolean isPad(String k){return k.startsWith("joystick")||k.startsWith("gamepad");}
    private void refresh(){
        chosen.removeAllViews();
        if(selected.isEmpty())chosen.addView(s.text(multi?"依次点选，最多五个键":"点选要绑定的键",12,s.muted(),false));
        for(int i=0;i<selected.size();i++){
            String k=selected.get(i);TextView cap=s.button((multi?(i+1)+" · ":"")+k+" ×","移除 "+k,"crown_picker_row_selected_bg",()->{selected.remove(k);refresh();});
            chosen.addView(cap,new LinearLayout.LayoutParams(-2,s.dp(34)));s.gap(chosen,4);
        }
        for(int i=0;i<tabs.length;i++)s.bg(tabButtons.get(i),i==tab?"crown_segment_selected_bg":"crown_segment_unselected_bg");
        grid.removeAllViews();LinearLayout row=null;int count=0;
        for(String key:keys){
            if(!matches(key))continue;
            if(count%4==0){row=s.row();s.addFull(grid,row,4);}else s.gap(row,3);
            TextView cap=s.button(key,"按键 "+key,selected.contains(key)?"crown_picker_row_selected_bg":"crown_picker_row_normal_bg",()->{
                if(selected.contains(key))selected.remove(key);
                else if(!multi){selected.clear();selected.add(key);}
                else if(selected.size()<5)selected.add(key);
                else Toast.makeText(s.activity,"一个组合最多五个键",Toast.LENGTH_SHORT).show();
                int y=results.getScrollY();refresh();results.post(()->results.scrollTo(0,y));
            });
            cap.setMaxLines(2);cap.setTextSize(key.length()>8?10:12);cap.setGravity(Gravity.CENTER);row.addView(cap,s.weighted(41));count++;
        }
        if(count==0)grid.addView(s.text("没有匹配的按键",13,s.muted(),false));
        else if(count%4!=0)for(int j=count%4;j<4;j++){s.gap(row,3);row.addView(new View(s.activity),s.weighted(41));}
    }
}
