package com.cozyting.app.ui

import android.content.Intent
import android.view.View
import android.view.ViewGroup
import android.widget.TextView
import com.cozyting.app.*
import com.cozyting.app.capture.CaptureEngineMode
import com.cozyting.app.capture.CaptureScopeMode.*
import com.cozyting.app.capture.PrefsTargetAppStore
import com.cozyting.app.capture.TargetAppSelection
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk=[34],qualifiers="zh-rCN-w392dp-h954dp-xhdpi")
class CaptureScopeUiTest {
    private fun visible(root: View, label: String): List<TextView> {
        if(root.visibility!=View.VISIBLE)return emptyList()
        if(root is TextView && root.text.toString()==label)return listOf(root)
        if(root is ViewGroup)return (0 until root.childCount).flatMap { visible(root.getChildAt(it),label) }
        return emptyList()
    }

    @Test fun homeSwitchHidesAndRestoresSavedSingleSource() {
        val ctl=Robolectric.buildActivity(MainActivity::class.java,Intent().putExtra("ui_preview",true))
        val a=ctl.get()
        try {
            ctl.setup()
            val settings=PrefsCastSettingsStore(a)
            settings.autoDetectAudioSource=false
            val store=PrefsTargetAppStore(a)
            val saved=TargetAppSelection("com.example.phone","Test reader","preview-cert")
            store.saveSelection(saved)
            val root=a.findViewById<View>(android.R.id.content)
            fun find(id:Int)=visible(root,a.getString(id))
            assertTrue(find(R.string.main_source_manage).isEmpty())
            find(R.string.main_source_global_title).single().performClick()
            assertEquals(SINGLE_APP,settings.captureScopeMode)
            assertTrue(find(R.string.main_source_manage).isNotEmpty())
            find(R.string.scope_single_app).single().performClick()
            assertEquals(GLOBAL_MEDIA,settings.captureScopeMode)
            assertTrue(find(R.string.main_source_manage).isEmpty())
            assertEquals(saved.packageName,store.loadSelection()?.packageName)
            assertFalse(settings.autoDetectAudioSource)
        } finally { ctl.pause().stop().destroy() }
    }

    @Test fun idleGlobalPlayerDoesNotOfferLastSingleApp() {
        val a=org.robolectric.RuntimeEnvironment.getApplication()
        val card=NowPlayingCardController(a,UiPalette.forMode(false),{},{},{},{},{},{})
        val idle=com.cozyting.app.cast.NowPlayingInfo.unavailable("")
        val reader="Test reader"
        fun bind(global:Boolean) = card.bind(idle,0L,true,"com.example.read",reader,global)
        val stale=a.getString(R.string.main_idle_playing_with_app,reader)
        bind(false)
        assertTrue(visible(card.rootView,stale).isNotEmpty())
        bind(true)
        assertTrue(visible(card.rootView,stale).isEmpty())
        assertTrue(visible(card.rootView,a.getString(R.string.home_scope_no_media)).isNotEmpty())
    }

    @Test fun settingsOrderAndSwitchFollowScope() {
        val ctl=Robolectric.buildActivity(SettingsActivity::class.java).setup()
        val a=ctl.get()
        try {
            val settings=PrefsCastSettingsStore(a)
            fun find(id:Int)=visible(a.findViewById(android.R.id.content),a.getString(id))
            val global=find(R.string.scope_global_media).single()
            val single=find(R.string.scope_single_app).single()
            assertSame(global.parent,single.parent)
            val parent=global.parent as ViewGroup
            assertTrue(parent.indexOfChild(global)<parent.indexOfChild(single))
            assertTrue(find(R.string.settings_auto_detect_title).isEmpty())
            single.performClick()
            assertEquals(SINGLE_APP,settings.captureScopeMode)
            assertTrue(find(R.string.settings_auto_detect_title).isNotEmpty())
            find(R.string.scope_global_media).single().performClick()
            assertTrue(find(R.string.settings_auto_detect_title).isEmpty())
            assertTrue(settings.autoDetectAudioSource)
        } finally { ctl.pause().stop().destroy() }
    }

    @Test fun missingSingleAppDuringLiveGlobalCastRequestsSelectionWithoutChangingScope() {
        val ctl=Robolectric.buildActivity(MainActivity::class.java,Intent().putExtra("ui_preview",true)).setup()
        val a=ctl.get()
        val prevSource=CastService.source
        val prevEngine=CastService.activeEngineMode
        val prevScope=CastService.activeScopeMode
        val prevLive=CastService.running.get()
        try {
            val settings=PrefsCastSettingsStore(a)
            PrefsTargetAppStore(a).clearSelection()
            CastService.source="app"
            CastService.activeEngineMode=CaptureEngineMode.WIRELESS_DEBUG
            CastService.activeScopeMode=GLOBAL_MEDIA
            CastService.running.set(true)
            CaptureScopeUi.change(a,settings,SINGLE_APP)
            assertEquals(GLOBAL_MEDIA,settings.captureScopeMode)
            assertEquals(AppPickerActivity::class.java.name,shadowOf(a).nextStartedActivity.component?.className)
            assertTrue(CastService.running.get())
        } finally {
            CastService.running.set(prevLive)
            CastService.activeEngineMode=prevEngine
            CastService.activeScopeMode=prevScope
            CastService.source=prevSource
            ctl.pause().stop().destroy()
        }
    }

    @Test fun projectionKeepsWirelessPreference() {
        val ctl=Robolectric.buildActivity(MainActivity::class.java,Intent().putExtra("ui_preview",true)).setup()
        try {
            val a=ctl.get()
            val settings=PrefsCastSettingsStore(a)
            settings.captureScopeMode=SINGLE_APP
            settings.captureEngineMode=CaptureEngineMode.STANDARD
            CaptureScopeUi.change(a,settings,SINGLE_APP)
            assertEquals(GLOBAL_MEDIA,CaptureScopeUi.current(settings))
            settings.captureEngineMode=CaptureEngineMode.WIRELESS_DEBUG
            assertEquals(SINGLE_APP,CaptureScopeUi.current(settings))
        } finally {ctl.pause().stop().destroy()}
    }
}
