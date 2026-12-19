package com.fdaacars.mobile.data

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import org.json.JSONObject

class ProxyException(message: String) : Exception(message)

/**
 * Cliente REST + WebSocket del contrato v1. El cliente OkHttp que recibe ya lleva el SSL fijado a
 * la huella del QR; aquí no se abre ninguna conexión sin ese cliente.
 */
object ProxyApi {
    private val JSON = "application/json; charset=utf-8".toMediaType()

    suspend fun pair(
        client: OkHttpClient,
        baseUrl: String,
        pairingToken: String,
        deviceName: String
    ): PairResult = withContext(Dispatchers.IO) {
        val body = JSONObject()
            .put("pairing_token", pairingToken)
            .put("device_name", deviceName)
            .toString()
            .toRequestBody(JSON)
        val request = Request.Builder()
            .url(baseUrl.trimEnd('/') + "/api/v1/pair")
            .header("Accept", "application/json")
            .post(body)
            .build()
        val json = execute(client, request)
        val token = json.optStringOrNull("device_token")
            ?: throw ProxyException("El PC no devolvió device_token.")
        val deviceId = json.optStringOrNull("device_id")
            ?: throw ProxyException("El PC no devolvió device_id.")
        PairResult(
            deviceToken = token,
            deviceId = deviceId,
            server = parseServerInfo(json.optJSONObject("server"))
        )
    }

    suspend fun getStatus(client: OkHttpClient, session: PairedSession): StatusSnapshot =
        withContext(Dispatchers.IO) {
            val json = getJson(client, session, "/api/v1/status")
            val data = json.optJSONObject("data")
                ?: throw ProxyException("status no trae data.")
            StatusSnapshot(
                utc = json.optStringOrNull("utc"),
                sessionId = json.optStringOrNull("session_id"),
                data = parseStatus(data)
            )
        }

    suspend fun getTelemetry(client: OkHttpClient, session: PairedSession): TelemetrySnapshot =
        withContext(Dispatchers.IO) {
            val json = getJson(client, session, "/api/v1/telemetry")
            TelemetrySnapshot(
                seq = json.optLongOrNull("seq"),
                utc = json.optStringOrNull("utc"),
                data = json.optJSONObject("data")?.let(::parseTelemetry)
            )
        }

    suspend fun getFlight(client: OkHttpClient, session: PairedSession): FlightSnapshot =
        withContext(Dispatchers.IO) {
            val json = getJson(client, session, "/api/v1/flight")
            val data = json.optJSONObject("data")
                ?: throw ProxyException("flight no trae data.")
            FlightSnapshot(utc = json.optStringOrNull("utc"), data = parseFlight(data))
        }

    fun openStream(
        client: OkHttpClient,
        session: PairedSession,
        listener: WebSocketListener
    ): WebSocket {
        val streamUrl = session.baseUrl.trimEnd('/')
            .replaceFirst("https://", "wss://")
            .replaceFirst("http://", "ws://") + "/api/v1/stream"
        val request = Request.Builder()
            .url(streamUrl)
            .header("Authorization", "Bearer ${session.deviceToken}")
            .build()
        return client.newWebSocket(request, listener)
    }

    private suspend fun getJson(
        client: OkHttpClient,
        session: PairedSession,
        path: String
    ): JSONObject {
        val request = Request.Builder()
            .url(session.baseUrl.trimEnd('/') + path)
            .header("Authorization", "Bearer ${session.deviceToken}")
            .header("Accept", "application/json")
            .get()
            .build()
        return execute(client, request)
    }

    private fun execute(client: OkHttpClient, request: Request): JSONObject {
        val response: Response = client.newCall(request).execute()
        response.use {
            val text = it.body?.string().orEmpty()
            if (!it.isSuccessful) {
                val message = try {
                    JSONObject(text).optJSONObject("error")
                        ?.optStringOrNull("message")
                        ?: "HTTP ${it.code}"
                } catch (_: Exception) {
                    "HTTP ${it.code}"
                }
                throw ProxyException(message)
            }
            if (text.isBlank()) throw ProxyException("El PC devolvió una respuesta vacía.")
            return try {
                JSONObject(text)
            } catch (e: Exception) {
                throw ProxyException("Respuesta JSON inválida del PC.")
            }
        }
    }
}
