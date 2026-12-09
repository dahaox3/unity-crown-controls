package io.github.unitycrown;

import android.content.res.ColorStateList;
import android.view.Gravity;
import android.view.KeyEvent;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;
import android.widget.HorizontalScrollView;
import android.widget.LinearLayout;
import android.widget.TextView;
import java.util.List;
import java.util.Locale;

/** The five device layouts are extracted from the pinned Moonlight V+ resource tree. */
final class DeviceDrawing {
    interface Pick { void key(String name); }
    private final CrownStyle s;
    private final List<String> available, chosen;
    private final Pick pick;
    DeviceDrawing(CrownStyle s,List<String> available,List<String> chosen,Pick pick) {
        this.s=s;this.available=available;this.chosen=chosen;this.pick=pick;
    }
    static String mouseLabel(String k) {
        switch(k) {
            case "LMB":return "鼠标左键"; case "RMB":return "鼠标右键"; case "MMB":return "滚轮按下";
            case "Mouse3":return "后退侧键 X1"; case "Mouse4":return "前进侧键 X2";
            case "ScrollUp":return "滚轮向上"; case "ScrollDown":return "滚轮向下";
            case "ScrollLeft":return "滚轮向左"; case "ScrollRight":return "滚轮向右";
            default:return k;
        }
    }
    private String find(String raw) {
        for(String v:available)if(v.equalsIgnoreCase(raw))return v;
        return null;
    }
    private static String keyName(int code) {
        if(code>=KeyEvent.KEYCODE_A&&code<=KeyEvent.KEYCODE_Z)return String.valueOf((char)('A'+code-KeyEvent.KEYCODE_A));
        if(code>=KeyEvent.KEYCODE_0&&code<=KeyEvent.KEYCODE_9)return "Alpha"+(code-KeyEvent.KEYCODE_0);
        if(code>=KeyEvent.KEYCODE_F1&&code<=KeyEvent.KEYCODE_F12)return "F"+(code-KeyEvent.KEYCODE_F1+1);
        if(code>=KeyEvent.KEYCODE_NUMPAD_0&&code<=KeyEvent.KEYCODE_NUMPAD_9)return "Keypad"+(code-KeyEvent.KEYCODE_NUMPAD_0);
        switch(code) {
            case 19:return "UpArrow"; case 20:return "DownArrow"; case 21:return "LeftArrow"; case 22:return "RightArrow";
            case 55:return "Comma";case 56:return "Period";case 57:return "LeftAlt";case 58:return "RightAlt";
            case 59:return "Shift";case 60:return "RightShift";case 61:return "Tab";case 62:return "Space";
            case 66:return "Return";case 67:return "Backspace";case 68:return "BackQuote";case 69:return "Minus";
            case 70:return "Equals";case 71:return "LeftBracket";case 72:return "RightBracket";case 73:return "Backslash";
            case 74:return "Semicolon";case 75:return "Quote";case 76:return "Slash";
            case 92:return "PageUp";case 93:return "PageDown";case 111:return "Esc";case 112:return "Delete";
            case 113:return "LeftControl";case 114:return "RightControl";case 115:return "CapsLock";case 116:return "ScrollLock";
            case 117:return "LeftWindows";case 118:return "RightWindows";case 120:return "Print";case 121:return "Pause";
            case 122:return "Home";case 123:return "End";case 124:return "Insert";case 143:return "Numlock";
            case 154:return "KeypadDivide";case 155:return "KeypadMultiply";case 156:return "KeypadMinus";case 157:return "KeypadPlus";
            case 158:return "KeypadPeriod";case 160:return "KeypadEnter";case 161:return "KeypadEquals";default:return "";
        }
    }
    private static String mapped(String tag) {
        if(tag.startsWith("k"))try{return keyName(Integer.parseInt(tag.substring(1)));}catch(NumberFormatException ignored){return "";}
        switch(tag) {
            case "m1":return "LMB";case "m2":return "MMB";case "m3":return "RMB";
            case "m4":return "Mouse3";case "m5":return "Mouse4";case "SU":return "ScrollUp";case "SD":return "ScrollDown";
            // Unity's legacy joystick button indices follow the Android gamepad button order.
            case "g4096":return "JoystickButton0";case "g8192":return "JoystickButton1";
            case "g16384":return "JoystickButton2";case "g32768":return "JoystickButton3";
            case "g256":return "JoystickButton4";case "g512":return "JoystickButton5";case "g32":return "JoystickButton6";
            case "g16":return "JoystickButton7";case "g64":return "JoystickButton8";case "g128":return "JoystickButton9";
            default:return "";
        }
    }
    private void bind(View v) {
        if(v instanceof ViewGroup){ViewGroup group=(ViewGroup)v;for(int i=0;i<group.getChildCount();i++)bind(group.getChildAt(i));}
        if(!(v instanceof TextView)||!(v.getTag() instanceof String))return;
        String key=find(mapped((String)v.getTag()));
        TextView cap=(TextView)v;
        if(key==null){cap.setEnabled(false);cap.setAlpha(.4f);cap.setContentDescription(cap.getText()+"（当前输入设备不提供此键）");return;}
        boolean selected=chosen.contains(key);
        cap.setSelected(selected);
        if(selected){cap.setBackgroundTintList(ColorStateList.valueOf(s.accent()));cap.setTextColor(s.night()?0xff20151c:0xffffffff);}
        cap.setGravity(Gravity.CENTER);cap.setMaxLines(2);cap.setPadding(0,0,0,0);
        s.activate(cap,"按键 "+key+" · "+mouseLabel(key),()->pick.key(key));
    }
    void show(LinearLayout root,String name,int height) {
        int layout=s.id("layout",name);
        if(layout==0)return;
        View drawing=s.activity.getLayoutInflater().inflate(layout,root,false);
        drawing.setVisibility(View.VISIBLE);bind(drawing);
        boolean keyboard=name.startsWith("keyboard_");
        int designW=s.dp(keyboard?(name.equals("keyboard_main")?640:390):(name.equals("mouse_drawing")?195:525));
        int designH=s.dp(keyboard?220:(name.equals("mouse_drawing")?280:200));
        FrameLayout holder=new FrameLayout(s.activity);
        HorizontalScrollView horizontal=new HorizontalScrollView(s.activity);
        horizontal.setFillViewport(true);horizontal.setHorizontalScrollBarEnabled(keyboard);
        horizontal.addView(holder,new ViewGroup.LayoutParams(-2,height));
        root.addView(horizontal,new LinearLayout.LayoutParams(-1,height));
        holder.addView(drawing,new FrameLayout.LayoutParams(designW,designH,Gravity.TOP|Gravity.LEFT));
        horizontal.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or,ob)->{
            if(r-l<1)return;
            float fit=Math.min((float)(r-l)/designW,(float)height/designH);
            float scale=keyboard?Math.max(.76f,fit):fit;
            float actualW=designW*scale;
            int needed=Math.max(r-l,Math.round(actualW));
            if(holder.getMinimumWidth()!=needed)holder.setMinimumWidth(needed);
            drawing.setPivotX(0);drawing.setPivotY(0);drawing.setScaleX(scale);drawing.setScaleY(scale);
            drawing.setTranslationX((needed-actualW)*.5f);drawing.setTranslationY(Math.max(0,(height-designH*scale)*.5f));
        });
    }
}
