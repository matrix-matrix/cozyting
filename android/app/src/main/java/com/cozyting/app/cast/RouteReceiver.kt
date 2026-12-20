package com.cozyting.app.cast

import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.os.Build
import android.widget.RemoteViews
import com.cozyting.app.QuickCastPanelActivity
import com.cozyting.app.R
import com.cozyting.app.link.OutputChoice
import com.cozyting.app.link.RouteControls

/** Private, explicit PendingIntents only. Starting capture always uses a visible activity. */
class RouteReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        val target = RouteControls.read(intent) ?: return
        val state = RouteControls.live()
        if (!state.matches(intent) || state.needsForeground(target)) return
        RouteControls.choose(context, target, expected = intent, keepShortcut = true)
    }
}

internal object NoticeRoutes {
    private val ids = intArrayOf(R.id.notice_phone, R.id.notice_second)

    internal fun shortcut(ctx: Context, controls: RouteControls, target: OutputChoice): PendingIntent {
        val ui = controls.needsForeground(target)
        val intent = (if (ui) QuickCastPanelActivity.createLaunchIntent(ctx) else Intent(ctx, RouteReceiver::class.java))
            .setAction(RouteControls.ACTION)
            .putExtra(RouteControls.TARGET, target.name)
            .putExtra(RouteControls.EXPECT_FROM, controls.selected?.name)
            .putExtra(RouteControls.EXPECT_PC, controls.linked)
        // Distinguish old cards even if System UI is still animating the previous state.
        val code = 320 + (if (controls.linked) 40 else 0) +
            (controls.selected?.ordinal ?: 4) * 5 + target.ordinal
        val flags = PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT
        return if (ui) PendingIntent.getActivity(ctx, code, intent, flags)
            else PendingIntent.getBroadcast(ctx, code, intent, flags)
    }

    fun view(ctx: Context, controls: RouteControls, quick: PendingIntent, heading: String): RemoteViews {
        return RemoteViews(ctx.packageName, R.layout.link_notice_routes).apply {
            setTextViewText(R.id.notice_heading, heading)
            setOnClickPendingIntent(R.id.notice_heading, quick)
            if (Build.VERSION.SDK_INT >= 31) setColor(R.id.notice_heading, "setTextColor", R.color.notice_headline)
            else setTextColor(R.id.notice_heading, ctx.getColor(R.color.notice_headline))
            controls.keys.forEachIndexed { i, key ->
                val id = ids[i]
                val title = ctx.getString(key.title)
                val target = key.target
                val disabled = controls.busy || target == null || controls.block(target) != null
                setTextViewText(id, if (key.active) ctx.getString(R.string.route_selected, title) else title)
                // Extra instructions are spoken by screen readers only.
                setContentDescription(id, title + " · " + ctx.getString(key.detail))
                setInt(id, "setBackgroundResource", if (key.active) R.drawable.notice_active else R.drawable.notice_choice)
                val color = when {
                    key.active -> android.R.color.white
                    disabled -> R.color.route_unavailable
                    else -> R.color.route_text
                }
                // System UI resolves this on every reapply, including night-mode changes.
                if (Build.VERSION.SDK_INT >= 31) setColor(id, "setTextColor", color)
                else setTextColor(id, ctx.getColor(color))
                setOnClickPendingIntent(id, if (disabled || target == null || target == controls.selected) quick
                    else shortcut(ctx, controls, target))
            }
        }
    }
}
