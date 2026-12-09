# Unity calls this entry point from managed code over JNI.
-keep class io.github.unitycrown.CrownPanel {
    public static void attach(android.app.Activity,java.lang.String,java.lang.String);
    public static void showExtension(android.app.Activity,android.view.View);
    public static void openKeyboard(android.app.Activity,boolean);
    public static void setTouchLayout(android.app.Activity,java.lang.String);
}
-keep class io.github.unitycrown.LayoutFiles { public <init>(); }
