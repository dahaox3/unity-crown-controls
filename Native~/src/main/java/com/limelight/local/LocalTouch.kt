// Derived from Moonlight V+ 59b946e TouchInputHandler and AbsoluteTouchContext.
// GPL-3.0, see upstream LICENSE.txt. Local Android adaptation, 2026-12-13.
package com.limelight.local

import android.os.Build
import android.view.MotionEvent
import android.view.View

/** Attach to the whole window at (0,0). All events and configuration use the UI thread. */
class LocalTouch(private val sink: Sink) : View.OnTouchListener {
    /** This source owns only its own button edges. Merge independent key sources in the host. */
    interface Sink {
        fun absolute(x: Float, y: Float)
        fun relative(dx: Float, dy: Float)
        fun button(id: Int, down: Boolean)
        fun wheel(steps: Float)
    }

    var relativeMode: Boolean = false
        set(value) { if (value != field) { reset(); field = value } }
    var sensitivity: Int = 100
        set(value) { field = value.coerceIn(1, 1000) }
    var enhanced: Boolean = false
        set(value) { if (value != field) { reset(); field = value } }
    var moveOnly: Boolean = false
        set(value) { if (value != field) { reset(); field = value } }
    var doubleClickDrag: Boolean = false
        set(value) { if (value != field) { reset(); field = value } }
    var doubleTapMs: Int = 125
        set(value) { field = value.coerceIn(1, 1000) }
    var scrollSpeed: Int = 100
        set(value) { field = value.coerceIn(1, 500) }
    var enhancedStartZonePx: Int = 0
    var enhancedDirection: Int = -1
    var enhancedDividerPercent: Int = 50
    var enhancedVelocityPercent: Int = 100

    private val pad = LocalRelativeTouch(this)
    private var left = 0
    private var top = 0
    internal var width = 0
        private set
    internal var height = 0
        private set
    private var primary = -1
    private var secondary = -1
    private var leftHeld = false
    private var enhancedPointer: EnhancedTouchPointerState? = null
    private var twoDown = 0L
    private var firstUp = -1L
    private var firstX = 0f
    private var firstY = 0f
    private var secondX = 0f
    private var secondY = 0f
    private var twoMoved = false

    fun bounds(left: Int, top: Int, width: Int, height: Int) {
        if (this.left == left && this.top == top && this.width == width && this.height == height) return
        reset()
        this.left = left
        this.top = top
        this.width = width.coerceAtLeast(0)
        this.height = height.coerceAtLeast(0)
    }

    /** Invoke also on focus loss, detach, editor takeover and input disable. */
    fun reset() {
        pad.reset()
        pressLeft(false)
        primary = -1
        secondary = -1
        firstUp = -1L
        twoMoved = false
        enhancedPointer = null
    }

    internal fun pressLeft(down: Boolean) {
        if (leftHeld == down || (down && moveOnly)) return
        leftHeld = down
        sink.button(0, down)
    }

    internal fun move(dx: Float, dy: Float) = sink.relative(dx, dy)

    internal fun scroll(steps: Float) {
        twoMoved = true
        sink.wheel(steps)
    }

    private fun rightClick() {
        firstUp = -1L
        twoMoved = true
        if (moveOnly || leftHeld) return
        // The host delivers both edges in order, including a click shorter than one frame.
        sink.button(1, true)
        sink.button(1, false)
    }

    private fun directPosition(x: Float, y: Float) {
        val p = enhancedPointer
        p?.update(x - left, y - top)
        val px = if (p == null) x else left + p.selectedX()
        val py = if (p == null) y else top + p.selectedY()
        sink.absolute(
            px.coerceIn(left.toFloat(), left.toFloat() + width - 1f),
            py.coerceIn(top.toFloat(), top.toFloat() + height - 1f)
        )
    }

    private fun begin(e: MotionEvent) {
        if (primary >= 0) reset()
        val x = e.x
        val y = e.y
        if (width == 0 || height == 0) return
        if (!relativeMode && (x < left || y < top || x - left >= width || y - top >= height)) return
        primary = e.getPointerId(0)
        secondary = -1
        firstUp = -1L
        twoMoved = false
        if (relativeMode) {
            pad.updateCount(1)
            pad.touchDownEvent(x.toInt(), y.toInt(), e.eventTime, true)
        } else {
            if (enhanced) {
                val cfg = EnhancedTouchPointerConfig(
                    width.toFloat(), enhancedStartZonePx.coerceAtLeast(0).toFloat(),
                    if (enhancedDirection < 0) -1 else 1,
                    enhancedDividerPercent.coerceIn(0, 100) / 100f,
                    enhancedVelocityPercent.coerceIn(1, 1000) / 100f
                )
                enhancedPointer = EnhancedTouchPointerState(x - left, y - top, cfg)
            }
            // No streaming dead zone or delayed conversion from a left to a right press.
            directPosition(x, y)
            pressLeft(true)
        }
    }

    private fun secondDown(e: MotionEvent) {
        if (!relativeMode) return
        if (e.pointerCount != 2 || secondary >= 0) {
            // There is no local three-finger keyboard shortcut.
            reset()
            return
        }
        val a = e.findPointerIndex(primary)
        if (a < 0) return reset()
        val b = e.actionIndex
        secondary = e.getPointerId(b)
        firstX = e.getX(a)
        firstY = e.getY(a)
        secondX = e.getX(b)
        secondY = e.getY(b)
        twoDown = e.eventTime
        firstUp = -1L
        twoMoved = pad.dragging()
        pad.updateCount(2)
    }

    private fun beyond(x: Float, y: Float, x0: Float, y0: Float): Boolean {
        val dx = x - x0
        val dy = y - y0
        return dx * dx + dy * dy > 40f * 40f
    }

    private fun sample(e: MotionEvent, a: Int, b: Int, history: Int) {
        val x = if (history < 0) e.getX(a) else e.getHistoricalX(a, history)
        val y = if (history < 0) e.getY(a) else e.getHistoricalY(a, history)
        if (!relativeMode) {
            directPosition(x, y)
            return
        }
        if (!twoMoved && (b >= 0 || firstUp >= 0L)) {
            twoMoved = beyond(x, y, firstX, firstY)
            if (b >= 0) {
                val bx = if (history < 0) e.getX(b) else e.getHistoricalX(b, history)
                val by = if (history < 0) e.getY(b) else e.getHistoricalY(b, history)
                if (beyond(bx, by, secondX, secondY)) twoMoved = true
            }
        }
        pad.touchMoveEvent(x.toInt(), y.toInt())
    }

    private fun end(e: MotionEvent, a: Int, b: Int) {
        val id = e.getPointerId(e.actionIndex)
        if (!relativeMode) {
            if (id == primary) {
                directPosition(e.getX(a), e.getY(a))
                pressLeft(false)
                primary = -1
                enhancedPointer = null
            }
            return
        }
        if (b >= 0) {
            sample(e, a, b, -1)
            val elapsed = e.eventTime - twoDown
            if (!twoMoved && (elapsed < 100L || (id == secondary && elapsed <= 250L))) {
                // Merge the handler's fast-tap route and action-index 1's tap into one pair.
                rightClick()
            } else if (!twoMoved) {
                firstUp = e.eventTime
            }
            if (id == primary) {
                primary = secondary
                firstX = secondX
                firstY = secondY
                pad.touchDownEvent(e.getX(b).toInt(), e.getY(b).toInt(), e.eventTime, false)
            }
            secondary = -1
            pad.updateCount(1)
        } else if (id == primary) {
            sample(e, a, -1, -1)
            if (!twoMoved && firstUp >= 0L && e.eventTime - firstUp < 100L) rightClick()
            pad.touchUpEvent(e.getX(a).toInt(), e.getY(a).toInt(), e.eventTime)
            pad.updateCount(0)
            primary = -1
            firstUp = -1L
        }
    }

    override fun onTouch(v: View, event: MotionEvent): Boolean {
        val action = event.actionMasked
        if (action == MotionEvent.ACTION_CANCEL ||
            (Build.VERSION.SDK_INT >= 33 && (action == MotionEvent.ACTION_POINTER_UP || action == MotionEvent.ACTION_UP) &&
                (event.flags and MotionEvent.FLAG_CANCELED) != 0)) {
            reset()
        } else if (action == MotionEvent.ACTION_DOWN) {
            begin(event)
        } else if (primary >= 0) {
            val a = event.findPointerIndex(primary)
            val b = if (secondary >= 0) event.findPointerIndex(secondary) else -1
            if (a < 0 || (secondary >= 0 && b < 0)) {
                reset()
                return true
            }
            when (action) {
                MotionEvent.ACTION_POINTER_DOWN -> secondDown(event)
                MotionEvent.ACTION_MOVE -> {
                    for (h in 0 until event.historySize) sample(event, a, b, h)
                    sample(event, a, b, -1)
                }
                MotionEvent.ACTION_POINTER_UP, MotionEvent.ACTION_UP -> end(event, a, b)
            }
        }
        // Always consume: forwarding to the covered view as well would generate a second click.
        return true
    }
}