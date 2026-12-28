package com.diegovelandia.opencodemovil

import android.net.Uri
import android.os.Build
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.net.HttpURLConnection
import java.net.URL

/** Vinculación con el PC: el QR trae un código de un solo uso que caduca; aquí se canjea por las credenciales. */
object Emparejar {
    data class Enlace(val codigo: String, val vence: Long, val nombre: String, val direcciones: List<String>)

    sealed class Resultado {
        data class Vinculado(val url: String, val usuario: String, val clave: String, val nombre: String) : Resultado()
        data class Fallo(val mensaje: String) : Resultado()
    }

    fun esEnlace(texto: String) = texto.trim().startsWith("opencodemovil://emparejar")

    fun leer(texto: String): Enlace? = try {
        val u = Uri.parse(texto.trim())
        val codigo = u.getQueryParameter("c").orEmpty()
        val dirs = u.getQueryParameters("u").filter { it.startsWith("https://") || it.startsWith("http://") }
        if (!esEnlace(texto) || codigo.isBlank() || dirs.isEmpty()) null
        else Enlace(codigo, u.getQueryParameter("e")?.toLongOrNull() ?: 0L, u.getQueryParameter("n")?.ifBlank { null } ?: "Mi Wichi", dirs)
    } catch (_: Exception) {
        null
    }

    /** Prueba cada dirección (primero la cifrada) y reintenta hasta 3 veces si no hay conexión. */
    suspend fun canjear(e: Enlace, avisar: (String) -> Unit): Resultado {
        val dirs = e.direcciones.sortedByDescending { it.startsWith("https://") }
        for (intento in 1..3) {
            for (d in dirs) {
                avisar("Conectando con tu PC… (intento $intento de 3)")
                val r = withContext(Dispatchers.IO) { pedir(d.trimEnd('/'), e) }
                if (r != null) return r
            }
            if (intento < 3) delay(2000L * intento)
        }
        return Resultado.Fallo(
            "No pude llegar a tu PC. Comprueba que Wichi siga encendido y que ambos estén en la misma red Wi-Fi, " +
                "o con Tailscale abierto y la misma cuenta. Luego vuelve a escanear.",
        )
    }

    /** null = no se pudo conectar por esta dirección (se prueba otra). */
    private fun pedir(base: String, e: Enlace): Resultado? {
        var c: HttpURLConnection? = null
        return try {
            c = URL("$base/api/wichi/emparejar/canjear").openConnection() as HttpURLConnection
            c.requestMethod = "POST"
            c.connectTimeout = 5_000
            c.readTimeout = 10_000
            c.doOutput = true
            c.setRequestProperty("Content-Type", "application/json")
            c.outputStream.use { it.write(JSONObject().put("codigo", e.codigo).put("dispositivo", Build.MODEL).toString().toByteArray()) }
            when (c.responseCode) {
                200 -> {
                    val d = JSONObject(c.inputStream.bufferedReader().use { it.readText() }).getJSONObject("data")
                    Resultado.Vinculado(base, d.getString("usuario"), d.getString("clave"), e.nombre)
                }
                410 -> Resultado.Fallo("Ese código caducó o ya se usó. En el PC pulsa «Generar otro código» y escanéalo.")
                404 -> Resultado.Fallo("Ese código ya no es válido. En el PC pulsa «Generar otro código» y escanéalo.")
                429 -> Resultado.Fallo("Demasiados intentos. Espera un minuto y vuelve a escanear.")
                else -> null
            }
        } catch (_: java.io.IOException) {
            null
        } catch (_: org.json.JSONException) {
            null
        } finally {
            c?.disconnect()
        }
    }
}