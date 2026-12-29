package com.diegovelandia.opencodemovil

import android.content.Context
import android.content.Intent
import android.net.Uri
import android.util.Base64
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.net.HttpURLConnection
import java.net.URL
import java.security.MessageDigest
import java.security.SecureRandom

/**
 * Conexión con la API oficial de Spotify (inicio de sesión OAuth con PKCE, sin guardar ningún secreto en la app).
 * Hace falta un «Client ID» propio (gratis, en developer.spotify.com) y Spotify Premium para controlar la reproducción.
 * Los permisos que se piden: ver y cambiar la reproducción. Nada más.
 */
object Spotify {
    const val REDIRECT = "opencodemovil://spotify"
    private const val SCOPES = "user-modify-playback-state user-read-playback-state user-read-currently-playing"
    private const val PAQUETE = "com.spotify.music"

    var conectado by mutableStateOf(false)
    var mensaje by mutableStateOf<String?>(null)
    var clientId by mutableStateOf("")
        private set

    private fun prefs(ctx: Context) = Prefs.spotify(ctx)   // cifrado con el Keystore de Android (ver Prefs.kt)

    /** Carga lo guardado (se llama al abrir la app). */
    fun iniciar(ctx: Context) {
        val p = prefs(ctx)
        clientId = p.getString("client_id", "") ?: ""
        conectado = !p.getString("refresh", "").isNullOrEmpty()
    }

    fun guardarClientId(ctx: Context, id: String) {
        clientId = id.trim()
        prefs(ctx).edit().putString("client_id", clientId).apply()
    }

    fun desconectar(ctx: Context) {
        prefs(ctx).edit().remove("access").remove("refresh").remove("expira").apply()
        conectado = false
        mensaje = "Spotify desconectado."
    }

    private fun b64(b: ByteArray) = Base64.encodeToString(b, Base64.URL_SAFE or Base64.NO_PADDING or Base64.NO_WRAP)

    /** Abre la página de Spotify para que autorices a Wichi; al volver, [recibir] termina el inicio de sesión. */
    fun conectar(ctx: Context) {
        if (clientId.isBlank()) { mensaje = "Pega primero tu Client ID."; return }
        prefs(ctx).edit().remove("sin_premium").apply()   // se vuelve a comprobar si ya tienes Premium
        val verificador = b64(ByteArray(48).also { SecureRandom().nextBytes(it) })
        val desafio = b64(MessageDigest.getInstance("SHA-256").digest(verificador.toByteArray()))
        prefs(ctx).edit().putString("verificador", verificador).apply()
        val url = Uri.parse("https://accounts.spotify.com/authorize").buildUpon()
            .appendQueryParameter("client_id", clientId)
            .appendQueryParameter("response_type", "code")
            .appendQueryParameter("redirect_uri", REDIRECT)
            .appendQueryParameter("code_challenge_method", "S256")
            .appendQueryParameter("code_challenge", desafio)
            .appendQueryParameter("scope", SCOPES)
            .build()
        mensaje = "Autoriza a Wichi en la página de Spotify…"
        ctx.startActivity(Intent(Intent.ACTION_VIEW, url).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
    }

    /** Spotify te devuelve a la app con un código: se cambia por las llaves de acceso. */
    suspend fun recibir(ctx: Context, enlace: String) {
        val u = Uri.parse(enlace)
        val error = u.getQueryParameter("error")
        val code = u.getQueryParameter("code")
        if (error != null || code == null) { mensaje = "Spotify no autorizó la conexión" + (error?.let { " ($it)" } ?: "") + "."; return }
        val p = prefs(ctx)
        val ver = p.getString("verificador", "") ?: ""
        val r = token(ctx, "grant_type=authorization_code&code=" + Uri.encode(code) + "&redirect_uri=" + Uri.encode(REDIRECT) + "&client_id=" + Uri.encode(clientId) + "&code_verifier=" + Uri.encode(ver))
        mensaje = if (r) "Spotify conectado." else "No se pudo conectar con Spotify. Revisa el Client ID y la dirección de redirección."
    }

    private suspend fun token(ctx: Context, form: String): Boolean = withContext(Dispatchers.IO) {
        try {
            val (c, t) = http("POST", "https://accounts.spotify.com/api/token", form, null, "application/x-www-form-urlencoded")
            if (c !in 200..299) return@withContext false
            val o = JSONObject(t)
            val e = prefs(ctx).edit()
                .putString("access", o.getString("access_token"))
                .putLong("expira", System.currentTimeMillis() + (o.optLong("expires_in", 3600) - 60) * 1000)
            if (o.has("refresh_token")) e.putString("refresh", o.getString("refresh_token"))
            e.apply()
            conectado = !prefs(ctx).getString("refresh", "").isNullOrEmpty()
            true
        } catch (_: Exception) { false }
    }

    private suspend fun acceso(ctx: Context): String? {
        val p = prefs(ctx)
        val a = p.getString("access", null)
        if (a != null && System.currentTimeMillis() < p.getLong("expira", 0)) return a
        val r = p.getString("refresh", null) ?: return null
        if (!token(ctx, "grant_type=refresh_token&refresh_token=" + Uri.encode(r) + "&client_id=" + Uri.encode(clientId))) return null
        return p.getString("access", null)
    }

    private fun http(metodo: String, url: String, cuerpo: String?, bearer: String?, tipo: String = "application/json"): Pair<Int, String> {
        val c = URL(url).openConnection() as HttpURLConnection
        c.requestMethod = metodo
        c.connectTimeout = 10_000; c.readTimeout = 15_000
        if (bearer != null) c.setRequestProperty("Authorization", "Bearer $bearer")
        if (metodo != "GET") {
            c.doOutput = true
            c.setRequestProperty("Content-Type", tipo)
            c.outputStream.use { it.write((cuerpo ?: "").toByteArray()) }
        }
        val code = c.responseCode
        val txt = (if (code in 200..299) c.inputStream else c.errorStream)?.bufferedReader()?.use { it.readText() }.orEmpty()
        c.disconnect()
        return code to txt
    }

    /** Resultado de una orden a Spotify: lo que Wichi dice. */
    private class Resp(val codigo: Int, val texto: String)

    private suspend fun api(ctx: Context, metodo: String, ruta: String, cuerpo: JSONObject? = null): Resp = withContext(Dispatchers.IO) {
        val t = acceso(ctx) ?: return@withContext Resp(401, "")
        try {
            val (c, txt) = http(metodo, "https://api.spotify.com/v1$ruta", cuerpo?.toString(), t)
            Resp(c, txt)
        } catch (_: Exception) { Resp(-1, "") }
    }

    private fun falla(r: Resp): String = when (r.codigo) {
        401 -> "Spotify no está conectado. Conéctalo en Ajustes."
        403 -> "Para controlar Spotify necesitas Spotify Premium."
        404 -> "Abre Spotify en este teléfono y vuelve a intentarlo."
        429 -> "Spotify está recibiendo muchas órdenes. Espera un momento."
        -1 -> "No pude comunicarme con Spotify. Revisa tu internet."
        else -> "Spotify respondió con un error (${r.codigo})."
    }

    private fun abrirApp(ctx: Context) {
        ctx.packageManager.getLaunchIntentForPackage(PAQUETE)?.let { ctx.startActivity(it.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) }
    }

    private fun norm(s: String) = java.text.Normalizer.normalize(s.lowercase(), java.text.Normalizer.Form.NFD).replace(Regex("\\p{Mn}+"), "")

    /** Ejecuta una orden de reproducción; si no hay un reproductor activo, abre Spotify y reintenta. */
    private suspend fun conDispositivo(ctx: Context, metodo: String, ruta: String, cuerpo: JSONObject? = null): Resp {
        var r = api(ctx, metodo, ruta, cuerpo)
        if (r.codigo == 404) {
            abrirApp(ctx)
            repeat(4) {
                delay(2500)
                val d = api(ctx, "GET", "/me/player/devices")
                val id = runCatching { JSONObject(d.texto).getJSONArray("devices").optJSONObject(0)?.optString("id") }.getOrNull()
                if (!id.isNullOrEmpty()) {
                    r = api(ctx, metodo, ruta + (if (ruta.contains("?")) "&" else "?") + "device_id=" + id, cuerpo)
                    if (r.codigo != 404) return r
                }
            }
        }
        return r
    }

    /** «Ponme música de X»: busca en Spotify y lo reproduce. Devuelve lo que Wichi responde. */
    private suspend fun sinApi(ctx: Context, consulta: String): String =
        if (Acciones.musica(ctx, consulta, PAQUETE)) Acciones.resultadoMusica(ctx, consulta, "Spotify") else "No pude abrir Spotify en este teléfono."

    suspend fun reproducir(ctx: Context, consulta: String): String {
        if (!usaApi(ctx)) return sinApi(ctx, consulta)
        val q = Uri.encode(consulta)
        val b = api(ctx, "GET", "/search?q=$q&type=track,artist&limit=1&market=from_token")
        if (b.codigo != 200) return falla(b)
        val j = JSONObject(b.texto)
        val artista = j.optJSONObject("artists")?.optJSONArray("items")?.optJSONObject(0)
        val cancion = j.optJSONObject("tracks")?.optJSONArray("items")?.optJSONObject(0)
        val nombreArtista = artista?.optString("name").orEmpty()
        val esArtista = artista != null && nombreArtista.isNotEmpty() && norm(consulta).contains(norm(nombreArtista))
        val cuerpo: JSONObject
        val dice: String
        if (esArtista) {
            cuerpo = JSONObject().put("context_uri", artista!!.getString("uri")); dice = "Poniendo música de $nombreArtista."
        } else if (cancion != null) {
            val aut = cancion.optJSONArray("artists")?.optJSONObject(0)?.optString("name").orEmpty()
            cuerpo = JSONObject().put("uris", org.json.JSONArray().put(cancion.getString("uri")))
            dice = "Poniendo " + cancion.optString("name") + (if (aut.isNotEmpty()) " de $aut." else ".")
        } else return "No encontré «$consulta» en Spotify."
        val r = conDispositivo(ctx, "PUT", "/me/player/play", cuerpo)
        if (r.codigo == 403) { marcarSinPremium(ctx); return sinApi(ctx, consulta) }
        return if (r.codigo in 200..299) dice else falla(r)
    }

    // ───────── Sin Premium (o sin conectar): teclas multimedia de Android, sirven con cualquier reproductor ─────────
    private fun usaApi(ctx: Context) = conectado && !sinPremium(ctx)
    fun sinPremium(ctx: Context) = prefs(ctx).getBoolean("sin_premium", false)
    private fun marcarSinPremium(ctx: Context) { prefs(ctx).edit().putBoolean("sin_premium", true).apply() }

    private fun tecla(ctx: Context, codigo: Int) {
        if (Musica.permitido(ctx) && Musica.tecla(ctx, codigo)) return   // con el permiso de música: directo al reproductor activo
        val am = ctx.getSystemService(Context.AUDIO_SERVICE) as android.media.AudioManager
        am.dispatchMediaKeyEvent(android.view.KeyEvent(android.view.KeyEvent.ACTION_DOWN, codigo))
        am.dispatchMediaKeyEvent(android.view.KeyEvent(android.view.KeyEvent.ACTION_UP, codigo))
    }

    /** Una orden de transporte: por la API si hay Premium; si no (o si Spotify dice que falta Premium), con la tecla multimedia. */
    private suspend fun control(ctx: Context, metodo: String, ruta: String, ok: String, codigoTecla: Int, conDisp: Boolean = false): String {
        if (usaApi(ctx)) {
            val r = if (conDisp) conDispositivo(ctx, metodo, ruta, JSONObject()) else api(ctx, metodo, ruta, JSONObject())
            if (r.codigo in 200..299) return ok
            if (r.codigo != 403) return falla(r)
            marcarSinPremium(ctx)
        }
        tecla(ctx, codigoTecla)
        return ok
    }

    suspend fun reanudar(ctx: Context) = control(ctx, "PUT", "/me/player/play", "Reanudado.", android.view.KeyEvent.KEYCODE_MEDIA_PLAY, true)
    suspend fun pausar(ctx: Context) = control(ctx, "PUT", "/me/player/pause", "Pausado.", android.view.KeyEvent.KEYCODE_MEDIA_PAUSE)
    suspend fun siguiente(ctx: Context) = control(ctx, "POST", "/me/player/next", "Siguiente canción.", android.view.KeyEvent.KEYCODE_MEDIA_NEXT)
    suspend fun anterior(ctx: Context) = control(ctx, "POST", "/me/player/previous", "Canción anterior.", android.view.KeyEvent.KEYCODE_MEDIA_PREVIOUS)

    /** Volumen del teléfono (sirve sin Premium y con cualquier reproductor). */
    private fun volumenSistema(ctx: Context, fijo: Int?, delta: Int): String {
        val am = ctx.getSystemService(Context.AUDIO_SERVICE) as android.media.AudioManager
        val max = am.getStreamMaxVolume(android.media.AudioManager.STREAM_MUSIC)
        val actual = am.getStreamVolume(android.media.AudioManager.STREAM_MUSIC) * 100 / max
        val v = (fijo ?: (actual + delta)).coerceIn(0, 100)
        am.setStreamVolume(android.media.AudioManager.STREAM_MUSIC, (v * max + 50) / 100, android.media.AudioManager.FLAG_SHOW_UI)
        return "Volumen al $v por ciento."
    }

    /** Volumen: valor fijo (0-100) o relativo al actual (`delta`). */
    suspend fun volumen(ctx: Context, fijo: Int?, delta: Int = 0): String {
        if (!usaApi(ctx)) return volumenSistema(ctx, fijo, delta)
        var v = fijo
        if (v == null) {
            val e = api(ctx, "GET", "/me/player")
            if (e.codigo != 200) return falla(e)
            val actual = runCatching { JSONObject(e.texto).getJSONObject("device").getInt("volume_percent") }.getOrDefault(50)
            v = actual + delta
        }
        v = v.coerceIn(0, 100)
        val r = api(ctx, "PUT", "/me/player/volume?volume_percent=$v", JSONObject())
        if (r.codigo == 403) { marcarSinPremium(ctx); return volumenSistema(ctx, v, 0) }
        return if (r.codigo in 200..299) "Volumen al $v por ciento." else falla(r)
    }

    suspend fun queSuena(ctx: Context): String {
        val r = api(ctx, "GET", "/me/player/currently-playing")
        if (r.codigo == 204 || (r.codigo == 200 && r.texto.isBlank())) return "Ahora no está sonando nada."
        if (r.codigo != 200) return falla(r)
        val o = runCatching { JSONObject(r.texto).getJSONObject("item") }.getOrNull() ?: return "Ahora no está sonando nada."
        val aut = o.optJSONArray("artists")?.optJSONObject(0)?.optString("name").orEmpty()
        return "Suena " + o.optString("name") + (if (aut.isNotEmpty()) " de $aut." else ".")
    }
}

/** Sección de Ajustes: conectar la cuenta de Spotify para que Wichi pueda controlarla por voz. */
@Composable
fun SpotifySection() {
    val ctx = LocalContext.current
    var id by remember { mutableStateOf(Spotify.clientId) }
    var ayuda by remember { mutableStateOf(false) }
    Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text("Spotify", style = MaterialTheme.typography.titleMedium)
            Text(
                if (Spotify.conectado) "Conectado. Puedes decir «Wichi, ponme música de…», «pausa», «siguiente», «sube el volumen» o «qué suena»."
                else "Conecta tu cuenta para que Wichi pueda poner música, pausar, cambiar de canción y subir el volumen por voz. Hace falta Spotify Premium.",
                style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            if (!Spotify.conectado) {
                OutlinedTextField(
                    value = id, onValueChange = { id = it.trim(); Spotify.guardarClientId(ctx, it) },
                    label = { Text("Client ID de Spotify") }, singleLine = true, modifier = Modifier.fillMaxWidth(),
                )
                TextButton(onClick = { ayuda = !ayuda }) { Text(if (ayuda) "Ocultar cómo conseguirlo" else "¿Cómo consigo el Client ID?") }
                if (ayuda) Text(
                    "1. Entra a developer.spotify.com/dashboard con tu cuenta de Spotify y pulsa «Create app».\n" +
                        "2. Ponle el nombre que quieras. En «Redirect URI» escribe exactamente: ${Spotify.REDIRECT}\n" +
                        "3. Marca «Web API», acepta y guarda.\n" +
                        "4. Abre la app que creaste, copia el «Client ID» y pégalo aquí.",
                    style = MaterialTheme.typography.bodySmall,
                )
            }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                if (Spotify.conectado) TextButton(onClick = { Spotify.desconectar(ctx) }) { Text("Desconectar") }
                else Button(enabled = id.isNotBlank(), onClick = { Spotify.conectar(ctx) }) { Text("Conectar con Spotify") }
            }
            Spotify.mensaje?.let { Text(it, style = MaterialTheme.typography.bodySmall) }
        }
    }
}
