package com.limelight.local

import android.content.ContentValues
import android.content.Context
import android.content.ContextWrapper
import android.database.sqlite.SQLiteDatabase
import android.graphics.Paint
import android.graphics.RectF
import android.preference.PreferenceManager
import android.view.SurfaceView
import android.view.View
import android.view.ViewGroup
import android.app.Activity
import com.limelight.binding.input.advance_setting.ControllerManager
import com.limelight.binding.input.advance_setting.element.*
import org.json.JSONArray
import org.json.JSONObject
import java.util.Locale

import kotlin.math.min
import kotlin.math.roundToInt

/**
 * One-way adapter for a caller-provided Unity Crown v2 snapshot. Call on the UI thread
 * after measuring the overlay, before the first ControllerManager.refreshLayout().
 * The old preference files are never edited. No profile identifiers or bindings are logged.
 */
object ProfileImporter {
    private const val PREFS = "moonlight_crown"
    private const val DONE = "profile_import_v1"
    private const val ACTIVE = "current_config_id"

    @JvmStatic
    @Synchronized
    fun install(context: Context, manager: ControllerManager, profileJson: String,
                width: Int, height: Int): Boolean {
        val prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE)
        val wasVisible = prefs.getBoolean("visible", false)
        if (prefs.getBoolean(DONE, false)) return wasVisible
        val db = checkNotNull(manager.superConfigDatabaseHelper).writableDatabase
        if (occupied(db)) return wasVisible
        if (width <= 0 || height <= 0 || profileJson.isBlank()) return wasVisible
        val root = JSONObject(profileJson)
        require(root.optInt("version", 1) == 1)
        val profiles = root.getJSONArray("profiles")
        if (profiles.length() == 0) return wasVisible
        val metrics = Window(context, width, height, root)
        val original = context.getSharedPreferences("UnityCrown.Menu", Context.MODE_PRIVATE)
        val relative = root.optBoolean("relativePointer", original.getBoolean("relativePointer", false))
        val active = root.optLong("active", -1L)
        val used = HashSet<Long>()
        var selected = 0L
        var visible = wasVisible
        var elementId = 0L
        db.beginTransaction()
        try {
            if (occupied(db)) return wasVisible
            // Upstream reserves config 0. Keep every imported profile renameable and removable.
            db.insertOrThrow("config", null, config(0L, "default", JSONObject(), relative))
            for (index in 0 until profiles.length()) {
                val profile = profiles.getJSONObject(index)
                val oldId = profile.getLong("id")
                require(oldId in 0L..Int.MAX_VALUE.toLong() && used.add(oldId))
                val id = oldId + 1L
                val layout = profile.optJSONObject("layout") ?: JSONObject(profile.getString("layoutJson"))
                require(layout.optInt("version", 2) == 2)
                val name = profile.getString("name")
                require(name.isNotBlank() && name.length <= 48)
                db.insertOrThrow("config", null, config(id, name, layout, relative))
                if (index == 0 || oldId == active) {
                    selected = id
                    visible = layout.optBoolean("visible", true)
                }
                val elements = layout.getJSONArray("elements")
                require(elements.length() <= 256)
                val ids = LinkedHashMap<String, Long>()
                for (n in 0 until elements.length()) {
                    val key = elements.getJSONObject(n).getString("id")
                    require(key.isNotEmpty() && !ids.containsKey(key))
                    elementId += 1L
                    ids[key] = elementId
                }
                for (n in 0 until elements.length()) {
                    val e = elements.getJSONObject(n)
                    val row = element(context, e, ids)
                    row.put("config_id", id)
                    row.put("element_id", ids.getValue(e.getString("id")))
                    val rect = metrics.place(e, oldId)
                    row.put("element_width", rect.width().roundToInt().coerceAtLeast(1))
                    row.put("element_height", rect.height().roundToInt().coerceAtLeast(1))
                    row.put("element_central_x", rect.centerX().roundToInt())
                    row.put("element_central_y", rect.centerY().roundToInt())
                    row.put("element_layer", e.optInt("layer", 50))
                    style(row, e, metrics.unit, layout.optInt("opacity", 68).coerceIn(0,100))
                    db.insertOrThrow("element", null, row)
                }
            }
            db.setTransactionSuccessful()
        } finally {
            db.endTransaction()
        }
        // Same preference file and deliberately the same numeric type as PageConfigController.
        PreferenceManager.getDefaultSharedPreferences(context).edit().putLong(ACTIVE, selected).apply()
        prefs.edit().putBoolean("visible", visible).putBoolean(DONE, true).apply()
        return visible
    }

    private fun occupied(db: SQLiteDatabase): Boolean =
        db.rawQuery("SELECT 1 FROM config UNION ALL SELECT 1 FROM element LIMIT 1", null)
            .use { it.moveToFirst() }

    private fun config(id: Long, name: String, layout: JSONObject, relative: Boolean) =
        ContentValues().apply {
            put("config_id", id)
            put("config_name", name)
            put("touch_enable", layout.optBoolean("touchEnabled", true).toString())
            put("touch_mode", relative.toString())
            put("touch_sense", 100)
            put("mouse_wheel_speed", 20)
            put("button_vibrator", layout.optBoolean("vibration", false).toString())
            put("apply_touchpad_sensitivity", 0)
            put("apply_mouse_wheel_speed", 0)
        }

    private fun strings(array: JSONArray?): List<String> =
        if (array == null) emptyList() else List(array.length()) { i -> array.getString(i) }

    private val directions = listOf("left", "up", "right", "down")
    private val combos = listOf("element_value", "element_up_value", "element_down_value",
        "element_left_value", "element_right_value")

    private fun element(context: Context, e: JSONObject, ids: Map<String,Long>): ContentValues {
        val type = e.getString("type")
        val bindings = strings(e.optJSONArray("bindings"))
        val key = binding(bindings.firstOrNull().orEmpty())
        val label = e.optString("label", "")
        val x = e.optBoolean("horizontal", true)
        val y = e.optBoolean("vertical", true)
        val analogOnly = (type == "stick" || type == "invisibleStick") &&
            !e.optBoolean("axisKeys", true)
        val analog = analogOnly && x && y &&
            e.optString("axisX", "Horizontal") == "Horizontal" &&
            e.optString("axisY", "Vertical") == "Vertical"
        val row = when (type) {
            "key", "mouse", "keyboard", "ime" -> DigitalCommonButton.getInitialInfo().apply {
                put("element_value", when(type) {
                    "keyboard" -> "PKS"
                    "ime" -> "AKS"
                    else -> key
                })
            }
            "toggle" -> DigitalSwitchButton.getInitialInfo().apply { put("element_value", key) }
            "move", "trackpad" -> DigitalMovableButton.getInitialInfo().apply {
                put("element_value", key)
                put("extra_attributes", JSONObject(getAsString("extra_attributes") ?: "{}")
                    .put("isTrackpadMode", type == "trackpad").toString())
            }
            "combo" -> DigitalCombineButton.getInitialInfo(context).apply {
                val chord = chord(bindings)
                combos.forEachIndexed { i, column -> put(column, chord.getOrNull(i) ?: "null") }
            }
            "wheel" -> WheelPad.getInitialInfo().apply {
                require(bindings.size in 2..16)
                put("element_mode", bindings.size)
                put("element_value", bindings.joinToString(",") {
                    chord(it.split(",")).joinToString("+").ifEmpty { "null" }
                })
                // A nonempty center text changes an upstream wheel into a popup.
                put("element_text", "")
            }
            "group" -> GroupButton.getInitialInfo().apply {
                val children = strings(e.optJSONArray("members")).filter { it != e.getString("id") }
                    .mapNotNull { ids[it] }.distinct()
                put("element_value", children.joinToString(",").ifEmpty { "-1" })
                put("extra_attributes", JSONObject(getAsString("extra_attributes") ?: "{}")
                    .put("isPermanentlyIndependent", true).toString())
            }
            "performance" -> SimplifyPerformance.getInitialInfo(context)
            "stick", "digitalStick", "dpad", "invisibleStick", "invisibleDpad" -> {
                val initial = when {
                    analog && type == "invisibleStick" -> InvisibleAnalogStick.getInitialInfo()
                    analog -> AnalogStick.getInitialInfo()
                    type == "invisibleStick" || type == "invisibleDpad" -> InvisibleDigitalStick.getInitialInfo()
                    type == "dpad" -> DigitalPad.getInitialInfo()
                    else -> DigitalStick.getInitialInfo()
                }
                initial.apply {
                    put("element_middle_value", "null")
                    if (!analog) {
                        require(bindings.size == 4)
                        directions.forEachIndexed { i, side ->
                            val enabled = !analogOnly && (if (i % 2 == 0) x else y)
                            put("element_" + side + "_value", if (enabled) binding(bindings[i]) else "null")
                        }
                    }
                }
            }
            else -> throw IllegalArgumentException("unsupported Unity Crown control type")
        }
        if (type !in directionsAndWheel && type != "performance") {
            row.put("element_text", label.ifBlank {
                when (type) {
                    "keyboard" -> "Kbd"
                    "ime" -> "IME"
                    "group" -> "Group"
                    "trackpad" -> "Pad"
                    "toggle" -> shortName(bindings.first()) + "*"
                    else -> bindings.joinToString("+") { shortName(it) }
                }
            })
        }
        return row
    }

    // A W prefix keeps the mouse wheel distinct from physical arrow keys.
    private fun shortName(name: String): String = when (binding(name)) {
        "m1" -> "LMB"
        "m2" -> "MMB"
        "m3" -> "RMB"
        "m4" -> "X1"
        "m5" -> "X2"
        "SU" -> "W↑"
        "SD" -> "W↓"
        "k19" -> "↑"
        "k20" -> "↓"
        "k21" -> "←"
        "k22" -> "→"
        "k57" -> "Alt"
        "k58" -> "RAlt"
        "k59" -> "Shift"
        "k60" -> "RShift"
        "k61" -> "Tab"
        "k62" -> "Space"
        "k66" -> "Enter"
        "k67" -> "Bksp"
        "k92" -> "PgUp"
        "k93" -> "PgDn"
        "k111" -> "Esc"
        "k112" -> "Del"
        "k113" -> "Ctrl"
        "k114" -> "RCtrl"
        "k115" -> "Caps"
        "k116" -> "ScrLk"
        "k117" -> "Meta"
        "k118" -> "RMeta"
        "k120" -> "PrtSc"
        "k124" -> "Ins"
        "k143" -> "Num"
        "k160" -> "NEnt"
        else -> when {
            name.startsWith("Alpha", ignoreCase = true) && name.length == 6 && name.last().isDigit() ->
                name.takeLast(1)
            name.startsWith("Keypad", ignoreCase = true) -> "N" + name.drop(6)
            else -> name
        }
    }

    // The upstream digital controls draw one centered line without automatic resizing.
    // Match their Paint and percentage units once during import, never during gameplay.
    private fun fitDefault(row: ContentValues, width: Int, height: Int, thickness: Int) {
        val text = row.getAsString("element_text") ?: return
        val available = width - 2 * thickness - 4
        val paint = Paint()
        var percent = 25
        while (percent > 10) {
            paint.textSize = height / 100f * percent
            if (paint.measureText(text) <= available) break
            percent--
        }
        row.put("textSizePercent", percent)
    }

    private val directionsAndWheel = setOf("stick","digitalStick","dpad","invisibleStick","invisibleDpad","wheel")
    private fun style(row: ContentValues, e: JSONObject, unit: Float, opacity: Int) {
        fun color(field: String, column: String) {
            val value = e.optString(field)
            if (value.length != 8) return
            val rgba = value.toLongOrNull(16) ?: return
            val alpha = (((rgba and 255L) * opacity + 50) / 100).toInt()
            row.put(column, (alpha shl 24) or (rgba ushr 8).toInt())
        }
        color("normalColor", "element_color")
        color("pressedColor", "element_pressed_color")
        color("fillColor", "element_background_color")
        color("textColor", "normalTextColor")
        color("pressedTextColor", "pressedTextColor")
        val type = e.getString("type")
        if (type == "performance") return // Its thickness column holds the font size.
        val width = checkNotNull(row.getAsInteger("element_width"))
        val height = checkNotNull(row.getAsInteger("element_height"))
        val thickness = (e.optInt("thickness", 5) * unit).roundToInt()
        row.put("element_thick", thickness)
        when (type) {
            "stick", "digitalStick", "invisibleStick", "invisibleDpad" -> {
                // Moonlight uses the movement radius here, not the corner radius (often 0).
                val radius = (min(width, height) / 2).coerceAtLeast(1)
                if (type == "stick" || type == "digitalStick") {
                    row.put("element_width", radius * 2)
                    row.put("element_height", radius * 2)
                }
                row.put("element_radius", radius)
                row.put("element_thick", min(thickness, radius / 4))
            }
            "wheel" -> {
                val diameter = min(width, height)
                row.put("element_width", diameter)
                row.put("element_height", diameter)
                // Constructor settings in this JSON override the pixel dimensions and text colors.
                val extra = JSONObject(row.getAsString("extra_attributes") ?: "{}")
                extra.put("wheelDiameter", diameter)
                for (name in listOf("normalTextColor", "pressedTextColor")) {
                    if (row.containsKey(name)) extra.put(name, checkNotNull(row.getAsInteger(name)))
                }
                row.put("extra_attributes", extra.toString())
            }
            else -> {
                row.put("element_radius", (e.optInt("radius", 0) * unit).roundToInt())
                if (type != "dpad" && e.optString("label", "").isBlank())
                    fitDefault(row, width, height, thickness)
            }
        }
    }

    private fun chord(parts: List<String>): List<String> {
        val codes = parts.map { binding(it) }
        // Avoid firing a partial shortcut when one of the original keys has no equivalent.
        return if ("null" in codes || codes.size !in 1..5) emptyList() else codes
    }

    // k = Android KeyEvent, m = Moonlight mouse button, SU/SD = wheel directions.
    private val named = mapOf(
        "lmb" to "m1", "mouse0" to "m1", "rmb" to "m3", "mouse1" to "m3",
        "mmb" to "m2", "mouse2" to "m2", "mouse3" to "m4", "mouse4" to "m5",
        "scrollup" to "SU", "scrolldown" to "SD",
        "uparrow" to "k19", "downarrow" to "k20", "leftarrow" to "k21", "rightarrow" to "k22",
        "esc" to "k111", "escape" to "k111", "return" to "k66", "enter" to "k66",
        "backspace" to "k67", "delete" to "k112", "space" to "k62", "tab" to "k61",
        "insert" to "k124", "home" to "k122", "end" to "k123", "pageup" to "k92",
        "pagedown" to "k93", "pause" to "k121", "break" to "k121", "print" to "k120",
        "sysreq" to "k120", "menu" to "k82", "capslock" to "k115", "scrolllock" to "k116",
        "numlock" to "k143", "shift" to "k59", "leftshift" to "k59", "rightshift" to "k60",
        "ctrl" to "k113", "leftcontrol" to "k113", "rightcontrol" to "k114",
        "alt" to "k57", "leftalt" to "k57", "rightalt" to "k58", "altgr" to "k58",
        "leftmeta" to "k117", "leftwindows" to "k117", "leftcommand" to "k117",
        "leftapple" to "k117", "rightmeta" to "k118", "rightwindows" to "k118",
        "rightcommand" to "k118", "rightapple" to "k118", "comma" to "k55",
        "period" to "k56", "backquote" to "k68", "minus" to "k69", "equals" to "k70",
        "leftbracket" to "k71", "rightbracket" to "k72", "backslash" to "k73",
        "semicolon" to "k74", "quote" to "k75", "slash" to "k76",
        "keypaddivide" to "k154", "keypadmultiply" to "k155", "keypadminus" to "k156",
        "keypadplus" to "k157", "keypadperiod" to "k158", "keypadenter" to "k160",
        "keypadequals" to "k161"
    )

    internal fun binding(source: String): String {
        val key = source.trim().lowercase(Locale.ROOT)
        named[key]?.let { return it }
        if (key.length == 1 && key[0] in 'a'..'z') return "k" + (29 + (key[0] - 'a'))
        if (key.length == 6 && key.startsWith("alpha") && key.last() in '0'..'9')
            return "k" + (7 + (key.last() - '0'))
        if (key.length == 7 && key.startsWith("keypad") && key.last() in '0'..'9')
            return "k" + (144 + (key.last() - '0'))
        if (key.startsWith("f")) {
            val index = key.substring(1).toIntOrNull()
            if (index != null && index in 1..12) return "k" + (130 + index)
        }
        return "null"
    }

    // Offsets from older normalized Unity Crown layouts. No key bindings are implied.
    private val two = floatArrayOf(.25f,.24f, -.24f,.20f, -.43f,.29f, -.15f,.40f,
        -.34f,.48f, .49f,.17f, .29f,.46f, -.62f,.49f, -.62f,.17f, .14f,.61f, .45f,.61f)
    private val one = floatArrayOf(-.63f,.20f, -.19f,.18f, -.38f,.27f, -.12f,.37f,
        -.31f,.46f, -.43f,.12f, -.60f,.40f, -.57f,.59f, -.16f,.57f, -.78f,.46f, -.38f,.65f)

    private class Window(context: Context, width: Int, height: Int, root: JSONObject) {
        private val screen = RectF(0f, 0f, width.toFloat(), height.toFloat())
        private val safe = rect(root, "safeRect") ?: screen
        private val game = (rect(root, "gameRect") ?: surface(context) ?: screen).let {
            RectF(it).apply { if (!intersect(safe)) set(safe) }
        }
        val unit = safe.height() / 1080f

        private fun rect(json: JSONObject, key: String): RectF? {
            val a = json.optJSONArray(key) ?: return null
            if (a.length() != 4) return null
            val x = a.optDouble(0).toFloat()
            val y = a.optDouble(1).toFloat()
            val width = a.optDouble(2).toFloat()
            val height = a.optDouble(3).toFloat()
            if (!x.isFinite() || !y.isFinite() || !width.isFinite() || !height.isFinite() ||
                width <= 0f || height <= 0f) return null
            return RectF(x,y,x+width,y+height).takeIf { it.intersect(screen) }
        }

        private fun surface(context: Context): RectF? {
            var current: Context = context
            while (current is ContextWrapper && current !is Activity) {
                val next = current.baseContext ?: return null
                if (current === next) return null
                current = next
            }
            val decor = (current as? Activity)?.window?.decorView ?: return null
            var best: RectF? = null
            var area = 0f
            val pos = IntArray(2)
            fun visit(v: View) {
                if (v.visibility != View.VISIBLE) return
                if (v is SurfaceView && v.width > 0 && v.height > 0) {
                    v.getLocationInWindow(pos)
                    val a = RectF(pos[0].toFloat(), pos[1].toFloat(),
                        (pos[0]+v.width).toFloat(), (pos[1]+v.height).toFloat())
                    if (a.intersect(screen) && a.width()*a.height() > area) {
                        best = a
                        area = a.width()*a.height()
                    }
                }
                if (v is ViewGroup) for (i in 0 until v.childCount) visit(v.getChildAt(i))
            }
            visit(decor)
            return best
        }

        fun place(e: JSONObject, profile: Long): RectF {
            rect(e, "windowRect")?.let { return it }
            val zone = if (e.optBoolean("windowPosition",false)) safe else game
            val type = e.getString("type")
            val direction = type in directionsAndWheel && type != "wheel"
            val vertical = e.optBoolean("vertical", true)
            val home = e.optInt("home",-1)
            val scale = min(zone.height(),zone.width()/1.5f)
            val size = scale * (if (direction) .16f else if (home == 1) .166f else .128f) *
                e.optInt("size",100).coerceIn(30,300) * .01f
            var w = size * when {
                direction -> if (vertical) 1.7f else 2f
                type == "trackpad" -> 2.8f
                type == "wheel" -> 2.4f
                else -> 1f
            }
            var h = size * when {
                direction && vertical -> 1.7f
                type == "trackpad" -> 1.9f
                type == "wheel" -> 2.4f
                else -> 1f
            }
            if (e.optInt("width") > 0) w = e.getInt("width") * zone.height()/1080f
            if (e.optInt("height") > 0) h = e.getInt("height") * zone.height()/1080f
            w = min(w, zone.width()*.92f)
            h = min(h, zone.height()*.92f)
            val dx = w*.5f + scale*.013f
            val dy = h*.5f + scale*.013f
            val x = e.optDouble("x", .5).toFloat()
            val y = e.optDouble("y", .5).toFloat()
            val cx: Float
            val cy: Float
            if (x < 0f && home >= 0) {
                val points = if (profile == 0L) two else one
                val ox = points.getOrNull(home*2) ?: (-.14f-((home-9)%6)*.15f)
                val oy = points.getOrNull(home*2+1) ?: (.78f+((home-9)/6)*.14f)
                cx = (if (ox < 0) zone.right else zone.left) + ox*scale
                cy = zone.bottom - oy*scale
            } else {
                cx = zone.left + dx + x * (zone.width()-2*dx)
                cy = zone.bottom - dy - y * (zone.height()-2*dy)
            }
            val left = cx.coerceIn(zone.left+dx,zone.right-dx) - w*.5f
            val top = cy.coerceIn(zone.top+dy,zone.bottom-dy) - h*.5f
            return RectF(left,top,left+w,top+h)
        }
    }
}
