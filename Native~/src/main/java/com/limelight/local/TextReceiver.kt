// SPDX-License-Identifier: GPL-3.0-only
package com.limelight.local

import android.content.Context
import android.text.InputType
import android.view.KeyEvent
import android.view.View
import android.view.inputmethod.*

/** A real input connection for the optional system keyboard, without a second keyboard UI. */
internal class TextReceiver(context: Context) : View(context) {
    private val ime get() = context.getSystemService(InputMethodManager::class.java)
    init {
        isFocusable = true
        isFocusableInTouchMode = true
        importantForAccessibility = IMPORTANT_FOR_ACCESSIBILITY_NO
        importantForAutofill = IMPORTANT_FOR_AUTOFILL_NO
    }
    override fun onCheckIsTextEditor() = true
    fun toggle() {
        if (hasFocus() && ime.isActive(this)) { close(); return }
        requestFocus()
        post { ime.showSoftInput(this, InputMethodManager.SHOW_IMPLICIT) }
    }
    fun close() {
        if (hasFocus()) {
            ime.hideSoftInputFromWindow(windowToken, 0)
            clearFocus()
        }
    }
    override fun onKeyPreIme(code: Int, event: KeyEvent): Boolean {
        if (event.action == KeyEvent.ACTION_UP && code == KeyEvent.KEYCODE_BACK) close()
        return super.onKeyPreIme(code, event)
    }
    override fun onCreateInputConnection(attrs: EditorInfo): InputConnection {
        attrs.inputType = InputType.TYPE_CLASS_TEXT or InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS
        attrs.imeOptions = EditorInfo.IME_FLAG_NO_EXTRACT_UI or EditorInfo.IME_ACTION_DONE
        return object : BaseInputConnection(this, true) {
            override fun commitText(text: CharSequence?, cursor: Int): Boolean {
                text?.take(512)?.forEach { CrownBridge.send(CrownBridge.TEXT, it.code) }
                editable?.clear()
                return true
            }
            override fun deleteSurroundingText(before: Int, after: Int): Boolean {
                repeat(before.coerceIn(0, 128)) {
                    CrownBridge.send(CrownBridge.KEY, KeyEvent.KEYCODE_DEL, 1)
                    CrownBridge.send(CrownBridge.KEY, KeyEvent.KEYCODE_DEL)
                }
                return true
            }
            override fun sendKeyEvent(event: KeyEvent): Boolean {
                if (event.action == KeyEvent.ACTION_DOWN || event.action == KeyEvent.ACTION_UP) {
                    CrownBridge.send(CrownBridge.KEY, event.keyCode, if (event.action == KeyEvent.ACTION_DOWN) 1 else 0)
                    return true
                }
                return false
            }
            override fun performEditorAction(actionCode: Int): Boolean {
                CrownBridge.send(CrownBridge.KEY, KeyEvent.KEYCODE_ENTER, 1)
                CrownBridge.send(CrownBridge.KEY, KeyEvent.KEYCODE_ENTER)
                close()
                return true
            }
        }
    }
}
