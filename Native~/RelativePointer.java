package io.github.unitycrown;

import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.Rect;
import android.os.Handler;
import android.os.Looper;
import android.util.SparseArray;
import java.util.ArrayDeque;

/** Local counterpart of Moonlight V+'s relative touch context. Only pad-owned fingers enter it. */
final class RelativePointer {
    interface Sink {void send(char edge,int button,float x,float y,float wheel); void redraw();}
    private static final int TAP_MS=250, HOLD_MS=650, SECOND_HOLD_MS=200, CLICK_MS=100, SECOND_DRAG_PX=10;
    private static final int IDLE=0, MOVING=1, DRAGGING=2, SCROLLING=3;
    private static final class Finger {
        final float startX,startY;
        float x,y,travel;
        Finger(float x,float y){this.x=startX=x;this.y=startY=y;}
        void move(float px,float py){travel+=Math.hypot(px-x,py-y);x=px;y=py;}
        boolean moved(){return Math.abs(x-startX)>40 || Math.abs(y-startY)>40 || travel>=50;}
    }
    private final Sink sink;
    private final Handler timer=new Handler(Looper.getMainLooper());
    private final SparseArray<Finger> fingers=new SparseArray<>();
    private final Rect game=new Rect();
    private final Path cursor=new Path();
    private final Paint brush=new Paint(Paint.ANTI_ALIAS_FLAG);
    private final ArrayDeque<Integer> clicks=new ArrayDeque<>();
    private boolean onlyMotion,doubleDrag,secondTap,multiMoved,visible,ignoreUntilUp;
    private int sensitivity=100,scrollSpeed=100,doubleTapMs=125,primary=-1,maxFingers,state,clickButton=-1,dragButton;
    private float nx=.5f,ny=.5f,lastTapX,lastTapY;
    private long began,pendingTapAt;
    private final Runnable clickRelease=()->releaseClick();
    private final Runnable leftTap=()->commitSingle();
    private final Runnable hold=()->startDrag();

    RelativePointer(Sink sink) {this.sink=sink;}
    void settings(boolean only,boolean dbl,int speed,int scroll,int tapMs){
        if(onlyMotion!=only || doubleDrag!=dbl || doubleTapMs!=tapMs)cancel();
        onlyMotion=only;doubleDrag=dbl;sensitivity=speed;scrollSpeed=scroll;doubleTapMs=tapMs;
    }
    void setGame(Rect rect){game.set(rect);}
    void show(boolean show){visible=show;sink.redraw();}
    void sendPosition(){send('p',0,0);}
    private void send(char edge,int b,float wheel){sink.send(edge,b,nx,ny,wheel);}
    private void releaseClick(){
        if(clickButton>=0){send('u',clickButton,0);clickButton=-1;}
        pumpClicks();
    }
    private void pumpClicks(){
        if(clickButton>=0||clicks.isEmpty())return;
        clickButton=clicks.remove();send('d',clickButton,0);timer.postDelayed(clickRelease,CLICK_MS);
    }
    private void click(int button){clicks.add(button);pumpClicks();}
    private void commitSingle(){
        if(pendingTapAt==0)return;
        pendingTapAt=0;click(0);
    }
    private void startDrag(){
        if(onlyMotion||ignoreUntilUp||fingers.size()!=1||maxFingers!=1||state!=IDLE||multiMoved)return;
        // A prior completed click owns its full button interval before a new drag starts.
        if(clickButton>=0||!clicks.isEmpty()){timer.postDelayed(hold,16);return;}
        state=DRAGGING;dragButton=0;secondTap=false;send('d',dragButton,0);
    }
    void down(int id,float x,float y,long time){
        if(fingers.size()==0){began=time;primary=id;state=IDLE;maxFingers=0;multiMoved=false;ignoreUntilUp=false;
            secondTap=doubleDrag&&pendingTapAt!=0&&time-pendingTapAt<=doubleTapMs&&
                Math.abs(x-lastTapX)<=40&&Math.abs(y-lastTapY)<=40;
            if(secondTap){timer.removeCallbacks(leftTap);pendingTapAt=0;}
            else if(pendingTapAt!=0){timer.removeCallbacks(leftTap);commitSingle();}
        }
        fingers.put(id,new Finger(x,y));maxFingers=Math.max(maxFingers,fingers.size());
        timer.removeCallbacks(hold);
        if(fingers.size()==2){secondTap=false;if(state==DRAGGING){send('u',dragButton,0);state=IDLE;}}
        if(fingers.size()>2){
            if(state==DRAGGING){send('u',dragButton,0);state=MOVING;}
            ignoreUntilUp=true;return;
        }
        if(!onlyMotion && fingers.size()==1 && state==IDLE)timer.postDelayed(hold,secondTap?SECOND_HOLD_MS:HOLD_MS);
    }
    void move(int id,float x,float y) {
        Finger finger=fingers.get(id);if(finger==null)return;
        float dx=x-finger.x,dy=y-finger.y;finger.move(x,y);
        if(ignoreUntilUp)return;
        if(fingers.size()==2){
            if(finger.moved())multiMoved=true;
            if(multiMoved && state!=DRAGGING){state=SCROLLING;timer.removeCallbacks(hold);}
            if(state==SCROLLING&&!onlyMotion&&dy!=0)send('s',0,dy*scrollSpeed/100f/48f*.5f);
            if(state!=DRAGGING || id!=primary)return;
        }else if(maxFingers>1)return;
        if(id!=primary)return;
        boolean secondDrag=secondTap && (Math.abs(x-finger.startX)>SECOND_DRAG_PX || Math.abs(y-finger.startY)>SECOND_DRAG_PX);
        if(state==IDLE && (onlyMotion||finger.moved()||secondDrag)){
            timer.removeCallbacks(hold);
            if(secondTap && !onlyMotion){state=DRAGGING;dragButton=0;secondTap=false;send('d',0,0);}
            else state=MOVING;
            dx=x-finger.startX;dy=y-finger.startY;
        }
        if((state==MOVING||state==DRAGGING) && !game.isEmpty() && (dx!=0||dy!=0)){
            nx=Math.max(0,Math.min(1,nx+dx/game.width()*sensitivity/100f));
            ny=Math.max(0,Math.min(1,ny+dy/game.height()*sensitivity/100f));
            visible=true;send('p',0,0);sink.redraw();
        }
    }
    void up(int id,float x,float y,long time){
        Finger finger=fingers.get(id);if(finger==null)return;
        move(id,x,y);fingers.remove(id);timer.removeCallbacks(hold);
        if(state==DRAGGING){send('u',dragButton,0);state=MOVING;ignoreUntilUp=true;}
        if(fingers.size()!=0)return;
        if(!ignoreUntilUp && !onlyMotion && state==IDLE && !multiMoved && !finger.moved() && time-began<=TAP_MS){
            if(maxFingers==2)click(1);
            else if(secondTap){click(0);click(0);}
            else if(doubleDrag){pendingTapAt=time;lastTapX=x;lastTapY=y;timer.postDelayed(leftTap,doubleTapMs);}
            else click(0);
        }
        state=IDLE;primary=-1;secondTap=false;ignoreUntilUp=false;
    }
    void cancel(){
        timer.removeCallbacksAndMessages(null);
        if(state==DRAGGING)send('u',dragButton,0);
        if(clickButton>=0)send('u',clickButton,0);
        fingers.clear();clicks.clear();state=IDLE;maxFingers=0;primary=clickButton=-1;
        secondTap=multiMoved=ignoreUntilUp=false;pendingTapAt=0;
    }
    void draw(Canvas canvas,float density){
        if(!visible||game.isEmpty())return;
        int restore=canvas.save();canvas.clipRect(game);
        canvas.translate(game.left+nx*(game.width()-1),game.top+ny*(game.height()-1));
        canvas.scale(density,density);
        cursor.reset();cursor.moveTo(1,1);cursor.lineTo(1,20);cursor.lineTo(6,15);cursor.lineTo(10,23);cursor.lineTo(13,21);
        cursor.lineTo(9,13);cursor.lineTo(16,13);cursor.close();
        brush.setStyle(Paint.Style.STROKE);brush.setStrokeJoin(Paint.Join.ROUND);brush.setStrokeWidth(2.4f);
        brush.setColor(0xff20232a);canvas.drawPath(cursor,brush);
        brush.setStyle(Paint.Style.FILL);brush.setColor(0xfffafcff);canvas.drawPath(cursor,brush);canvas.restoreToCount(restore);
    }
}
