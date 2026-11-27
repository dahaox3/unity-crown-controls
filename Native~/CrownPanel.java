package io.github.unitycrown;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Context;
import android.content.SharedPreferences;
import android.graphics.Color;
import android.graphics.Rect;
import android.graphics.drawable.GradientDrawable;
import android.os.Build;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewConfiguration;
import android.view.WindowInsets;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import android.widget.Toast;
import com.unity3d.player.UnityPlayer;
import java.util.ArrayList;
import java.util.Arrays;
import org.json.JSONArray;
import org.json.JSONObject;

/** Android host for the local Unity port of the Crown layout and chord editor. */
public final class CrownPanel extends LinearLayout {
    private static final String OWNER="UnityCrown.Menu";
    private static final int INK=0xfff0f4f7, ACCENT=0xff83e9ce, MUTED=0xffaebfc2;
    private final Activity activity;
    private final FrameLayout root;
    private final SharedPreferences prefs;
    private final TextView handle;
    private ScrollView scroll;
    private EditGrid grid;
    private final LinearLayout actions;
    private JSONObject state=new JSONObject();
    private String extension="";
    private View extensionView;
    private String lastUi="";
    private float x,y,downX,downY,startX,startY;
    private boolean dragging;

    public static void attach(Activity activity,String state,String extension) {
        activity.runOnUiThread(() -> {
            if(activity.isFinishing() || activity.isDestroyed()) return;
            FrameLayout host=activity.findViewById(android.R.id.content);
            if(host==null) return;
            CrownPanel menu=host.findViewWithTag(OWNER);
            if(menu==null) menu=new CrownPanel(activity,host);
            try { menu.state=new JSONObject(state); }
            catch(org.json.JSONException invalid) { android.util.Log.e("UnityCrown","Invalid input state",invalid); return; }
            menu.extension=extension;
            menu.render();
        });
    }

    /** Embed an app-owned native controls view in the same draggable Crown window. */
    public static void showExtension(Activity activity,View content) {
        activity.runOnUiThread(() -> {
            FrameLayout host=activity.findViewById(android.R.id.content);
            CrownPanel menu=host==null?null:host.findViewWithTag(OWNER);
            if(menu==null || content.getParent()!=null)return;
            menu.extensionView=content;
            menu.scroll.setVisibility(VISIBLE);
            menu.lastUi="";
            menu.render();
        });
    }

    private CrownPanel(Activity activity,FrameLayout host) {
        super(activity);
        this.activity=activity; root=host; setTag(OWNER);
        prefs=activity.getSharedPreferences(OWNER,Context.MODE_PRIVATE);
        x=prefs.getFloat("x",1f); y=prefs.getFloat("y",.13f);
        setOrientation(VERTICAL);
        setBackground(shape(0xf5212c30,15));
        setElevation(dp(6)); setPadding(dp(3),dp(2),dp(3),dp(2));
        handle=make("♛","王冠菜单"); addView(handle);
        handle.setContentDescription("王冠菜单");
        handle.setBackground(shape(0xff245548,14));
        handle.setOnClickListener(v -> {
            if(scrollVisible()) close();
            else { scroll.setVisibility(VISIBLE); send("status"); render(); }
        });
        handle.setOnTouchListener(this::drag);
        scroll=new ScrollView(activity);
        scroll.setFillViewport(false);
        actions=new LinearLayout(activity); actions.setOrientation(VERTICAL);
        scroll.addView(actions); addView(scroll);
        scroll.setVisibility(GONE);
        root.addView(this,new FrameLayout.LayoutParams(-2,-2,Gravity.TOP|Gravity.LEFT));
        addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or_,ob) -> place());
        root.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or_,ob) -> {requestLayout();place();});
    }

    @Override protected void onMeasure(int widthSpec,int heightSpec) {
        if(scroll!=null && root!=null && scrollVisible() && root.getWidth()>0) {
            Rect r=usable();
            int w=Math.max(1, Math.min(dp(248),r.width()-getPaddingLeft()-getPaddingRight()));
            actions.measure(MeasureSpec.makeMeasureSpec(w,MeasureSpec.EXACTLY),MeasureSpec.UNSPECIFIED);
            LayoutParams lp=(LayoutParams)scroll.getLayoutParams();
            int h=Math.max(1,Math.min(actions.getMeasuredHeight(),r.height()-dp(48)));
            lp.width=w; lp.height=h;
        }
        super.onMeasure(widthSpec,heightSpec);
    }

    private boolean scrollVisible(){return scroll!=null && scroll.getVisibility()==VISIBLE;}
    private void close(){
        if(extensionView!=null){actions.removeAllViews();extensionView=null;lastUi="";}
        scroll.setVisibility(GONE);place();
    }
    private void send(String command){UnityPlayer.UnitySendMessage(OWNER,"Receive",command);}
    private boolean editing(){return state.optBoolean("editing",false);}
    private void render() {
        handle.setText(editing() ? "♛  编辑" : "♛  王冠");
        applyGrid();
        if(!scrollVisible()) return;
        String signature=state.toString()+"|"+extension;
        if(signature.equals(lastUi)) return;
        lastUi=signature;
        actions.removeAllViews();
        if(extensionView!=null){
            add(row(),"‹  返回王冠","返回王冠",() -> {extensionView=null;lastUi="";render();});
            if(extensionView.getParent()==null)actions.addView(extensionView,new LayoutParams(-1,-2));
        }
        else if(editing()) editor(); else play();
        requestLayout();
    }
    private void applyGrid(){
        if(!editing()){
            if(grid!=null)root.removeView(grid);
            grid=null;return;
        }
        if(grid==null){grid=new EditGrid(activity);root.addView(grid,root.indexOfChild(this),new FrameLayout.LayoutParams(-1,-1));}
        View surface=findSurface(root);
        if(surface==null || surface.getWidth()==0)return;
        int[] a=new int[2],b=new int[2];
        root.getLocationOnScreen(a);surface.getLocationOnScreen(b);
        FrameLayout.LayoutParams lp=(FrameLayout.LayoutParams)grid.getLayoutParams();
        int left=b[0]-a[0],top=b[1]-a[1];
        if(lp.width!=surface.getWidth() || lp.height!=surface.getHeight() || lp.leftMargin!=left || lp.topMargin!=top){
            lp.width=surface.getWidth();lp.height=surface.getHeight();lp.gravity=Gravity.TOP|Gravity.LEFT;
            lp.leftMargin=left;lp.topMargin=top;grid.setLayoutParams(lp);
        }
    }
    private static View findSurface(View view){
        if(view instanceof android.view.SurfaceView)return view;
        if(view instanceof android.view.ViewGroup){
            android.view.ViewGroup group=(android.view.ViewGroup)view;
            for(int i=0;i<group.getChildCount();i++){View s=findSurface(group.getChildAt(i));if(s!=null)return s;}
        }
        return null;
    }
    private void play() {
        LinearLayout row=row();
        int profile=state.optInt("profile");
        add(row,"双手","双手配置",() -> send("profile0")).setTextColor(profile==0?ACCENT:MUTED);
        add(row,"单手","单手配置",() -> send("profile1")).setTextColor(profile==1?ACCENT:MUTED);
        boolean visible=state.optBoolean("visible",true);
        add(row(),visible?"隐藏屏幕按键":"显示屏幕按键","显示或隐藏屏幕按键",() -> {send("toggle");close();});
        row=row();
        add(row,"编辑布局","编辑按键布局",() -> {send("edit");close();});
        add(row,"组合键","设置一键组合",() -> send("editCombo0"));
        if(!extension.isEmpty()) add(row(),extension,extension,() -> {close();send("extension");});
    }
    private void editor() {
        String label=state.optString("selected","");
        if(label.isEmpty()) {
            add(row(),"点选或拖动屏幕按键","返回选择按键",this::close);
        } else {
            String binding=state.optString("binding","");
            if(!state.optString("selectedLabel","").isEmpty()) label=state.optString("selectedLabel");
            String title=binding.isEmpty()?label:label+"  ·  "+binding.replace(","," + ");
            add(row(),title,"当前选择",this::close).setTextColor(ACCENT);
        }
        if(state.optBoolean("bindable",true) && !label.isEmpty())
            add(row(),state.optBoolean("combo")?"编辑组合键":"更改绑定","编辑选中按键绑定",this::bindings);
        LinearLayout row=row();
        adjust(row,"大小",state.optInt("size",100),"size");
        row=row(); adjust(row,"透明度",state.optInt("opacity",65),"opacity");
        row=row();
        add(row,"组合 1","选中组合一",() -> send("selectCombo0"));
        add(row,"组合 2","选中组合二",() -> send("selectCombo1"));
        row=row();
        add(row,"保存","保存布局",() -> {send("save");close();}).setTextColor(ACCENT);
        add(row,"取消","取消布局修改",() -> {send("cancel");close();});
        add(row,"还原","还原当前配置",() -> new AlertDialog.Builder(activity)
            .setMessage("将当前配置恢复为初始布局？").setNegativeButton("取消",null)
            .setPositiveButton("还原", (d,i) -> send("reset")).show());
    }
    private void adjust(LinearLayout row,String label,int val,String cmd) {
        add(row,"−","减小"+label,() -> send(cmd+"-"));
        TextView value=make(label+" "+val+"%",label); value.setTextSize(13); value.setClickable(false);
        row.addView(value,new LayoutParams(dp(106),dp(42)));
        add(row,"+","增大"+label,() -> send(cmd+"+"));
    }
    private String[] keys(){
        JSONArray a=state.optJSONArray(state.optBoolean("combo")?"keys":"actionKeys");
        if(a==null || a.length()==0) return new String[]{"W","A","S","D","Shift","Space","Q","E","C","Esc"};
        String[] choices=new String[a.length()];
        for(int i=0;i<choices.length;i++) choices[i]=a.optString(i);
        return choices;
    }
    private void bindings() {
        String[] keys=keys();
        AlertDialog.Builder builder=new AlertDialog.Builder(activity);
        if(!state.optBoolean("combo")) {
            builder.setTitle("选择按键").setItems(keys,(d,i) -> send("bind:"+keys[i]))
                .setNegativeButton("取消",null).show();
            return;
        }
        String initial=state.optString("binding","");
        ArrayList<String> chosen=new ArrayList<>();
        if(!initial.isEmpty()) chosen.addAll(Arrays.asList(initial.split(",")));
        boolean[] checked=new boolean[keys.length];
        for(int i=0;i<keys.length;i++) checked[i]=chosen.contains(keys[i]);
        AlertDialog dialog=builder.setTitle("组合键 · 按选择顺序触发")
            .setMultiChoiceItems(keys,checked,(d,i,on) -> {
                if(!on) chosen.remove(keys[i]);
                else if(chosen.size()<5) chosen.add(keys[i]);
                else {
                    ((AlertDialog)d).getListView().setItemChecked(i,false);
                    Toast.makeText(activity,"最多可选 5 个键",Toast.LENGTH_SHORT).show();
                }
            })
            .setNegativeButton("取消",null).setPositiveButton("应用",null).create();
        dialog.setOnShowListener(e -> dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v -> {
            if(chosen.isEmpty()){Toast.makeText(activity,"请选择至少一个按键",Toast.LENGTH_SHORT).show();return;}
            send("chord:"+android.text.TextUtils.join(",",chosen));dialog.dismiss();
        }));dialog.show();
    }

    private LinearLayout row() {
        LinearLayout row=new LinearLayout(activity);row.setGravity(Gravity.CENTER);
        actions.addView(row,new LayoutParams(-1,-2));return row;
    }
    private TextView add(LinearLayout row,String text,String desc,Runnable run) {
        TextView b=make(text,desc);row.addView(b,new LayoutParams(0,dp(42),1f));b.setOnClickListener(v->run.run());return b;
    }
    private TextView make(String text,String desc) {
        TextView b=new TextView(activity); b.setGravity(Gravity.CENTER); b.setText(text); b.setContentDescription(desc);
        b.setTextColor(INK); b.setTextSize(15); b.setMinWidth(dp(46));b.setHeight(dp(44));b.setSingleLine(true);
        b.setPadding(dp(6),0,dp(6),0);b.setClickable(true);return b;
    }
    private GradientDrawable shape(int color,int radius) {
        GradientDrawable drawable=new GradientDrawable();drawable.setColor(color);drawable.setCornerRadius(dp(radius));return drawable;
    }
    private int dp(int v){return Math.round(v*activity.getResources().getDisplayMetrics().density);}
    private Rect usable() {
        Rect r=new Rect();root.getWindowVisibleDisplayFrame(r);
        int[] origin=new int[2];root.getLocationOnScreen(origin);r.offset(-origin[0],-origin[1]);
        if(!r.intersect(0,0,root.getWidth(),root.getHeight()))r.set(0,0,root.getWidth(),root.getHeight());
        WindowInsets wi=Build.VERSION.SDK_INT>=23?root.getRootWindowInsets():null;
        if(Build.VERSION.SDK_INT>=28 && wi!=null && wi.getDisplayCutout()!=null) {
            android.view.DisplayCutout c=wi.getDisplayCutout();
            r.left=Math.max(r.left,c.getSafeInsetLeft());r.top=Math.max(r.top,c.getSafeInsetTop());
            r.right=Math.min(r.right,root.getWidth()-c.getSafeInsetRight());r.bottom=Math.min(r.bottom,root.getHeight()-c.getSafeInsetBottom());
        }
        r.inset(dp(5),dp(5));return r;
    }
    private void place() {
        if(getWidth()==0 || root.getWidth()==0)return;
        Rect r=usable();setX(r.left+x*Math.max(0,r.width()-getWidth()));setY(r.top+y*Math.max(0,r.height()-getHeight()));
    }
    private boolean drag(View v,MotionEvent e) {
        float dx=e.getRawX()-downX,dy=e.getRawY()-downY;
        switch(e.getActionMasked()){
            case MotionEvent.ACTION_DOWN:
                dragging=false;downX=e.getRawX();downY=e.getRawY();startX=getX();startY=getY();return true;
            case MotionEvent.ACTION_MOVE:
                if(Math.hypot(dx,dy)>ViewConfiguration.get(activity).getScaledTouchSlop())dragging=true;
                if(dragging){Rect r=usable();x=clamp((startX+dx-r.left)/Math.max(1,r.width()-getWidth()));
                    y=clamp((startY+dy-r.top)/Math.max(1,r.height()-getHeight()));place();}
                return true;
            case MotionEvent.ACTION_UP:
                if(dragging)prefs.edit().putFloat("x",x).putFloat("y",y).apply();else v.performClick();return true;
            default:return true;
        }
    }
    private static float clamp(float v){return Math.max(0f,Math.min(1f,v));}
}
