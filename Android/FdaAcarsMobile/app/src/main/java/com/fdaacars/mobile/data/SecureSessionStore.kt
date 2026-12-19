package com.fdaacars.mobile.data

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import org.json.JSONObject
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/**
 * Guarda la sesión emparejada cifrada con AES-GCM. La clave vive en Android Keystore y no sale de
 * él: el archivo de preferencias solo contiene el IV y el texto cifrado. Así `device_token` no
 * queda en claro en el disco del teléfono.
 */
class SecureSessionStore(context: Context) {
    private val prefs = context.applicationContext
        .getSharedPreferences("fda_acars_mobile", Context.MODE_PRIVATE)

    fun load(): PairedSession? {
        val encoded = prefs.getString(KEY_SESSION, null) ?: return null
        return try {
            val blob = Base64.decode(encoded, Base64.NO_WRAP)
            require(blob.size > 2)
            val ivLength = blob[0].toInt() and 0xFF
            require(ivLength > 0 && 1 + ivLength < blob.size)
            val iv = blob.copyOfRange(1, 1 + ivLength)
            val ciphertext = blob.copyOfRange(1 + ivLength, blob.size)

            val cipher = Cipher.getInstance(TRANSFORMATION)
            cipher.init(Cipher.DECRYPT_MODE, getOrCreateKey(), GCMParameterSpec(128, iv))
            val json = JSONObject(String(cipher.doFinal(ciphertext), Charsets.UTF_8))
            PairedSession.fromJson(json)
        } catch (e: Exception) {
            // Si la clave se invalidó o el archivo está corrupto, es mejor pedir un QR nuevo que
            // arrancar con una sesión a medias.
            forget()
            null
        }
    }

    fun save(session: PairedSession) {
        val cipher = Cipher.getInstance(TRANSFORMATION)
        cipher.init(Cipher.ENCRYPT_MODE, getOrCreateKey())
        val iv = cipher.iv
        val ciphertext = cipher.doFinal(session.toJson().toString().toByteArray(Charsets.UTF_8))
        require(iv.size <= 255)
        val blob = ByteArray(1 + iv.size + ciphertext.size)
        blob[0] = iv.size.toByte()
        System.arraycopy(iv, 0, blob, 1, iv.size)
        System.arraycopy(ciphertext, 0, blob, 1 + iv.size, ciphertext.size)
        prefs.edit()
            .putString(KEY_SESSION, Base64.encodeToString(blob, Base64.NO_WRAP))
            .apply()
    }

    fun forget() {
        prefs.edit().remove(KEY_SESSION).apply()
        try {
            val keyStore = KeyStore.getInstance(KEYSTORE)
            keyStore.load(null)
            if (keyStore.containsAlias(KEY_ALIAS)) keyStore.deleteEntry(KEY_ALIAS)
        } catch (_: Exception) {
            // Borrar la preferencia ya invalida la sesión; la clave huérfana no da acceso a nada.
        }
    }

    private fun getOrCreateKey(): SecretKey {
        val keyStore = KeyStore.getInstance(KEYSTORE)
        keyStore.load(null)
        (keyStore.getKey(KEY_ALIAS, null) as? SecretKey)?.let { return it }

        val generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, KEYSTORE)
        val spec = KeyGenParameterSpec.Builder(
            KEY_ALIAS,
            KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT
        )
            .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
            .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
            .setKeySize(256)
            .setRandomizedEncryptionRequired(true)
            .build()
        generator.init(spec)
        return generator.generateKey()
    }

    companion object {
        private const val KEYSTORE = "AndroidKeyStore"
        private const val KEY_ALIAS = "fda_acars_mobile_session_v1"
        private const val KEY_SESSION = "session"
        private const val TRANSFORMATION = "AES/GCM/NoPadding"
    }
}
