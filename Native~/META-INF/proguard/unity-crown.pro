# Unity calls this entry point from managed code over JNI.
-keep class io.github.unitycrown.CrownPanel {
    public static void attach(android.app.Activity,java.lang.String,java.lang.String);
}
