// SPDX-License-Identifier: GPL-3.0-only
package com.limelight.local

import com.limelight.Game
import android.app.Activity
import android.view.View
import android.os.Looper
import java.lang.ref.WeakReference

/**
 * Both sides use groups of four signed ints. Touch movement is coalesced between edges.
 * A complete press and release can cross JNI together without losing either edge.
 */
object CrownBridge {
    const val KEY = 1
    const val BUTTON = 2
    const val POSITION = 3
    const val WHEEL = 4
    const val PAD = 5
    const val STICKS = 6
    const val MENU = 7
    const val RESET = 8
    const val TEXT = 9
    const val DIRECT = 10
    @Volatile private var current = WeakReference<Game>(null)
    private var packet = IntArray(128)
    private var used = 0

    @JvmStatic fun install(activity: Activity, defaults: String, extensionTitle: String) {
        activity.runOnUiThread {
            if (activity.isFinishing || activity.isDestroyed) return@runOnUiThread
            val previous = current.get()
            if (previous?.activity === activity && !previous.isDestroyed && previous.extensionTitle == extensionTitle) return@runOnUiThread
            previous?.dispose()
            val host = Game(activity, extensionTitle)
            current = WeakReference(host)
            host.attach(defaults)
        }
    }

    @JvmStatic fun host(activity: Activity): Game? {
        check(Looper.myLooper() === Looper.getMainLooper())
        return current.get()?.takeIf { it.activity === activity && !it.isDestroyed }
    }

    @JvmStatic fun command(action: String) {
        val game = current.get() ?: return
        game.activity.runOnUiThread {
            if (game !== current.get()) return@runOnUiThread
            when (action) {
                "toggle" -> game.toggleElements()
                "menu" -> game.back()
                "release" -> game.releaseInput()
                "detach" -> { game.dispose(); current.clear() }
            }
        }
    }
    @Synchronized internal fun send(op: Int, x: Int = 0, y: Int = 0, z: Int = 0) {
        if (op == RESET || used >= 4096) {
            used = 0
            if (op != RESET) send(RESET)
        }
        if (op == POSITION && used >= 4 && packet[used - 4] == POSITION) used -= 4
        if (used == packet.size) packet = packet.copyOf(used * 2)
        packet[used++] = op
        packet[used++] = x
        packet[used++] = y
        packet[used++] = z
    }

    /** Called by Unity on its own main thread. The idle path allocates nothing. */
    @Synchronized @JvmStatic fun poll(): IntArray? {
        if (used == 0) return null
        val result = packet.copyOf(used)
        used = 0
        return result
    }

    @JvmStatic fun performance(fps: Int, width: Int, height: Int) {
        val host = current.get() ?: return
        host.activity.runOnUiThread { if (current.get() === host) host.performance(fps, width, height) }
    }
}
