package io.github.unitycrown;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.content.SharedPreferences;
import android.graphics.Rect;
import android.os.Build;
import android.text.InputFilter;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewConfiguration;
import android.view.WindowInsets;
import android.view.WindowManager;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.SeekBar;
import android.widget.TextView;
import android.widget.Toast;
import com.unity3d.player.UnityPlayer;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.HashSet;
import java.util.Set;
import org.json.JSONArray;
import org.json.JSONObject;

/** Native local-game implementation of the Moonlight V+ Crown and inspector pages. */
public final class CrownPanel extends LinearLayout {
    private static final String OWNER="UnityCrown.Menu";
    private static final float DEFAULT_X=1f,DEFAULT_Y=.13f;
    enum Page { HOME, EDITOR, INSPECTOR, ELEMENTS, PROFILES, INPUT, KEYBOARD, EXTENSION }
    final Activity activity;
    final CrownStyle s;
    final FrameLayout root;
    final LinearLayout header,body,footer;
    final ScrollView scroller;
    final SharedPreferences prefs;
    JSONObject state=new JSONObject();
    private final View collapsed;
    private View extensionView;
    private View backdrop;
    private EditGrid grid;
    private final WindowControls windowControls;
    private Page page=Page.HOME;
    private String extension="",signature="";
    private boolean open,dragging,awaitSelection;
    private boolean extensionShortcut,pendingHandleTap,secondHandleTap;
    private long handleDownTime,firstHandleUpTime;
    private float firstHandleX,firstHandleY;
    private final Runnable confirmHandleTap=this::performHandleTap;
    private String exportField="", importCommand="";
    private float x,y,downX,downY,touchOffsetX,touchOffsetY,dragStartX,dragStartY;
    private int dragPointer=-1;
    private int lastSelectionVersion=-1;
    private final ControlInspector inspector;
    private LocalKeyboard physicalKeyboard;

    public static void attach(Activity activity,String payload,String extension) {
        attach(activity,payload,extension,false);
    }

    public static void attach(Activity activity,String payload,String extension,boolean shortcut) {
        activity.runOnUiThread(()->{
            if(activity.isFinishing()||activity.isDestroyed())return;
            FrameLayout root=activity.findViewById(android.R.id.content);
            if(root==null)return;
            CrownPanel panel=root.findViewWithTag(OWNER);
            if(panel==null)panel=new CrownPanel(activity,root);
            try{panel.update(new JSONObject(payload),extension==null?"":extension,shortcut);}
            catch(org.json.JSONException e){android.util.Log.e("UnityCrown","Invalid Crown state",e);}
        });
    }
    public static void showExtension(Activity activity,View content) {
        activity.runOnUiThread(()->{
            FrameLayout root=activity.findViewById(android.R.id.content);
            CrownPanel menu=root==null?null:root.findViewWithTag(OWNER);
            if(menu==null||content==null)return;
            if(content.getParent()!=null && content!=menu.extensionView)return;
            menu.extensionView=content;menu.go(Page.EXTENSION);
        });
    }
    public static void openKeyboard(Activity a,boolean system){
        a.runOnUiThread(()->{
            FrameLayout host=a.findViewById(android.R.id.content);
            CrownPanel menu=host==null?null:host.findViewWithTag(OWNER);
            if(menu==null)return;
            if(system)menu.ime();else menu.go(Page.KEYBOARD);
        });
    }
    public static void setTouchLayout(Activity a,String json){
        a.runOnUiThread(()->{
            FrameLayout host=a.findViewById(android.R.id.content);
            CrownPanel menu=host==null?null:host.findViewWithTag(OWNER);
            if(menu==null)return;
            try{menu.windowControls.update(new JSONObject(json));}
            catch(org.json.JSONException bad){android.util.Log.e("UnityCrown","Invalid control layout",bad);}
        });
    }
    static void importDocument(Activity activity,String json){
        FrameLayout host=activity.findViewById(android.R.id.content);
        CrownPanel menu=host==null?null:host.findViewWithTag(OWNER);
        if(menu!=null)menu.importText(json);
        else Toast.makeText(activity,"请重新打开王冠菜单并导入布局",Toast.LENGTH_LONG).show();
    }
    private CrownPanel(Activity activity,FrameLayout root) {
        super(activity);this.activity=activity;this.root=root;s=new CrownStyle(activity);setTag(OWNER);
        prefs=activity.getSharedPreferences(OWNER,Context.MODE_PRIVATE);
        x=readPosition("x",DEFAULT_X);y=readPosition("y",DEFAULT_Y);
        setOrientation(VERTICAL);setClickable(true);setElevation(s.dp(8));
        collapsed=s.icon("ic_super_crown");s.pad(collapsed,6,6);s.bg(collapsed,"crown_header_mark_bg");
        collapsed.setTag(OWNER+".Handle");collapsed.setElevation(s.dp(12));collapsed.setWillNotDraw(false);
        s.activate(collapsed,"王冠菜单",()->{go(editing()?(page==Page.INSPECTOR&&!selected().isEmpty()?Page.INSPECTOR:Page.EDITOR):Page.HOME);send("status");});
        collapsed.setOnTouchListener(this::drag);
        header=s.row();addView(header,new LayoutParams(-1,-2));
        scroller=new ScrollView(activity);scroller.setFillViewport(false);scroller.setClipToPadding(false);
        body=s.column();scroller.addView(body);addView(scroller,new LayoutParams(-1,0,1));
        footer=s.row();addView(footer,new LayoutParams(-1,-2));inspector=new ControlInspector(this);
        windowControls=new WindowControls(activity, root);
        root.addView(windowControls,new FrameLayout.LayoutParams(-1,-1));
        root.addView(this,new FrameLayout.LayoutParams(-2,-2,Gravity.TOP|Gravity.LEFT));
        root.addView(collapsed,new FrameLayout.LayoutParams(s.dp(46),s.dp(46),Gravity.TOP|Gravity.LEFT));
        collapsed.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or_,ob)->{
            if(l!=ol||t!=ot||r!=or_||b!=ob){v.invalidate();root.postInvalidateOnAnimation();}
        });
        root.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or_,ob)->{if(r-l!=or_-ol||b-t!=ob-ot){endDrag(true,null);place();updateGrid();}});
        getViewTreeObserver().addOnGlobalLayoutListener(()->{windowControls.measureViewport(interactiveArea());updateGrid();place();});
        render();
    }
    boolean editing(){return state.optBoolean("editing",false);}
    String selected(){return state.optString("selectedId",state.optString("selected",""));}
    String selectedType(){return state.optString("selectedType",state.optString("type","key"));}
    String selectedLabel(){return state.optString("selectedLabel",state.optString("label",selected()));}
    void send(String cmd){UnityPlayer.UnitySendMessage(OWNER,"Receive",cmd);}
    void notice(String text){Toast.makeText(activity,text,Toast.LENGTH_SHORT).show();}
    private void update(JSONObject next,String extra,boolean shortcut){
        boolean oldEdit=editing();String oldId=selected();
        state=next;extension=extra;extensionShortcut=shortcut;applyPointerSettings();
        if(!hasHandleShortcut())clearHandleTap();
        int version=state.optInt("selectionVersion",-1);
        if(open&&editing()&&((awaitSelection&&!selected().isEmpty())||
            (oldEdit&&version!=lastSelectionVersion&&lastSelectionVersion!=-1&&!selected().isEmpty()&&
             (page==Page.EDITOR||page==Page.ELEMENTS||!oldId.equals(selected()))))){
            awaitSelection=false;page=Page.INSPECTOR;scroller.scrollTo(0,0);
        }
        if(open && editing() && !oldEdit && page!=Page.INSPECTOR)page=Page.EDITOR;
        if(!editing()&&oldEdit){page=Page.HOME;awaitSelection=false;}
        if(page==Page.INSPECTOR&&selected().isEmpty())page=Page.EDITOR;
        lastSelectionVersion=version;String error=state.optString("error","");
        if(!error.isEmpty()){notice(error);exportField="";awaitSelection=false;}
        updateGrid();render();
        if(!exportField.isEmpty()&&state.has(exportField)&&!state.optString(exportField).isEmpty()){
            String json=state.optString(exportField);exportField="";exportChoice(json);
        }
    }
    void go(Page target){
        clearHandleTap();
        if(page==Page.KEYBOARD&&target!=Page.KEYBOARD&&physicalKeyboard!=null)physicalKeyboard.release();
        open=true;page=target;signature="";scroller.scrollTo(0,0);render();
    }
    void closePanel(){
        if(page==Page.KEYBOARD&&physicalKeyboard!=null)physicalKeyboard.release();
        open=false;signature="";awaitSelection=false;extensionView=null;render();
    }
    void choose(String command){
        awaitSelection=true;page=Page.INSPECTOR;send(command);
    }
    void placeOnCanvas(){
        send("place");closePanel();notice("轻触画布放置控件，点王冠返回属性");
    }
    private void render(){
        String key=page+"⎮"+open+"⎮"+(page==Page.KEYBOARD?String.valueOf(keys().length()):state.toString())+"⎮"+extension;
        if(key.equals(signature))return;signature=key;
        int oldY=scroller.getScrollY();
        setVisibility(open?VISIBLE:GONE);collapsed.setVisibility(open?GONE:VISIBLE);
        if(!open){collapsed.bringToFront();collapsed.invalidate();root.postInvalidateOnAnimation();}
        header.setVisibility(open?VISIBLE:GONE);scroller.setVisibility(open?VISIBLE:GONE);
        header.removeAllViews();body.removeAllViews();footer.removeAllViews();footer.setVisibility(GONE);
        boolean modal=open&&!editing();
        if(modal&&backdrop==null){
            backdrop=new View(activity);backdrop.setBackgroundColor(0x300b0c17);backdrop.setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
            backdrop.setOnClickListener(v->closePanel());root.addView(backdrop,root.indexOfChild(this),new FrameLayout.LayoutParams(-1,-1));
        }else if(!modal&&backdrop!=null){root.removeView(backdrop);backdrop=null;}
        if(open){
            if(page==Page.HOME)s.homeSurface(this);else s.bg(this,"crown_config_panel_bg");s.pad(this,9,6);s.pad(body,4,3);
            makeHeader();
            switch(page){
                case HOME:home();break;
                case EDITOR:editor();break;
                case ELEMENTS:elements();break;
                case INSPECTOR:inspector.render();break;
                case PROFILES:profiles();break;
                case INPUT:input();break;
                case KEYBOARD:keyboard();break;
                case EXTENSION:
                    if(extensionView!=null&&extensionView.getParent()==null)body.addView(extensionView,new LayoutParams(-1,-2));
                    break;
            }
        }else{setBackground(null);setPadding(0,0,0,0);}
        requestLayout();post(()->{if(open)scroller.scrollTo(0,oldY);place();});
    }
    private void makeHeader(){
        if(page==Page.INSPECTOR){inspector.header();return;}
        s.pad(header,0,0);
        String title,sub="";
        switch(page){
            case EDITOR:title="编辑按键布局";sub="拖动移动 · 双指缩放 · 对齐吸附跟随网格";break;
            case ELEMENTS:title="当前布局";sub="选择要编辑的控件";break;
            case PROFILES:title="王冠配置";sub="切换、管理和分享本地布局";break;
            case INPUT:title="触控输入";break;
            case KEYBOARD:title="虚拟键盘";break;
            case EXTENSION:title=extension;break;
            default:title="王冠";sub=profileName();
        }
        if(page==Page.HOME){
            View back=s.button("‹","收起王冠菜单","crown_ghost_button_bg",this::closePanel);
            header.addView(back,new LayoutParams(s.dp(40),s.dp(40)));s.gap(header,6);
        }
        LinearLayout text=s.column();s.pageTitle(text,title,sub);header.addView(text,s.weighted(-2));
        if(page==Page.HOME)return;
        if(page!=Page.HOME&&page!=Page.EDITOR)
            header.addView(s.button("‹","返回王冠","crown_ghost_button_bg",this::back),new LayoutParams(s.dp(42),s.dp(38)));
        header.addView(s.button("×","收起王冠菜单","crown_ghost_button_bg",this::closePanel),new LayoutParams(s.dp(42),s.dp(38)));
    }
    private void back(){
        if(page==Page.INSPECTOR||page==Page.ELEMENTS)go(Page.EDITOR);
        else if(page==Page.KEYBOARD)go(Page.INPUT);
        else {extensionView=null;go(editing()?Page.EDITOR:Page.HOME);}
    }
    private void home(){
        boolean visible=state.optBoolean("visible",true);
        homeRow(visible?"ic_visibility_off":"ic_visibility","显示/隐藏按键",visible?"屏幕按键已显示":"屏幕按键已隐藏","显示或隐藏屏幕按键",()->{send("toggle");closePanel();});
        homeRow("ic_mouse_cute","触控输入",flag("touchEnabled",true)?"触控已开启":"触控已关闭","触控输入",()->go(Page.INPUT));
        homeRow("phc_layers","切换配置","当前配置："+profileName(),"切换配置",()->go(Page.PROFILES));
        homeRow("phc_action_edit","编辑按键布局","添加、移动和调整控件","编辑按键布局",()->send("edit"));
        if(!extension.isEmpty())homeRow("phc_settings",extension,"",extension,()->send("extension"));
        homeRow("ic_send_keys_cute","发送组合键","","发送组合键",()->picker("发送组合键","",true,b->send("tap:"+b)));
        homeRow("phc_action_reset","复位王冠位置","还原到右上方的安全位置","复位王冠位置",()->{
            x=DEFAULT_X;y=DEFAULT_Y;savePosition();closePanel();
        });
    }
    private void homeRow(String icon,String title,String detail,String desc,Runnable action){s.addFull(body,s.homeRow(icon,title,detail,desc,action),6);}
    void line(String icon,String title,String detail,String desc,Runnable action){s.addFull(body,s.line(icon,title,detail,desc,action),4);}
    void section(String label){TextView t=s.text(label,12,s.accent(),true);s.pad(t,3,4);s.addFull(body,t,6);}
    LinearLayout pair(){LinearLayout line=s.row();s.addFull(body,line,4);return line;}
    void foot(String label,String desc,String style,Runnable action){
        footer.setVisibility(VISIBLE);if(footer.getChildCount()>0)s.gap(footer,5);
        footer.addView(s.button(label,desc,style,action),s.weighted(42));
    }
    private void editor(){
        LayoutPalette.populate(this);
        line("phc_stack","当前控件",state.optJSONArray("elements")==null?"":state.optJSONArray("elements").length()+" 个控件","当前布局控件",()->go(Page.ELEMENTS));
        section("布局操作");
        line("phc_action_auto_color","全部控件自动配色","从各控件下方取得背景色","全部控件自动配色",()->send("autoColorAll"));
        line("phc_layers","导入或导出布局","可复制 JSON 或选择本地文件","布局导入导出",()->transfer(false));
        line("phc_action_reset","恢复初始布局","","还原当前配置",()->confirm("恢复当前配置的初始布局？",()->send("reset")));
        foot("取消","取消布局修改","crown_ghost_button_bg",()->{send("cancel");go(Page.HOME);});
        foot("保存布局","保存布局","crown_primary_button_bg",()->{send("save");go(Page.HOME);});
    }
    private void elements(){
        JSONArray rows=state.optJSONArray("elements");
        if(rows==null||rows.length()==0){line("ic_add","添加首个控件","","返回控件库",()->go(Page.EDITOR));return;}
        for(int i=0;i<rows.length();i++){JSONObject o=rows.optJSONObject(i);if(o==null)continue;
            String id=o.optString("id"),type=o.optString("type"),name=o.optString("label");ControlCatalog item=ControlCatalog.get(type);
            line(item==null?"phc_key":item.icon,name,item==null?"":item.title,"选择控件 "+name,()->choose("select:"+id));}
    }
    JSONArray keys(){JSONArray keys=state.optJSONArray("keys");return keys==null?new JSONArray():keys;}
    void picker(String title,String current,boolean multi,BindingPicker.Done done){
        if(keys().length()==0){notice("按键列表尚未就绪");send("status");return;}
        new BindingPicker(s,title,keys(),current,multi,done);
    }
    String profileName(){
        JSONArray names=state.optJSONArray("profileNames"),ids=state.optJSONArray("profileIds");int active=state.optInt("profile");
        if(ids!=null&&names!=null)for(int i=0;i<ids.length();i++)if(ids.optInt(i,-1)==active)return names.optString(i);
        return active==1?"单手":"双手";
    }
    private void profiles(){
        JSONArray ids=state.optJSONArray("profileIds"),names=state.optJSONArray("profileNames");
        if(ids==null){ids=new JSONArray(Arrays.asList(0,1));names=new JSONArray(Arrays.asList("双手","单手"));}
        if(names==null)names=new JSONArray();
        int active=state.optInt("profile");
        for(int i=0;i<ids.length();i++){
            final int id=ids.optInt(i,i);String name=names.optString(i,"配置 "+(i+1));
            line(id==active?"phc_action_check":"phc_layers",name,id==active?"当前配置":"",
                id==0?"双手配置":id==1?"单手配置":"切换 "+name,()->send("profile:"+id));
        }
        section("管理配置");
        line("ic_add","新建配置","从空白布局开始","新建配置",()->ask("新建配置","配置名称","",32,t->send("profileNew:"+t)));
        line("ic_copy","复制当前配置",profileName(),"复制当前配置",()->ask("复制配置","新配置名称",profileName()+" 副本",32,t->send("profileCopy:"+t)));
        line("phc_action_edit","重命名当前配置","","重命名配置",()->ask("重命名配置","配置名称",profileName(),32,t->send("profileRename:"+t)));
        line("phc_stack","导入或导出配置","分享或备份 JSON","配置导入导出",()->transfer(true));
        if(ids.length()>1)line("ic_delete","删除当前配置","","删除配置",()->confirm("删除“"+profileName()+"”？",()->send("profileDelete")));
    }
    boolean flag(String key,boolean fallback){
        Object val=state.opt(key);if(val instanceof Number)return ((Number)val).intValue()!=0;
        return state.optBoolean(key,fallback);
    }
    private void input(){
        boolean touch=flag("touchEnabled",true),vibrate=flag("vibration",false);
        line("phc_hand_tap","触控输入",touch?"已开启":"已关闭","触控输入开关",()->send("appearance:touchEnabled:"+(touch?0:1)));
        boolean relative=prefs.getBoolean("relativePointer",false);
        line("ic_mouse_cute","指针模式",relative?"触摸板 · 相对移动":"直接触摸 · 点按落点","指针模式",()->{
            String[] modes={"直接触摸","触摸板指针"};
            s.dialog().setTitle("指针模式").setSingleChoiceItems(modes,relative?1:0,(dialog,index)->{
                prefs.edit().putBoolean("relativePointer",index==1).apply();
                applyPointerSettings();signature="";render();dialog.dismiss();
            }).setNegativeButton("取消",null).show();
        });
        if(relative){
            line("ic_pan_zoom_cute","指针与滚动速度","指针 "+prefs.getInt("pointerSpeed",100)+"%  ·  滚动 "+prefs.getInt("pointerScroll",100)+"%",
                "指针与滚动速度",this::pointerSpeeds);
            boolean motion=prefs.getBoolean("pointerMotionOnly",false),doubleDrag=prefs.getBoolean("pointerDoubleDrag",false);
            line("ic_mouse_cute","仅移动指针",motion?"已开启":"轻点左击，双指轻点右击，双指滑动滚动","仅移动指针",()->pointerToggle("pointerMotionOnly",!motion));
            if(!motion)line("phc_hand_tap","双击按住拖动",doubleDrag?"已开启":"长按 650 毫秒可拖动","双击按住拖动",()->pointerToggle("pointerDoubleDrag",!doubleDrag));
            if(!motion&&doubleDrag)line("phc_hand_tap","双击识别间隔",prefs.getInt("pointerDoubleTapMs",125)+" 毫秒","双击识别间隔",this::pointerDoubleTapTime);
        }
        line("ic_keyboard_cute","虚拟键盘","全屏按键面板","全屏实体键盘",()->go(Page.KEYBOARD));
        line("phc_keyboard","系统软键盘","输入文字并发送给当前文本框","系统软键盘",this::ime);
        line("ic_send_keys_cute","发送按键","选择按键或组合","发送按键",()->picker("发送按键","",true,b->send("tap:"+b)));
        line("ic_rumble_cute","触控振动",vibrate?"已开启":"已关闭","触控振动",()->{
            prefs.edit().putBoolean("haptics",!vibrate).apply();send("appearance:vibration:"+(vibrate?0:1));});
    }
    private void pointerToggle(String key,boolean value){
        prefs.edit().putBoolean(key,value).apply();applyPointerSettings();signature="";render();
    }
    private void applyPointerSettings(){
        windowControls.pointerSettings(flag("touchEnabled",true)&&prefs.getBoolean("relativePointer",false)&&!editing(),
            prefs.getBoolean("pointerMotionOnly",false),prefs.getBoolean("pointerDoubleDrag",false),
            prefs.getInt("pointerSpeed",100),prefs.getInt("pointerScroll",100),prefs.getInt("pointerDoubleTapMs",125));
        windowControls.measureViewport(interactiveArea());
    }
    private void pointerSpeeds(){
        LinearLayout content=s.column();s.pad(content,16,8);
        int[] values={prefs.getInt("pointerSpeed",100),prefs.getInt("pointerScroll",100)};
        String[] labels={"指针速度","滚动速度"};
        for(int i=0;i<2;i++){
            final int n=i;TextView value=s.text(labels[n]+"  "+values[n]+"%",14,s.ink(),true);content.addView(value);
            android.widget.SeekBar bar=new android.widget.SeekBar(activity);bar.setMax((i==0?1000:500)-1);
            bar.setProgress(values[i]-1);bar.setContentDescription(labels[n]);content.addView(bar,new LayoutParams(-1,s.dp(42)));
            bar.setOnSeekBarChangeListener(new android.widget.SeekBar.OnSeekBarChangeListener(){
                public void onStartTrackingTouch(android.widget.SeekBar b){}
                public void onStopTrackingTouch(android.widget.SeekBar b){}
                public void onProgressChanged(android.widget.SeekBar b,int v,boolean user){values[n]=v+1;value.setText(labels[n]+"  "+values[n]+"%");}
            });
        }
        s.dialog().setTitle("指针与滚动速度").setView(content).setNegativeButton("取消",null)
            .setNeutralButton("恢复 100%",(d,w)->saveSpeeds(100,100))
            .setPositiveButton("应用",(d,w)->saveSpeeds(values[0],values[1])).show();
    }
    private void saveSpeeds(int speed,int scroll){
        prefs.edit().putInt("pointerSpeed",speed).putInt("pointerScroll",scroll).apply();
        applyPointerSettings();signature="";render();
    }
    private void pointerDoubleTapTime(){
        LinearLayout content=s.column();s.pad(content,16,8);
        int initial=prefs.getInt("pointerDoubleTapMs",125);
        TextView value=s.text(initial+" 毫秒",14,s.ink(),true);content.addView(value);
        SeekBar slider=new SeekBar(activity);slider.setContentDescription("双击间隔滑块");
        slider.setMax(39);slider.setProgress(initial/25-1);content.addView(slider,new LayoutParams(-1,s.dp(42)));
        slider.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener(){
            public void onStartTrackingTouch(SeekBar bar){}
            public void onStopTrackingTouch(SeekBar bar){}
            public void onProgressChanged(SeekBar bar,int progress,boolean user){value.setText((progress+1)*25+" 毫秒");}
        });
        s.dialog().setTitle("双击识别间隔").setView(content).setNegativeButton("取消",null)
            .setNeutralButton("恢复 125 毫秒",(d,w)->saveDoubleTapTime(125))
            .setPositiveButton("应用",(d,w)->saveDoubleTapTime((slider.getProgress()+1)*25)).show();
    }
    private void saveDoubleTapTime(int value){
        prefs.edit().putInt("pointerDoubleTapMs",value).apply();
        applyPointerSettings();signature="";render();
    }
    private void keyboard(){physicalKeyboard=new LocalKeyboard(this);physicalKeyboard.populate();}
    @Override public void onWindowFocusChanged(boolean focused){
        super.onWindowFocusChanged(focused);
        if(!focused){endDrag(true,null);if(physicalKeyboard!=null)physicalKeyboard.release();}
    }
    private void ime(){send("textBegin");ask("系统软键盘","输入文字","",1024,t->{closePanel();send("text:"+t);});}
    void confirm(String msg,Runnable action){s.dialog().setMessage(msg).setNegativeButton("取消",null).setPositiveButton("确定",(d,i)->action.run()).show();}
    void ask(String title,String hint,String initial,int max,BindingPicker.Done done){
        EditText input=new EditText(activity);input.setSingleLine(true);input.setHint(hint);input.setText(initial);input.selectAll();
        input.setFilters(new InputFilter[]{new InputFilter.LengthFilter(max)});
        input.setTextColor(s.ink());input.setHintTextColor(s.muted());s.pad(input,12,4);
        LinearLayout box=s.column();s.pad(box,16,4);box.addView(input);
        AlertDialog d=s.dialog().setTitle(title).setView(box).setNegativeButton("取消",null)
            .setPositiveButton("确定",(item,i)->done.accept(input.getText().toString())).create();
        input.requestFocus();d.setOnShowListener(v->{input.requestFocus();android.view.inputmethod.InputMethodManager ime=
            (android.view.inputmethod.InputMethodManager)activity.getSystemService(Context.INPUT_METHOD_SERVICE);if(ime!=null)ime.showSoftInput(input,android.view.inputmethod.InputMethodManager.SHOW_IMPLICIT);});
        d.show();
    }
    private ClipboardManager clipboard(){return (ClipboardManager)activity.getSystemService(Context.CLIPBOARD_SERVICE);}
    private void transfer(boolean profile){
        s.dialog().setTitle(profile?"配置导入与导出":"布局导入与导出").setItems(new String[]{"从剪贴板导入","从文件导入","导出…"},(dialog,i)->{
            importCommand=profile?"profileImport:":"import:";
            if(i==0){ClipData clip=clipboard().getPrimaryClip();
                if(clip==null||clip.getItemCount()==0){notice("剪贴板为空");return;}
                CharSequence value=clip.getItemAt(0).getText();importText(value==null?"":value.toString());}
            else if(i==1)LayoutFiles.choose(activity,null);
            else{exportField=profile?"profileJson":"layoutJson";send(profile?"profileExport":"export");}
        }).setNegativeButton("取消",null).show();
    }
    private void importText(String json){
        String data=json.trim();
        if(data.isEmpty()||data.length()>256*1024){notice("布局内容为空或过大");return;}
        try{new JSONObject(data);}catch(org.json.JSONException invalid){notice("未能读取布局 JSON");return;}
        String cmd=importCommand.isEmpty()?(editing()?"import:":"profileImport:"):importCommand;
        if(cmd.equals("import:")&&!editing()){notice("请先进入布局编辑");return;}
        confirm(cmd.equals("profileImport:")?"将此布局导入为新配置？":"将此布局导入当前草稿？",()->send(cmd+data));
    }
    private void exportChoice(String json){
        s.dialog().setTitle("导出配置").setItems(new String[]{"复制 JSON","保存为文件"},(d,i)->{
            if(i==0){clipboard().setPrimaryClip(ClipData.newPlainText("Crown layout",json));notice("布局已复制");}
            else LayoutFiles.choose(activity,json);
        }).setNegativeButton("取消",null).show();
    }
    private static View surface(View view){
        if(view instanceof android.view.SurfaceView)return view;
        if(view instanceof android.view.ViewGroup){android.view.ViewGroup g=(android.view.ViewGroup)view;
            for(int i=0;i<g.getChildCount();i++){View target=surface(g.getChildAt(i));if(target!=null)return target;}}
        return null;
    }
    private void updateGrid(){
        if(!editing()){if(grid!=null)root.removeView(grid);grid=null;return;}
        if(grid==null){grid=new EditGrid(activity);root.addView(grid,root.indexOfChild(this),new FrameLayout.LayoutParams(-1,-1));}
        Rect area;
        if(windowControls.active())area=windowControls.available();
        else {
            View player=surface(root);if(player==null||player.getWidth()==0)return;
            int[] a=new int[2],b=new int[2];root.getLocationOnScreen(a);player.getLocationOnScreen(b);
            int l=b[0]-a[0],t=b[1]-a[1];area=new Rect(l,t,l+player.getWidth(),t+player.getHeight());
        }
        FrameLayout.LayoutParams lp=(FrameLayout.LayoutParams)grid.getLayoutParams();
        int l=area.left-root.getPaddingLeft(),t=area.top-root.getPaddingTop();
        if(lp.width!=area.width()||lp.height!=area.height()||lp.leftMargin!=l||lp.topMargin!=t){
            lp.width=area.width();lp.height=area.height();lp.leftMargin=l;lp.topMargin=t;lp.gravity=Gravity.TOP|Gravity.LEFT;grid.setLayoutParams(lp);}
        int logical=state.optInt("gridWidth",32);
        grid.setSpacing(logical<=1?0:logical*area.height()/(float)Math.max(1,state.optInt("canvasHeight",1080)));
    }
    private Rect usable(){
        Rect r=new Rect();root.getWindowVisibleDisplayFrame(r);
        int[] p=new int[2];root.getLocationOnScreen(p);r.offset(-p[0],-p[1]);
        if(!r.intersect(0,0,root.getWidth(),root.getHeight()))r.set(0,0,root.getWidth(),root.getHeight());
        WindowInsets wi=Build.VERSION.SDK_INT>=23?root.getRootWindowInsets():null;
        if(Build.VERSION.SDK_INT>=28&&wi!=null&&wi.getDisplayCutout()!=null){android.view.DisplayCutout c=wi.getDisplayCutout();
            r.left=Math.max(r.left,c.getSafeInsetLeft());r.right=Math.min(r.right,root.getWidth()-c.getSafeInsetRight());
            r.top=Math.max(r.top,c.getSafeInsetTop());r.bottom=Math.min(r.bottom,root.getHeight()-c.getSafeInsetBottom());}
        return r;
    }
    private Rect interactiveArea(){
        Rect r=new Rect(0,0,root.getWidth(),root.getHeight());
        WindowInsets wi=Build.VERSION.SDK_INT>=23?root.getRootWindowInsets():null;
        if(wi!=null){
            int left=0,top=0,right=0,bottom=0;
            if(Build.VERSION.SDK_INT>=30){
                android.graphics.Insets bars=wi.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.ime());
                left=bars.left;top=bars.top;right=bars.right;bottom=bars.bottom;
            }else{
                int flags=root.getSystemUiVisibility()|root.getRootView().getSystemUiVisibility();
                if((flags&SYSTEM_UI_FLAG_HIDE_NAVIGATION)==0){left=wi.getSystemWindowInsetLeft();right=wi.getSystemWindowInsetRight();bottom=wi.getSystemWindowInsetBottom();}
                if((flags&SYSTEM_UI_FLAG_FULLSCREEN)==0)top=wi.getSystemWindowInsetTop();
            }
            View window=root.getRootView();int[] offset=new int[2],origin=new int[2];
            root.getLocationInWindow(offset);window.getLocationInWindow(origin);
            r.intersect(origin[0]-offset[0]+left,origin[1]-offset[1]+top,
                origin[0]-offset[0]+window.getWidth()-right,origin[1]-offset[1]+window.getHeight()-bottom);
        }
        return r;
    }
    private Rect handleArea(){
        Rect r=interactiveArea();
        int size=s.dp(46),gap=s.dp(12);
        r.inset(Math.max(0,Math.min(gap,(r.width()-size)/2)),Math.max(0,Math.min(gap,(r.height()-size)/2)));
        return r;
    }
    private void avoidCutout(Rect area,Rect handle){
        if(Build.VERSION.SDK_INT<28)return;
        WindowInsets wi=root.getRootWindowInsets();if(wi==null||wi.getDisplayCutout()==null)return;
        int[] offset=new int[2];root.getLocationInWindow(offset);
        for(Rect windowHole:wi.getDisplayCutout().getBoundingRects()){
            Rect hole=new Rect(windowHole);hole.offset(-offset[0],-offset[1]);
            if(!Rect.intersects(handle,hole))continue;
            int up=hole.top-handle.bottom,down=hole.bottom-handle.top;
            boolean canUp=handle.top+up>=area.top,canDown=handle.bottom+down<=area.bottom;
            if(canUp||canDown){handle.offset(0,canUp&&(!canDown||-up<down)?up:down);continue;}
            int left=hole.left-handle.right,right=hole.right-handle.left;
            if(handle.left+left>=area.left)handle.offset(left,0);
            else if(handle.right+right<=area.right)handle.offset(right,0);
        }
    }
    @Override public WindowInsets onApplyWindowInsets(WindowInsets insets){
        WindowInsets result=super.onApplyWindowInsets(insets);post(this::place);return result;
    }
    private int dockRightMargin(Rect r){
        if(r.width()<=r.height())return 0;
        return Math.min(Math.round(r.width()*.025f),Math.max(0,r.width()/2-s.dp(235)));
    }
    private int dockVerticalMargin(Rect r){
        if(r.width()<=r.height())return 0;
        return Math.min(Math.round(r.height()*.05f),Math.max(0,(r.height()-s.dp(245))/2));
    }
    private void place(){
        if(root==null||root.getWidth()==0||root.getHeight()==0)return;
        Rect r=open?usable():handleArea();
        if(r.isEmpty())return;
        int w,h,l,t;
        if(open){
            boolean dock=editing(),portrait=r.width()<=r.height();
            w=dock?(portrait?r.width():r.width()/2-dockRightMargin(r)):(page==Page.KEYBOARD?r.width():Math.round(r.width()*.81f));
            h=dock?r.height()-2*dockVerticalMargin(r):(page==Page.KEYBOARD?r.height():Math.round(r.height()*.88f));
            l=dock?r.right-w-dockRightMargin(r):r.left+(r.width()-w)/2;
            t=r.top+(r.height()-h)/2;
        }else{
            w=Math.min(s.dp(46),r.width());h=Math.min(s.dp(46),r.height());
            l=r.left+Math.round(x*(r.width()-w));t=r.top+Math.round(y*(r.height()-h));
            Rect handle=new Rect(l,t,l+w,t+h);avoidCutout(r,handle);l=handle.left;t=handle.top;
        }
        View target=open?this:collapsed;
        FrameLayout.LayoutParams lp=(FrameLayout.LayoutParams)target.getLayoutParams();
        l-=root.getPaddingLeft();t-=root.getPaddingTop();
        if(lp!=null&&(lp.width!=w||lp.height!=h||lp.leftMargin!=l||lp.topMargin!=t)){
            lp.width=w;lp.height=h;lp.leftMargin=l;lp.topMargin=t;target.setLayoutParams(lp);
            target.invalidate();root.postInvalidateOnAnimation();
        }
    }
    private static float unit(float value){return Math.max(0,Math.min(1,value));}
    private float readPosition(String key,float fallback){
        Object old=prefs.getAll().get(key);
        if(old==null)return fallback;
        if(old instanceof Number){
            float n=((Number)old).floatValue();
            if(!Float.isNaN(n)&&!Float.isInfinite(n)&&n>=0&&n<=1)return n;
        }
        prefs.edit().putFloat(key,fallback).apply();return fallback;
    }
    private void savePosition(){prefs.edit().putFloat("x",x).putFloat("y",y).apply();}
    private boolean hasHandleShortcut(){return extensionShortcut&&!extension.isEmpty()&&!editing();}
    private void clearHandleTap(){
        collapsed.removeCallbacks(confirmHandleTap);
        pendingHandleTap=false;secondHandleTap=false;
    }
    private void performHandleTap(){
        clearHandleTap();
        if(!open&&collapsed.isShown())collapsed.performClick();
    }
    private void handleTap(MotionEvent released){
        if(!hasHandleShortcut()){
            performHandleTap();return;
        }
        if(secondHandleTap&&released.getEventTime()-handleDownTime<ViewConfiguration.getLongPressTimeout()){
            clearHandleTap();
            if(prefs.getBoolean("haptics",false))
                collapsed.performHapticFeedback(android.view.HapticFeedbackConstants.VIRTUAL_KEY);
            send("extensionShortcut");return;
        }
        secondHandleTap=false;pendingHandleTap=true;
        firstHandleUpTime=released.getEventTime();firstHandleX=downX;firstHandleY=downY;
        collapsed.postDelayed(confirmHandleTap,ViewConfiguration.getDoubleTapTimeout());
    }
    @Override protected void onDetachedFromWindow(){
        clearHandleTap();super.onDetachedFromWindow();
    }
    private void endDrag(boolean cancel,MotionEvent click){
        if(cancel)clearHandleTap();
        if(dragPointer<0)return;
        boolean moved=dragging;dragPointer=-1;dragging=false;
        root.requestDisallowInterceptTouchEvent(false);
        if(cancel){x=dragStartX;y=dragStartY;place();}
        else if(moved)savePosition();
        else if(click!=null)handleTap(click);
    }
    private boolean drag(View v,MotionEvent e){
        int action=e.getActionMasked();
        if(action==MotionEvent.ACTION_DOWN){
            dragPointer=e.getPointerId(0);dragging=false;dragStartX=x;dragStartY=y;
            downX=e.getRawX();downY=e.getRawY();touchOffsetX=e.getX();touchOffsetY=e.getY();
            handleDownTime=e.getEventTime();
            long gap=handleDownTime-firstHandleUpTime;
            boolean second=pendingHandleTap&&hasHandleShortcut()&&gap>=0&&gap<=ViewConfiguration.getDoubleTapTimeout()
                &&Math.hypot(downX-firstHandleX,downY-firstHandleY)<=ViewConfiguration.get(activity).getScaledDoubleTapSlop();
            clearHandleTap();secondHandleTap=second;
            root.requestDisallowInterceptTouchEvent(true);return true;
        }
        if(action==MotionEvent.ACTION_CANCEL){endDrag(true,null);return true;}
        int index=e.findPointerIndex(dragPointer);if(index<0)return true;
        if(action==MotionEvent.ACTION_POINTER_DOWN){clearHandleTap();return true;}
        boolean up=action==MotionEvent.ACTION_UP || (action==MotionEvent.ACTION_POINTER_UP && e.getActionIndex()==index);
        if(!up && action!=MotionEvent.ACTION_MOVE)return true;
        float rawX=e.getRawX()+e.getX(index)-e.getX(0),rawY=e.getRawY()+e.getY(index)-e.getY(0);
        if(!dragging&&Math.hypot(rawX-downX,rawY-downY)>ViewConfiguration.get(activity).getScaledTouchSlop()){
            dragging=true;clearHandleTap();
        }
        if(dragging){
            Rect r=handleArea();int[] origin=new int[2];root.getLocationOnScreen(origin);
            x=unit((rawX-origin[0]-touchOffsetX-r.left)/Math.max(1,r.width()-collapsed.getWidth()));
            y=unit((rawY-origin[1]-touchOffsetY-r.top)/Math.max(1,r.height()-collapsed.getHeight()));place();
        }
        if(up)endDrag(false,action==MotionEvent.ACTION_UP?e:null);
        return true;
    }
}
