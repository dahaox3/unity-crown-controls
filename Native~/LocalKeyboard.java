package io.github.unitycrown;

import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.widget.LinearLayout;
import android.widget.TextView;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.Locale;
import java.util.Map;
import org.json.JSONArray;

/** Local on-screen hardware keyboard. Each touch owns a key until release or cancellation. */
final class LocalKeyboard {
    private static final String[][][] PAGES={
        {{"Esc","Alpha1","Alpha2","Alpha3","Alpha4","Alpha5","Alpha6","Alpha7","Alpha8","Alpha9","Alpha0","Minus","Equals","Backspace"},
         {"Tab","Q","W","E","R","T","Y","U","I","O","P","LeftBracket","RightBracket","Backslash"},
         {"CapsLock","A","S","D","F","G","H","J","K","L","Semicolon","Quote","Return"},
         {"Shift","Z","X","C","V","B","N","M","Comma","Period","Slash","RightShift"},
         {"LeftControl","LeftAlt","BackQuote","Space","RightAlt","RightControl","LeftArrow","DownArrow","UpArrow","RightArrow"}},
        {{"Esc","F1","F2","F3","F4","F5","F6"},{"F7","F8","F9","F10","F11","F12"},
         {"Insert","Home","PageUp","Print","ScrollLock","Pause"},{"Delete","End","PageDown","LeftArrow","UpArrow","DownArrow","RightArrow"}},
        {{"Numlock","KeypadDivide","KeypadMultiply","KeypadMinus"},{"Keypad7","Keypad8","Keypad9","KeypadPlus"},
         {"Keypad4","Keypad5","Keypad6"},{"Keypad1","Keypad2","Keypad3","KeypadEnter"},{"Keypad0","KeypadPeriod","Backspace"}},
        {{"LMB","MMB","RMB","Mouse3","Mouse4"},{"ScrollLeft","ScrollUp","ScrollDown","ScrollRight"}}
    };
    private final CrownPanel menu;
    private final CrownStyle s;
    private final HashMap<Integer,String> pointers=new HashMap<>();
    private final HashMap<String,String> available=new HashMap<>();
    private final LinearLayout rows;
    private LinearLayout tabs;
    private int page;
    LocalKeyboard(CrownPanel menu){
        this.menu=menu;s=menu.s;rows=s.column();
        JSONArray a=menu.keys();for(int i=0;i<a.length();i++){String k=a.optString(i);available.put(k.toLowerCase(Locale.ROOT),k);}
    }
    void populate(){
        tabs=s.row();s.addFull(menu.body,tabs,2);s.addFull(menu.body,rows,4);draw();
        menu.foot("全部按键","选择全部键盘按键","crown_ghost_button_bg",()->menu.picker("发送按键","",true,b->menu.send("tap:"+b)));
        menu.foot("收起键盘","收起实体键盘","crown_primary_button_bg",menu::closePanel);
    }
    private void draw(){
        String[] names={"主键盘","功能与导航","数字键盘","鼠标"};
        tabs.removeAllViews();rows.removeAllViews();
        for(int i=0;i<names.length;i++){final int n=i;if(i>0)s.gap(tabs,3);
            tabs.addView(s.button(names[i],"键盘页 "+names[i],i==page?"crown_segment_selected_bg":"crown_segment_unselected_bg",()->{
                release();page=n;draw();}),s.weighted(34));}
        for(String[] line:PAGES[page]){
            LinearLayout row=s.row();row.setMotionEventSplittingEnabled(true);s.addFull(rows,row,3);
            for(String raw:line){
                String key=available.get(raw.toLowerCase(Locale.ROOT));
                if(key==null)continue;
                if(row.getChildCount()>0)s.gap(row,2);
                TextView k=s.button(caption(key),"实体键 "+key,"crown_picker_row_normal_bg",()->menu.send("tap:"+key));
                k.setPadding(0,0,0,0);k.setMaxLines(2);k.setTextSize(caption(key).length()>4?10:13);
                LinearLayout.LayoutParams lp=s.weighted(41);lp.weight=key.equalsIgnoreCase("Space")?4f:1f;
                row.addView(k,lp);
                k.setOnTouchListener((v,e)->touch(k,key,e));
            }
        }
    }
    private boolean touch(View button,String key,MotionEvent e){
        int action=e.getActionMasked(),idx=e.getActionIndex(),id=e.getPointerId(idx);
        if(action==MotionEvent.ACTION_DOWN||action==MotionEvent.ACTION_POINTER_DOWN){
            if(!pointers.containsKey(id)){pointers.put(id,key);menu.send("keyDown:"+key);button.setPressed(true);}
            button.getParent().requestDisallowInterceptTouchEvent(true);
        }else if(action==MotionEvent.ACTION_UP||action==MotionEvent.ACTION_POINTER_UP){
            String old=pointers.remove(id);if(old!=null)menu.send("keyUp:"+old);
            button.setPressed(pointers.containsValue(key));if(pointers.isEmpty())button.getParent().requestDisallowInterceptTouchEvent(false);
        }else if(action==MotionEvent.ACTION_CANCEL){
            for(int i=0;i<e.getPointerCount();i++){String old=pointers.remove(e.getPointerId(i));if(old!=null)menu.send("keyUp:"+old);}
            button.setPressed(false);
        }return true;
    }
    void release(){if(!pointers.isEmpty()){pointers.clear();menu.send("keysUp");}}
    private static String caption(String k){
        if(k.startsWith("Alpha"))return k.substring(5);
        if(k.startsWith("Keypad")&&k.length()==7&&Character.isDigit(k.charAt(6)))return k.substring(6);
        switch(k){
            case "Return":case "KeypadEnter":return "Enter";case "Backspace":return "⌫";case "LeftControl":case "RightControl":return "Ctrl";
            case "LeftAlt":case "RightAlt":return "Alt";case "RightShift":return "Shift";case "LeftArrow":return "←";case "UpArrow":return "↑";
            case "DownArrow":return "↓";case "RightArrow":return "→";case "LeftBracket":return "[";case "RightBracket":return "]";
            case "Semicolon":return ";";case "Quote":return "'";case "Slash":case "KeypadDivide":return "/";
            case "Comma":return ",";case "Period":case "KeypadPeriod":return ".";case "KeypadPlus":return "+";
            case "Minus":case "KeypadMinus":return "−";case "KeypadMultiply":return "×";case "Space":return "空格";
            case "Equals":return "=";case "Backslash":return "\\";case "BackQuote":return "`";default:return k;
        }
    }
}
