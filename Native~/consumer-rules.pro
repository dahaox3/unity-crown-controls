-keep class com.limelight.local.CrownBridge { public static *; }
-keep class com.limelight.binding.input.advance_setting.** extends android.view.View { public <init>(...); }
-keep class com.limelight.utils.AppSwitchView { public <init>(...); }
-keep class com.limelight.utils.AppSliderView { public <init>(...); }
-keepclassmembers class com.unity3d.player.** {
    *** getUnityPlayerConnection();
    boolean injectEvent(android.view.InputEvent);
}
-keepclassmembers,allowobfuscation class * { @com.google.gson.annotations.SerializedName <fields>; }
-keepattributes Signature,RuntimeVisibleAnnotations,AnnotationDefault,InnerClasses,EnclosingMethod
