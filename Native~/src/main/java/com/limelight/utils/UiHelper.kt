package com.limelight.utils

import android.content.Context
import android.util.TypedValue
import com.limelight.R

internal object UiHelper {
    fun accentSoftColor(context: Context): Int {
        val value = TypedValue()
        return if (context.theme.resolveAttribute(R.attr.appAccentSoft, value, true)) value.data
               else context.getColor(R.color.ui_shell_accent_soft)
    }
    fun accentColor(context: Context): Int {
        val value = TypedValue()
        return if (context.theme.resolveAttribute(R.attr.appAccent, value, true)) value.data
               else context.getColor(R.color.ui_shell_accent)
    }
}

/** Views inherit the activity's light/dark configuration and the Crown theme overlay. */
internal object AppTheme {
    fun paletteContext(context: Context): Context = context
}
