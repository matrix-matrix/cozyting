package com.cozyting.app.ui

import android.content.Intent
import android.graphics.Bitmap
import android.graphics.Canvas
import android.view.View
import com.cozyting.app.CastService
import com.cozyting.app.MainActivity
import com.cozyting.app.R
import com.cozyting.app.capture.FavoriteAudioSource
import com.cozyting.app.capture.LaunchableApp
import com.cozyting.app.cast.CastProtocol
import com.cozyting.app.cast.CastRouteSelection.Device
import com.cozyting.app.cast.CastRouteSelection.Kind
import com.cozyting.app.cast.NowPlayingInfo
import com.cozyting.app.link.DeskLink
import org.json.JSONArray
import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.annotation.GraphicsMode
import java.io.File

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34], qualifiers = "zh-rCN-w392dp-h954dp-xhdpi")
@GraphicsMode(GraphicsMode.Mode.NATIVE)
class LinkedHomePreviewTest {
    @Test fun homeReplacesLocalRowOnlyWhenComputerIsControllable() {
        val controller = Robolectric.buildActivity(MainActivity::class.java, Intent().putExtra("ui_preview",true)).setup()
        val activity = controller.get()
        try {
            val devices = listOf(
                Device("this","本机播放",Kind.THIS_DEVICE,true),
                Device("192.0.2.10","小米智能家庭屏 10",Kind.SPEAKER,true,true,protocol=CastProtocol.MIPLAY,roomName="客厅"),
                Device("192.0.2.11","小米智能家庭屏 11",Kind.SPEAKER,true,true,protocol=CastProtocol.MIPLAY,roomName="书房")
            )
            val rooms = devices.drop(1)
            val levels = rooms.mapIndexed { i,d -> d.id to (42 - i*8) }.toMap()
            val stats = JSONObject().put("receivers",JSONArray().apply {
                for (d in rooms) put(JSONObject().put("ip",d.id).put("phase","streaming")
                    .put("ui_state","streaming").put("volume_now",levels[d.id]).put("display_latency_ms",510))
            })
            val apps = listOf(LaunchableApp("com.example.read","番茄小说",true),LaunchableApp("com.example.music","QQ音乐",true))
            for (dark in listOf(false, true)) {
                DeskLink.online = true
                DeskLink.relay = true
                DeskLink.state = JSONObject().put("control",true).put("accept",true).put("active",true).put("receiving",true)
                activity.applyUiPreviewStateForTest(dark,
                    NowPlayingInfo("山间来信 · 第十二章","番茄小说",1260000,396000,true,null,"com.example.read",true,""),
                    devices, levels.keys, apps, apps.map { FavoriteAudioSource(it.packageName, true) },
                    "com.example.read","番茄小说",true,42,levels,true,stats)
                // Render the settled service state, after the initial start request.
                controller.pause().resume()
                val root = activity.findViewById<View>(android.R.id.content)
                fun exact(n: Int) = View.MeasureSpec.makeMeasureSpec(n,View.MeasureSpec.EXACTLY)
                root.measure(exact(784),exact(1908))
                root.layout(0,0,784,1908)
                fun selected(title: Int): Boolean {
                    val matches = ArrayList<View>()
                    root.findViewsWithText(matches,activity.getString(title),View.FIND_VIEWS_WITH_CONTENT_DESCRIPTION)
                    assertTrue(matches.single().isEnabled)
                    return matches.single().isSelected
                }
                assertTrue(selected(R.string.route_mix))
                assertFalse(selected(R.string.route_phone))
                val screen = Bitmap.createBitmap(root.width,root.height,Bitmap.Config.ARGB_8888)
                root.draw(Canvas(screen))
                val dir = File("build/ui-previews").apply { mkdirs() }
                File(dir, if (dark) "home-night.png" else "home-day.png").outputStream().use {
                    screen.compress(Bitmap.CompressFormat.PNG,100,it)
                }
                DeskLink.online = false
                DeskLink.relay = false
                controller.pause().resume()
                val local = ArrayList<View>()
                root.findViewsWithText(local,activity.getString(R.string.main_this_device_name),View.FIND_VIEWS_WITH_TEXT)
                assertTrue(local.any { it.isShown })
            }
        } finally {
            DeskLink.online=false
            DeskLink.relay=false
            DeskLink.state=JSONObject()
            CastService.running.set(false)
            CastService.lastStats=""
            CastService.setActiveReceiverIps(emptySet())
            controller.pause().stop().destroy()
        }
    }
}
