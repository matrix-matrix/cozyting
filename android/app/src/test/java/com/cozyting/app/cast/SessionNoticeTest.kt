package com.cozyting.app.cast

import android.app.Notification
import android.app.NotificationManager
import android.app.Service
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.IBinder
import com.cozyting.app.CastService
import com.cozyting.app.QuickCastPanelActivity
import com.cozyting.app.link.DeskActivity
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class SessionNoticeTest {
    class Owner : Service() {
        override fun onBind(intent: Intent?): IBinder? = null
    }

    private val hub = SessionNotice()
    private val phone by lazy { Robolectric.buildService(Owner::class.java).create().get() }
    private val pc by lazy { Robolectric.buildService(Owner::class.java).create().get() }
    private val manager by lazy { phone.getSystemService(NotificationManager::class.java) }
    private val playing = SessionNotice.Cast(
        CastNotificationFormatter.NotificationCopy("Reader", "Room", "Room A\nRoom B"), false,
    )
    private val linked = SessionNotice.Desktop(
        online = true, canControl = true, pcLive = true, mixing = true, suspended = false,
        recovering = false, invitation = "", connectionStatus = "Connected",
    )

    private fun one(): Notification {
        val items = manager.activeNotifications
        assertEquals(1, items.size)
        assertEquals(SessionNotice.ID, items.single().id)
        return items.single().notification
    }

    private fun startCast() = hub.startCast(phone, ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PLAYBACK, playing)
    private fun startLink() = hub.startDesktop(pc, ServiceInfo.FOREGROUND_SERVICE_TYPE_CONNECTED_DEVICE, linked)
    private fun action(n: Notification, i: Int) = shadowOf(n.actions[i].actionIntent).savedIntent.action

    @Test fun deskThenCastAndBackToRemote() {
        startLink()
        assertEquals(DeskActivity::class.java.name, shadowOf(one().contentIntent).savedIntent.component?.className)
        startCast()
        val n = one()
        assertEquals(3, n.actions.size)
        assertEquals(QuickCastPanelActivity::class.java.name, shadowOf(n.contentIntent).savedIntent.component?.className)
        assertEquals("back", action(n, 0))
        assertEquals(CastService.ACTION_PAUSE, action(n, 1))
        assertEquals(CastService.ACTION_STOP, action(n, 2))
        hub.finish(phone)
        hub.updateCast(phone, playing.copy(paused = true))
        assertEquals(listOf("toggle", "disconnect"), one().let { listOf(action(it, 0), action(it, 1)) })
        hub.finish(pc)
        assertTrue(manager.activeNotifications.isEmpty())
    }

    @Test fun castThenDeskAndBackToCast() {
        startCast()
        startLink()
        assertEquals("back", action(one(), 0))
        hub.updateCast(phone, playing.copy(paused = true))
        hub.finish(pc)
        hub.updateDesktop(pc, linked.copy(pcLive = false))
        assertEquals(CastService.ACTION_RESUME, action(one(), 1))
        assertNull(one().extras.getCharSequence(Notification.EXTRA_SUB_TEXT))
        hub.finish(phone)
        assertEquals(0, manager.activeNotifications.size)
    }

    @Test fun deskAndCastUpdatesOnlyReplaceTheSharedCard() {
        startLink()
        startCast()
        hub.updateDesktop(pc, linked.copy(suspended = true))
        assertEquals("resumeTransfer", action(one(), 1))
        hub.updateDesktop(pc, linked.copy(mixing = false, invitation = "Request"))
        val n = one()
        assertEquals(DeskActivity::class.java.name, shadowOf(n.actions[0].actionIntent).savedIntent.component?.className)
        assertTrue(n.extras.getCharSequence(Notification.EXTRA_BIG_TEXT).toString().contains("Request"))
        assertEquals("Reader", n.extras.getCharSequence(Notification.EXTRA_TITLE))
        hub.finish(pc)
        hub.finish(phone)
        hub.finish(phone)
        assertEquals(0, manager.activeNotifications.size)
    }

    @Test fun notificationOwnerReplacementIgnoresLateStop() {
        startCast()
        val next = Robolectric.buildService(Owner::class.java).create().get()
        hub.startCast(next, ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION, playing.copy(paused = true))
        hub.finish(phone)
        hub.updateCast(phone, playing)
        assertEquals(CastService.ACTION_RESUME, action(one(), 1))
        hub.finish(next)
    }
}
