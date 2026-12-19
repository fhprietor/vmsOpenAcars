package com.fdaacars.mobile

import android.app.Application
import android.os.Build
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.fdaacars.mobile.data.FlightData
import com.fdaacars.mobile.data.FlightSnapshot
import com.fdaacars.mobile.data.PairedSession
import com.fdaacars.mobile.data.PairingPayload
import com.fdaacars.mobile.data.PinnedTls
import com.fdaacars.mobile.data.ProxyApi
import com.fdaacars.mobile.data.ProxyException
import com.fdaacars.mobile.data.SecureSessionStore
import com.fdaacars.mobile.data.StatusData
import com.fdaacars.mobile.data.StatusSnapshot
import com.fdaacars.mobile.data.TelemetryData
import com.fdaacars.mobile.data.TelemetrySnapshot
import com.fdaacars.mobile.data.optLongOrNull
import com.fdaacars.mobile.data.optStringOrNull
import com.fdaacars.mobile.data.parseFlight
import com.fdaacars.mobile.data.parsePairingPayload
import com.fdaacars.mobile.data.parseStatus
import com.fdaacars.mobile.data.parseTelemetry
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Job
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import okhttp3.OkHttpClient
import okhttp3.Response
import okhttp3.WebSocket
import okhttp3.WebSocketListener
import org.json.JSONObject
import java.net.ConnectException
import java.net.SocketTimeoutException
import java.net.UnknownHostException
import java.security.cert.CertificateException
import java.time.LocalTime
import javax.net.ssl.SSLHandshakeException

enum class LinkState { Disconnected, Connecting, Connected, Reconnecting }

data class AppUiState(
    val session: PairedSession? = null,
    val link: LinkState = LinkState.Disconnected,
    val status: StatusData? = null,
    val telemetry: TelemetryData? = null,
    val flight: FlightData? = null,
    val lastTelemetryUtc: String? = null,
    val lastUpdateUtc: String? = null,
    val sessionId: String? = null,
    val latestSeq: Long? = null,
    val busy: Boolean = false,
    val message: String? = null,
    val events: List<String> = emptyList()
)

class MobileViewModel(application: Application) : AndroidViewModel(application) {
    private val store = SecureSessionStore(application)
    private val _ui = MutableStateFlow(AppUiState())
    val ui: StateFlow<AppUiState> = _ui.asStateFlow()

    private var connectionJob: Job? = null
    private var socket: WebSocket? = null
    private var client: OkHttpClient? = null

    @Volatile
    private var resyncInFlight = false

    init {
        val saved = store.load()
        if (saved != null) {
            _ui.update { it.copy(session = saved, link = LinkState.Connecting) }
            startConnection(saved)
        }
    }

    fun onQrScanned(raw: String) {
        if (_ui.value.busy) return
        val payload: PairingPayload = try {
            parsePairingPayload(raw)
        } catch (e: Exception) {
            _ui.update { it.copy(message = e.message ?: "El QR no es válido.") }
            return
        }
        pairAndStart(payload)
    }

    private fun pairAndStart(payload: PairingPayload) {
        viewModelScope.launch {
            _ui.update { it.copy(busy = true, message = "Emparejando con el PC…") }
            try {
                val pinningClient = PinnedTls.buildClient(payload.fingerprintSha256)
                val deviceName = listOf(Build.MANUFACTURER, Build.MODEL)
                    .filter { !it.isNullOrBlank() }
                    .joinToString(" ")
                    .trim()
                    .ifBlank { "Android" }
                val result = ProxyApi.pair(
                    pinningClient, payload.url, payload.pairingToken, deviceName
                )
                val session = PairedSession(
                    baseUrl = payload.url,
                    fingerprintSha256 = payload.fingerprintSha256,
                    deviceToken = result.deviceToken,
                    deviceId = result.deviceId,
                    deviceName = deviceName,
                    serverName = result.server.name,
                    serverVersion = result.server.version,
                    schema = result.server.schema,
                    sessionId = result.server.sessionId
                )
                store.save(session)
                client = pinningClient
                _ui.update {
                    it.copy(
                        session = session,
                        link = LinkState.Connecting,
                        busy = false,
                        message = null,
                        status = null,
                        telemetry = null,
                        flight = null,
                        lastTelemetryUtc = null,
                        lastUpdateUtc = null,
                        sessionId = result.server.sessionId,
                        latestSeq = null,
                        events = emptyList()
                    )
                }
                startConnection(session)
            } catch (e: Exception) {
                _ui.update {
                    it.copy(
                        busy = false,
                        message = "No se pudo emparejar: ${friendlyError(e)}"
                    )
                }
            }
        }
    }

    fun refreshNow() {
        val session = _ui.value.session ?: return
        val currentClient = client ?: return
        if (_ui.value.busy) return
        viewModelScope.launch {
            _ui.update { it.copy(busy = true) }
            try {
                resync(session, currentClient)
                _ui.update { it.copy(busy = false, message = "Datos actualizados.") }
            } catch (e: Exception) {
                _ui.update {
                    it.copy(busy = false, message = "No se pudo actualizar: ${friendlyError(e)}")
                }
            }
        }
    }

    fun forgetDevice() {
        connectionJob?.cancel()
        connectionJob = null
        socket?.close(1000, "forget")
        socket = null
        client = null
        try {
            store.forget()
        } catch (_: Exception) {
            // La preferencia ya se borra aunque el alias de Keystore falle.
        }
        _ui.value = AppUiState(message = "Dispositivo olvidado. Escanea un QR nuevo para volver.")
    }

    private fun startConnection(session: PairedSession) {
        connectionJob?.cancel()
        socket?.cancel()
        socket = null
        val pinningClient = client ?: try {
            PinnedTls.buildClient(session.fingerprintSha256).also { client = it }
        } catch (e: Exception) {
            _ui.update {
                it.copy(link = LinkState.Disconnected, message = friendlyError(e))
            }
            return
        }
        connectionJob = viewModelScope.launch {
            connectionLoop(session, pinningClient)
        }
    }

    private suspend fun connectionLoop(session: PairedSession, okClient: OkHttpClient) {
        var backoff = 2000L
        var firstAttempt = true
        while (currentCoroutineContext().isActive) {
            if (!firstAttempt) {
                _ui.update { it.copy(link = LinkState.Reconnecting) }
                delay(backoff)
            }
            firstAttempt = false

            try {
                _ui.update { it.copy(link = LinkState.Connecting, message = null) }
                resync(session, okClient)

                val closed = CompletableDeferred<String>()
                val listener = object : WebSocketListener() {
                    override fun onOpen(webSocket: WebSocket, response: Response) {
                        backoff = 2000L
                        socket = webSocket
                        _ui.update { it.copy(link = LinkState.Connected) }
                        addEvent("WebSocket conectado")
                    }

                    override fun onMessage(webSocket: WebSocket, text: String) {
                        handleEvent(text, webSocket)
                    }

                    override fun onClosing(webSocket: WebSocket, code: Int, reason: String) {
                        webSocket.close(1000, null)
                    }

                    override fun onClosed(webSocket: WebSocket, code: Int, reason: String) {
                        closed.complete("cerrado por el servidor ($code)")
                    }

                    override fun onFailure(
                        webSocket: WebSocket,
                        t: Throwable,
                        response: Response?
                    ) {
                        closed.complete(friendlyError(t))
                    }
                }

                val ws = ProxyApi.openStream(okClient, session, listener)
                socket = ws
                val reason = closed.await()
                addEvent("Stream perdido: $reason")
                _ui.update { it.copy(link = LinkState.Reconnecting) }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                addEvent("Conexión: ${friendlyError(e)}")
                _ui.update {
                    it.copy(link = LinkState.Reconnecting, message = friendlyError(e))
                }
            } finally {
                socket = null
            }

            if (!currentCoroutineContext().isActive) break
            backoff = (backoff * 2).coerceAtMost(30_000L)
        }
    }

    private suspend fun resync(session: PairedSession, okClient: OkHttpClient) {
        val status: StatusSnapshot = ProxyApi.getStatus(okClient, session)
        val telemetry: TelemetrySnapshot = ProxyApi.getTelemetry(okClient, session)
        val flight: FlightSnapshot = ProxyApi.getFlight(okClient, session)
        _ui.update { state ->
            val newSeq = listOfNotNull(state.latestSeq, telemetry.seq).maxOrNull()
            val lastTelemetry = telemetry.utc
                ?: status.data.lastTelemetryUtc
                ?: state.lastTelemetryUtc
            state.copy(
                status = status.data,
                telemetry = telemetry.data ?: state.telemetry,
                flight = flight.data,
                lastTelemetryUtc = lastTelemetry,
                lastUpdateUtc = status.utc,
                sessionId = status.sessionId ?: state.sessionId,
                latestSeq = newSeq
            )
        }
    }

    private fun handleEvent(text: String, webSocket: WebSocket) {
        try {
            val json = JSONObject(text)
            val type = json.optString("type", "")
            when (type) {
                "hello" -> {
                    val data = json.optJSONObject("data")
                    val sessionId = json.optStringOrNull("session_id")
                        ?: data?.optStringOrNull("session_id")
                    val latest = json.optLongOrNull("latest_seq")
                        ?: data?.optLongOrNull("latest_seq")
                        ?: 0L
                    _ui.update {
                        it.copy(
                            sessionId = sessionId ?: it.sessionId,
                            latestSeq = listOfNotNull(it.latestSeq, latest).maxOrNull()
                        )
                    }
                    addEvent("hello · sesión ${sessionId ?: "?"} · seq $latest")
                }

                "telemetry" -> {
                    val data = json.optJSONObject("data") ?: return
                    noteSequence(json.optLongOrNull("seq"))
                    val telemetry = parseTelemetry(data)
                    val utc = json.optStringOrNull("utc")
                    _ui.update { state ->
                        state.copy(
                            telemetry = telemetry,
                            lastTelemetryUtc = utc ?: state.lastTelemetryUtc,
                            lastUpdateUtc = utc ?: state.lastUpdateUtc,
                            status = state.status?.copy(
                                lastTelemetryUtc = utc ?: state.status.lastTelemetryUtc
                            )
                        )
                    }
                }

                "status" -> {
                    val data = json.optJSONObject("data") ?: return
                    noteSequence(json.optLongOrNull("seq"))
                    val status = parseStatus(data)
                    val utc = json.optStringOrNull("utc")
                    _ui.update { state ->
                        state.copy(
                            status = status,
                            lastUpdateUtc = utc ?: state.lastUpdateUtc,
                            lastTelemetryUtc = status.lastTelemetryUtc
                                ?: state.lastTelemetryUtc,
                            sessionId = json.optStringOrNull("session_id") ?: state.sessionId
                        )
                    }
                }

                "flight" -> {
                    val data = json.optJSONObject("data") ?: return
                    noteSequence(json.optLongOrNull("seq"))
                    val flight = parseFlight(data)
                    _ui.update { it.copy(flight = flight) }
                }

                "phase" -> {
                    val phase = json.optJSONObject("data")?.optStringOrNull("phase") ?: return
                    noteSequence(json.optLongOrNull("seq"))
                    _ui.update { state ->
                        state.copy(status = state.status?.copy(phase = phase))
                    }
                }

                "ping" -> {
                    // El contrato define `ping` como mensaje de control JSON; el pong de protocolo
                    // WebSocket lo responde OkHttp, pero este pong mantiene el diálogo del proxy.
                    webSocket.send("{\"type\":\"pong\"}")
                }

                "error" -> {
                    val data = json.optJSONObject("data")
                    val message = data?.optStringOrNull("message")
                        ?: json.optStringOrNull("message")
                        ?: "desconocido"
                    addEvent("Error del proxy: $message")
                }
            }
        } catch (e: Exception) {
            addEvent("Evento ilegible: ${e.message ?: e.javaClass.simpleName}")
        }
    }

    /**
     * `seq` es la señal para detectar un hueco. Si el evento saltó más de uno, se pide la
     * telemetría por REST para volver a la última instantánea; no hay historial que reproducir.
     */
    private fun noteSequence(seq: Long?) {
        if (seq == null) return
        val previous = _ui.value.latestSeq
        val gap = previous != null && seq > previous + 1
        _ui.update { state ->
            state.copy(latestSeq = listOfNotNull(state.latestSeq, seq).maxOrNull())
        }
        if (!gap || resyncInFlight) return
        resyncInFlight = true
        addEvent("Hueco de secuencia ($previous → $seq); resincronizando por REST")
        viewModelScope.launch {
            try {
                val currentSession = _ui.value.session
                val currentClient = client
                if (currentSession != null && currentClient != null) {
                    resync(currentSession, currentClient)
                }
            } catch (e: CancellationException) {
                throw e
            } catch (e: Exception) {
                addEvent("No se pudo resincronizar: ${friendlyError(e)}")
            } finally {
                resyncInFlight = false
            }
        }
    }

    private fun addEvent(message: String) {
        val stamp = LocalTime.now().withNano(0).toString()
        _ui.update { state ->
            state.copy(events = (listOf("$stamp  $message") + state.events).take(20))
        }
    }

    private fun friendlyError(error: Throwable): String {
        var current: Throwable? = error
        while (current != null) {
            if (current is CertificateException) {
                return current.message ?: "El certificado del PC no coincide con el QR."
            }
            if (current is SSLHandshakeException) {
                return current.message ?: "No se pudo negociar TLS con el PC."
            }
            current = current.cause
        }
        return when (error) {
            is ProxyException -> error.message ?: "El PC rechazó la petición."
            is ConnectException -> "No se puede conectar al PC. ¿Está en la misma red Wi-Fi y el proxy encendido?"
            is SocketTimeoutException -> "El PC tardó demasiado en responder."
            is UnknownHostException -> "No se encuentra el PC en la red."
            else -> error.message ?: error.javaClass.simpleName
        }
    }

    override fun onCleared() {
        connectionJob?.cancel()
        socket?.cancel()
        super.onCleared()
    }
}
