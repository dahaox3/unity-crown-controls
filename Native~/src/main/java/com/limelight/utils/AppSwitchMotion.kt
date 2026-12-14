// Derived from Moonlight V+ 59b946e. Modified for local input, 2026-12-13.
package com.limelight.utils

import android.view.animation.AccelerateDecelerateInterpolator

/** Match SwitchCompat's native thumb animator without replacing its input handling. */
internal object AppSwitchMotion {
    const val DurationMillis = 250
    val interpolator = AccelerateDecelerateInterpolator()
}
