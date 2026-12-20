package com.cozyting.app.cast

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.Looper
import java.lang.ref.WeakReference
import com.cozyting.app.CastService
import com.cozyting.app.QuickCastPanelActivity
import com.cozyting.app.R
import com.cozyting.app.link.DeskActivity
import com.cozyting.app.link.DeskService
import com.cozyting.app.ui.AppLocaleManager

/**
 * Both Android foreground services keep their declared types. They share one ongoing
 * notification ID and channel. A late update from an old service must not replace
 * the controls of a newer session. All mutations are serialized on the main looper.
 */
internal class SessionNotice {
    companion object {
        const val ID = 1
        const val CHANNEL = "cast"
        val shared = SessionNotice()
    }

    data class Cast(val copy: CastNotificationFormatter.NotificationCopy, val paused: Boolean)
    data class Desktop(
        val online: Boolean, val canControl: Boolean, val pcLive: Boolean,
        val mixing: Boolean, val suspended: Boolean, val recovering: Boolean,
        val invitation: String, val connectionStatus: String,
    )

    private var castOwner: WeakReference<Service>? = null
    private var deskOwner: WeakReference<Service>? = null
    private var cast: Cast? = null
    private var desk: Desktop? = null

    fun startCast(owner: Service, type: Int, value: Cast) {
        onMain()
        promote(owner, type, value, desk)
        castOwner = WeakReference(owner)
        cast = value
    }

    fun updateCast(owner: Service, value: Cast, force: Boolean = false) {
        onMain()
        if (castOwner?.get() !== owner || (!force && cast == value)) return
        cast = value
        refresh(owner)
    }

    fun startDesktop(owner: Service, type: Int, value: Desktop) {
        onMain()
        promote(owner, type, cast, value)
        deskOwner = WeakReference(owner)
        desk = value
    }

    fun updateDesktop(owner: Service, value: Desktop) {
        onMain()
        if (deskOwner?.get() !== owner || desk == value) return
        desk = value
        refresh(owner)
    }

    fun finish(owner: Service) {
        onMain()
        if (castOwner?.get() === owner) {
            castOwner = null
            cast = null
        } else if (deskOwner?.get() === owner) {
            deskOwner = null
            desk = null
        } else return

        // Never cancel an active sibling's notification through NotificationManager.
        // Detach just this service, then publish the surviving owner's controls.
        val survivor = castOwner?.get() ?: deskOwner?.get()
        owner.stopForeground(if (survivor == null) Service.STOP_FOREGROUND_REMOVE else Service.STOP_FOREGROUND_DETACH)
        if (survivor != null) refresh(survivor)
    }

    private fun onMain() = check(Looper.myLooper() == Looper.getMainLooper())

    private fun promote(owner: Service, type: Int, cast: Cast?, desk: Desktop?) {
        val ctx = AppLocaleManager.localizedContext(owner)
        owner.getSystemService(NotificationManager::class.java).createNotificationChannel(
            NotificationChannel(CHANNEL, ctx.getString(R.string.cast_channel_name), NotificationManager.IMPORTANCE_LOW),
        )
        owner.startForeground(ID, build(owner, cast, desk), type)
    }

    private fun refresh(owner: Service) {
        owner.getSystemService(NotificationManager::class.java).notify(ID, build(owner, cast, desk))
    }

    internal fun build(context: Context, cast: Cast?, desk: Desktop?): Notification {
        val ctx = AppLocaleManager.localizedContext(context)
        val flags = PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE
        fun deskPanel() = PendingIntent.getActivity(
            context, 82, Intent(context, DeskActivity::class.java), flags,
        )
        fun deskAction(name: String, id: Int) = PendingIntent.getService(
            context, id, Intent(context, DeskService::class.java).setAction(name), flags,
        )
        fun action(label: Int, pi: PendingIntent) =
            Notification.Action.Builder(null as android.graphics.drawable.Icon?, ctx.getString(label), pi).build()

        val builder = Notification.Builder(context, CHANNEL)
            .setSmallIcon(if (cast?.paused == true) android.R.drawable.ic_media_pause else R.drawable.ic_stat_miplay)
            .setOngoing(true)
            .setShowWhen(false)
            .setOnlyAlertOnce(true)
        if (Build.VERSION.SDK_INT >= 31) {
            builder.setForegroundServiceBehavior(Notification.FOREGROUND_SERVICE_IMMEDIATE)
        }

        if (cast == null) {
            requireNotNull(desk)
            val body = desk.invitation.ifBlank {
                when {
                    desk.pcLive -> ctx.getString(R.string.link_notice_pc_live)
                    desk.online -> ctx.getString(R.string.link_notice_linked)
                    else -> desk.connectionStatus.ifBlank { ctx.getString(R.string.link_notice_waiting) }
                }
            }
            builder.setContentTitle(ctx.getString(R.string.link_notice_desktop))
                .setContentText(body).setContentIntent(deskPanel())
            if (desk.canControl) {
                builder.addAction(action(if (desk.pcLive) R.string.link_notice_pc_stop else R.string.link_notice_pc_start, deskAction("toggle", 92)))
            }
            return builder.addAction(action(R.string.link_notice_disconnect, deskAction("disconnect", 93))).build()
        }

        val quick = PendingIntent.getActivity(context, 9, QuickCastPanelActivity.createLaunchIntent(context), flags)
        val stop = PendingIntent.getService(
            context, 1, Intent(context, CastService::class.java).setAction(CastService.ACTION_STOP)
                .putExtra(CastService.EXTRA_STOP_SOURCE, CastService.STOP_SOURCE_NOTIFICATION), flags,
        )
        val pause = PendingIntent.getService(
            context, 2, Intent(context, CastService::class.java)
                .setAction(if (cast.paused) CastService.ACTION_RESUME else CastService.ACTION_PAUSE), flags,
        )
        val copy = cast.copy
        builder.setContentTitle(copy.title).setContentText(copy.collapsedText).setContentIntent(quick)
        if (desk != null) {
            val state = when {
                desk.recovering -> R.string.link_notice_recovering
                desk.mixing && !desk.online -> R.string.link_notice_waiting
                desk.mixing && desk.suspended -> R.string.link_notice_suspended
                desk.mixing -> R.string.link_notice_mixing
                desk.online -> R.string.link_notice_online
                else -> R.string.link_notice_waiting
            }
            builder.setSubText(ctx.getString(state))
        }
        val expanded = listOfNotNull(
            desk?.invitation?.takeIf { it.isNotBlank() },
            copy.expandedText?.takeIf { it.isNotBlank() } ?: copy.collapsedText,
        ).joinToString("\n")
        if (expanded != copy.collapsedText) builder.setStyle(Notification.BigTextStyle().bigText(expanded))
        when {
            desk == null -> builder.addAction(action(R.string.cast_action_devices_volume, quick))
            desk.mixing && desk.canControl && !desk.recovering ->
                builder.addAction(action(R.string.link_notice_takeover, deskAction("back", 91)))
            else -> builder.addAction(action(R.string.link_notice_desktop, deskPanel()))
        }
        if (desk?.mixing == true && desk.suspended && !cast.paused) {
            builder.addAction(action(R.string.cast_action_resume, deskAction("resumeTransfer", 94)))
        } else {
            builder.addAction(action(if (cast.paused) R.string.cast_action_resume else R.string.cast_action_pause, pause))
        }
        builder.addAction(action(R.string.cast_action_stop, stop))
        return builder.build()
    }
}
