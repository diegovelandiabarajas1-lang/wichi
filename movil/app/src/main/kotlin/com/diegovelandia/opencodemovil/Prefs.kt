package com.diegovelandia.opencodemovil

import android.content.Context
import android.content.SharedPreferences
import androidx.security.crypto.EncryptedSharedPreferences
import androidx.security.crypto.MasterKey

/**
 * "conexion" (contraseñas de tus servidores) y "secretos" (tu clave de NVIDIA y las de tus conectores) vivían en
 * SharedPreferences normales: texto plano, legible si el teléfono está rooteado, con un backup de ADB, o por un
 * escáner de malware con permisos elevados. Se cifran en reposo con la clave maestra del Keystore de Android
 * (AES-256-GCM, nunca sale del chip de seguridad del teléfono).
 *
 * Migración automática y silenciosa: la primera vez que se pide cada archivo, si hay datos en el viejo sin cifrar,
 * se copian aquí y se borra el original. Si el cifrado falla en algún equipo raro (Keystore roto), se usa el
 * archivo normal en su lugar: mejor seguir funcionando sin cifrar que dejar a la persona sin sus servidores o claves.
 */
object Prefs {
    private val cache = HashMap<String, SharedPreferences>()

    fun conexion(context: Context): SharedPreferences = cifradas(context, "conexion")
    fun secretos(context: Context): SharedPreferences = cifradas(context, "secretos")
    fun spotify(context: Context): SharedPreferences = cifradas(context, "spotify")   // guarda el refresh token de Spotify

    private fun cifradas(context: Context, nombre: String): SharedPreferences {
        cache[nombre]?.let { return it }
        synchronized(this) {
            cache[nombre]?.let { return it }
            val app = context.applicationContext
            val cifradas = try {
                val clave = MasterKey.Builder(app).setKeyScheme(MasterKey.KeyScheme.AES256_GCM).build()
                EncryptedSharedPreferences.create(
                    app, nombre + "_cifrado", clave,
                    EncryptedSharedPreferences.PrefKeyEncryptionScheme.AES256_SIV,
                    EncryptedSharedPreferences.PrefValueEncryptionScheme.AES256_GCM,
                )
            } catch (_: Exception) {
                null
            }
            val resultado = cifradas ?: app.getSharedPreferences(nombre, Context.MODE_PRIVATE)
            if (cifradas != null) migrar(app, nombre, cifradas)
            cache[nombre] = resultado
            return resultado
        }
    }

    /** Copia lo que hubiera en el archivo viejo sin cifrar al nuevo, una sola vez, y borra el viejo. */
    private fun migrar(app: Context, nombre: String, destino: SharedPreferences) {
        if (destino.contains("__migrado")) return
        val viejo = app.getSharedPreferences(nombre, Context.MODE_PRIVATE)
        val datos = viejo.all
        if (datos.isNotEmpty()) {
            val e = destino.edit()
            for ((k, v) in datos) when (v) {
                is String -> e.putString(k, v)
                is Boolean -> e.putBoolean(k, v)
                is Int -> e.putInt(k, v)
                is Long -> e.putLong(k, v)
                is Float -> e.putFloat(k, v)
                is Set<*> -> @Suppress("UNCHECKED_CAST") e.putStringSet(k, v as Set<String>)
                else -> {}
            }
            e.apply()
            viejo.edit().clear().apply()
        }
        destino.edit().putBoolean("__migrado", true).apply()
    }
}
