package com.fdaacars.mobile.ui

import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.systemBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment

import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.lifecycle.viewmodel.compose.viewModel
import com.fdaacars.mobile.LinkState
import com.fdaacars.mobile.MobileViewModel
import com.fdaacars.mobile.AppUiState
import com.fdaacars.mobile.data.FlightData
import com.fdaacars.mobile.data.StatusData
import com.fdaacars.mobile.data.TelemetryData
import com.journeyapps.barcodescanner.ScanContract
import com.journeyapps.barcodescanner.ScanOptions
import java.util.Locale

@Composable
fun MobileApp(viewModel: MobileViewModel = viewModel()) {
    val state by viewModel.ui.collectAsState()
    val scanLauncher = rememberLauncherForActivityResult(contract = ScanContract()) { result ->
        result.contents?.let { viewModel.onQrScanned(it) }
    }

    if (state.session == null) {
        PairingScreen(
            state = state,
            onScan = {
                scanLauncher.launch(ScanOptions())
            },
            onManualJson = { viewModel.onQrScanned(it) }
        )
    } else {
        Dashboard(
            state = state,
            onRefresh = { viewModel.refreshNow() },
            onForget = { viewModel.forgetDevice() }
        )
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun PairingScreen(
    state: AppUiState,
    onScan: () -> Unit,
    onManualJson: (String) -> Unit
) {
    var manualJson by remember { mutableStateOf("") }

    Column(
        modifier = Modifier
            .fillMaxSize()
            // targetSdk 36 fuerza edge-to-edge en Android 15+: sin este inset el título queda
            // debajo de la barra de estado y del reloj.
            .systemBarsPadding()
            .verticalScroll(rememberScrollState())
            .padding(20.dp),
        verticalArrangement = Arrangement.spacedBy(14.dp)
    ) {
        Text(
            text = "FDA-ACARS Mobile",
            style = MaterialTheme.typography.headlineSmall,
            fontWeight = FontWeight.Bold
        )
        Text(
            text = "Conecta el móvil al ACARS del PC en la misma red local. Es de solo lectura.",
            style = MaterialTheme.typography.bodyMedium,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )

        Card(modifier = Modifier.fillMaxWidth()) {
            Column(
                modifier = Modifier.padding(16.dp),
                verticalArrangement = Arrangement.spacedBy(10.dp)
            ) {
                Text("1. En el PC", style = MaterialTheme.typography.titleMedium)
                Text(
                    "Abre Ajustes → Proxy móvil → Ver QR. Si el QR tiene más de 5 minutos, " +
                        "pulsa «Nuevo QR» antes de escanearlo.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
                Spacer(modifier = Modifier.height(2.dp))
                Button(
                    onClick = onScan,
                    enabled = !state.busy,
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Text("Escanear QR")
                }
            }
        }

        Card(modifier = Modifier.fillMaxWidth()) {
            Column(
                modifier = Modifier.padding(16.dp),
                verticalArrangement = Arrangement.spacedBy(10.dp)
            ) {
                Text("O pega el JSON del QR", style = MaterialTheme.typography.titleMedium)
                Text(
                    "Útil en emulador o si la cámara no está disponible.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
                OutlinedTextField(
                    value = manualJson,
                    onValueChange = { manualJson = it },
                    modifier = Modifier
                        .fillMaxWidth()
                        .heightIn(min = 96.dp),
                    label = { Text("{\"v\":1,\"url\":…}") },
                    singleLine = false
                )
                Button(
                    onClick = { onManualJson(manualJson) },
                    enabled = !state.busy && manualJson.isNotBlank(),
                    modifier = Modifier.fillMaxWidth()
                ) {
                    Text("Emparejar con JSON")
                }
            }
        }

        if (state.busy) {
            CircularProgressIndicator(modifier = Modifier.align(Alignment.CenterHorizontally))
        }
        state.message?.let {
            Surface(
                color = MaterialTheme.colorScheme.error.copy(alpha = 0.15f),
                shape = RoundedCornerShape(8.dp),
                modifier = Modifier.fillMaxWidth()
            ) {
                Text(
                    text = it,
                    color = MaterialTheme.colorScheme.error,
                    modifier = Modifier.padding(12.dp),
                    style = MaterialTheme.typography.bodyMedium
                )
            }
        }
        Text(
            text = "El QR no es una URL web: solo esta app lo entiende. El token caduca a los 5 " +
                "minutos y se gasta al emparejar.",
            style = MaterialTheme.typography.bodySmall,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )
    }
}

@Composable
private fun Dashboard(
    state: AppUiState,
    onRefresh: () -> Unit,
    onForget: () -> Unit
) {
    Column(
        modifier = Modifier
            .fillMaxSize()
            .systemBarsPadding()
            .verticalScroll(rememberScrollState())
            .padding(16.dp),
        verticalArrangement = Arrangement.spacedBy(12.dp)
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically
        ) {
            Column(modifier = Modifier.weight(1f)) {
                Text(
                    text = "FDA-ACARS Mobile",
                    style = MaterialTheme.typography.titleLarge,
                    fontWeight = FontWeight.Bold
                )
                Text(
                    text = state.session?.baseUrl ?: "",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
            TextButton(onClick = onForget) { Text("Olvidar") }
        }

        LinkBanner(state)

        state.message?.let {
            Text(
                text = it,
                style = MaterialTheme.typography.bodyMedium,
                color = MaterialTheme.colorScheme.primary
            )
        }

        FlightCard(state.flight, state.status)

        TelemetryCard(state.telemetry, state.lastTelemetryUtc)

        StatusCard(state.status, state.sessionId, state.latestSeq)

        EventsCard(state.events)

        Button(
            onClick = onRefresh,
            enabled = !state.busy,
            modifier = Modifier.fillMaxWidth()
        ) {
            Text(if (state.busy) "Actualizando…" else "Actualizar ahora")
        }
        Text(
            text = "Solo lectura. El PC debe tener FDA-ACARS abierto y el proxy móvil encendido.",
            style = MaterialTheme.typography.bodySmall,
            color = MaterialTheme.colorScheme.onSurfaceVariant
        )
    }
}

@Composable
private fun LinkBanner(state: AppUiState) {
    val (label, color) = when (state.link) {
        LinkState.Connected -> "Conectado al proxy" to Color(0xFF66BB6A)
        LinkState.Connecting -> "Conectando…" to Color(0xFF42A5F5)
        LinkState.Reconnecting -> "Reconectando…" to Color(0xFFFFA726)
        LinkState.Disconnected -> "Sin conexión" to Color(0xFFEF5350)
    }
    Surface(
        color = color.copy(alpha = 0.16f),
        shape = RoundedCornerShape(10.dp),
        modifier = Modifier.fillMaxWidth()
    ) {
        Column(modifier = Modifier.padding(12.dp)) {
            Text(label, color = color, fontWeight = FontWeight.Bold)
            if (state.link != LinkState.Connected) {
                Text(
                    "Datos desactualizados: la última lectura puede no ser la actual.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
            if (state.status?.connected == false) {
                Text(
                    "El ACARS no está conectado al simulador.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
        }
    }
}

@Composable
private fun FlightCard(flight: FlightData?, status: StatusData?) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(
            modifier = Modifier.padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(6.dp)
        ) {
            Text("Vuelo", style = MaterialTheme.typography.titleMedium)
            if (flight == null) {
                Text("Sin datos de vuelo todavía.", style = MaterialTheme.typography.bodySmall)
            } else if (!flight.active) {
                Text("Sin vuelo activo.", style = MaterialTheme.typography.bodySmall)
                status?.phase?.let { Text("Fase: $it", style = MaterialTheme.typography.bodySmall) }
            } else {
                Text(
                    text = "${flight.flightNumber ?: "—"} · ${flight.origin ?: "—"} → " +
                        "${flight.destination ?: "—"}",
                    style = MaterialTheme.typography.titleLarge,
                    fontWeight = FontWeight.Bold
                )
                if (!flight.aircraftTitle.isNullOrBlank() || !flight.registration.isNullOrBlank()) {
                    Text(
                        "Avión: ${listOfNotNull(flight.aircraftTitle, flight.aircraftIcao, flight.registration).joinToString(" · ")}",
                        style = MaterialTheme.typography.bodySmall
                    )
                }
                if (!flight.route.isNullOrBlank()) {
                    Text(
                        "Ruta: ${flight.route}",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant
                    )
                }
                if (!flight.pilotName.isNullOrBlank()) {
                    Text("Piloto: ${flight.pilotName}", style = MaterialTheme.typography.bodySmall)
                }
                status?.phase?.let {
                    Text("Fase: $it", style = MaterialTheme.typography.bodySmall)
                }
            }
        }
    }
}

@Composable
private fun TelemetryCard(telemetry: TelemetryData?, lastTelemetryUtc: String?) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(
            modifier = Modifier.padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Text("Telemetría", style = MaterialTheme.typography.titleMedium)
                Text(
                    text = if (lastTelemetryUtc == null) "sin datos" else "UTC $lastTelemetryUtc",
                    style = MaterialTheme.typography.labelSmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
            if (telemetry == null) {
                Text(
                    "El ACARS aún no ha enviado una instantánea. Mientras el simulador esté " +
                        "desconectado, no se inventan valores.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            } else {
                StatGrid(
                    listOf(
                        "Alt MSL" to altitude(telemetry.altitudeMslFt),
                        "Alt AGL" to altitude(telemetry.altitudeAglFt),
                        "Radio alt" to altitude(telemetry.radioAltitudeFt),
                        "VS" to number(telemetry.verticalSpeedFpm, 0, " fpm"),
                        "GS" to number(telemetry.groundSpeedKt, 0, " kt"),
                        "IAS" to number(telemetry.iasKt, 0, " kt"),
                        "Rumbo" to number(telemetry.headingTrueDeg, 0, "°"),
                        "Pitch" to number(telemetry.pitchDeg, 1, "°"),
                        "Bank" to number(telemetry.bankDeg, 1, "°"),
                        "G" to number(telemetry.gForce, 2, " g"),
                        "Flaps" to (telemetry.flapsLabel ?: number(telemetry.flapsPct, 0, " %")),
                        "Tren" to bool(telemetry.gearDown, "abajo", "arriba"),
                        "Spoilers" to bool(telemetry.spoilersDeployed, "desplegados", "recogidos"),
                        "Autopiloto" to bool(telemetry.autopilotEngaged, "on", "off"),
                        "Combustible" to number(telemetry.fuelLbs, 0, " lb"),
                        "QNH" to number(telemetry.qnhHpa, 0, " hPa"),
                        "Transpondedor" to (telemetry.transponder?.toString() ?: "—"),
                        "En tierra" to bool(telemetry.onGround, "sí", "no"),
                        "Lat" to number(telemetry.lat, 5, ""),
                        "Lon" to number(telemetry.lon, 5, "")
                    )
                )
            }
        }
    }
}

@Composable
private fun StatusCard(status: StatusData?, sessionId: String?, latestSeq: Long?) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(
            modifier = Modifier.padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(6.dp)
        ) {
            Text("Estado del PC", style = MaterialTheme.typography.titleMedium)
            if (status == null) {
                Text("Sin estado todavía.", style = MaterialTheme.typography.bodySmall)
            } else {
                Text(
                    "${status.app ?: "FDA-ACARS"} ${status.version ?: ""} · " +
                        "simulador: ${status.simulator ?: "—"}",
                    style = MaterialTheme.typography.bodySmall
                )
                Text(
                    "Simulador conectado: ${bool(status.connected, "sí", "no")} · " +
                        "vuelo activo: ${bool(status.flightActive, "sí", "no")}",
                    style = MaterialTheme.typography.bodySmall
                )
                Text(
                    "Fase: ${status.phase ?: "—"} · PIREP: ${status.pirepId ?: "—"}",
                    style = MaterialTheme.typography.bodySmall
                )
                Text(
                    "Última telemetría: ${status.lastTelemetryUtc ?: "—"}",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
            if (!sessionId.isNullOrBlank() || latestSeq != null) {
                Text(
                    "Sesión: ${sessionId ?: "—"} · seq: ${latestSeq ?: "—"}",
                    style = MaterialTheme.typography.labelSmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            }
        }
    }
}

@Composable
private fun EventsCard(events: List<String>) {
    Card(modifier = Modifier.fillMaxWidth()) {
        Column(
            modifier = Modifier.padding(16.dp),
            verticalArrangement = Arrangement.spacedBy(4.dp)
        ) {
            Text("Eventos recientes", style = MaterialTheme.typography.titleMedium)
            if (events.isEmpty()) {
                Text(
                    "Sin eventos. La app pide estado y telemetría al conectar y luego escucha el stream.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant
                )
            } else {
                events.take(12).forEach {
                    Text(it, style = MaterialTheme.typography.bodySmall)
                }
            }
        }
    }
}

@Composable
private fun StatGrid(items: List<Pair<String, String>>) {
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        items.chunked(2).forEach { row ->
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(8.dp)
            ) {
                row.forEach { (label, value) ->
                    StatTile(label, value, Modifier.weight(1f))
                }
                if (row.size == 1) Spacer(modifier = Modifier.weight(1f))
            }
        }
    }
}

@Composable
private fun StatTile(label: String, value: String, modifier: Modifier = Modifier) {
    Surface(
        color = MaterialTheme.colorScheme.surfaceVariant,
        shape = RoundedCornerShape(8.dp),
        modifier = modifier
    ) {
        Column(modifier = Modifier.padding(10.dp)) {
            Text(
                text = label,
                style = MaterialTheme.typography.labelSmall,
                color = MaterialTheme.colorScheme.onSurfaceVariant
            )
            Text(
                text = value,
                style = MaterialTheme.typography.titleMedium,
                fontWeight = FontWeight.SemiBold
            )
        }
    }
}

private fun number(value: Double?, decimals: Int, suffix: String): String =
    if (value == null) "—"
    else String.format(Locale.US, "%.${decimals}f%s", value, suffix)

private fun altitude(value: Double?): String =
    if (value == null) "—" else String.format(Locale.US, "%,.0f ft", value)

private fun bool(value: Boolean?, yes: String, no: String): String = when (value) {
    true -> yes
    false -> no
    null -> "—"
}
