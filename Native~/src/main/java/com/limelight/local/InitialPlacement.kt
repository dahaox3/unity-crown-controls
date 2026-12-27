// SPDX-License-Identifier: GPL-3.0-only
package com.limelight.local

import kotlin.math.abs
import kotlin.math.min
import kotlin.math.roundToInt

/** First-run positions in the playable rectangle. Each action or chord consumes one slot. */
internal object InitialPlacement {
    data class Slot(val x: Int, val y: Int, val size: Int)

    private val twoHands = floatArrayOf(.25f,.24f, -.24f,.20f, -.43f,.29f, -.15f,.40f,
        -.34f,.48f, .49f,.17f, .29f,.46f, -.62f,.49f, -.62f,.17f, .14f,.61f, .45f,.61f)
    private val oneHand = floatArrayOf(-.63f,.20f, -.19f,.18f, -.38f,.27f, -.12f,.37f,
        -.31f,.46f, -.43f,.12f, -.60f,.40f, -.57f,.59f, -.16f,.57f, -.78f,.46f, -.38f,.65f)

    fun place(w: Int, h: Int, buttons: Int, stick: Boolean, singleHand: Boolean): List<Slot> {
        require(w > 0 && h > 0 && buttons >= 0)
        val scale = min(h.toFloat(), w / 1.5f)
        val preferred = if (singleHand) oneHand else twoHands
        val result = ArrayList<Slot>()
        val gap = (scale * .013f).roundToInt().coerceAtLeast(2)
        val base = (scale * .128f).roundToInt().coerceAtLeast(50)
        // Try the thumb-friendly positions first. Reserve the entire rectangular hit box.
        for (index in (if (stick) 0 else 1)..buttons) {
            val size = when (index) {
                0 -> (scale * .136f).roundToInt().coerceAtLeast(50) * 2
                1 -> (scale * .166f).roundToInt().coerceAtLeast(50)
                else -> base
            }
            val low = size / 2 + gap
            val right = w - size + size / 2 - gap
            val bottom = h - size + size / 2 - gap
            if (right < low || bottom < low) return packed(w, h, buttons, stick, base)
            val ox = preferred.getOrNull(index * 2) ?: -.14f
            val oy = preferred.getOrNull(index * 2 + 1) ?: .78f
            val x = ((if (ox < 0) w else 0) + ox * scale).roundToInt().coerceIn(low, right)
            val y = (h - oy * scale).roundToInt().coerceIn(low, bottom)
            fun free(cx: Int, cy: Int) = result.none {
                val limit = (it.size + size + 1) / 2 + gap
                abs(it.x - cx) < limit && abs(it.y - cy) < limit
            }
            if (free(x, y)) {
                result.add(Slot(x, y, size))
                continue
            }
            // Search from the requested edge, also keeping the middle free when possible.
            val candidates = (bottom downTo low step (size + gap)).asSequence().flatMap { cy ->
                (right downTo low step (size + gap)).asSequence().map { cx -> Slot(cx, cy, size) }
            }
            val fit = candidates.filter { free(it.x, it.y) }
                .minByOrNull { abs(it.x - x) + abs(it.y - y) }
                ?: return packed(w, h, buttons, stick, base)
            result.add(fit)
        }
        return result
    }

    // Dense layouts use an evenly spaced grid. A stick reserves a whole 2 x 2 block.
    private fun packed(w: Int, h: Int, buttons: Int, stick: Boolean, base: Int): List<Slot> {
        for (size in base downTo 50) {
            val columns = w / size
            val rows = h / size
            if (columns < 1 || rows < 1 || stick && (columns < 2 || rows < 2)) continue
            if (columns * rows < buttons + (if (stick) 4 else 0)) continue
            val result = ArrayList<Slot>()
            if (stick) result.add(Slot(size, h - size, 2 * size))
            for (row in 0 until rows) for (column in columns - 1 downTo 0) {
                if (stick && row < 2 && column < 2) continue
                if (result.size == buttons + (if (stick) 1 else 0)) return result
                result.add(Slot(column * size + size / 2, h - (row + 1) * size + size / 2, size))
            }
            return result
        }
        throw IllegalArgumentException("Not enough space for $buttons Crown buttons on a $w x $h canvas")
    }
}
