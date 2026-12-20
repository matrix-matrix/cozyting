package com.cozyting.app.update

import org.json.JSONObject
import org.junit.Assert.*
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@RunWith(RobolectricTestRunner::class)
@Config(sdk = [34])
class LinkUpdateFeedTest {
    private val releases = "https://github.com/matrix-matrix/cozyting/releases"
    private val sum = "a".repeat(64)
    private val apk = "CozyTing-Link-Android-0.7.4-arm64-v8a.apk"
    private val manifest = """{"repo":"matrix-matrix/cozyting","channels":{"stable":{
        "tag":"link-v0.7.2","version":"0.9.14+smart.18","release_url":"$releases/tag/link-v0.7.2",
        "android":{"assets":[]}}}}"""
    private val item = """{"tag_name":"link-v0.7.4","html_url":"$releases/tag/link-v0.7.4","draft":false,"assets":[
        {"name":"$apk","size":123,"digest":"sha256:$sum","browser_download_url":"$releases/download/link-v0.7.4/$apk"}]}"""
    private fun releases(raw:String) = JSONObject(LinkUpdateFeed.prepare(raw)).getJSONArray("releases")
    @Test fun oldMetadataUsesLinkTagAndNotUpstreamBuild() {
        assertEquals("0.7.2",releases(manifest).getJSONObject(0).getString("version"))
        assertTrue(UpdateConfig.MANIFEST_PRIMARY_URL.startsWith(releases+"/latest/"))
    }
    @Test fun githubFallbackFiltersDraftsAndForeignTags() {
        val draft = item.replace("false","true")
        val other = item.replace("link-v","v")
        val list = releases("[$draft,$item,$other]")
        assertEquals(1,list.length())
        val release = list.getJSONObject(0)
        assertEquals("0.7.4",release.getString("version"))
        assertEquals("link-v0.7.4",release.getString("tag"))
        val asset = release.getJSONObject("android").getJSONArray("assets").getJSONObject(0)
        assertEquals(sum,asset.getString("sha256"))
        assertEquals(apk,asset.getString("name"))
    }
    @Test fun rejectsWrongRepositoryAndMismatchedAssetLocations() {
        assertTrue(runCatching { LinkUpdateFeed.prepare(manifest.replace("matrix-matrix/","foreign/")) }.isFailure)
        for (entry in listOf(item.replace("/download/","/other/"),item.replace("sha256:$sum",""),item.replace("arm64-v8a","unsigned"))) {
            val row = releases("[$entry]").getJSONObject(0)
            assertEquals(0,row.getJSONObject("android").getJSONArray("assets").length())
        }
    }
}
