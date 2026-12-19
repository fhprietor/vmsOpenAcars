package com.fdaacars.mobile.data

import okhttp3.OkHttpClient
import java.security.MessageDigest
import java.security.cert.CertificateException
import java.security.cert.X509Certificate
import java.util.concurrent.TimeUnit
import javax.net.ssl.SSLContext
import javax.net.ssl.X509TrustManager

/**
 * El PC usa un certificado autofirmado por instalación. No se puede validar contra una CA, así que
 * la confianza se fija en la huella SHA-256 que viajó dentro del QR: si el servidor presenta otro
 * certificado, el handshake falla antes de enviar el `device_token`.
 */
object PinnedTls {
    fun buildClient(fingerprintSha256: String): OkHttpClient {
        val expected = normalizeFingerprint(fingerprintSha256)
        val trustManager = PinTrustManager(expected)
        val sslContext = SSLContext.getInstance("TLS")
        sslContext.init(null, arrayOf(trustManager), null)

        return OkHttpClient.Builder()
            .sslSocketFactory(sslContext.socketFactory, trustManager)
            // La huella del certificado exacto ya autentica al servidor. No se exige que el nombre
            // del certificado coincida con la IP: el PC puede cambiar de interfaz y el QR nuevo
            // trae la IP nueva, mientras el certificado persistente conserva su SAN original.
            .hostnameVerifier { _, _ -> true }
            .connectTimeout(6, TimeUnit.SECONDS)
            .readTimeout(20, TimeUnit.SECONDS)
            .writeTimeout(15, TimeUnit.SECONDS)
            .pingInterval(15, TimeUnit.SECONDS)
            .retryOnConnectionFailure(true)
            .build()
    }

    private class PinTrustManager(private val expectedHex: String) : X509TrustManager {
        override fun checkClientTrusted(chain: Array<out X509Certificate>?, authType: String?) = Unit

        override fun checkServerTrusted(chain: Array<out X509Certificate>?, authType: String?) {
            if (chain.isNullOrEmpty()) throw CertificateException("El servidor no presentó certificado.")
            val leaf = chain[0]
            leaf.checkValidity()
            val actual = MessageDigest.getInstance("SHA-256")
                .digest(leaf.encoded)
                .joinToString("") { "%02X".format(it) }
            if (!MessageDigest.isEqual(
                    expectedHex.toByteArray(Charsets.US_ASCII),
                    actual.toByteArray(Charsets.US_ASCII)
                )
            ) {
                throw CertificateException(
                    "La huella TLS del PC no coincide con la del QR. ¿Estás en el PC correcto?"
                )
            }
        }

        override fun getAcceptedIssuers(): Array<X509Certificate> = emptyArray()
    }
}
