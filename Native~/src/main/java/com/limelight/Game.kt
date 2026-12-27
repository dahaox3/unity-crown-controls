// SPDX-License-Identifier: GPL-3.0-only
package com.limelight

import android.app.Activity
import android.app.AlertDialog
import android.content.Context
import android.graphics.Rect
import android.os.Build
import android.view.*
import android.widget.*
import android.window.OnBackInvokedCallback
import android.window.OnBackInvokedDispatcher
import com.limelight.binding.input.advance_setting.*
import com.limelight.binding.input.advance_setting.element.ElementController
import com.limelight.binding.input.advance_setting.element.DigitalMovableButton
import com.limelight.binding.input.advance_setting.superpage.SuperPageLayout
import com.limelight.local.*
import kotlin.math.roundToInt

/**
 * Host expected by the upstream controllers. This is an activity context, never a
 * system overlay. The original views, dialogs, database and keyboard share it.
 */
class Game(val activity: Activity, val extensionTitle: String) :
    ContextThemeWrapper(activity, R.style.LocalCrownTheme), View.OnTouchListener, LocalTouch.Sink {

    companion object {
        const val REFERENCE_HORIZ_RES = 1280
        const val REFERENCE_VERT_RES = 720
        const val UNIT = 1_000_000
    }
    enum class BackKeyMenuMode { GAME_MENU, CROWN_MODE, NO_MENU, NO_MENU_LOCKED }
    interface PerformanceInfoDisplay { fun display(performanceAttrs: Map<String, String>) }

    init { theme.applyStyle(R.style.AppAccentBrand, true) }
    val windowManager get() = activity.windowManager
    val isFinishing get() = activity.isFinishing
    val isDestroyed get() = disposed || activity.isDestroyed
    val currentFocus get() = activity.currentFocus
    val controllerHandler get() = this
    private val prefs = getSharedPreferences("moonlight_crown", Context.MODE_PRIVATE)
    private val content = requireNotNull(activity.findViewById<FrameLayout>(android.R.id.content))
    val root = LayoutInflater.from(this).inflate(R.layout.crown_overlay, content, false) as FrameLayout
    val streamView: View get() = surface ?: root
    private val receiver = TextReceiver(this)
    private val listeners = linkedSetOf<PerformanceInfoDisplay>()
    private val touch = LocalTouch(this)
    private val direct = PlayerTouch(activity)
    private val cursor = Rect()
    private val tmp = IntArray(2)
    private val q = IntArray(2)
    private val touchHeld = BooleanArray(5)
    private val held = IntArray(5)
    private val pressed = mutableMapOf<Int, Int>()
    private var px = .5f
    private var py = .5f
    private var enabled = true
    private var visible = true
    private var disposed = false
    private var editing = false
    private var interceptBack = false
    private var systemBack: Any? = null
    private var inputDialog: AlertDialog? = null
    private var picker: CrownConfigPickerDialog? = null
    private var surface: SurfaceView? = null
    private var menu: SuperPageLayout? = null
    private var mode = BackKeyMenuMode.CROWN_MODE
    private var ready = false
    private var keyboardUsed = false
    var isMouseMoveOnlyEnabled = prefs.getBoolean("move_only", false)
        private set
    lateinit var manager: ControllerManager
        private set

    private fun findSurface(v: View): SurfaceView? {
        if (v === root || v.visibility != View.VISIBLE) return null
        if (v is SurfaceView && v.width > 0 && v.height > 0) return v
        if (v is ViewGroup) for (i in 0 until v.childCount) {
            val result = findSurface(v.getChildAt(i))
            if (result != null) return result
        }
        return null
    }

    private val layout = ViewTreeObserver.OnGlobalLayoutListener { updateBounds() }
    private val focus = ViewTreeObserver.OnWindowFocusChangeListener { focused ->
        if (!focused) releaseInput() else updateBounds()
    }

    private fun updateBounds() {
        if (root.width <= 0 || root.height <= 0 || isDestroyed) return
        if (surface?.isShown != true) surface = findSurface(content)
        root.getLocationInWindow(q)
        streamView.getLocationInWindow(tmp)
        var l = tmp[0] - q[0]
        var t = tmp[1] - q[1]
        var w = streamView.width
        var h = streamView.height
        if (w <= 0 || h <= 0) { l = 0; t = 0; w = root.width; h = root.height }
        if (cursor.left != l || cursor.top != t || cursor.width() != w || cursor.height() != h) direct.cancel()
        cursor.set(l, t, l + w, t + h)
        touch.bounds(l, t, w, h)
    }

    fun attach(defaults: String) {
        root.isMotionEventSplittingEnabled = true
        root.findViewById<FrameLayout>(R.id.layer_2_element).isMotionEventSplittingEnabled = true
        root.tag = "crown.root"
        root.setOnTouchListener(this)
        root.addView(receiver, FrameLayout.LayoutParams(1, 1))
        content.addView(root, FrameLayout.LayoutParams(-1, -1))
        root.addOnAttachStateChangeListener(object : View.OnAttachStateChangeListener {
            override fun onViewAttachedToWindow(v: View) = Unit
            override fun onViewDetachedFromWindow(v: View) { if (!disposed) dispose() }
        })
        fun start() {
            if (isDestroyed || isFinishing || ready) return
            updateBounds()
            manager = ControllerManager(root, this)
            visible = try {
                InitialControls.install(this, manager, defaults, root, cursor)
            } catch (failure: Exception) {
                android.util.Log.e("Crown", "Cannot create initial Crown controls", failure)
                android.widget.Toast.makeText(this, R.string.crown_initial_failure, android.widget.Toast.LENGTH_LONG).show()
                true
            }
            manager.refreshLayout()
            ready = true
            manager.pageSuperMenuController?.open()
            refreshVisibility()
            touch.moveOnly = isMouseMoveOnlyEnabled
            root.viewTreeObserver.addOnGlobalLayoutListener(layout)
            root.viewTreeObserver.addOnWindowFocusChangeListener(focus)
            installBack()
        }
        if (root.width > 0 && root.height > 0) start()
        else root.addOnLayoutChangeListener(object : View.OnLayoutChangeListener {
            override fun onLayoutChange(v: View, l: Int, t: Int, r: Int, b: Int, ol: Int, ot: Int, or: Int, ob: Int) {
                if (r <= l || b <= t) return
                root.removeOnLayoutChangeListener(this)
                root.post { start() }
            }
        })
    }

    private var delegated: Window.Callback? = null
    private var previous: Window.Callback? = null
    private fun installBack() {
        if (Build.VERSION.SDK_INT >= 33) systemBack = ModernBack.register(activity, ::back)
        val old = activity.window.callback ?: return
        previous = old
        val delegate = object : Window.Callback by old {
            override fun dispatchTouchEvent(event: MotionEvent): Boolean {
                if (!ready || isDestroyed) return old.dispatchTouchEvent(event)
                val controls = manager.elementController
                if (event.actionMasked == MotionEvent.ACTION_DOWN) controls?.cancelDirectConfigSwitch()
                return try { old.dispatchTouchEvent(event) }
                finally { controls?.finishStreamTouch(event.actionMasked) }
            }

            override fun dispatchKeyEvent(event: KeyEvent): Boolean {
                if (disposed || event.keyCode != KeyEvent.KEYCODE_BACK ||
                    event.isFromSource(InputDevice.SOURCE_MOUSE) ||
                    event.isFromSource(InputDevice.SOURCE_MOUSE_RELATIVE)) return old.dispatchKeyEvent(event)
                when (event.action) {
                    KeyEvent.ACTION_DOWN -> if (event.repeatCount == 0) interceptBack = true
                    KeyEvent.ACTION_UP -> {
                        if (interceptBack && !event.isCanceled) back()
                        interceptBack = false
                    }
                }
                return true
            }
        }
        delegated = delegate
        activity.window.callback = delegate
    }

    @android.annotation.TargetApi(33)
    private object ModernBack {
        fun register(a: Activity, onBack: () -> Unit): Any {
            val callback = OnBackInvokedCallback { onBack() }
            a.onBackInvokedDispatcher.registerOnBackInvokedCallback(OnBackInvokedDispatcher.PRIORITY_OVERLAY, callback)
            return callback
        }
        fun unregister(a: Activity, callback: Any) {
            a.onBackInvokedDispatcher.unregisterOnBackInvokedCallback(callback as OnBackInvokedCallback)
        }
    }

    fun dispose() {
        if (disposed) return
        disposed = true
        if (root.viewTreeObserver.isAlive) {
            root.viewTreeObserver.removeOnGlobalLayoutListener(layout)
            root.viewTreeObserver.removeOnWindowFocusChangeListener(focus)
        }
        if (activity.window.callback === delegated && previous != null) activity.window.callback = previous
        if (Build.VERSION.SDK_INT >= 33) systemBack?.let { ModernBack.unregister(activity, it) }
        receiver.close()
        inputDialog?.dismiss()
        picker?.dismiss()
        releaseInput()
        listeners.clear()
        if (ready) {
            manager.elementController?.dispose()
            manager.superConfigDatabaseHelper?.close()
        }
        if (root.parent == content && root.isAttachedToWindow) content.removeView(root)
    }

    fun back() {
        if (isDestroyed || !ready || mode == BackKeyMenuMode.NO_MENU_LOCKED) return
        if (keyboardUsed && manager.keyboardUIController?.isVisible == true) {
            manager.keyboardUIController?.hide()
            return
        }
        if (receiver.hasFocus()) { receiver.close(); return }
        touch.reset()
        direct.cancel()
        manager.superPagesController?.returnOperation()
    }

    fun bindLocalMenu(page: SuperPageLayout, list: LinearLayout) {
        menu = page
        LocalMenu.bind(this, page, list, extensionTitle, { visible }, ::toggleElements,
            { CrownBridge.send(CrownBridge.MENU, 1) }, ::back)
    }
    fun presentExtension(page: SuperPageLayout, onBack: () -> Boolean = { false }): Boolean {
        val pages = manager.superPagesController ?: return false
        if (pages.pageNow !== menu || isDestroyed || !ready) return false
        if ((page.tag?.toString()?.toIntOrNull() ?: 0) !in 100..1200) page.tag = "380"
        page.setPageReturnListener(object : SuperPageLayout.ReturnListener {
            override fun returnCallBack() { if (!onBack()) pages.returnToPreviousPage(page) }
        })
        pages.openNewPage(page, fitToViewport = true)
        return true
    }
    fun getCurrentBackKeyMenuMode() = mode
    fun setcurrentBackKeyMenu(next: BackKeyMenuMode) {
        mode = if (next == BackKeyMenuMode.GAME_MENU) BackKeyMenuMode.CROWN_MODE else next
    }
    fun showGameMenu(device: Any?) = back()
    fun toggleBackKeyMenuType() = back()

    fun showCrownInputDialog(dialog: AlertDialog) {
        if (isFinishing || isDestroyed || inputDialog != null || picker != null) return
        inputDialog = dialog
        dialog.setOnDismissListener {
            if (inputDialog === dialog) inputDialog = null
        }
        try {
            dialog.show()
        } catch (_: WindowManager.BadTokenException) {
            inputDialog = null
        }
    }

    fun showCrownConfigPicker(choices: List<CrownConfigChoice>, onSelected: (CrownConfigChoice) -> Unit, onDismiss: () -> Unit) {
        if (isFinishing || isDestroyed || choices.isEmpty() || picker != null || inputDialog != null) return
        val window = CrownConfigPickerDialog(this, choices,
            readAxes = { e -> listOf(
                e.getAxisValue(MotionEvent.AXIS_X) to e.getAxisValue(MotionEvent.AXIS_Y),
                e.getAxisValue(MotionEvent.AXIS_HAT_X) to e.getAxisValue(MotionEvent.AXIS_HAT_Y)
            ) to e.getAxisValue(MotionEvent.AXIS_RZ) },
            onInputFocusLost = ::releaseInput,
            onSelected = onSelected)
        picker = window
        window.setOnDismissListener {
            if (picker === window) picker = null
            if (!isDestroyed) onDismiss()
        }
        try { window.show() } catch (_: WindowManager.BadTokenException) { picker = null; onDismiss() }
    }
    fun toggleElements() {
        if (!ready || editing) return
        if (visible) releaseInput()
        visible = !visible
        prefs.edit().putBoolean("visible", visible).apply()
        refreshVisibility()
    }
    private fun refreshVisibility() {
        if (!ready) return
        val controller = manager.elementController ?: return
        if (editing || visible) controller.showAllElementsForTest() else controller.hideAllElementsForTest()
        menu?.let { LocalMenu.refresh(it, visible) }
    }
    fun onEditorMode(next: ElementController.Mode) {
        editing = next != ElementController.Mode.Normal
        if (editing) releaseInput()
        refreshVisibility()
    }

    fun releaseInput() {
        if (ready) {
            manager.resetKeyboardInputState()
            manager.elementController?.clearLocalState()
            manager.elementController?.elements?.toList()?.forEach { it.releaseLatchedInput(); it.invalidate() }
        }
        touch.reset()
        direct.cancel()
        held.fill(0)
        touchHeld.fill(false)
        pressed.clear()
        touch.moveOnly = isMouseMoveOnlyEnabled
        CrownBridge.send(CrownBridge.RESET)
    }

    fun inputEnabled(value: Boolean) {
        if (!value) { touch.reset(); direct.cancel() }
        enabled = value
    }
    override fun onTouch(view: View, event: MotionEvent): Boolean {
        if (event.isFromSource(InputDevice.SOURCE_MOUSE) || event.isFromSource(InputDevice.SOURCE_MOUSE_RELATIVE))
            return false
        if (!ready || editing || !enabled || disposed) return true
        val pages = manager.superPagesController
        if (pages != null && pages.pageNow !== pages.pageNull) return true
        if (event.actionMasked == MotionEvent.ACTION_DOWN && !cursor.contains(event.x.toInt(), event.y.toInt()) && !touch.relativeMode) return true
        val native = !touch.relativeMode && !touch.moveOnly
        if ((native || (direct.active && event.actionMasked != MotionEvent.ACTION_DOWN)) && direct.route(event, surface, cursor, touch)) {
            if (event.pointerCount == 1 && event.actionMasked != MotionEvent.ACTION_CANCEL) {
                px = ((event.x - cursor.left) / cursor.width().coerceAtLeast(1)).coerceIn(0f, 1f)
                py = ((event.y - cursor.top) / cursor.height().coerceAtLeast(1)).coerceIn(0f, 1f)
            }
            return true
        }
        return touch.onTouch(view, event)
    }
    fun getHandleMotionEvent(view: View, event: MotionEvent): Boolean {
        val copy = MotionEvent.obtain(event)
        copy.offsetLocation(cursor.left.toFloat(), cursor.top.toFloat())
        return try { onTouch(view, copy) } finally { copy.recycle() }
    }

    val suppressPadClicks: Boolean get() = isMouseMoveOnlyEnabled || held[1] > 0
    private fun syncMoveOnly() {
        if (suppressPadClicks) direct.cancel()
        touch.moveOnly = suppressPadClicks
        if (ready && suppressPadClicks) manager.elementController?.elements
            ?.filterIsInstance<DigitalMovableButton>()?.forEach { it.suppressLocalTap() }
    }
    fun localPadPosition(u: Float, v: Float) {
        px = u.coerceIn(0f, 1f)
        py = v.coerceIn(0f, 1f)
        emitPosition()
    }
    private fun emitPosition() {
        CrownBridge.send(CrownBridge.POSITION, (px * UNIT).roundToInt(), (py * UNIT).roundToInt())
    }
    override fun absolute(x: Float, y: Float) {
        px = ((x - cursor.left) / cursor.width().coerceAtLeast(1)).coerceIn(0f, 1f)
        py = ((y - cursor.top) / cursor.height().coerceAtLeast(1)).coerceIn(0f, 1f)
        emitPosition()
    }
    override fun relative(dx: Float, dy: Float) {
        px = (px + dx / cursor.width().coerceAtLeast(1)).coerceIn(0f, 1f)
        py = (py + dy / cursor.height().coerceAtLeast(1)).coerceIn(0f, 1f)
        emitPosition()
    }
    fun mouseMove(dx: Int, dy: Int) {
        px = (px + dx.toFloat() / REFERENCE_HORIZ_RES).coerceIn(0f, 1f)
        py = (py + dy.toFloat() / REFERENCE_VERT_RES).coerceIn(0f, 1f)
        emitPosition()
    }
    private fun emitButton(id: Int, down: Boolean) {
        if (down) emitPosition()
        CrownBridge.send(CrownBridge.BUTTON, id, if (down) 1 else 0)
    }
    override fun button(id: Int, down: Boolean) {
        if (id !in 0..4 || touchHeld[id] == down) return
        touchHeld[id] = down
        if (held[id] == 0) emitButton(id, down)
    }
    fun mouseButtonEvent(buttonId: Int, down: Boolean) {
        val id = when (buttonId) { 1 -> 0; 3 -> 1; 2 -> 2; 4 -> 3; 5 -> 4; else -> return }
        val before = held[id]
        held[id] = (before + if (down) 1 else -1).coerceAtLeast(0)
        if ((before > 0) == (held[id] > 0)) return
        if (id == 1) syncMoveOnly()
        if (!touchHeld[id]) emitButton(id, down)
    }
    fun keyboardEvent(down: Boolean, code: Short) {
        val k = code.toInt()
        val old = pressed[k] ?: 0
        val n = (old + if (down) 1 else -1).coerceAtLeast(0)
        if (n == 0) pressed.remove(k) else pressed[k] = n
        if ((old == 0) != (n == 0)) CrownBridge.send(CrownBridge.KEY, k, if (down) 1 else 0)
    }
    fun mouseVScroll(amount: Byte) = wheel(amount.toFloat())
    override fun wheel(steps: Float) {
        CrownBridge.send(CrownBridge.WHEEL, (steps * 1000f).roundToInt())
    }
    fun reportOscState(mask: Int, lx: Short, ly: Short, rx: Short, ry: Short, lt: Byte, rt: Byte) {
        CrownBridge.send(CrownBridge.STICKS, lx.toInt(), ly.toInt(), (rx.toInt() and 65535) or (ry.toInt() shl 16))
        CrownBridge.send(CrownBridge.PAD, mask and 65535, lt.toInt() and 255, rt.toInt() and 255)
    }

    fun shouldApplyCrownInputProfile(id: Long) = true
    fun updateTouchpadSensitivity(percent: Int) { touch.sensitivity = percent }
    fun updateCrownWheelSpeed(value: Int) { ElementController.setMouseScrollRepeatInterval(120 - value.coerceIn(1, 100)) }
    fun setTouchMode(relative: Boolean) { if (relative) direct.cancel(); touch.relativeMode = relative }
    fun setEnhancedTouch(enhanced: Boolean) { if (enhanced != touch.enhanced) direct.cancel(); touch.enhanced = enhanced }
    fun toggleMouseMoveOnly() {
        isMouseMoveOnlyEnabled = !isMouseMoveOnlyEnabled
        syncMoveOnly()
        prefs.edit().putBoolean("move_only", isMouseMoveOnlyEnabled).apply()
    }
    fun toggleVirtualKeyboard() {
        if (!keyboardUsed && root.findViewById<View>(R.id.layer_6_keyboard) == null) {
            LayoutInflater.from(this).inflate(R.layout.layer_6_keyboard, root, true)
        }
        keyboardUsed = true
        manager.keyboardUIController?.toggle()
    }
    fun toggleKeyboard() = receiver.toggle()
    fun addPerformanceInfoDisplay(listener: PerformanceInfoDisplay) { listeners.add(listener) }
    fun removePerformanceInfoDisplay(listener: PerformanceInfoDisplay) { listeners.remove(listener) }
    fun performance(fps: Int, width: Int, height: Int) {
        if (listeners.isEmpty() || isDestroyed) return
        val metrics = mapOf("FPS" to fps.toString(), "Resolution" to (width.toString()+"×"+height))
        listeners.toList().forEach { it.display(metrics) }
    }
    fun playDeviceTouchHaptic(low: Short, high: Short, duration: Int) {
        if (duration > 0 && (low.toInt() != 0 || high.toInt() != 0))
            root.performHapticFeedback(HapticFeedbackConstants.VIRTUAL_KEY)
    }
    fun submitLegacyDeviceRumble(low: Short, high: Short) = playDeviceTouchHaptic(low, high, 1)
}
