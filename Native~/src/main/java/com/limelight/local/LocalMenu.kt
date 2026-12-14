package com.limelight.local

import android.content.Context
import android.os.Build
import android.view.LayoutInflater
import android.view.View
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.TextView
import com.limelight.R
import com.limelight.binding.input.advance_setting.superpage.SuperPageLayout

/** Local-only actions for the original Crown page. The host owns all state. */
object LocalMenu {
    fun bind(
        context: Context,
        menu: SuperPageLayout,
        list: LinearLayout,
        extensionTitle: String,
        visible: () -> Boolean,
        toggle: () -> Unit,
        open: () -> Unit,
        close: () -> Unit
    ) {
        val disconnect = requireNotNull(menu.findViewById<View>(R.id.page_super_menu_disconnect))
        disconnect.setOnClickListener(null)
        disconnect.visibility = View.GONE
        val dismiss = requireNotNull(menu.findViewById<LinearLayout>(R.id.page_super_menu_toggle_normal_mode))
        (dismiss.getChildAt(0) as TextView).setText(R.string.dialog_button_close)
        dismiss.setOnClickListener { close() }

        // A host can replace its extension, or call bind again after reattaching.
        list.findViewWithTag<View>("crown.visibility")?.let { list.removeView(it) }
        list.findViewWithTag<View>("crown.extension")?.let { list.removeView(it) }
        val config = requireNotNull(list.findViewById<View>(R.id.page_super_menu_config_page))
        val index = list.indexOfChild(config)
        require(index >= 0)
        val inflater = LayoutInflater.from(list.context)
        fun row(title: String, icon: Int): View {
            val view = inflater.inflate(R.layout.local_crown_action, list, false)
            requireNotNull(view.findViewWithTag<ImageView>("local.icon")).setImageResource(icon)
            requireNotNull(view.findViewWithTag<TextView>("local.title")).text = title
            view.isFocusable = true
            return view
        }

        val visibility = row(context.getString(R.string.game_menu_toggle_elements_visibility), R.drawable.ic_ui_settings)
        visibility.setTag("crown.visibility")
        if (Build.VERSION.SDK_INT >= 26) {
            visibility.tooltipText = context.getString(R.string.crown_control_visibility_subtitle)
        }
        visibility.setOnClickListener {
            toggle()
            refresh(menu, visible())
        }
        list.addView(visibility, index)
        refresh(menu, visible())

        if (extensionTitle.isNotBlank()) {
            val extension = row(extensionTitle, R.drawable.phc_layers)
            extension.setTag("crown.extension")
            extension.setOnClickListener { open() }
            list.addView(extension, index + 1)
        }
    }

    fun refresh(menu: SuperPageLayout, visible: Boolean) {
        val row = menu.findViewWithTag<View>("crown.visibility") ?: return
        val status = requireNotNull(row.findViewWithTag<TextView>("local.status"))
        status.setText(if (visible) R.string.toast_elements_visible else R.string.toast_elements_hidden)
        status.visibility = View.VISIBLE
    }
}
