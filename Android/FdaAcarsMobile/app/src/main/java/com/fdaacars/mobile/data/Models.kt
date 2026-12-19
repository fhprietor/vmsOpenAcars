package com.fdaacars.mobile.data

import org.json.JSONObject
import java.net.URI
import java.time.Instant
import java.util.Locale

/**
 * Modelos del contrato v1 (`Docs/PROXY-MOVIL.md`). El móvil no conoce FSUIPC ni los tipos de la
 * app de escritorio: solo estos DTO y el JSON de la API.
 */

data class PairingPayload(
    val url: String,
    val fingerprintSha256: String,
    val pairingToken: String,
    val expiresUtc: String,
    val expiresAt: Instant
)

data class ServerInfo(
    val name: String?,
    val version: String?,
    val schema: Int,
    val sessionId: String?
)

data class PairResult(
    val deviceToken: String,
    val deviceId: String,
    val server: ServerInfo
)

/**
 * Lo que se guarda cifrado con Android Keystore. No incluye `pairing_token`: ese token es de un
 * solo uso y no debe sobrevivir al canje.
 */
data class PairedSession(
    val baseUrl: String,
    val fingerprintSha256: String,
    val deviceToken: String,
    val deviceId: String,
    val deviceName: String,
    val serverName: String?,
    val serverVersion: String?,
    val schema: Int,
    val sessionId: String?
) {
    fun toJson(): JSONObject = JSONObject()
        .put("base_url", baseUrl)
        .put("fingerprint_sha256", fingerprintSha256)
        .put("device_token", deviceToken)
        .put("device_id", deviceId)
        .put("device_name", deviceName)
        .put("server_name", serverName ?: JSONObject.NULL)
        .put("server_version", serverVersion ?: JSONObject.NULL)
        .put("schema", schema)
        .put("session_id", sessionId ?: JSONObject.NULL)

    companion object {
        fun fromJson(json: JSONObject): PairedSession = PairedSession(
            baseUrl = json.getString("base_url"),
            fingerprintSha256 = json.getString("fingerprint_sha256"),
            deviceToken = json.getString("device_token"),
            deviceId = json.getString("device_id"),
            deviceName = json.optStringOrNull("device_name") ?: "Android",
            serverName = json.optStringOrNull("server_name"),
            serverVersion = json.optStringOrNull("server_version"),
            schema = json.optInt("schema", 1),
            sessionId = json.optStringOrNull("session_id")
        )
    }
}

data class StatusData(
    val app: String?,
    val version: String?,
    val simulator: String?,
    val connected: Boolean?,
    val flightActive: Boolean?,
    val pirepId: String?,
    val phase: String?,
    val flightStartedUtc: String?,
    val lastTelemetryUtc: String?
)

data class StatusSnapshot(
    val utc: String?,
    val sessionId: String?,
    val data: StatusData
)

data class TelemetryData(
    val lat: Double?,
    val lon: Double?,
    val altitudeMslFt: Double?,
    val altitudeAglFt: Double?,
    val radioAltitudeFt: Double?,
    val verticalSpeedFpm: Double?,
    val groundSpeedKt: Double?,
    val iasKt: Double?,
    val headingTrueDeg: Double?,
    val headingMagDeg: Double?,
    val pitchDeg: Double?,
    val bankDeg: Double?,
    val gForce: Double?,
    val onGround: Boolean?,
    val phase: String?,
    val flapsPct: Double?,
    val flapsIndex: Int?,
    val flapsLabel: String?,
    val gearDown: Boolean?,
    val spoilersDeployed: Boolean?,
    val fuelLbs: Double?,
    val qnhHpa: Double?,
    val stdPressureApplied: Boolean?,
    val autopilotEngaged: Boolean?,
    val transponder: Int?
)

data class TelemetrySnapshot(
    val seq: Long?,
    val utc: String?,
    val data: TelemetryData?
)

data class FlightData(
    val active: Boolean,
    val pirepId: String?,
    val flightNumber: String?,
    val pilotName: String?,
    val aircraftTitle: String?,
    val registration: String?,
    val aircraftIcao: String?,
    val origin: String?,
    val destination: String?,
    val alternate: String?,
    val route: String?,
    val cruiseAltitudeFt: Int?,
    val distanceNm: Double?,
    val originRunway: String?,
    val destinationRunway: String?,
    val sid: String?,
    val star: String?,
    val vrefKt: Int?
)

data class FlightSnapshot(
    val utc: String?,
    val data: FlightData
)

internal fun JSONObject.optStringOrNull(name: String): String? {
    if (!has(name) || isNull(name)) return null
    val value = optString(name, "")
    return value.ifEmpty { null }
}

internal fun JSONObject.optDoubleOrNull(name: String): Double? {
    if (!has(name) || isNull(name)) return null
    val value = optDouble(name, Double.NaN)
    return if (value.isNaN()) null else value
}

internal fun JSONObject.optIntOrNull(name: String): Int? {
    if (!has(name) || isNull(name)) return null
    if (opt(name) is Number) return optInt(name)
    return optString(name, "").toIntOrNull()
}

internal fun JSONObject.optLongOrNull(name: String): Long? {
    if (!has(name) || isNull(name)) return null
    if (opt(name) is Number) return optLong(name)
    return optString(name, "").toLongOrNull()
}

internal fun JSONObject.optBooleanOrNull(name: String): Boolean? {
    if (!has(name) || isNull(name)) return null
    return optBoolean(name)
}

fun normalizeFingerprint(fingerprint: String): String {
    val normalized = fingerprint.replace(":", "").replace(" ", "").uppercase(Locale.US)
    require(normalized.length == 64 && normalized.all { it in '0'..'9' || it in 'A'..'F' }) {
        "La huella TLS del QR no es un SHA-256 válido."
    }
    return normalized
}

fun formatFingerprint(normalized: String): String =
    normalized.chunked(2).joinToString(":")

/**
 * Parsea y valida el JSON que lleva el QR. Se comprueba la versión, que la URL sea HTTPS y que la
 * huella sea un SHA-256; la caducidad se deja al servidor salvo que ya haya pasado con holgura,
 * porque el reloj del móvil y el del PC pueden no coincidir.
 */
fun parsePairingPayload(raw: String): PairingPayload {
    val json = JSONObject(raw)
    val version = json.optInt("v", -1)
    require(version == 1) { "El QR no es de la versión 1 (v=$version)." }

    val url = json.optString("url", "").trim().trimEnd('/')
    require(url.isNotEmpty()) { "El QR no trae la URL del proxy." }
    val uri = try { URI(url) } catch (e: Exception) { null }
    require(uri != null && uri.scheme.equals("https", ignoreCase = true) && !uri.host.isNullOrBlank()) {
        "La URL del QR no es HTTPS o no es válida."
    }

    val token = json.optString("pairing_token", "").trim()
    require(token.isNotEmpty()) { "El QR no trae pairing_token." }

    val fingerprint = normalizeFingerprint(json.optString("fingerprint_sha256", ""))
    val expiresUtc = json.optString("expires_utc", "").trim()
    require(expiresUtc.isNotEmpty()) { "El QR no trae expires_utc." }
    val expiresAt = Instant.parse(expiresUtc)
    require(!expiresAt.isBefore(Instant.now().minusSeconds(60))) {
        "El QR ha caducado. Pulsa «Nuevo QR» en el PC y vuelve a escanearlo."
    }

    return PairingPayload(
        url = url,
        fingerprintSha256 = fingerprint,
        pairingToken = token,
        expiresUtc = expiresUtc,
        expiresAt = expiresAt
    )
}

fun parseServerInfo(json: JSONObject?): ServerInfo = ServerInfo(
    name = json?.optStringOrNull("name"),
    version = json?.optStringOrNull("version"),
    schema = json?.optInt("schema", 1) ?: 1,
    sessionId = json?.optStringOrNull("session_id")
)

fun parseStatus(json: JSONObject): StatusData = StatusData(
    app = json.optStringOrNull("app"),
    version = json.optStringOrNull("version"),
    simulator = json.optStringOrNull("simulator"),
    connected = json.optBooleanOrNull("connected"),
    flightActive = json.optBooleanOrNull("flight_active"),
    pirepId = json.optStringOrNull("pirep_id"),
    phase = json.optStringOrNull("phase"),
    flightStartedUtc = json.optStringOrNull("flight_started_utc"),
    lastTelemetryUtc = json.optStringOrNull("last_telemetry_utc")
)

fun parseTelemetry(json: JSONObject): TelemetryData = TelemetryData(
    lat = json.optDoubleOrNull("lat"),
    lon = json.optDoubleOrNull("lon"),
    altitudeMslFt = json.optDoubleOrNull("altitude_msl_ft"),
    altitudeAglFt = json.optDoubleOrNull("altitude_agl_ft"),
    radioAltitudeFt = json.optDoubleOrNull("radio_altitude_ft"),
    verticalSpeedFpm = json.optDoubleOrNull("vertical_speed_fpm"),
    groundSpeedKt = json.optDoubleOrNull("ground_speed_kt"),
    iasKt = json.optDoubleOrNull("ias_kt"),
    headingTrueDeg = json.optDoubleOrNull("heading_true_deg"),
    headingMagDeg = json.optDoubleOrNull("heading_mag_deg"),
    pitchDeg = json.optDoubleOrNull("pitch_deg"),
    bankDeg = json.optDoubleOrNull("bank_deg"),
    gForce = json.optDoubleOrNull("g_force"),
    onGround = json.optBooleanOrNull("on_ground"),
    phase = json.optStringOrNull("phase"),
    flapsPct = json.optDoubleOrNull("flaps_pct"),
    flapsIndex = json.optIntOrNull("flaps_index"),
    flapsLabel = json.optStringOrNull("flaps_label"),
    gearDown = json.optBooleanOrNull("gear_down"),
    spoilersDeployed = json.optBooleanOrNull("spoilers_deployed"),
    fuelLbs = json.optDoubleOrNull("fuel_lbs"),
    qnhHpa = json.optDoubleOrNull("qnh_hpa"),
    stdPressureApplied = json.optBooleanOrNull("std_pressure_applied"),
    autopilotEngaged = json.optBooleanOrNull("autopilot_engaged"),
    transponder = json.optIntOrNull("transponder")
)

fun parseFlight(json: JSONObject): FlightData {
    val plan = json.optJSONObject("plan")
    val pilot = json.optJSONObject("pilot")
    val aircraft = json.optJSONObject("aircraft")
    return FlightData(
        active = json.optBoolean("active", false),
        pirepId = json.optStringOrNull("pirep_id"),
        flightNumber = json.optStringOrNull("flight_number"),
        pilotName = pilot?.optStringOrNull("name"),
        aircraftTitle = aircraft?.optStringOrNull("title"),
        registration = aircraft?.optStringOrNull("registration"),
        aircraftIcao = aircraft?.optStringOrNull("icao"),
        origin = plan?.optStringOrNull("origin"),
        destination = plan?.optStringOrNull("destination"),
        alternate = plan?.optStringOrNull("alternate"),
        route = plan?.optStringOrNull("route"),
        cruiseAltitudeFt = plan?.optIntOrNull("cruise_altitude_ft"),
        distanceNm = plan?.optDoubleOrNull("distance_nm"),
        originRunway = plan?.optStringOrNull("origin_runway"),
        destinationRunway = plan?.optStringOrNull("destination_runway"),
        sid = plan?.optStringOrNull("sid"),
        star = plan?.optStringOrNull("star"),
        vrefKt = plan?.optIntOrNull("vref_kt")
    )
}
