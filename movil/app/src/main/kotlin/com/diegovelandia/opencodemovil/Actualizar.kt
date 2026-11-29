package com.diegovelandia.opencodemovil

import android.content.Context
import android.content.Intent
import android.net.Uri
import android.provider.Settings
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import androidx.core.content.FileProvider
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.io.File
import java.net.HttpURLConnection
import java.net.URL

/** Repositorio de GitHub donde Diego publica cada versión (Release con tag vX.Y.Z y el asset AI-Mobile.apk). */
const val REPO_ACTUALIZACIONES = "diegovelandiabarajas1-lang/wichi"

class VersionNueva(val tag: String, val notas: String, val url: String, val tamano: Long)

sealed class BusquedaActualizacion {
    data object AlDia : BusquedaActualizacion()
    data object SinPublicar : BusquedaActualizacion()
    class Nueva(val v: VersionNueva) : BusquedaActualizacion()
    class Error(val mensaje: String) : BusquedaActualizacion()
}

object Actualizar {
    /** Compara versiones «0.5.17» con «v0.5.18»: true si [nueva] es mayor que [actual]. */
    fun esMayor(nueva: String, actual: String): Boolean {
        fun partes(s: String) = s.trim().trimStart('v', 'V').split('.', '-', '+').map { it.takeWhile { c -> c.isDigit() }.toIntOrNull() ?: 0 }
        val a = partes(nueva); val b = partes(actual)
        for (i in 0 until maxOf(a.size, b.size)) {
            val x = a.getOrElse(i) { 0 }; val y = b.getOrElse(i) { 0 }
            if (x != y) return x > y
        }
        return false
    }

    suspend fun buscar(versionActual: String): BusquedaActualizacion = withContext(Dispatchers.IO) {
        try {
            val c = URL("https://api.github.com/repos/$REPO_ACTUALIZACIONES/releases/latest").openConnection() as HttpURLConnection
            c.connectTimeout = 10_000
            c.readTimeout = 15_000
            c.setRequestProperty("Accept", "application/vnd.github+json")
            c.setRequestProperty("User-Agent", "Wichi-Android")
            try {
                val code = c.responseCode
                if (code == 404) return@withContext BusquedaActualizacion.SinPublicar
                if (code !in 200..299) return@withContext BusquedaActualizacion.Error("GitHub respondió HTTP $code")
                val j = JSONObject(c.inputStream.bufferedReader(Charsets.UTF_8).use { it.readText() })
                val tag = j.optString("tag_name")
                if (!esMayor(tag, versionActual)) return@withContext BusquedaActualizacion.AlDia
                val assets = j.optJSONArray("assets")
                var elegido: JSONObject? = null
                if (assets != null) {
                    for (i in 0 until assets.length()) {
                        val a = assets.optJSONObject(i) ?: continue
                        val n = a.optString("name")
                        if (n.equals("AI-Mobile.apk", true)) { elegido = a; break }
                        if (elegido == null && n.endsWith(".apk", true)) elegido = a
                    }
                }
                if (elegido == null) return@withContext BusquedaActualizacion.Error("La versión $tag no trae un archivo .apk.")
                BusquedaActualizacion.Nueva(VersionNueva(tag, j.optString("body").take(600), elegido.optString("browser_download_url"), elegido.optLong("size")))
            } finally {
                c.disconnect()
            }
        } catch (e: Throwable) {
            BusquedaActualizacion.Error("No se pudo consultar GitHub: " + (e.message ?: "error"))
        }
    }

    /** Descarga el APK a cache/apk/ avisando el avance (0..1). Solo acepta direcciones https de github.com. */
    suspend fun descargar(ctx: Context, v: VersionNueva, avance: (Float) -> Unit): File = withContext(Dispatchers.IO) {
        require(v.url.startsWith("https://")) { "Dirección de descarga no segura" }
        val carpeta = File(ctx.cacheDir, "apk").apply { mkdirs() }
        carpeta.listFiles()?.forEach { it.delete() }
        val destino = File(carpeta, "Wichi-${v.tag}.apk")
        val c = URL(v.url).openConnection() as HttpURLConnection
        c.connectTimeout = 15_000
        c.readTimeout = 60_000
        c.instanceFollowRedirects = true
        try {
            if (c.responseCode !in 200..299) error("La descarga respondió HTTP ${c.responseCode}")
            val total = c.contentLengthLong.takeIf { it > 0 } ?: v.tamano
            var leido = 0L
            c.inputStream.use { entrada ->
                destino.outputStream().use { salida ->
                    val buf = ByteArray(64 * 1024)
                    while (true) {
                        val n = entrada.read(buf)
                        if (n < 0) break
                        salida.write(buf, 0, n)
                        leido += n
                        if (total > 0) avance((leido.toFloat() / total).coerceIn(0f, 1f))
                    }
                }
            }
        } finally {
            c.disconnect()
        }
        destino
    }

    /** Abre el instalador de Android. Devuelve false si antes hay que permitir «instalar apps desconocidas» para Wichi. */
    fun instalar(ctx: Context, apk: File): Boolean {
        if (!ctx.packageManager.canRequestPackageInstalls()) {
            ctx.startActivity(
                Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + ctx.packageName)).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            )
            return false
        }
        val uri = FileProvider.getUriForFile(ctx, ctx.packageName + ".fileprovider", apk)
        ctx.startActivity(
            Intent(Intent.ACTION_VIEW).setDataAndType(uri, "application/vnd.android.package-archive")
                .addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION or Intent.FLAG_ACTIVITY_NEW_TASK)
        )
        return true
    }
}

/** Ajustes → Actualizaciones: busca la última versión en GitHub Releases y la instala sin enviar el APK a mano. */
@Composable
fun ActualizacionesSection() {
    val ctx = LocalContext.current
    val scope = rememberCoroutineScope()
    var resultado by remember { mutableStateOf<BusquedaActualizacion?>(null) }
    var buscando by remember { mutableStateOf(false) }
    var avance by remember { mutableStateOf<Float?>(null) }
    var mensaje by remember { mutableStateOf<String?>(null) }
    var descargado by remember { mutableStateOf<File?>(null) }

    Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text("Actualizaciones", style = MaterialTheme.typography.titleMedium)
            Text("Versión instalada: ${BuildConfig.VERSION_NAME}", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            FilledTonalButton(
                onClick = {
                    buscando = true; mensaje = null; descargado = null
                    scope.launch {
                        resultado = Actualizar.buscar(BuildConfig.VERSION_NAME)
                        buscando = false
                    }
                },
                enabled = !buscando && avance == null,
            ) { Text(if (buscando) "Buscando…" else "Buscar actualización") }
            when (val r = resultado) {
                BusquedaActualizacion.AlDia -> Text("Ya tienes la última versión.", style = MaterialTheme.typography.bodyMedium)
                BusquedaActualizacion.SinPublicar -> Text("Todavía no hay versiones publicadas en GitHub ($REPO_ACTUALIZACIONES).", style = MaterialTheme.typography.bodyMedium)
                is BusquedaActualizacion.Error -> Text(r.mensaje, color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodyMedium)
                is BusquedaActualizacion.Nueva -> {
                    Text("Hay una versión nueva: ${r.v.tag}" + if (r.v.tamano > 0) " (${r.v.tamano / 1_000_000} MB)" else "", style = MaterialTheme.typography.bodyMedium)
                    if (r.v.notas.isNotBlank()) Text(r.v.notas, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    avance?.let { LinearProgressIndicator(progress = { it }, modifier = Modifier.fillMaxWidth()) }
                    Button(
                        onClick = {
                            mensaje = null
                            scope.launch {
                                try {
                                    avance = 0f
                                    val f = descargado ?: Actualizar.descargar(ctx, r.v) { avance = it }
                                    descargado = f
                                    avance = null
                                    if (!Actualizar.instalar(ctx, f)) mensaje = "Permite a Wichi instalar apps y vuelve a tocar «Instalar»."
                                } catch (e: Throwable) {
                                    avance = null
                                    mensaje = "No se pudo descargar: " + (e.message ?: "error")
                                }
                            }
                        },
                        enabled = avance == null,
                    ) { Text(if (descargado != null) "Instalar" else "Descargar e instalar") }
                }
                null -> {}
            }
            mensaje?.let { Text(it, style = MaterialTheme.typography.bodySmall) }
        }
    }
}
