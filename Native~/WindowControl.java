package io.github.unitycrown;

import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.DashPathEffect;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RectF;
import org.json.JSONArray;
import org.json.JSONObject;

/** A device-pixel snapshot of one Unity Crown control on the window canvas. */
final class WindowControl {
    final RectF bounds;
    final String id,type,label;
    final String[] keys;
    final int outline,fill,text,sector,layer;
    final float radius,stroke,dx,dy;
    final boolean shown,active,invisible,horizontal,vertical,axisKeys,directional,round,pointerMode;
    WindowControl(JSONObject o) {
        id=o.optString("id");type=o.optString("type");label=o.optString("label");
        float x=num(o,"left"),y=num(o,"top");bounds=new RectF(x,y,x+num(o,"width"),y+num(o,"height"));
        radius=Math.max(0,num(o,"radius"));stroke=Math.max(0,num(o,"thickness"));
        dx=num(o,"dx");dy=num(o,"dy");sector=o.optInt("sector",-1);
        active=o.optBoolean("active");shown=o.optBoolean("shown",true);invisible=o.optBoolean("invisible");
        layer=o.optInt("layer",50);pointerMode=o.optBoolean("pointerMode");
        horizontal=o.optBoolean("horizontal",true);vertical=o.optBoolean("vertical",true);axisKeys=o.optBoolean("axisKeys",true);
        directional=type.equals("dpad")||type.equals("stick")||type.equals("digitalStick")||type.startsWith("invisible");
        round=(directional&&!type.equals("dpad"))||type.equals("wheel");
        outline=ControlInspector.rgba(o.optString(active?"pressedColor":"normalColor"),Color.GRAY);
        fill=ControlInspector.rgba(o.optString("fillColor"),Color.TRANSPARENT);
        text=ControlInspector.rgba(o.optString(active?"pressedTextColor":"textColor"),Color.WHITE);
        JSONArray names=o.optJSONArray("bindings");keys=new String[names==null?0:names.length()];
        for(int i=0;i<keys.length;i++)keys[i]=names.optString(i).replace(",","+");
    }
    float distance(float x,float y){
        float dx=(x-bounds.centerX())/bounds.width(),dy=(y-bounds.centerY())/bounds.height();
        return dx*dx+dy*dy;
    }
    private static float num(JSONObject o,String name){return (float)o.optDouble(name,0);}
    boolean hit(float x,float y){
        if(!shown||!bounds.contains(x,y))return false;
        float nx=2*(x-bounds.centerX())/bounds.width(),ny=2*(y-bounds.centerY())/bounds.height();
        if(round)return nx*nx+ny*ny<=1;
        if(type.equals("dpad"))return Math.abs(nx)<=1f/3||Math.abs(ny)<=1f/3;
        float r=Math.min(radius,Math.min(bounds.width(),bounds.height())/2);
        float cx=Math.max(bounds.left+r,Math.min(bounds.right-r,x)),cy=Math.max(bounds.top+r,Math.min(bounds.bottom-r,y));
        return (x-cx)*(x-cx)+(y-cy)*(y-cy)<=r*r;
    }
    private static void tint(Paint p,int color,float opacity){
        p.setColor(color);p.setAlpha(Math.round(Color.alpha(color)*opacity));
    }
    void draw(Canvas c,Paint p,Path shape,RectF item,float opacity,boolean editing,boolean selected,float unit){
        if(!shown||bounds.isEmpty()||invisible&&!editing&&!active)return;
        float w=bounds.width(),h=bounds.height(),cx=bounds.centerX(),cy=bounds.centerY(),s=Math.min(stroke,Math.min(w,h)/2);
        item.set(bounds);item.inset(s/2,s/2);shape.reset();
        if(type.equals("dpad")){
            final int[] corners={-1,-3,1,-3,1,-1,3,-1,3,1,1,1,1,3,-1,3,-1,1,-3,1,-3,-1,-1,-1};
            for(int i=0;i<corners.length;i+=2){float x=cx+corners[i]*item.width()/6,y=cy+corners[i+1]*item.height()/6;
                if(i==0)shape.moveTo(x,y);else shape.lineTo(x,y);}shape.close();
        }else if(round)shape.addOval(item,Path.Direction.CW);
        else shape.addRoundRect(item,Math.max(0,radius-s/2),Math.max(0,radius-s/2),Path.Direction.CW);
        p.setStyle(Paint.Style.FILL);tint(p,fill,opacity);c.drawPath(shape,p);
        if(s>0){p.setStyle(Paint.Style.STROKE);p.setStrokeWidth(s);tint(p,outline,opacity);c.drawPath(shape,p);}
        if(type.equals("wheel")&&keys.length>0){
            int n=keys.length;item.set(cx-w*.48f,cy-h*.48f,cx+w*.48f,cy+h*.48f);
            if(sector>=0&&sector<n){
                float start=-90f+(sector-.5f)*360f/n,angle=360f/n;
                shape.reset();shape.arcTo(item,start,angle);item.set(cx-w*.1344f,cy-h*.1344f,cx+w*.1344f,cy+h*.1344f);
                shape.arcTo(item,start+angle,-angle);shape.close();
                p.setStyle(Paint.Style.FILL);tint(p,outline,opacity*.48f);c.drawPath(shape,p);
            }
            tint(p,outline,opacity);p.setStrokeWidth(Math.max(1,unit*1.4f));
            for(int i=0;i<n;i++){double a=(i-.5)*2*Math.PI/n;float ex=(float)Math.sin(a)*w*.48f,ey=-(float)Math.cos(a)*h*.48f;
                c.drawLine(cx+ex*.28f,cy+ey*.28f,cx+ex,cy+ey,p);}
        }
        p.setStyle(Paint.Style.FILL);tint(p,text,opacity);
        if(directional||type.equals("wheel")){
            boolean wheel=type.equals("wheel");
            for(int i=0;i<keys.length;i++){
                if(!wheel&&((i%2==0&&!horizontal)||(i%2==1&&!vertical)))continue;
                double angle=wheel?2*Math.PI*i/keys.length-Math.PI/2:Math.PI+i*Math.PI/2;
                String k=!wheel&&!axisKeys&&!type.equals("dpad")?new String[]{"‹","↑","›","↓"}[i]:keys[i];
                text(c,p,k,cx+.33f*w*(float)Math.cos(angle),cy+.33f*h*(float)Math.sin(angle),w*.31f,h*.19f);
            }
        }
        text(c,p,label,cx,cy,w*.88f,Math.min(h*.29f,w*.29f));
        if(directional&&!type.equals("dpad")){
            float d=h*(vertical?.44f:.68f);tint(p,outline,opacity*.75f);
            c.drawCircle(cx+dx*(w-d)*.5f,cy-dy*(h-d)*.5f,d*.5f,p);
        }
        if(editing){
            p.setColor(selected?0xfffe68a2:0xffd32353);p.setStrokeWidth(Math.max(1.5f,3*unit));p.setStyle(Paint.Style.STROKE);
            float dash=Math.max(3,8*unit);p.setPathEffect(new DashPathEffect(new float[]{dash,dash},0));c.drawRect(bounds,p);p.setPathEffect(null);
            p.setStyle(Paint.Style.FILL);if(selected)for(int i=0;i<4;i++)c.drawCircle((i&1)==0?bounds.left:bounds.right,
                i<2?bounds.top:bounds.bottom,Math.max(3,7*unit),p);
        }
    }
    private static void text(Canvas c,Paint p,String s,float x,float y,float maxW,float size){
        if(s.isEmpty()||size<=0)return;
        p.setTextSize(size);float measure=p.measureText(s);if(measure>maxW)p.setTextSize(size*maxW/measure);
        c.drawText(s,x,y-(p.ascent()+p.descent())*.5f,p);
    }
}
