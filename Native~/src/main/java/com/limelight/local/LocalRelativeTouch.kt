// Derived from Moonlight V+ 59b946e (GPL-3.0, see upstream LICENSE.txt).
// Local Android adaptation: com.limelight.local, 2026-12-13.
package com.limelight.local

import android.os.Handler
import android.os.Looper
import android.os.SystemClock

/** Primary finger of RelativeTouchContext. LocalTouch arbitrates the other fingers. */
internal class LocalRelativeTouch(private val owner: LocalTouch) {
    private val handler = Handler(Looper.getMainLooper())
    private var lastTouchX = 0
    private var lastTouchY = 0
    private var originalTouchX = 0
    private var originalTouchY = 0
    private var originalTouchTime: Long = 0
    private var cancelled = false
    private var confirmedMove = false
    private var confirmedDrag = false
    private var confirmedScroll = false
    private var distanceMoved = 0.0
    private var xFactor = 0.6
    private var yFactor = 0.6
    private var gestureScrollSpeedPercent = 100
    private val scrollScaler = TouchpadScrollScaler()
    private var pointerCount = 0
    private var maxPointerCountInGesture = 0

    private var lastTapUpTime: Long = 0
    /** 记录上一次成功单击的结束位置X */
    private var lastTapUpX = 0
    /** 记录上一次成功单击的结束位置Y */
    private var lastTapUpY = 0
    /** 标志位，表示当前是否处于"双击并按住"触发的拖拽模式 */
    private var isDoubleClickDrag = false
    /** 标志位，表示当前手势可能是双击的第二次点击，处于"待定"状态 */
    private var isPotentialDoubleClick = false
    /** 记录双击第二次点击的按下时间，用于按真实间隔回放第二击 */
    private var potentialSecondTapDownTime: Long = 0

    private fun sendMouseButtonDownProxy() = owner.pressLeft(true)
    private fun sendMouseButtonUpProxy() = owner.pressLeft(false)

    //  用于处理"双击并按住"的计时器
    private var doubleTapHoldRunnable: Runnable? = null

    /** 左键合成点击队列项：downAt为期望按下时刻(uptimeMillis)；未确认的延迟单击可被新手势取消 */
    private class QueuedLeftClick(val downAt: Long, var isPendingSingleTap: Boolean)

    /** 待交付的左键合成点击队列，逐个完整发送down/up，避免相互覆盖或截断 */
    private val leftClickQueue = java.util.ArrayDeque<QueuedLeftClick>()
    private var leftSyntheticActive = false
    private var leftSyntheticDownRunnable: Runnable? = null
    private var leftSyntheticDownClick: QueuedLeftClick? = null
    /** 拖拽按下需等待合成点击队列清空后再发送 */
    private var dragButtonDownQueued = false
    /** 左键拖拽按下已经实际发送给主机 */
    private var dragButtonDownSent = false
    /** 左键拖拽按下排队期间缓存的移动事件 */
    private val queuedDragMoves = java.util.ArrayDeque<QueuedDragMove>()
    /** 已正常结束但仍等待点击队列清空的完整左键拖拽序列 */
    private val completedQueuedDrags = java.util.ArrayDeque<QueuedLeftDrag>()

    private data class QueuedDragMove(val deltaX: Int, val deltaY: Int)
    private data class QueuedLeftDrag(val moves: List<QueuedDragMove>)

    private val dragTimerRunnable = Runnable {
        if (!cancelled && !confirmedMove && maxPointerCountInGesture == 1) {
            confirmedDrag = true
            sendDragButtonDown()
        }
    }

    private fun isWithinTapBounds(touchX: Int, touchY: Int): Boolean {
        val xDelta = Math.abs(touchX - originalTouchX)
        val yDelta = Math.abs(touchY - originalTouchY)
        return xDelta <= TAP_MOVEMENT_THRESHOLD && yDelta <= TAP_MOVEMENT_THRESHOLD
    }

    private fun isTap(eventTime: Long): Boolean {
        if (confirmedDrag || confirmedMove || confirmedScroll) {
            return false
        }

        // If this input wasn't the last finger down, do not report
        // a tap. This ensures we don't report duplicate taps for each
        // finger on a multi-finger tap gesture
        if (maxPointerCountInGesture != 1) {
            return false
        }

        val timeDelta = eventTime - originalTouchTime
        return isWithinTapBounds(lastTouchX, lastTouchY) && timeDelta <= TAP_TIME_THRESHOLD
    }

    private var pxPerUnitX = 1.0
    private var pxPerUnitY = 1.0

    fun touchDownEvent(eventX: Int, eventY: Int, eventTime: Long, isNewFinger: Boolean) {
        // Retain the upstream reference quantization, convert back to screen px at the Sink.
        if (isNewFinger) {
            pxPerUnitX = owner.width / 1280.0
            pxPerUnitY = owner.height / 720.0
            xFactor = owner.sensitivity / (100.0 * pxPerUnitX)
            yFactor = owner.sensitivity / (100.0 * pxPerUnitY)
        }
        originalTouchX = eventX
        lastTouchX = eventX
        originalTouchY = eventY
        lastTouchY = eventY

        if (isNewFinger) {
            scrollScaler.reset()
            gestureScrollSpeedPercent = owner.scrollSpeed
            val doubleCandidate = owner.doubleClickDrag && lastTapUpTime > 0 &&
                eventTime - lastTapUpTime in 0L..owner.doubleTapMs.toLong() &&
                Math.abs(eventX - lastTapUpX) <= DOUBLE_TAP_MOVEMENT_THRESHOLD &&
                Math.abs(eventY - lastTapUpY) <= DOUBLE_TAP_MOVEMENT_THRESHOLD
            if (doubleCandidate) cancelPendingSingleTap()
            else leftClickQueue.forEach { it.isPendingSingleTap = false }
            //  新手势开始，丢弃上一手势尚未发出的排队拖拽按下
            discardQueuedDrag()
            //  新手势开始，取消任何可能存在的按住计时器
            cancelDoubleTapHoldTimer()

            maxPointerCountInGesture = pointerCount
            originalTouchTime = eventTime
            cancelled = false
            confirmedDrag = false
            confirmedMove = false
            confirmedScroll = false
            isDoubleClickDrag = false
            distanceMoved = 0.0

            isPotentialDoubleClick = false // 重置双击待定状态

            if (owner.moveOnly) {
                confirmedMove = true
                return
            }

            if (doubleCandidate) {
                isPotentialDoubleClick = true
                potentialSecondTapDownTime = eventTime
                cancelDragTimer()
                startDoubleTapHoldTimer()
                return
            }

            startDragTimer()
        }
    }

    /** Completes the current gesture and delivers any queued click or drag sequence. */
    fun touchUpEvent(eventX: Int, eventY: Int, eventTime: Long) {
        scrollScaler.reset()
        if (cancelled) {
            return
        }

        // 决策点1：如果在"待定"状态下抬起，说明用户意图是"双击"
        if (isPotentialDoubleClick) {
            //  用户抬起了，说明是双击，取消"按住确认拖拽"计时器
            cancelDoubleTapHoldTimer()

            isPotentialDoubleClick = false

            //  第一、二击进入合成点击队列依次交付：第一击立即按下，
            //  第二击按"第一次抬起至第二次按下"的真实间隔按下，
            //  每击均保持100ms按下时长，且不会被后续双击覆盖或取消
            val now = SystemClock.uptimeMillis()
            val secondClickDelay = (potentialSecondTapDownTime - lastTapUpTime).coerceAtLeast(0L)
            scheduleLeftClick(now, false)
            // 第一击保持100ms按下，第二击的目标时刻从第一击抬起后开始计算，
            // 因而不会因点击保持时间把真实的抬起到按下间隔压缩成0ms。
            scheduleLeftClick(now + SYNTHETIC_CLICK_HOLD_MS + secondClickDelay, false)

            // Invalidate the tap time to prevent a triple-tap from becoming a double-tap drag
            lastTapUpTime = 0
            return
        }

        if (isDoubleClickDrag) {
            finishLeftDragGesture()
            isDoubleClickDrag = false
            lastTapUpTime = 0
            return
        }

        cancelDragTimer()

        if (confirmedDrag) {
            finishLeftDragGesture()
            lastTapUpTime = 0
        } else if (isTap(eventTime)) {
            if (owner.doubleClickDrag) {
                lastTapUpTime = eventTime
                lastTapUpX = eventX
                lastTapUpY = eventY
                scheduleLeftClick(eventTime + owner.doubleTapMs, true)
            } else {
                // Queue both taps even when the second arrives inside the first 100ms.
                lastTapUpTime = 0
                scheduleLeftClick(eventTime, false)
            }
        } else {
            // 无效点击，重置
            lastTapUpTime = 0
        }
    }

    /** Processes movement, buffering it when a left drag is waiting behind synthetic clicks. */
    fun touchMoveEvent(eventX: Int, eventY: Int) {
        if (cancelled) {
            return
        }

        // 决策点2：如果在"待定"状态下移动，说明用户意图是"双击拖拽"
        if (isPotentialDoubleClick) {
            val xDelta = Math.abs(eventX - originalTouchX)
            val yDelta = Math.abs(eventY - originalTouchY)
            if (xDelta > DRAG_START_THRESHOLD || yDelta > DRAG_START_THRESHOLD) {
                //  用户移动了，说明是拖拽，取消"按住确认拖拽"计时器
                cancelDoubleTapHoldTimer()
                //  确认是双击拖拽（不向主机发送双击），此时才请求鼠标按下
                isPotentialDoubleClick = false
                isDoubleClickDrag = true
                confirmedMove = true // 标记为已移动，避免后续逻辑冲突

                sendDragButtonDown()
            }
        }

        //  如果发生移动，说明不是单击，取消待处理的延迟单击
        if (!isWithinTapBounds(eventX, eventY)) {
            cancelPendingSingleTap()
        }

        if (eventX != lastTouchX || eventY != lastTouchY) {
            checkForConfirmedMove(eventX, eventY)
            checkForConfirmedScroll()

            var deltaX = eventX - lastTouchX
            var deltaY = eventY - lastTouchY
            deltaX = Math.round(Math.abs(deltaX) * xFactor * if (eventX < lastTouchX) -1 else 1).toInt()
            deltaY = Math.round(Math.abs(deltaY) * yFactor * if (eventY < lastTouchY) -1 else 1).toInt()

            if (pointerCount == 2) {
                if (confirmedScroll) {
                    scrollScaler.send(deltaY, gestureScrollSpeedPercent) { owner.scroll(it / 120f) }
                }
            } else if (confirmedMove || isDoubleClickDrag || confirmedDrag) {
                if (isDoubleClickDrag || confirmedDrag) {
                    if (dragButtonDownQueued) {
                        queuedDragMoves.add(QueuedDragMove(deltaX, deltaY))
                    } else {
                        sendDragMove(deltaX, deltaY)
                    }
                } else {
                    sendDragMove(deltaX, deltaY)
                }
            }

            // If the scaling factor ended up rounding deltas to zero, wait until they are
            // non-zero to update lastTouch that way devices that report small touch events often
            // will work correctly
            if (deltaX != 0) {
                lastTouchX = eventX
            }
            if (deltaY != 0) {
                lastTouchY = eventY
            }
        }
    }

    /** Hard cancellation: no stale click or drag may survive focus loss or a mode change. */
    fun reset() {
        handler.removeCallbacksAndMessages(null)
        cancelled = true
        pointerCount = 0
        maxPointerCountInGesture = 0
        lastTapUpTime = 0
        confirmedMove = false
        confirmedScroll = false
        confirmedDrag = false
        isDoubleClickDrag = false
        isPotentialDoubleClick = false
        doubleTapHoldRunnable = null
        leftClickQueue.clear()
        leftSyntheticDownRunnable = null
        leftSyntheticDownClick = null
        leftSyntheticActive = false
        discardQueuedDrag()
        dragButtonDownSent = false
        completedQueuedDrags.clear()
        scrollScaler.reset()
    }

    //  启动"按住确认拖拽"计时器的方法
    private fun startDoubleTapHoldTimer() {
        cancelDoubleTapHoldTimer() // 防御性取消
        doubleTapHoldRunnable = Runnable {
            // 计时器触发，说明用户按住不动，确认为拖拽（不向主机发送双击，只按下）
            if (isPotentialDoubleClick) {
                isPotentialDoubleClick = false
                isDoubleClickDrag = true
                confirmedMove = true
                sendDragButtonDown()
            }
        }
        handler.postDelayed(doubleTapHoldRunnable!!, DOUBLE_TAP_HOLD_TO_DRAG_THRESHOLD.toLong())
    }

    //  取消"按住确认拖拽"计时器的方法
    private fun cancelDoubleTapHoldTimer() {
        doubleTapHoldRunnable?.let { handler.removeCallbacks(it) }
        doubleTapHoldRunnable = null
    }

    private fun startDragTimer() {
        cancelDragTimer()
        handler.postDelayed(dragTimerRunnable, DRAG_TIME_THRESHOLD.toLong())
    }

    private fun cancelDragTimer() {
        handler.removeCallbacks(dragTimerRunnable)
    }

    //  把一个左键合成点击排入队列；downAt为期望按下时刻(uptimeMillis)
    /** Adds one synthetic left click to the FIFO queue and starts delivery if idle. */
    private fun scheduleLeftClick(downAt: Long, isPendingSingleTap: Boolean) {
        leftClickQueue.add(QueuedLeftClick(downAt, isPendingSingleTap))
        pumpLeftClicks()
    }

    //  依次交付队列中的点击：每次完整发送down+100ms up，再交付下一个
    /** Schedules the queue head without removing it until its button-down is sent. */
    private fun pumpLeftClicks() {
        if (leftSyntheticActive || leftSyntheticDownRunnable != null) {
            return
        }

        val next = leftClickQueue.peekFirst()
        if (next == null) {
            deliverQueuedDrag()
            return
        }

        val wait = next.downAt - SystemClock.uptimeMillis()
        val downRunnable = Runnable {
            leftSyntheticDownRunnable = null
            leftSyntheticDownClick = null
            // The queue item remains visible until its down is actually sent.
            // This keeps cancellation from removing a confirmed click's task.
            if (leftClickQueue.peekFirst() !== next) {
                pumpLeftClicks()
                return@Runnable
            }
            leftClickQueue.removeFirst()
            if (next.isPendingSingleTap) lastTapUpTime = 0
            startLeftSyntheticClick()
        }
        leftSyntheticDownRunnable = downRunnable
        leftSyntheticDownClick = next
        if (wait > 0) {
            handler.postDelayed(downRunnable, wait)
        } else {
            downRunnable.run()
        }
    }

    /** Sends one queued click and schedules its independent button-up task. */
    private fun startLeftSyntheticClick() {
        leftSyntheticActive = true
        sendMouseButtonDownProxy()
        val upRunnable = Runnable {
            sendMouseButtonUpProxy()
            leftSyntheticActive = false
            pumpLeftClicks()
        }
        handler.postDelayed(upRunnable, SYNTHETIC_CLICK_HOLD_MS)
    }

    //  取消尚未交付的延迟单击（第一击被双击/拖拽征用时调用）
    /** Removes only unconfirmed single taps, preserving confirmed queued clicks. */
    private fun cancelPendingSingleTap() {
        val iterator = leftClickQueue.iterator()
        while (iterator.hasNext()) {
            if (iterator.next().isPendingSingleTap) {
                iterator.remove()
            }
        }
        val scheduledClick = leftSyntheticDownClick
        if (scheduledClick?.isPendingSingleTap == true) {
            leftSyntheticDownRunnable?.let { handler.removeCallbacks(it) }
            leftSyntheticDownRunnable = null
            leftSyntheticDownClick = null
            if (leftClickQueue.peekFirst() === scheduledClick) {
                leftClickQueue.removeFirst()
            }
        }
        pumpLeftClicks()
    }

    //  发送拖拽的左键按下；若有合成点击在途/在队列中则排队，
    //  避免旧点击的延迟松键提前释放新拖拽
    /** Sends or queues a left drag press until preceding synthetic clicks complete. */
    private fun sendDragButtonDown() {
        if (dragButtonDownQueued || dragButtonDownSent) {
            return
        }
        if (leftSyntheticActive || leftSyntheticDownRunnable != null || !leftClickQueue.isEmpty() ||
            !completedQueuedDrags.isEmpty()
        ) {
            dragButtonDownQueued = true
        } else {
            sendMouseButtonDownProxy()
            dragButtonDownSent = true
        }
    }

    private fun sendDragMove(deltaX: Int, deltaY: Int) {
        if (deltaX != 0 || deltaY != 0) {
            owner.move((deltaX * pxPerUnitX).toFloat(), (deltaY * pxPerUnitY).toFloat())
        }
    }

    /** Records or sends the drag release, preserving a queued drag's complete sequence. */
    private fun finishLeftDragGesture() {
        if (dragButtonDownQueued) {
            completedQueuedDrags.add(QueuedLeftDrag(queuedDragMoves.toList()))
            dragButtonDownQueued = false
            queuedDragMoves.clear()
            pumpLeftClicks()
        } else if (dragButtonDownSent) {
            sendMouseButtonUpProxy()
            dragButtonDownSent = false
        }
    }

    /** Drops only the current undelivered drag without releasing a synthetic click. */
    private fun discardQueuedDrag() {
        dragButtonDownQueued = false
        queuedDragMoves.clear()
    }

    /** Delivers a queued drag press, buffered movement, and normal release in order. */
    private fun deliverQueuedDragSequence(drag: QueuedLeftDrag) {
        sendMouseButtonDownProxy()
        dragButtonDownSent = true
        drag.moves.forEach { move -> sendDragMove(move.deltaX, move.deltaY) }
        sendMouseButtonUpProxy()
        dragButtonDownSent = false
    }

    /** Delivers completed drags before the current still-active queued drag. */
    private fun deliverQueuedDrag() {
        while (!completedQueuedDrags.isEmpty()) {
            deliverQueuedDragSequence(completedQueuedDrags.removeFirst())
        }

        if (dragButtonDownQueued) {
            dragButtonDownQueued = false
            sendMouseButtonDownProxy()
            dragButtonDownSent = true
            while (!queuedDragMoves.isEmpty()) {
                val move = queuedDragMoves.removeFirst()
                sendDragMove(move.deltaX, move.deltaY)
            }
        }
    }

    private fun checkForConfirmedMove(eventX: Int, eventY: Int) {
        if (confirmedMove || confirmedDrag || isPotentialDoubleClick) return
        if (!isWithinTapBounds(eventX, eventY)) {
            confirmedMove = true
            cancelDragTimer()
            return
        }
        distanceMoved += Math.sqrt(Math.pow((eventX - lastTouchX).toDouble(), 2.0) + Math.pow((eventY - lastTouchY).toDouble(), 2.0))
        if (distanceMoved >= TAP_DISTANCE_THRESHOLD) {
            confirmedMove = true
            cancelDragTimer()
        }
    }

    private fun checkForConfirmedScroll() {
        confirmedScroll = pointerCount == 2 && confirmedMove
    }

    fun updateCount(count: Int) {
        if (pointerCount != count) scrollScaler.reset()
        pointerCount = count
        maxPointerCountInGesture = maxOf(maxPointerCountInGesture, count)
        if (count == 2) {
            cancelDragTimer()
            cancelDoubleTapHoldTimer()
            isPotentialDoubleClick = false
            lastTapUpTime = 0
            cancelPendingSingleTap()
        }
    }

    fun dragging() = confirmedDrag || isDoubleClickDrag

    companion object {
        private const val TAP_MOVEMENT_THRESHOLD = 40
        private const val TAP_DISTANCE_THRESHOLD = 50
        private const val TAP_TIME_THRESHOLD = 250
        private const val DRAG_TIME_THRESHOLD = 650
        private const val DRAG_START_THRESHOLD = 10
        //  定义双击后按住多久确认为拖拽
        private const val DOUBLE_TAP_HOLD_TO_DRAG_THRESHOLD = 200
        private const val SYNTHETIC_CLICK_HOLD_MS = 100L
        /** 定义双击时，两次点击位置的最大允许偏差 */
        private const val DOUBLE_TAP_MOVEMENT_THRESHOLD = 40

    }
}
