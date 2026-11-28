package io.github.unitycrown;

import android.app.Activity;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.Rect;
import android.graphics.RectF;
import android.os.SystemClock;
import android.util.SparseArray;
import android.util.SparseIntArray;
import android.view.InputDevice;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;
import com.unity3d.player.UnityPlayer;
import java.util.LinkedHashMap;
import org.json.JSONArray;
import org.json.JSONObject;

/** Full-window controls for a UnityPlayer that occupies only part of an Activity. */
final class WindowControls extends View {
    private static final int GAME=1,CROWN=2,BLACK=3;
    private static final String OWNER="UnityCrown.Menu";
    private final Activity activity;
    private final FrameLayout host;
    private final Rect game=new Rect(),safe=new Rect();
    private final int[] origin=new int[2],offset=new int[2];
    private final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Path path=new Path();
    private final RectF scratch=new RectF();
    private final LinkedHashMap<String,WindowControl> faces=new LinkedHashMap<>();
    private final SparseIntArray routes=new SparseIntArray();
    private final android.util.SparseBooleanArray pointerModes=new android.util.SparseBooleanArray();
    private final SparseArray<float[]> points=new SparseArray<>();
    private View player;
    private boolean requested,ready,editing,visible,touchEnabled,captureWorld;
    private int rootWidth,rootHeight;
    private int opacity;
    private String selected="";
    private long gameDownTime;
    private MotionEvent last;
    WindowControls(Activity activity, FrameLayout host) {
        super(host.getContext());
        this.activity = activity;
        this.host = host;
        paint.setTextAlign(Paint.Align.CENTER);
        setVisibility(GONE);setFocusable(false);setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
    }
    private View findPlayer() {
        View legacyPlayer = findPlayerInTree(host);
        if (legacyPlayer != null) return legacyPlayer;

        // Unity 6 exposes the view through the Activity's player connection.
        try {
            Object connection = activity.getClass().getMethod("getUnityPlayerConnection").invoke(activity);
            if (!(connection instanceof UnityPlayer)) return null;
            Object frameLayout = UnityPlayer.class.getMethod("getFrameLayout").invoke(connection);
            return frameLayout instanceof View ? (View) frameLayout : null;
        } catch (ReflectiveOperationException unavailable) {
            return null;
        }
    }
    private static View findPlayerInTree(View node){
        if(UnityPlayer.class.isInstance(node))return node;
        if(node instanceof ViewGroup){ViewGroup group=(ViewGroup)node;
            for(int i=0;i<group.getChildCount();i++){View hit=findPlayerInTree(group.getChildAt(i));if(hit!=null)return hit;}
        }
        return null;
    }
    boolean active(){return requested;}
    Rect available(){return safe;}
    void measureViewport(Rect available){
        int w=host.getWidth(),h=host.getHeight();
        if(w<1||h<1||available.isEmpty())return;
        if(player==null||!player.isAttachedToWindow())player=findPlayer();
        Rect bounds=new Rect();
        if(player!=null&&player.isShown()&&player.getWidth()>0&&player.getHeight()>0){
            host.getLocationInWindow(origin);player.getLocationInWindow(offset);
            int l=offset[0]-origin[0],t=offset[1]-origin[1];bounds.set(l,t,l+player.getWidth(),t+player.getHeight());
        }
        boolean enabled=!bounds.isEmpty()&&(bounds.left-available.left>2||bounds.top-available.top>2
            ||available.right-bounds.right>2||available.bottom-bounds.bottom>2);
        if(!enabled&&!requested)return;
        if(enabled==requested&&bounds.equals(game)&&safe.equals(available)&&w==rootWidth&&h==rootHeight)return;
        cancelStream();
        requested=enabled;safe.set(available);game.set(bounds);rootWidth=w;rootHeight=h;
        if(enabled){
            FrameLayout.LayoutParams lp=(FrameLayout.LayoutParams)getLayoutParams();
            lp.width=w;lp.height=h;lp.leftMargin=-host.getPaddingLeft();lp.topMargin=-host.getPaddingTop();
            lp.gravity=android.view.Gravity.TOP|android.view.Gravity.LEFT;setLayoutParams(lp);
        }
        ready=false;faces.clear();setVisibility(GONE);
        String metrics=enabled?w+","+h+","+safe.left+","+safe.top+","+safe.right+","+safe.bottom+","
            +game.left+","+game.top+","+game.right+","+game.bottom:"off";
        UnityPlayer.UnitySendMessage(OWNER,"CanvasViewport",metrics);
    }
    void update(JSONObject state){
        if(!requested||state.optInt("width")!=rootWidth||state.optInt("height")!=rootHeight)return;
        boolean replace=state.optBoolean("replace");
        if(!replace&&!ready)return;
        if(replace)faces.clear();
        JSONArray data=state.optJSONArray("elements");
        if(data!=null)for(int i=0;i<data.length();i++){
            JSONObject o=data.optJSONObject(i);if(o!=null){WindowControl f=new WindowControl(o);faces.put(f.id,f);}
        }
        editing=state.optBoolean("editing");visible=state.optBoolean("visible");touchEnabled=state.optBoolean("touchEnabled");
        captureWorld=state.optBoolean("captureWorld");selected=state.optString("selectedId");opacity=state.optInt("opacity",68);
        ready=true;setVisibility(VISIBLE);invalidate();
    }
    @Override protected void onDraw(Canvas c){
        if(!ready||(!editing&&!visible))return;
        int save=c.save();
        c.translate(-getLeft(),-getTop());c.clipRect(safe);
        for(WindowControl f:faces.values())f.draw(c,paint,path,scratch,opacity*.01f,editing,selected.equals(f.id),safe.height()/1080f);
        c.restoreToCount(save);
    }
    private int route(int id,float x,float y){
        if(editing)return CROWN;
        WindowControl hit=null;float nearest=Float.POSITIVE_INFINITY;
        if(touchEnabled&&visible&&safe.contains((int)x,(int)y))for(WindowControl f:faces.values()){
            if(f.type.equals("performance")||!f.hit(x,y)||hit!=null&&f.layer<hit.layer)continue;
            float distance=f.distance(x,y);
            if(hit==null||f.layer>hit.layer||distance<=nearest){hit=f;nearest=distance;}
        }
        if(hit!=null){
            if(hit.pointerMode)pointerModes.put(id,true);
            return CROWN;
        }
        boolean inside=game.contains((int)x,(int)y);
        if(inside&&touchEnabled&&(captureWorld||pointerModes.size()>0))return CROWN;
        return inside?GAME:BLACK;
    }
    private static void send(String phase,int id,float x,float y,long when){
        UnityPlayer.UnitySendMessage(OWNER,"CanvasTouch",phase+","+id+","+x+","+y+","+when);
    }
    @Override public boolean onTouchEvent(MotionEvent event){
        if(!ready||player==null||(!editing&&event.isFromSource(InputDevice.SOURCE_MOUSE)))return false;
        int action=event.getActionMasked(),idx=event.getActionIndex(),id=event.getPointerId(idx);
        if(action==MotionEvent.ACTION_DOWN){cancelStream();getParent().requestDisallowInterceptTouchEvent(true);}
        boolean down=action==MotionEvent.ACTION_DOWN||action==MotionEvent.ACTION_POINTER_DOWN;
        boolean up=action==MotionEvent.ACTION_UP||action==MotionEvent.ACTION_POINTER_UP;
        float x=event.getX(idx)+getLeft(),y=event.getY(idx)+getTop();
        if(down){routes.put(id,route(id,x,y));points.put(id,new float[]{x,y});}
        for(int i=0;i<event.getPointerCount();i++){
            int pointer=event.getPointerId(i);float[] p=points.get(pointer);if(p==null)continue;
            float px=event.getX(i)+getLeft(),py=event.getY(i)+getTop();
            if(routes.get(pointer)==CROWN){
                if(action==MotionEvent.ACTION_CANCEL)send("c",pointer,px,py,event.getEventTime());
                else if(down&&i==idx)send("d",pointer,px,py,event.getEventTime());
                else if(up&&i==idx)send("u",pointer,px,py,event.getEventTime());
                else if(p[0]!=px||p[1]!=py)send("m",pointer,px,py,event.getEventTime());
            }
            p[0]=px;p[1]=py;
        }
        sendGameEvent(event,action,id);
        if(up){routes.delete(id);points.remove(id);pointerModes.delete(id);}
        if(last!=null){last.recycle();last=null;}
        if(action==MotionEvent.ACTION_CANCEL||action==MotionEvent.ACTION_UP){
            routes.clear();points.clear();pointerModes.clear();getParent().requestDisallowInterceptTouchEvent(false);
        }else last=MotionEvent.obtainNoHistory(event);
        return true;
    }
    /** Rebuild the game's own stream. A Crown press must never become an extra game pointer. */
    private void sendGameEvent(MotionEvent source,int action,int changed){
        int count=0,index=-1;
        for(int i=0;i<source.getPointerCount();i++)if(routes.get(source.getPointerId(i))==GAME){
            if(source.getPointerId(i)==changed)index=count;
            count++;
        }
        if(count==0)return;
        int next=MotionEvent.ACTION_MOVE;
        if(action==MotionEvent.ACTION_CANCEL)next=MotionEvent.ACTION_CANCEL;
        else if(index>=0){
            if(action==MotionEvent.ACTION_DOWN||action==MotionEvent.ACTION_POINTER_DOWN)
                next=count==1?MotionEvent.ACTION_DOWN:MotionEvent.ACTION_POINTER_DOWN|(index<<MotionEvent.ACTION_POINTER_INDEX_SHIFT);
            if(action==MotionEvent.ACTION_UP||action==MotionEvent.ACTION_POINTER_UP)
                next=count==1?MotionEvent.ACTION_UP:MotionEvent.ACTION_POINTER_UP|(index<<MotionEvent.ACTION_POINTER_INDEX_SHIFT);
        }
        if(next==MotionEvent.ACTION_DOWN)gameDownTime=source.getEventTime();
        MotionEvent.PointerProperties[] properties=new MotionEvent.PointerProperties[count];
        MotionEvent.PointerCoords[] coords=new MotionEvent.PointerCoords[count];
        int n=0;
        for(int i=0;i<source.getPointerCount();i++){
            if(routes.get(source.getPointerId(i))!=GAME)continue;
            properties[n]=new MotionEvent.PointerProperties();source.getPointerProperties(i,properties[n]);
            coords[n]=new MotionEvent.PointerCoords();source.getPointerCoords(i,coords[n]);
            coords[n].x+=getLeft()-game.left;coords[n].y+=getTop()-game.top;n++;
        }
        MotionEvent result=MotionEvent.obtain(gameDownTime,source.getEventTime(),next,count,properties,coords,source.getMetaState(),
            source.getButtonState(),source.getXPrecision(),source.getYPrecision(),source.getDeviceId(),source.getEdgeFlags(),source.getSource(),source.getFlags());
        try{player.dispatchTouchEvent(result);}finally{result.recycle();}
    }
    private void cancelStream(){
        long now=SystemClock.uptimeMillis();
        for(int i=0;i<routes.size();i++)if(routes.valueAt(i)==CROWN){
            int id=routes.keyAt(i);float[] p=points.get(id);if(p!=null)send("c",id,p[0],p[1],now);
        }
        if(last!=null){if(player!=null)sendGameEvent(last,MotionEvent.ACTION_CANCEL,-1);last.recycle();last=null;}
        if(routes.size()>0&&getParent()!=null)getParent().requestDisallowInterceptTouchEvent(false);
        routes.clear();points.clear();pointerModes.clear();
    }
    @Override public void onWindowFocusChanged(boolean focused){super.onWindowFocusChanged(focused);if(!focused)cancelStream();}
    @Override protected void onDetachedFromWindow(){cancelStream();super.onDetachedFromWindow();}
}
