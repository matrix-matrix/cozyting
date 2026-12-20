package com.cozyting.app.link

import android.content.Context
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import org.json.JSONObject
import java.io.*
import java.net.*
import java.security.KeyStore
import java.security.MessageDigest
import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import java.util.concurrent.ArrayBlockingQueue
import java.util.concurrent.TimeUnit
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec
import javax.net.ssl.SSLContext
import javax.net.ssl.SSLSocket
import javax.net.ssl.X509TrustManager

internal object LinkWire {
    const val PORT=49761
    const val PREF="desktop_link_1"
    const val KEY="CozyTing.LanPeer"
    data class Host(val address:String,val fingerprint:String)
    fun wifiIp(c:Context):String {
        val cm=c.getSystemService(ConnectivityManager::class.java)
        @Suppress("DEPRECATION")
        return cm.allNetworks.firstNotNullOfOrNull { n ->
            if(cm.getNetworkCapabilities(n)?.hasTransport(NetworkCapabilities.TRANSPORT_WIFI)!=true) null
            else cm.getLinkProperties(n)?.linkAddresses?.firstOrNull { it.address is Inet4Address && it.address.isSiteLocalAddress }?.address?.hostAddress
        }.orEmpty()
    }
    fun fingerprint(cert:X509Certificate):String =
        MessageDigest.getInstance("SHA-256").digest(cert.encoded).joinToString(""){"%02X".format(it)}
    fun readBeacon(bytes:ByteArray,address:InetAddress):Host? {
        if(address !is Inet4Address || !address.isSiteLocalAddress) return null
        val m=Regex("CozyTing/1 ([A-F0-9]{64})").matchEntire(String(bytes,Charsets.US_ASCII))?:return null
        return Host(address.hostAddress!!,m.groupValues[1])
    }
    fun connect(c:Context,host:Host):SSLSocket {
        val ip=InetAddress.getByName(host.address)
        require(ip is Inet4Address && ip.isSiteLocalAddress && host.address==ip.hostAddress)
        val local=wifiIp(c)
        require(local.isNotBlank())
        val trust=object:X509TrustManager{
            override fun getAcceptedIssuers():Array<X509Certificate> = emptyArray()
            override fun checkClientTrusted(chain:Array<X509Certificate>,authType:String) { throw CertificateException() }
            override fun checkServerTrusted(chain:Array<X509Certificate>,authType:String) {
                val cert=chain.firstOrNull()?:throw CertificateException()
                cert.checkValidity()
                if(fingerprint(cert)!=host.fingerprint)throw CertificateException("Unrecognized computer")
            }
        }
        val tls=SSLContext.getInstance("TLS").apply{init(null,arrayOf(trust),null)}
        val s=tls.socketFactory.createSocket() as SSLSocket
        try {
            s.enabledProtocols=s.supportedProtocols.filter {it=="TLSv1.3"||it=="TLSv1.2"}.toTypedArray()
            s.bind(InetSocketAddress(InetAddress.getByName(local),0))
            s.tcpNoDelay=true
            s.soTimeout=6500
            s.connect(InetSocketAddress(ip,PORT),3000)
            s.startHandshake()
            if(fingerprint(s.session.peerCertificates[0] as X509Certificate)!=host.fingerprint) throw CertificateException()
            return s
        } catch(e:Exception){s.close();throw e}
    }
    fun read(input:DataInputStream):JSONObject{
        val n=input.readInt()
        if(n !in 1..65536)throw IOException("Invalid control packet")
        return JSONObject(String(ByteArray(n).also{ input.readFully(it) },Charsets.UTF_8))
    }
    fun write(out:DataOutputStream,body:ByteArray,audio:Boolean=false){
        require(if(audio) body.size in 4..16384 && body.size%4==0 else body.size in 1..65536)
        out.writeInt(if(audio) -body.size else body.size)
        out.write(body);out.flush()
    }
    private fun key():SecretKey {
        val store=KeyStore.getInstance("AndroidKeyStore").apply{load(null)}
        (store.getKey(KEY,null) as? SecretKey)?.let{return it}
        return KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES,"AndroidKeyStore").apply{
            init(KeyGenParameterSpec.Builder(KEY,KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build())
        }.generateKey()
    }
    fun protect(secret:String):String {
        val cipher=Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.ENCRYPT_MODE,key())
        return Base64.encodeToString(cipher.iv+cipher.doFinal(secret.toByteArray()),Base64.NO_WRAP)
    }
    fun recover(blob:String):String {
        val data=Base64.decode(blob,Base64.NO_WRAP)
        val cipher=Cipher.getInstance("AES/GCM/NoPadding")
        cipher.init(Cipher.DECRYPT_MODE,key(),GCMParameterSpec(128,data,0,12))
        return String(cipher.doFinal(data,12,data.size-12),Charsets.UTF_8)
    }
    fun erase(){runCatching{KeyStore.getInstance("AndroidKeyStore").apply{load(null)}.deleteEntry(KEY)}}
}

internal class TransmitQueue {
    data class Packet(val bytes:ByteArray,val pcm:Boolean=false,val time:Long=System.nanoTime())
    private val controls=ArrayBlockingQueue<Packet>(32)
    private val frames=ArrayBlockingQueue<Packet>(7)
    fun control(j:JSONObject)=controls.offer(Packet(j.toString().toByteArray()))
    fun push(buffer:ByteArray,n:Int){
        if(n !in 4..minOf(buffer.size,16384) || n%4!=0)return
        val p=Packet(buffer.copyOf(n),true)
        if(!frames.offer(p)){frames.poll();frames.offer(p)}
    }
    fun clearAudio()=frames.clear()
    fun next():Packet?{
        controls.poll()?.let{return it}
        val p=frames.poll(15,TimeUnit.MILLISECONDS)?:return null
        return p.takeIf{System.nanoTime()-it.time<210_000_000}
    }
}
