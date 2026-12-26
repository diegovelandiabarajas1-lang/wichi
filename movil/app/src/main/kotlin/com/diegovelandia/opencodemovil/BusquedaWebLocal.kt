package com.diegovelandia.opencodemovil

import android.content.Context
import android.content.Intent
import android.net.Uri
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.BufferedReader
import java.io.InputStreamReader
import java.net.HttpURLConnection
import java.net.URL
import java.net.URLEncoder

/**
 * Búsqueda Web Local: busca en internet directamente desde el celular
 * sin pasar por un servidor externo. El modelo de IA puede usarla como herramienta MCP.
 *
 * Devuelve resultados de búsqueda formateados como texto plano.
 */
object BusquedaWebLocal {

    private const val USER_AGENT = "Wichi/0.5.80 (Mobile; Local Search)"

    /** Busca en internet y devuelve los primeros resultados como texto. */
    suspend fun buscar(consulta: String): String {
        return try {
            val resultados = withContext(Dispatchers.IO) {
                buscarDuckDuckGo(consulta)
            }
            if (resultados.isBlank()) "No se encontraron resultados para: $consulta" else resultados
        } catch (e: Exception) {
            "Error buscando en internet: ${e.message}"
        }
    }

    private fun buscarDuckDuckGo(consulta: String): String {
        val url = "https://duckduckgo.com/html/?q=" + URLEncoder.encode(consulta, "UTF-8")
        val conn = URL(url).openConnection() as HttpURLConnection
        conn.requestMethod = "GET"
        conn.setRequestProperty("User-Agent", USER_AGENT)
        conn.connectTimeout = 15000
        conn.readTimeout = 15000
        conn.instanceFollowRedirects = true

        try {
            val code = conn.responseCode
            if (code != 200) return "Error HTTP $code buscando en internet."
            val reader = BufferedReader(InputStreamReader(conn.inputStream, java.nio.charset.StandardCharsets.UTF_8))
            val sb = StringBuilder()
            var line: String?
            while ({ line = reader.readLine(); line != null }()) {
                sb.append(line).append("\n")
            }
            reader.close()
            extraerResultados(sb.toString())
        } finally {
            conn.disconnect()
        }
    }

    /** Extrae títulos y enlaces de los resultados HTML de DuckDuckGo. */
    private fun extraerResultados(html: String): String {
        val resultados = mutableListOf<String>()
        // Patrón simple para extraer resultados de DuckDuckGo HTML
        val pattern = java.util.regex.Pattern.compile(
            "result__a[^>]*href=\"([^\"]+)\"[^>]*>(.*?)</a>",
            java.util.regex.Pattern.DOTALL
        )
        val matcher = pattern.matcher(html)
        var count = 0
        while (matcher.find() && count < 5) {
            val url = matcher.group(1)
            var titulo = matcher.group(2)
            // Limpiar etiquetas HTML del título
            titulo = titulo.replace(Regex("<[^>]*>"), "").trim()
            if (titulo.isNotBlank() && url.isNotBlank()) {
                resultados.add("• $titulo\n  $url")
                count++
            }
        }
        return if (resultados.isEmpty()) "" else resultados.joinToString("\n\n")
    }

    /** Abre un enlace en el navegador del celular (desde el modelo o el usuario). */
    fun abrirEnNavegador(ctx: Context, url: String): Boolean {
        return try {
            val intent = Intent(Intent.ACTION_VIEW, Uri.parse(url))
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            ctx.startActivity(intent)
            true
        } catch (e: Exception) {
            false
        }
    }

    /** Devuelve una descripción de las capacidades de búsqueda para el modelo. */
    val descripcion: String =
        "Busca información en internet usando texto libre. Devuelve hasta 5 resultados con título y enlace.\n" +
        "Uso: buscar_web <consulta>\n" +
        "Ejemplo: buscar_web clima en Buenos Aires hoy"

    companion object {
        /** Inicializa cualquier cosa necesaria al arrancar la app (por ahora vacío). */
        fun init() {}
    }
}
