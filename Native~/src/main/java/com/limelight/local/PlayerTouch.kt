// SPDX-License-Identifier: GPL-3.0-only
package com.limelight.local

import android.app.Activity
import android.graphics.Matrix
import android.graphics.Rect
import android.os.Build
import android.util.SparseArray
import android.view.InputEvent
import android.view.MotionEvent
import android.view.SurfaceView
import java.lang.reflect.Method

/** Native Unity contacts. Android has already split the pointers claimed by controls. */
internal class PlayerTouch(activity: Activity) {
    private var player: Any? = null
    private var inject: Method? = null
    private val matrix = Matrix()
    private var last: MotionEvent? = null
    private var consuming = false
    private var enhanced: EnhancedTouchPointerConfig? = null
    private val pointers = SparseArray<EnhancedTouchPointerState>()
    private var properties = Array(2) { MotionEvent.PointerProperties() }
    private var coords = Array(2) { MotionEvent.PointerCoords() }
    private var width = 0
    private var height = 0
    val active get() = last != null || consuming

    init {
        try {
            val access = activity.javaClass.getMethod("getUnityPlayerConnection")
            val candidate = access.invoke(activity)
            if (candidate != null && candidate.javaClass.name.startsWith("com.unity3d.player.")) {
                inject = candidate.javaClass.getMethod("injectEvent", InputEvent::class.java)
                player = candidate
            }
        } catch (_: ReflectiveOperationException) { }
    }

    fun route(event: MotionEvent, view: SurfaceView?, bounds: Rect, touch: LocalTouch): Boolean {
        val action = event.actionMasked
        if (action == MotionEvent.ACTION_DOWN) {
            cancel()
            consuming = false
            if (player == null || inject == null || view == null || bounds.isEmpty ||
                !bounds.contains(event.x.toInt(), event.y.toInt())) return false
            val size = view.holder.surfaceFrame
            if (size.isEmpty) return false
            width = size.width()
            height = size.height()
            matrix.setTranslate(-bounds.left.toFloat(), -bounds.top.toFloat())
            matrix.postScale(width.toFloat() / bounds.width(), height.toFloat() / bounds.height())
            enhanced = if (touch.enhanced && (touch.enhancedStartZonePx > 0 || touch.enhancedVelocityPercent != 100))
                EnhancedTouchPointerConfig(bounds.width().toFloat(), touch.enhancedStartZonePx.coerceAtLeast(0).toFloat(),
                    if (touch.enhancedDirection < 0) -1 else 1, touch.enhancedDividerPercent.coerceIn(0, 100) / 100f,
                    touch.enhancedVelocityPercent.coerceIn(1, 1000) / 100f)
            else null
        } else if (consuming || last == null) {
            val answer = consuming
            if (action == MotionEvent.ACTION_UP || action == MotionEvent.ACTION_CANCEL) consuming = false
            return answer
        }
        if (action == MotionEvent.ACTION_CANCEL) {
            cancel()
            consuming = false
            return true
        }
        if (view == null || width != view.holder.surfaceFrame.width() || height != view.holder.surfaceFrame.height()) {
            cancel()
            return true
        }
        if (Build.VERSION.SDK_INT >= 33 && (action == MotionEvent.ACTION_POINTER_UP || action == MotionEvent.ACTION_UP)
            && (event.flags and MotionEvent.FLAG_CANCELED) != 0) {
            cancel()
            return true
        }
        val copy = enhanced?.let { adjustedEvent(event, bounds, it) } ?: MotionEvent.obtain(event)
        copy.transform(matrix)
        last?.recycle()
        last = null
        val sent = dispatch(copy)
        if (sent && action == MotionEvent.ACTION_POINTER_UP) {
            last = afterLift(copy)
            copy.recycle()
        }
        else if (sent && action != MotionEvent.ACTION_UP && action != MotionEvent.ACTION_CANCEL) last = copy
        else { copy.recycle(); pointers.clear() }
        if (sent && action == MotionEvent.ACTION_DOWN) CrownBridge.send(CrownBridge.DIRECT)
        if (!sent && action != MotionEvent.ACTION_DOWN) {
            consuming = true
            return true
        }
        return sent
    }

    private fun afterLift(e: MotionEvent): MotionEvent {
        val n = e.pointerCount - 1
        if (n > properties.size) {
            properties = Array(n) { MotionEvent.PointerProperties() }
            coords = Array(n) { MotionEvent.PointerCoords() }
        }
        for (i in 0 until n) {
            val source = if (i >= e.actionIndex) i + 1 else i
            e.getPointerProperties(source, properties[i])
            e.getPointerCoords(source, coords[i])
        }
        return MotionEvent.obtain(e.downTime,e.eventTime,MotionEvent.ACTION_MOVE,n,properties,coords,e.metaState,
            e.buttonState,e.xPrecision,e.yPrecision,e.deviceId,e.edgeFlags,e.source,e.flags)
    }

    /** Coordinates must stay attached to pointer ids when Android repacks indices after a lift. */
    private fun adjustedEvent(e: MotionEvent, r: Rect, cfg: EnhancedTouchPointerConfig): MotionEvent {
        val n = e.pointerCount
        if (n > properties.size) {
            properties = Array(n) { MotionEvent.PointerProperties() }
            coords = Array(n) { MotionEvent.PointerCoords() }
        }
        for (i in 0 until n) {
            e.getPointerProperties(i, properties[i])
            val id = properties[i].id
            var pointer = pointers[id]
            if (pointer == null) {
                pointer = EnhancedTouchPointerState(e.getX(i) - r.left, e.getY(i) - r.top, cfg)
                pointers.put(id, pointer)
            }
            for (h in 0 until e.historySize) pointer.update(e.getHistoricalX(i,h) - r.left, e.getHistoricalY(i,h) - r.top)
            val c = coords[i]
            e.getPointerCoords(i,c)
            pointer.update(c.x - r.left, c.y - r.top)
            c.x = r.left + pointer.selectedX().coerceIn(0f,r.width() - 1f)
            c.y = r.top + pointer.selectedY().coerceIn(0f,r.height() - 1f)
        }
        if (e.actionMasked == MotionEvent.ACTION_POINTER_UP) pointers.remove(e.getPointerId(e.actionIndex))
        return MotionEvent.obtain(e.downTime,e.eventTime,e.action,n,properties,coords,e.metaState,
            e.buttonState,e.xPrecision,e.yPrecision,e.deviceId,e.edgeFlags,e.source,e.flags)
    }

    private fun dispatch(e: MotionEvent): Boolean {
        return try {
            val method = inject ?: return false
            method.invoke(player, e)
            true
        } catch (_: ReflectiveOperationException) {
            inject = null
            player = null
            false
        }
    }

    fun cancel() {
        pointers.clear()
        val previous = last ?: return
        last = null
        consuming = true
        previous.action = MotionEvent.ACTION_CANCEL
        dispatch(previous)
        previous.recycle()
    }
}
