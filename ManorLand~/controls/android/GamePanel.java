package com.pangpangsoft.manorport;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.DialogInterface;
import android.text.InputType;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.SurfaceView;
import android.view.KeyEvent;
import android.view.inputmethod.EditorInfo;
import android.widget.Button;
import android.widget.EditText;
import android.widget.FrameLayout;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import com.unity3d.player.UnityPlayer;
import org.json.JSONArray;
import org.json.JSONObject;
import java.lang.ref.WeakReference;

public final class GamePanel {
    private static WeakReference<Activity> owner = new WeakReference<>(null);
    private static FrameLayout panel;
    private static JSONObject model;
    private static LinearLayout body;
    private static ScrollView scroll;
    private static String page = "";
    private static boolean awaiting;

    private static int dp(Activity a,int value) {
        return Math.round(value * a.getResources().getDisplayMetrics().density);
    }
    private static void send(String method,String value) {
        UnityPlayer.UnitySendMessage("ManorLand controls",method,value);
    }
    private static JSONObject parse(String json) {
        try { return new JSONObject(json); }
        catch (org.json.JSONException bad) { throw new IllegalArgumentException(bad); }
    }
    public static void open(Activity a,String data) {
        a.runOnUiThread(()->{
            if (a.isFinishing() || a.isDestroyed()) { send("Closed",""); return; }
            model=parse(data); owner=new WeakReference<>(a); awaiting=false;
            if (panel!=null && panel.isAttachedToWindow()) { render(a); return; }
            FrameLayout root=a.findViewById(android.R.id.content);
            if (root==null) { send("Closed",""); return; }
            panel=new FrameLayout(a);panel.setBackgroundColor(0x66000000);panel.setClickable(true);
            LinearLayout card=new LinearLayout(a);card.setOrientation(LinearLayout.VERTICAL);card.setClickable(true);
            android.util.TypedValue bg=new android.util.TypedValue();
            a.getTheme().resolveAttribute(android.R.attr.colorBackground,bg,true);
            card.setBackgroundColor(bg.type>=16 && bg.type<=31 ? bg.data : 0xff303030);
            card.setElevation(dp(a,12));card.setPadding(dp(a,12),dp(a,8),dp(a,12),dp(a,6));
            TextView title=new TextView(a);title.setText("ManorLand · 游戏工具");title.setTextSize(20);card.addView(title);
            scroll=new ScrollView(a); body=new LinearLayout(a); body.setOrientation(LinearLayout.VERTICAL);
            body.setPadding(dp(a,16),dp(a,6),dp(a,16),dp(a,8)); scroll.addView(body);
            card.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
            Button done=new Button(a);done.setText("关闭");done.setOnClickListener(v->dismiss());card.addView(done);
            panel.addView(card,new FrameLayout.LayoutParams(Math.min(dp(a,620),Math.max(1,root.getWidth()-dp(a,32))),
                Math.max(1,root.getHeight()-dp(a,24)),Gravity.CENTER));
            root.addView(panel,new FrameLayout.LayoutParams(-1,-1));
            panel.setElevation(dp(a,32));panel.setFocusableInTouchMode(true);panel.requestFocus();
            panel.setOnKeyListener((v,k,e)->{
                if(k!=KeyEvent.KEYCODE_BACK)return false;
                if(e.getAction()==KeyEvent.ACTION_UP)dismiss();return true;
            });
            page=""; render(a);
        });
    }
    private static void dismiss() {
        if(panel==null)return;
        if(panel.getParent() instanceof ViewGroup)((ViewGroup)panel.getParent()).removeView(panel);
        panel=null;body=null;scroll=null;awaiting=false;send("Closed","");
    }
    public static void close() {
        Activity a=owner.get(); if(a!=null) a.runOnUiThread(GamePanel::dismiss);
    }
    public static void update(String data) {
        Activity a=owner.get(); if (a==null) return;
        a.runOnUiThread(()->{if(panel!=null && panel.isAttachedToWindow()){ model=parse(data);awaiting=false;render(a); }});
    }
    private static void text(Activity a,String s) {
        TextView v=new TextView(a);v.setText(s);v.setPadding(dp(a,6),dp(a,4),dp(a,6),dp(a,4));body.addView(v);
    }
    private static void action(Activity a,String caption,boolean enabled,Runnable run) {
        Button v=new Button(a);v.setText(caption);v.setAllCaps(false);v.setEnabled(enabled && !awaiting && !model.optBoolean("busy"));
        v.setOnClickListener(x->run.run());body.addView(v);
    }
    private static void cmd(String value) {
        if (awaiting) return;
        awaiting=true;send("Command",value);
    }
    private static void go(Activity a,String target) {page=target;render(a);scroll.scrollTo(0,0);}
    private static void number(Activity a,String caption,int initial,int min,int max,String prefix) {
        EditText input=new EditText(a);input.setSingleLine(true);input.setInputType(InputType.TYPE_CLASS_NUMBER);
        input.setImeOptions(EditorInfo.IME_FLAG_NO_EXTRACT_UI|EditorInfo.IME_ACTION_DONE);
        input.setText(Integer.toString(initial));input.selectAll();
        AlertDialog edit=new AlertDialog.Builder(a).setTitle(caption).setView(input).setNegativeButton("取消",null)
            .setPositiveButton("应用",null).create();
        edit.setOnShowListener(d->edit.getButton(DialogInterface.BUTTON_POSITIVE).setOnClickListener(v->{
            try { int n=Integer.parseInt(input.getText().toString());
                if(n<min || n>max) throw new NumberFormatException();
                edit.dismiss();cmd(prefix+n);
            } catch(NumberFormatException bad){input.setError(min+" – "+max);}
        })); edit.show();
    }
    private static void confirm(Activity a,String label,String op) {
        new AlertDialog.Builder(a).setTitle(label).setMessage("应用后将写入当前游戏存档。")
            .setNegativeButton("取消",null).setPositiveButton("应用",(d,w)->cmd(op)).show();
    }
    private static void render(Activity a) {
        body.removeAllViews();
        String feedback=model.optString("feedback");
        if(!feedback.isEmpty()) text(a,feedback);
        if(!page.isEmpty()) action(a,"返回游戏工具",true,()->go(a,""));
        boolean saved=model.optBoolean("savedGame"),battle=model.optBoolean("battle");
        if(page.isEmpty()){
            action(a,"存档数值与解锁",saved,()->go(a,"save"));
            action(a,"战斗工具",true,()->go(a,"battle"));
            action(a,"显示与触控",true,()->go(a,"display"));
        } else if(page.equals("save")){
            int gold=model.optInt("gold"),points=model.optInt("points");
            action(a,"金币　"+gold,saved,()->number(a,"金币",gold,0,1000000000,"gold:"));
            action(a,"属性点　"+points,saved,()->number(a,"属性点",points,0,1000000000,"points:"));
            action(a,"六项属性等级",saved,()->go(a,"attributes"));
            action(a,"单位等级",saved,()->go(a,"units"));
            for(String[] entry:new String[][]{{"解锁地图并标记关卡已完成","stages"},{"解锁全部遗物","relics"},
                    {"标记已看过的场景","scenarios"},{model.optBoolean("gallery")?"关闭全图鉴标记":"开启全图鉴标记","gallery"}})
                action(a,entry[0],saved,()->confirm(a,entry[0],entry[1]));
        } else if(page.equals("attributes")){
            String[] labels={"生命","攻击","速度","金币收益","部署费用","法力"};
            JSONArray values=model.optJSONArray("attributes");
            for(int i=0;i<labels.length;i++){final int idx=i, value=values==null?0:values.optInt(i);
                action(a,labels[i]+"　"+value,saved,()->number(a,labels[idx],value,0,999,"attribute:"+idx+":"));}
        } else if(page.equals("units")){
            JSONArray levels=model.optJSONArray("unitLevels"), limits=model.optJSONArray("unitLimits");
            for(int i=0;i<model.optInt("unitCount");i++){final int idx=i;
                int level=levels.optInt(i),limit=limits.optInt(i);
                String label="单位 "+(i+1);
                action(a,label+"　"+level+" / "+limit,saved,()->number(a,label,Math.max(1,level),1,limit,"unit:"+idx+":"));}
            action(a,"全部单位升到各自上限",saved,()->confirm(a,"全部单位满级","units"));
        } else if(page.equals("battle")){
            for(String[] toggle:new String[][]{{"玩家无敌","protectedPlayer","protect"},{"持续补满法力","mana","mana"},{"持续补满部署点","cost","cost"}})
                action(a,toggle[0]+(model.optBoolean(toggle[1])?"　开":"　关"),true,()->cmd(toggle[2]));
            action(a,"玩家回满生命",battle,()->cmd("heal"));action(a,"解锁本场技能及强化",battle,()->cmd("skills"));
            action(a,"增加本场金币",battle,()->number(a,"本场增加金币",1000,1,1000000,"battleGold:"));
            action(a,"切换原游戏战斗倍速",battle,()->cmd("speed"));
        } else if(page.equals("display")){
            text(a,"当前设置　"+model.optInt("width")+" × "+model.optInt("height"));
            for(int[] size:new int[][]{{1920,1080},{1600,900},{1280,720}})
                action(a,size[0]+" × "+size[1],true,()->cmd("resolution:"+size[0]+":"+size[1]));
            action(a,"自定义分辨率",true,()->dimensions(a));
            JSONArray names=model.optJSONArray("qualityNames");
            if(names!=null)for(int i=0;i<names.length();i++){final int idx=i;
                action(a,"画质　"+names.optString(i)+(i==model.optInt("currentQuality")?"　✓":""),true,()->cmd("quality:"+idx));}
            for(int pct:new int[]{50,75,100})action(a,"内部渲染比例　"+pct+"%",true,()->cmd("scale:"+pct));
            action(a,"触控配置　战斗"+(!model.optBoolean("story")?"　✓":""),true,()->cmd("battle"));
            action(a,"触控配置　对话"+(model.optBoolean("story")?"　✓":""),true,()->cmd("story"));
        }
    }
    private static void dimensions(Activity a) {
        LinearLayout row=new LinearLayout(a);EditText[] inputs={new EditText(a), new EditText(a)};
        for(int i=0;i<2;i++){inputs[i].setSingleLine(true);inputs[i].setInputType(InputType.TYPE_CLASS_NUMBER);
            inputs[i].setText(String.valueOf(model.optInt(i==0?"width":"height")));
            row.addView(inputs[i],new LinearLayout.LayoutParams(0,-2,1));}
        AlertDialog dlg=new AlertDialog.Builder(a).setTitle("宽 × 高").setView(row).setNegativeButton("取消",null)
            .setPositiveButton("应用",null).create();
        dlg.setOnShowListener(d->dlg.getButton(DialogInterface.BUTTON_POSITIVE).setOnClickListener(v->{
            try {int w=Integer.parseInt(inputs[0].getText().toString()),h=Integer.parseInt(inputs[1].getText().toString());
                if(w<320||h<180||w>8192||h>8192)throw new NumberFormatException();
                dlg.dismiss();cmd("resolution:"+w+":"+h);
            } catch(NumberFormatException bad){inputs[0].setError("宽 320–8192，高 180–8192");}
        }));dlg.show();
    }

    private static WeakReference<SurfaceView> surfaceRef=new WeakReference<>(null);
    private static double aspect=16.0/9.0;
    public static void viewport(Activity activity,int width,int height) {
        activity.runOnUiThread(()->{
            if (width<=0||height<=0) return;
            aspect=(double)width/height;
            View content=activity.findViewById(android.R.id.content);
            if (content==null) return;
            SurfaceView s=findSurface(content);
            if(s==null) return;
            if(s!=surfaceRef.get()) {
                surfaceRef=new WeakReference<>(s);
                content.addOnLayoutChangeListener((v,l,t,r,b,ol,ot,or_,ob)->{if(r-l!=or_-ol||b-t!=ob-ot) v.post(()->fit(s));});
            }
            fit(s);
        });
    }
    private static SurfaceView findSurface(View v) {
        if(v instanceof SurfaceView)return (SurfaceView)v;
        if(v instanceof ViewGroup) {
            ViewGroup g=(ViewGroup)v;
            for(int i=0;i<g.getChildCount();i++){SurfaceView s=findSurface(g.getChildAt(i));if(s!=null)return s;}
        }
        return null;
    }
    private static void fit(SurfaceView s) {
        if(!(s.getParent() instanceof FrameLayout) || !(s.getLayoutParams() instanceof FrameLayout.LayoutParams))return;
        FrameLayout parent=(FrameLayout)s.getParent();
        int availableW=parent.getWidth()-parent.getPaddingLeft()-parent.getPaddingRight();
        int availableH=parent.getHeight()-parent.getPaddingTop()-parent.getPaddingBottom();
        if(availableW<=0||availableH<=0)return;
        int w=Math.min(availableW,(int)Math.round(availableH*aspect)),h=Math.min(availableH,(int)Math.round(w/aspect));
        FrameLayout.LayoutParams lp=(FrameLayout.LayoutParams)s.getLayoutParams();
        if(lp.width==w && lp.height==h && lp.gravity==Gravity.CENTER)return;
        parent.setBackgroundColor(android.graphics.Color.BLACK);
        lp.width=w;lp.height=h;lp.gravity=Gravity.CENTER;s.setLayoutParams(lp);
        android.util.Log.i("ManorPort","MANOR_VIEW area="+w+"x"+h+" window="+availableW+"x"+availableH);
    }
    private GamePanel(){}
}
