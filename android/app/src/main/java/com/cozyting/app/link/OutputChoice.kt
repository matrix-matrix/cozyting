package com.cozyting.app.link

import android.content.Context
import android.graphics.Typeface
import android.view.Gravity
import android.view.View
import android.view.accessibility.AccessibilityNodeInfo
import android.widget.LinearLayout
import android.widget.TextView
import com.cozyting.app.R
import com.cozyting.app.ui.UiComponents
import com.cozyting.app.ui.UiPalette

internal enum class OutputChoice(val title: Int, val detail: Int) {
    BOTH(R.string.route_mix, R.string.route_mix_detail),
    PC(R.string.route_pc, R.string.route_pc_detail),
    PHONE(R.string.route_phone, R.string.route_phone_detail),
    LOCAL(R.string.route_local, R.string.route_local_detail);

    enum class Transition {
        KEEP, START_PC, STOP_PC, RELEASE_TO_PHONE, START_PHONE, YIELD_TO_PC,
        STOP_PHONE, JOIN, HAND_BACK, KEEP_PC, STOP_BOTH
    }

    fun transitionTo(goal: OutputChoice): Transition = when {
        goal == this -> Transition.KEEP
        goal == BOTH -> Transition.JOIN
        this == BOTH -> when (goal) {
            PC -> Transition.KEEP_PC
            PHONE -> Transition.HAND_BACK
            else -> Transition.STOP_BOTH
        }
        goal == PC -> if (this == PHONE) Transition.YIELD_TO_PC else Transition.START_PC
        goal == PHONE -> if (this == PC) Transition.RELEASE_TO_PHONE else Transition.START_PHONE
        this == PC -> Transition.STOP_PC
        else -> Transition.STOP_PHONE
    }

    companion object {
        fun current(phone: Boolean, desktop: Boolean, relay: Boolean, receiving: Boolean): OutputChoice? {
            // Never highlight an unacknowledged handoff as an active route.
            if (relay || receiving) return if (phone && desktop && relay && receiving) BOTH else null
            if (phone && desktop) return null
            return when {
                phone -> PHONE
                desktop -> PC
                else -> LOCAL
            }
        }
    }
}

/** A single selection shared by the phone and PC. Each tile is one accessibility target. */
internal fun LinearLayout.addOutputChoices(
    palette: UiPalette, selected: OutputChoice?, waiting: Boolean,
    allowMix: Boolean, choose: (OutputChoice) -> Unit,
) {
    val ctx = context
    fun dp(value: Int) = UiComponents.dp(ctx, value)
    for (pair in OutputChoice.entries.chunked(2)) {
        val row = LinearLayout(ctx).apply { orientation = LinearLayout.HORIZONTAL; isBaselineAligned = false }
        addView(row, LinearLayout.LayoutParams(-1, -2).apply { topMargin = dp(8) })
        pair.forEachIndexed { index, choice ->
            val checked = selected == choice
            val available = !waiting && (choice != OutputChoice.BOTH || allowMix || checked)
            val tile = LinearLayout(ctx).apply {
                orientation = LinearLayout.VERTICAL
                gravity = Gravity.CENTER
                setPadding(dp(6), dp(10), dp(6), dp(10))
                minimumHeight = dp(70)
                background = UiComponents.rippleSurface(
                    fillColor = if (checked) palette.accentSoftBg else palette.controlSurface,
                    radiusPx = dp(14).toFloat(),
                    rippleColor = palette.ripple,
                    strokeColor = if (checked) palette.accent else palette.panelBorder,
                    strokeWidthPx = dp(if (checked) 2 else 1),
                )
                contentDescription = ctx.getString(choice.title) + " · " + ctx.getString(choice.detail)
                isSelected = checked
                isFocusable = true
                accessibilityDelegate = object : View.AccessibilityDelegate() {
                    override fun onInitializeAccessibilityNodeInfo(host: View, info: AccessibilityNodeInfo) {
                        super.onInitializeAccessibilityNodeInfo(host, info)
                        info.className = android.widget.RadioButton::class.java.name
                        info.isCheckable = true
                        info.isChecked = checked
                    }
                }
                fun caption(value: Int, heading: Boolean) {
                    addView(TextView(ctx).apply {
                        text = if (heading && checked) ctx.getString(R.string.route_selected, ctx.getString(value))
                               else ctx.getString(value)
                        importantForAccessibility = View.IMPORTANT_FOR_ACCESSIBILITY_NO
                        gravity = Gravity.CENTER
                        textSize = if (heading) 14f else 11.5f
                        if (heading) setTypeface(null, Typeface.BOLD) else setPadding(0,dp(3),0,0)
                        setTextColor(if (checked) palette.accentBright else if (heading) palette.textPrimary else palette.textSecondary)
                    })
                }
                caption(choice.title, true)
                caption(choice.detail, false)
                setOnClickListener { if (!checked) choose(choice) }
                isEnabled = available
                if (!available && !checked) alpha = .55f
            }
            row.addView(tile, LinearLayout.LayoutParams(0, -1, 1f).apply { if (index == 0) marginEnd = dp(8) })
        }
    }
}
