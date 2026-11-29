package com.diegovelandia.opencodemovil

import android.content.Context
import java.io.File

/**
 * Copia de las conversaciones en el teléfono. Un servidor gratuito en la nube pierde sus datos cuando se
 * duerme o se reinicia; con esta copia la app puede devolverlas al servidor.
 * Los archivos viven en la carpeta privada de la app (nadie más puede leerlos).
 */
object Respaldo {
    private fun carpeta(ctx: Context, url: String): File {
        val h = url.trim().trimEnd('/').hashCode().toUInt().toString(16)
        return File(ctx.filesDir, "respaldo/$h").apply { mkdirs() }
    }

    fun existe(ctx: Context, url: String, id: String) = File(carpeta(ctx, url), "$id.json").exists()

    fun guardar(ctx: Context, url: String, id: String, json: String) {
        if (json.length > 20_000_000) return // conversaciones enormes (con muchas imágenes): no se copian
        val d = carpeta(ctx, url)
        val tmp = File(d, "$id.tmp")
        tmp.writeText(json)
        tmp.renameTo(File(d, "$id.json"))
    }

    fun lista(ctx: Context, url: String): Map<String, File> =
        carpeta(ctx, url).listFiles { f -> f.name.endsWith(".json") }?.associateBy { it.name.removeSuffix(".json") } ?: emptyMap()

    fun borrar(ctx: Context, url: String, id: String) {
        File(carpeta(ctx, url), "$id.json").delete()
    }

    fun borrarTodo(ctx: Context, url: String) {
        carpeta(ctx, url).listFiles()?.forEach { it.delete() }
    }
}

/** Claves que la persona puso (NVIDIA), guardadas en el teléfono para volver a ponerlas si el servidor se reinicia. */
object Secretos {
    private fun p(ctx: Context) = Prefs.secretos(ctx)   // cifrado con el Keystore de Android (ver Prefs.kt)
    private fun k(url: String) = "nvidia:" + url.trim().trimEnd('/')

    fun clave(ctx: Context, url: String): String? = p(ctx).getString(k(url), null)?.takeIf { it.isNotBlank() }
    fun guardarClave(ctx: Context, url: String, clave: String) { p(ctx).edit().putString(k(url), clave).apply() }
    fun borrar(ctx: Context, url: String) { p(ctx).edit().remove(k(url)).apply() }

    /** Copia de los conectores (nombre, dirección, llave) de un servidor, para devolverlos si Render reinicia. */
    private fun kc(url: String) = "mcp:" + url.trim().trimEnd('/')
    fun conectores(ctx: Context, url: String): String? = p(ctx).getString(kc(url), null)?.takeIf { it.isNotBlank() }
    fun guardarConectores(ctx: Context, url: String, json: String) { p(ctx).edit().putString(kc(url), json).apply() }
}
