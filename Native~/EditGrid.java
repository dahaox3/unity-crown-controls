package io.github.unitycrown;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.DashPathEffect;
import android.graphics.Paint;
import android.view.View;

/**
 * Unity viewport adaptation of Moonlight V+ EditGridView.kt.
 * Copyright Moonlight V+ contributors. Distributed under GPL-3.0.
 * Draw-only view; contacts remain owned by the Unity input adapter.
 */
final class EditGrid extends View {
    private final Paint grid=new Paint();
    private final Paint guide=new Paint(Paint.ANTI_ALIAS_FLAG);
    private float spacing;
    EditGrid(Context context){
        super(context);
        float density=context.getResources().getDisplayMetrics().density;
        spacing=Math.max(16,32*density);
        grid.setColor(0x36ff8fa3); grid.setStrokeWidth(1);
        guide.setColor(0x95ff8fa3);guide.setStrokeWidth(1.5f);
        guide.setPathEffect(new DashPathEffect(new float[]{12f,8f},0));
        setClickable(false);setFocusable(false);setImportantForAccessibility(IMPORTANT_FOR_ACCESSIBILITY_NO);
    }
    void setSpacing(float pixels){if(spacing!=pixels){spacing=pixels;invalidate();}}
    @Override protected void onDraw(Canvas canvas){
        super.onDraw(canvas);
        if(spacing>=3){
            for(float x=0;x<=getWidth();x+=spacing)canvas.drawLine(x,0,x,getHeight(),grid);
            for(float y=0;y<=getHeight();y+=spacing)canvas.drawLine(0,y,getWidth(),y,grid);
        }
        canvas.drawLine(getWidth()/2f,0,getWidth()/2f,getHeight(),guide);
        canvas.drawLine(0,getHeight()/2f,getWidth(),getHeight()/2f,guide);
    }
}
