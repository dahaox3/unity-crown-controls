// SPDX-License-Identifier: GPL-3.0-only
package com.limelight.local

import org.junit.Assert.*
import org.junit.Test

class InitialPlacementTest {
    @Test fun noPhantomOrReservedChords() {
        assertTrue(InitialPlacement.place(2060, 960, 0, false, false).isEmpty())
        assertEquals(1, InitialPlacement.place(2060, 960, 1, false, false).size)
        val demo = InitialPlacement.place(2060, 960, 5, true, false)
        assertEquals(1916, demo[3].x)
        assertEquals(576, demo[3].y)
    }

    @Test fun distinctHitBoxesOnBothProfiles() {
        for ((w,h) in listOf(2060 to 960, 1920 to 1080, 960 to 2060, 800 to 1280,
            640 to 360, 360 to 640, 480 to 320, 1280 to 720, 1440 to 1440)) {
            for (hand in listOf(false,true)) for (stick in listOf(false,true)) {
                for (n in listOf(0,1,3,8,9,10,11,12,16,24,36)) {
                    val slots = InitialPlacement.place(w,h,n,stick,hand)
                    assertEquals(n + (if (stick) 1 else 0), slots.size)
                    for ((i, a) in slots.withIndex()) {
                        val l = a.x - a.size / 2
                        val t = a.y - a.size / 2
                        assertTrue(l >= 0 && t >= 0 && l + a.size <= w && t + a.size <= h)
                        assertTrue(a.size >= if (stick && i == 0) 100 else 50)
                        for (b in slots.take(i)) {
                            val x = b.x - b.size / 2
                            val y = b.y - b.size / 2
                            assertTrue("Collision on $w x $h at $a and $b",
                                l >= x + b.size || x >= l + a.size || t >= y + b.size || y >= t + a.size)
                        }
                    }
                }
            }
        }
    }

    @Test(expected = IllegalArgumentException::class)
    fun rejectImpossibleLayoutInsteadOfStackingKeys() {
        InitialPlacement.place(100, 100, 5, false, false)
    }
}
