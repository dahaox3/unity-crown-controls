package io.github.unitycrown;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.res.Configuration;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.text.TextUtils;
import android.view.Gravity;
import android.view.View;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.TextView;

/** Native counterparts of the Moonlight V+ inspector, segment and action rows. */
final class CrownStyle {
    final Activity activity;
    CrownStyle(Activity activity) { this.activity=activity; }
    int dp(float n) { return Math.round(n*activity.getResources().getDisplayMetrics().density); }
    int id(String kind,String name) {
        return activity.getResources().getIdentifier("uc_"+name,kind,activity.getPackageName());
    }
    boolean night() { return (activity.getResources().getConfiguration().uiMode & Configuration.UI_MODE_NIGHT_MASK)==Configuration.UI_MODE_NIGHT_YES; }
    int color(String name,int light,int dark) {
        int id=id("color",name);
        return id==0?(night()?dark:light):activity.getResources().getColor(id);
    }
    int ink(){return color("crown_text_primary",0xff20212b,0xfff1eff6);}
    int muted(){return color("crown_text_secondary",0xff5f6172,0xffc8c3d0);}
    int accent(){return color("crown_section_label",0xffaf3d69,0xffffa4c3);}
    int danger(){return color("crown_text_danger",0xffad2946,0xffff869d);}
    int onAccent(){return color("crown_on_accent",0xff20212b,0xff20212b);}
    AlertDialog.Builder dialog() {
        return new AlertDialog.Builder(activity,night()?android.R.style.Theme_Material_Dialog_Alert:android.R.style.Theme_Material_Light_Dialog_Alert);
    }
    void bg(View view,String name) {
        int id=id("drawable",name);
        if(id!=0){view.setBackgroundResource(id);return;}
        GradientDrawable shape=new GradientDrawable();
        shape.setColor(color("crown_section_background",0xfffbf4f7,0xff292833));
        shape.setCornerRadius(dp(13));view.setBackground(shape);
    }
    LinearLayout column(){LinearLayout v=new LinearLayout(activity);v.setOrientation(LinearLayout.VERTICAL);return v;}
    LinearLayout row(){LinearLayout v=new LinearLayout(activity);v.setGravity(Gravity.CENTER_VERTICAL);return v;}
    void pad(View v,int x,int y){v.setPadding(dp(x),dp(y),dp(x),dp(y));}
    TextView text(String label,int size,int color,boolean bold){
        TextView v=new TextView(activity);v.setText(label);v.setTextSize(size);v.setTextColor(color);
        if(bold)v.setTypeface(Typeface.create("sans-serif-medium",Typeface.NORMAL));
        v.setGravity(Gravity.CENTER_VERTICAL);return v;
    }
    ImageView icon(String resource){
        ImageView image=new ImageView(activity);int id=id("drawable",resource);
        if(id!=0)image.setImageResource(id);
        image.setScaleType(ImageView.ScaleType.FIT_CENTER);
        image.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);return image;
    }
    LinearLayout.LayoutParams weighted(int height) {return new LinearLayout.LayoutParams(0,height<0?height:dp(height),1f);}
    void addFull(LinearLayout parent,View view,int gap){
        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,-2);lp.topMargin=dp(gap);parent.addView(view,lp);
    }
    void gap(LinearLayout row,int width){row.addView(new View(activity),new LinearLayout.LayoutParams(dp(width),1));}
    void activate(View v,String desc,Runnable action) {
        v.setContentDescription(desc);v.setClickable(true);v.setFocusable(true);
        v.setOnClickListener(w->{if(activity.getSharedPreferences("UnityCrown.Menu",0).getBoolean("haptics",false))
            w.performHapticFeedback(android.view.HapticFeedbackConstants.VIRTUAL_KEY);action.run();});
    }
    LinearLayout tile(String iconName,String title,String subtitle,String desc,Runnable action){
        LinearLayout v=column();bg(v,"crown_config_section_bg");pad(v,12,9);v.setGravity(Gravity.CENTER_VERTICAL);
        v.addView(icon(iconName),new LinearLayout.LayoutParams(dp(23),dp(23)));
        TextView head=text(title,14,ink(),true);head.setSingleLine();head.setEllipsize(TextUtils.TruncateAt.END);
        addFull(v,head,4);
        if(!subtitle.isEmpty()){TextView sub=text(subtitle,11,muted(),false);sub.setMaxLines(2);sub.setEllipsize(TextUtils.TruncateAt.END);addFull(v,sub,1);}
        activate(v,desc,action);return v;
    }
    View line(String iconName,String title,String detail,String desc,Runnable action) {
        LinearLayout v=row();bg(v,"crown_picker_row_normal_bg");pad(v,10,5);v.setMinimumHeight(dp(45));
        v.addView(icon(iconName),new LinearLayout.LayoutParams(dp(23),dp(23)));gap(v,10);
        LinearLayout words=column();v.addView(words,weighted(-2));
        TextView a=text(title,14,ink(),true);a.setMaxLines(2);words.addView(a);
        if(!detail.isEmpty()){TextView b=text(detail,11,muted(),false);b.setMaxLines(2);words.addView(b);}
        gap(v,5);v.addView(icon("phc_caret_right"),new LinearLayout.LayoutParams(dp(15),dp(15)));
        activate(v,desc,action);return v;
    }
    TextView button(String label,String desc,String style,Runnable action){
        int color=style.equals("crown_primary_button_bg")?onAccent():style.equals("crown_danger_button_bg")?danger():ink();
        TextView b=text(label,13,color,true);b.setGravity(Gravity.CENTER);b.setMinHeight(dp(42));pad(b,5,2);
        bg(b,style);activate(b,desc,action);return b;
    }
    void pageTitle(LinearLayout parent,String title,String subtitle){
        int layout=id("layout","crown_page_title");
        if(layout!=0){
            View v=activity.getLayoutInflater().inflate(layout,parent,false);
            TextView a=v.findViewById(id("id","crown_page_title_text")),b=v.findViewById(id("id","crown_page_subtitle"));
            if(a!=null && b!=null){a.setText(title);b.setText(subtitle);b.setVisibility(subtitle.isEmpty()?View.GONE:View.VISIBLE);parent.addView(v);return;}
        }
        parent.addView(text(title,19,ink(),true));if(!subtitle.isEmpty())parent.addView(text(subtitle,12,muted(),false));
    }
}
