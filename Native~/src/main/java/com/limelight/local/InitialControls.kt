// SPDX-License-Identifier: GPL-3.0-only
package com.limelight.local

import android.content.ContentValues
import android.content.Context
import android.database.sqlite.SQLiteDatabase
import android.graphics.Paint
import android.graphics.Rect
import android.os.Build
import android.preference.PreferenceManager
import android.view.View
import com.limelight.R
import com.limelight.binding.input.advance_setting.ControllerManager
import com.limelight.binding.input.advance_setting.element.*
import org.json.JSONObject

/** Only the first launch uses Unity defaults. The native editor owns all saved layouts. */
internal object InitialControls {
    private data class Key(val tag: String, val label: String)
    private val fields = listOf("element_value", "element_up_value", "element_down_value",
        "element_left_value", "element_right_value")

    fun install(context: Context, manager: ControllerManager, defaults: String,
                view: View, surface: Rect): Boolean {
        val prefs = context.getSharedPreferences("moonlight_crown", Context.MODE_PRIVATE)
        val db = checkNotNull(manager.superConfigDatabaseHelper).writableDatabase
        if (occupied(db)) return prefs.getBoolean("visible", true)
        val spec = JSONObject(defaults)
        fun keys(field: String): List<Key> {
            val items = spec.getJSONArray(field)
            return List(items.length()) { index ->
                val item = items.getJSONObject(index)
                Key(item.getString("tag"), item.getString("label"))
            }
        }
        val actions = keys("actions")
        val chords = listOf(keys("combo0"), keys("combo1")).filter { it.isNotEmpty() }
        val horizontal = spec.getBoolean("horizontal")
        val vertical = spec.getBoolean("vertical")
        val arrows = spec.getBoolean("arrows")
        val visible = spec.getBoolean("initiallyVisible")
        val stick = horizontal || vertical
        val theme = CrownMaterialTheme.current(context)
        val area = Rect(surface)
        if (!area.intersect(0, 0, view.width, view.height)) area.set(0, 0, view.width, view.height)
        if (Build.VERSION.SDK_INT >= 28) {
            view.rootWindowInsets?.displayCutout?.let { cutout ->
                area.intersect(cutout.safeInsetLeft, cutout.safeInsetTop,
                    view.width - cutout.safeInsetRight, view.height - cutout.safeInsetBottom)
            }
        }

        db.beginTransaction()
        try {
            if (occupied(db)) return prefs.getBoolean("visible", true)
            insertConfig(db, 0L, "default")
            var elementId = 0L
            for (id in 1L..2L) {
                val oneHand = id == 2L
                insertConfig(db, id, context.getString(if (oneHand) R.string.crown_initial_single
                                                     else R.string.crown_initial_dual))
                val slots = InitialPlacement.place(area.width(), area.height(),
                    actions.size + chords.size, stick, oneHand).iterator()
                fun add(row: ContentValues, label: String? = null) {
                    val slot = slots.next()
                    row.put("config_id", id)
                    row.put("element_id", ++elementId)
                    row.put("element_central_x", area.left + slot.x)
                    row.put("element_central_y", area.top + slot.y)
                    row.put("element_width", slot.size)
                    row.put("element_height", slot.size)
                    row.put("element_radius", if (label == null) slot.size / 2 else slot.size / 5)
                    row.put("element_layer", 50)
                    theme.applyColorsToContentValues(row)
                    val extra = JSONObject(row.getAsString("extra_attributes") ?: "{}")
                    extra.put(Element.CROWN_EXTRA_MATERIAL_PRESET, theme.id)
                    row.put("extra_attributes", extra.toString())
                    if (label != null) {
                        row.put("element_text", label)
                        fitText(row, label, slot.size)
                    }
                    db.insertOrThrow("element", null, row)
                }

                if (stick) add(DigitalStick.getInitialInfo().apply {
                    put("element_left_value", direction(horizontal, arrows, "k29", "k21"))
                    put("element_right_value", direction(horizontal, arrows, "k32", "k22"))
                    put("element_up_value", direction(vertical, arrows, "k51", "k19"))
                    put("element_down_value", direction(vertical, arrows, "k47", "k20"))
                    put("element_middle_value", "null")
                })
                for (key in actions) {
                    val toggle = oneHand && key.tag == "k59"
                    val row = if (toggle) DigitalSwitchButton.getInitialInfo() else DigitalCommonButton.getInitialInfo()
                    row.put("element_value", key.tag)
                    add(row, if (toggle) key.label + "*" else key.label)
                }
                for (chord in chords) {
                    require(chord.size <= fields.size)
                    val row = DigitalCombineButton.getInitialInfo(context)
                    fields.forEachIndexed { i, column -> row.put(column, chord.getOrNull(i)?.tag ?: "null") }
                    add(row, chord.joinToString("+") { it.label })
                }
            }
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
        PreferenceManager.getDefaultSharedPreferences(context).edit().putLong("current_config_id", 1L).apply()
        prefs.edit().putBoolean("visible", visible).apply()
        return visible
    }

    private fun direction(enabled: Boolean, arrows: Boolean, letter: String, arrow: String) =
        if (!enabled) "null" else if (arrows) arrow else letter

    private fun occupied(db: SQLiteDatabase): Boolean =
        db.rawQuery("SELECT 1 FROM config UNION ALL SELECT 1 FROM element LIMIT 1", null)
            .use { it.moveToFirst() }

    private fun insertConfig(db: SQLiteDatabase, id: Long, name: String) {
        db.insertOrThrow("config", null, ContentValues().apply {
            put("config_id", id)
            put("config_name", name)
            put("touch_enable", "true")
            put("touch_mode", "false")
            put("touch_sense", 100)
            put("mouse_wheel_speed", 20)
            put("button_vibrator", "false")
            put("apply_touchpad_sensitivity", 0)
            put("apply_mouse_wheel_speed", 0)
        })
    }

    private fun fitText(row: ContentValues, text: String, size: Int) {
        val paint = Paint(Paint.ANTI_ALIAS_FLAG)
        var percent = 25
        while (percent > 9) {
            paint.textSize = size * percent / 100f
            if (paint.measureText(text) <= size * .88f) break
            percent--
        }
        row.put("textSizePercent", percent)
    }
}
