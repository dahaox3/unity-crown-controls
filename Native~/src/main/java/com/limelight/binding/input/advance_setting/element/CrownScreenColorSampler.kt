// Derived from Moonlight V+ 59b946e. Modified for local input, 2026-12-13.
package com.limelight.binding.input.advance_setting.element

import com.limelight.Game
import com.limelight.utils.UiHelper

/** Local controls never capture the Unity surface. Use the original palette generator. */
object CrownScreenColorSampler {
    interface Callback {
        fun onPalette(palette: CrownAutoColorPalette)
        fun onError(message: String)
    }
    fun sample(game: Game, callback: Callback) {
        callback.onPalette(CrownAutoColorPalette.fromAccent(UiHelper.accentColor(game)))
    }
}
