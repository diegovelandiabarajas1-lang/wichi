package com.diegovelandia.opencodemovil

import android.content.Context
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.json.JSONArray
import java.net.HttpURLConnection
import java.net.URL
import java.text.SimpleDateFormat
import java.util.Locale
import java.util.TimeZone

/**
 * Novedades (0.5.56): aviso de «qué hay de nuevo» cuando la app se actualiza, y el historial completo de
 * versiones en Ajustes → Actualizaciones. Usa el mismo repo de GitHub Releases que [Actualizar], pero lista
 * TODAS las releases publicadas (sin draft ni prerelease) en vez de solo la última.
 */
object Novedades {
    /** Una release publicada en GitHub, ya filtrada (sin draft ni prerelease). */
    data class Release(val version: String, val titulo: String, val fecha: String, val notas: String)

    private const val PREFS = "novedades"
    private const val CLAVE_VISTA = "ultima_version_vista"

    // Caché en memoria: el aviso al abrir la app y la sección «Actualizaciones» piden la lista completa,
    // pero a GitHub solo se le pregunta una vez por arranque (regla 4 de la tarea).
    private var cache: List<Release>? = null
    private var intentado = false

    private fun partes(s: String) = s.trim().trimStart('v', 'V').split('.', '-', '+').map { it.takeWhile { c -> c.isDigit() }.toIntOrNull() ?: 0 }

    /** -1 si [a] < [b], 0 si son iguales, 1 si [a] > [b] (comparación numérica por partes, tolerante a «v» y sufijos). */
    fun comparar(a: String, b: String): Int {
        val x = partes(a); val y = partes(b)
        for (i in 0 until maxOf(x.size, y.size)) {
            val xi = x.getOrElse(i) { 0 }; val yi = y.getOrElse(i) { 0 }
            if (xi != yi) return xi.compareTo(yi)
        }
        return 0
    }

    /**
     * Todas las releases publicadas (no draft, no prerelease), de más nueva a más vieja.
     * null si la consulta a GitHub falló (sin internet, etc.). Solo se consulta una vez por arranque:
     * las llamadas siguientes reutilizan el resultado en memoria, incluso si fue null.
     */
    suspend fun listar(): List<Release>? = withContext(Dispatchers.IO) {
        if (intentado) return@withContext cache
        intentado = true
        cache = try {
            val c = URL("https://api.github.com/repos/$REPO_ACTUALIZACIONES/releases?per_page=100").openConnection() as HttpURLConnection
            c.connectTimeout = 10_000
            c.readTimeout = 15_000
            c.setRequestProperty("Accept", "application/vnd.github+json")
            c.setRequestProperty("User-Agent", "Wichi-Android")
            try {
                if (c.responseCode !in 200..299) {
                    null
                } else {
                    val arr = JSONArray(c.inputStream.bufferedReader(Charsets.UTF_8).use { it.readText() })
                    val lista = ArrayList<Release>()
                    for (i in 0 until arr.length()) {
                        val o = arr.optJSONObject(i) ?: continue
                        if (o.optBoolean("draft", false) || o.optBoolean("prerelease", false)) continue
                        val tag = o.optString("tag_name")
                        if (tag.isBlank()) continue
                        val nombre = o.optString("name").ifBlank { tag }
                        lista.add(Release(tag, nombre, o.optString("published_at"), o.optString("body")))
                    }
                    lista.sortedWith { r1, r2 -> comparar(r2.version, r1.version) }
                }
            } finally {
                c.disconnect()
            }
        } catch (e: Throwable) {
            null
        }
        cache
    }

    private fun prefs(ctx: Context) = ctx.applicationContext.getSharedPreferences(PREFS, Context.MODE_PRIVATE)

    fun ultimaVista(ctx: Context): String? = prefs(ctx).getString(CLAVE_VISTA, null)

    private fun marcarVista(ctx: Context, version: String) {
        prefs(ctx).edit().putString(CLAVE_VISTA, version).apply()
    }

    /**
     * Qué releases mostrar en el aviso al abrir la app: las con versión mayor a la última vista y
     * menor o igual a la instalada, de más nueva a más vieja. Vacía si no hay nada que avisar.
     *
     * - Primera vez que existe esta persistencia (no hay «última vista» guardada): no se muestra nada,
     *   solo se guarda la versión actual como ya vista, para no inundar a quien instala por primera vez.
     * - Si la consulta a GitHub falla, no se actualiza la «última vista» (se reintenta la próxima apertura).
     */
    suspend fun pendientes(ctx: Context): List<Release> {
        val actual = BuildConfig.VERSION_NAME
        val vista = ultimaVista(ctx)
        if (vista == null) {
            marcarVista(ctx, actual)
            return emptyList()
        }
        if (comparar(actual, vista) <= 0) return emptyList()
        val todas = listar() ?: return emptyList()
        marcarVista(ctx, actual)
        return todas.filter { comparar(it.version, vista) > 0 && comparar(it.version, actual) <= 0 }
    }

    private val fmtEntrada = SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ss'Z'", Locale.US).apply { timeZone = TimeZone.getTimeZone("UTC") }
    private val fmtSalida = SimpleDateFormat("d 'de' MMMM 'de' yyyy", Locale("es", "ES"))

    fun formatearFecha(iso: String): String = try {
        val d = fmtEntrada.parse(iso)
        if (d != null) fmtSalida.format(d) else iso.take(10)
    } catch (e: Throwable) {
        iso.take(10)
    }
}

/** Aviso que se abre una sola vez, al arrancar la app, con las novedades desde la última versión vista (como mucho 10, las más recientes). */
@Composable
fun NovedadesDialog(releases: List<Novedades.Release>, onClose: () -> Unit) {
    val mostradas = releases.take(10)
    val restantes = releases.size - mostradas.size
    AlertDialog(
        onDismissRequest = onClose,
        title = { Text("Novedades de Wichi") },
        text = {
            LazyColumn(Modifier.height(420.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                items(mostradas, key = { it.version }) { r ->
                    Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        Text(r.titulo, style = MaterialTheme.typography.titleMedium)
                        Text(Novedades.formatearFecha(r.fecha), style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        if (r.notas.isNotBlank()) RichText(r.notas)
                        HorizontalDivider(Modifier.fillMaxWidth(), color = MaterialTheme.colorScheme.outlineVariant)
                    }
                }
                if (restantes > 0) {
                    item {
                        Text(
                            "y $restantes versión" + (if (restantes == 1) "" else "es") + " más; ve el historial completo en Actualizaciones.",
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                        )
                    }
                }
            }
        },
        confirmButton = { TextButton(onClick = onClose) { Text("Cerrar") } },
    )
}

/** Ajustes → Actualizaciones: historial COMPLETO de versiones publicadas (sin el tope de 10 del aviso). */
@Composable
fun HistorialVersiones() {
    val scope = rememberCoroutineScope()
    var lista by remember { mutableStateOf<List<Novedades.Release>?>(null) }
    var buscando by remember { mutableStateOf(false) }
    var abierto by remember { mutableStateOf(false) }

    Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
        Column(Modifier.fillMaxWidth().padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text("Historial de versiones", style = MaterialTheme.typography.titleMedium)
            if (!abierto) {
                TextButton(onClick = {
                    abierto = true
                    if (lista == null && !buscando) {
                        buscando = true
                        scope.launch {
                            lista = Novedades.listar()
                            buscando = false
                        }
                    }
                }) { Text("Ver historial completo") }
            } else {
                TextButton(onClick = { abierto = false }) { Text("Ocultar") }
                when {
                    buscando -> CircularProgressIndicator()
                    lista == null -> Text("No se pudo consultar GitHub ($REPO_ACTUALIZACIONES). Revisa tu conexión y vuelve a tocar «Ver historial completo».", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    lista!!.isEmpty() -> Text("Todavía no hay versiones publicadas en GitHub.", style = MaterialTheme.typography.bodySmall)
                    else -> LazyColumn(Modifier.fillMaxWidth().height(480.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        items(lista!!, key = { it.version }) { r ->
                            Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                                Text(r.titulo, style = MaterialTheme.typography.titleMedium)
                                Text(Novedades.formatearFecha(r.fecha), style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                                if (r.notas.isNotBlank()) RichText(r.notas)
                                HorizontalDivider(Modifier.fillMaxWidth(), color = MaterialTheme.colorScheme.outlineVariant)
                            }
                        }
                    }
                }
            }
        }
    }
}
