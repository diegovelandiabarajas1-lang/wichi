package com.diegovelandia.opencodemovil

import android.util.Base64
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.flow
import kotlinx.coroutines.flow.flowOn
import kotlinx.coroutines.withContext
import org.json.JSONArray
import org.json.JSONObject
import java.net.HttpURLConnection
import java.net.URL
import java.net.URLEncoder

class ApiError(val code: Int, message: String) : Exception(message)

/** Cliente mínimo de la API HTTP de Wichinion (usuario + contraseña; por defecto «opencode»). */
class Api(baseUrl: String, password: String, user: String = "opencode") {
    val base = baseUrl.trim().trimEnd('/')
    private val auth = "Basic " + Base64.encodeToString("${user.ifBlank { "opencode" }}:$password".toByteArray(), Base64.NO_WRAP)

    private fun open(path: String, method: String, readTimeoutMs: Int): HttpURLConnection {
        val c = URL(base + path).openConnection() as HttpURLConnection
        c.requestMethod = method
        c.connectTimeout = 8000
        c.readTimeout = readTimeoutMs
        c.setRequestProperty("Authorization", auth)
        c.setRequestProperty("Accept", "application/json")
        return c
    }

    private fun friendly(code: Int, body: String): String {
        if (code == 401) return "Contraseña incorrecta o sesión no autorizada (401)"
        val msg = try { JSONObject(body).optString("message") } catch (_: Exception) { "" }
        return if (msg.isNotBlank()) "HTTP $code: $msg" else "HTTP $code"
    }

    /** Para lo que hace pensar al modelo (la portada de un perfil): espera mucho más. */
    suspend fun postLento(path: String, body: JSONObject) = call("POST", path, body, 200_000)

    suspend fun call(method: String, path: String, body: JSONObject? = null, esperaMs: Int = 30_000): JSONObject? =
        withContext(Dispatchers.IO) {
            val c = open(path, method, esperaMs)
            try {
                if (body != null) {
                    c.doOutput = true
                    c.setRequestProperty("Content-Type", "application/json")
                    c.outputStream.use { it.write(body.toString().toByteArray(Charsets.UTF_8)) }
                }
                val code = c.responseCode
                val stream = if (code in 200..299) c.inputStream else c.errorStream
                val text = stream?.bufferedReader(Charsets.UTF_8)?.use { it.readText() } ?: ""
                if (code !in 200..299) throw ApiError(code, friendly(code, text))
                if (text.isBlank()) null else JSONObject(text)
            } finally {
                c.disconnect()
            }
        }

    /** Sube un archivo binario al servidor (POST con el contenido tal cual). */
    suspend fun putBytes(path: String, bytes: ByteArray): JSONObject? =
        withContext(Dispatchers.IO) {
            val c = open(path, "POST", 180_000)
            try {
                c.doOutput = true
                c.setRequestProperty("Content-Type", "application/octet-stream")
                c.setFixedLengthStreamingMode(bytes.size)
                c.outputStream.use { it.write(bytes) }
                val code = c.responseCode
                val stream = if (code in 200..299) c.inputStream else c.errorStream
                val text = stream?.bufferedReader(Charsets.UTF_8)?.use { it.readText() } ?: ""
                if (code !in 200..299) throw ApiError(code, friendly(code, text))
                if (text.isBlank()) null else JSONObject(text)
            } finally {
                c.disconnect()
            }
        }

    /** Descarga un archivo del servidor (por ejemplo, de /api/fs/read/...). */
    suspend fun getBytes(path: String): ByteArray =
        withContext(Dispatchers.IO) {
            val c = open(path, "GET", 120_000)
            try {
                c.setRequestProperty("Accept", "*/*")
                val code = c.responseCode
                if (code !in 200..299) {
                    val text = c.errorStream?.bufferedReader(Charsets.UTF_8)?.use { it.readText() } ?: ""
                    throw ApiError(code, friendly(code, text))
                }
                c.inputStream.use { it.readBytes() }
            } finally {
                c.disconnect()
            }
        }

    suspend fun put(path: String, body: JSONObject) = call("PUT", path, body)
    suspend fun get(path: String) = call("GET", path)
    suspend fun post(path: String, body: JSONObject? = null) = call("POST", path, body)
    suspend fun delete(path: String) = call("DELETE", path)
    suspend fun patch(path: String, body: JSONObject) = call("PATCH", path, body)

    /** true si algo contesta en esa dirección (cualquier respuesta HTTP, incluso 401). Espera poco. */
    suspend fun reachable(): Boolean = withContext(Dispatchers.IO) {
        try {
            val c = URL(base + "/api/info").openConnection() as HttpURLConnection
            c.connectTimeout = 4_000
            c.readTimeout = 4_000
            try {
                c.responseCode
                true
            } finally {
                c.disconnect()
            }
        } catch (_: Exception) {
            false
        }
    }

    /** true si el servidor contesta algo (incluso 401). Espera hasta ~70 s a que despierte. */
    suspend fun awake(): Boolean = withContext(Dispatchers.IO) {
        try {
            val c = URL(base + "/api/info").openConnection() as HttpURLConnection
            c.connectTimeout = 15_000
            c.readTimeout = 70_000
            c.setRequestProperty("Authorization", auth)
            try {
                c.responseCode
                true
            } finally {
                c.disconnect()
            }
        } catch (_: Exception) {
            false
        }
    }

    /** Flujo de eventos (SSE) de todo el servidor. Termina si se corta la conexión. */
    fun events(): Flow<JSONObject> = flow {
        val c = open("/api/event", "GET", 0)
        c.setRequestProperty("Accept", "text/event-stream")
        currentCoroutineContext()[Job]?.invokeOnCompletion { c.disconnect() }
        try {
            val code = c.responseCode
            if (code !in 200..299) throw ApiError(code, friendly(code, ""))
            c.inputStream.bufferedReader(Charsets.UTF_8).use { reader ->
                while (true) {
                    val line = reader.readLine() ?: break
                    if (!line.startsWith("data:")) continue
                    val payload = line.substring(5).trim()
                    if (payload.isEmpty()) continue
                    val obj = try { JSONObject(payload) } catch (_: Exception) { null }
                    if (obj != null) emit(obj)
                }
            }
        } finally {
            c.disconnect()
        }
    }.flowOn(Dispatchers.IO)

    companion object {
        fun enc(s: String): String = URLEncoder.encode(s, "UTF-8")
        /** Codifica un trozo de ruta (los espacios van como %20, no como +). */
        fun encPath(s: String): String = URLEncoder.encode(s, "UTF-8").replace("+", "%20")
        fun locationQuery(dir: String) = "location%5Bdirectory%5D=" + enc(dir)
    }
}

fun JSONObject.str(key: String, default: String = ""): String =
    if (has(key) && !isNull(key)) optString(key, default) else default

fun JSONObject.obj(key: String): JSONObject? = optJSONObject(key)
fun JSONObject.arr(key: String): JSONArray = optJSONArray(key) ?: JSONArray()

inline fun JSONArray.forEachObject(f: (JSONObject) -> Unit) {
    for (i in 0 until length()) optJSONObject(i)?.let(f)
}

inline fun <T> JSONArray.mapObjects(f: (JSONObject) -> T): List<T> {
    val out = ArrayList<T>(length())
    for (i in 0 until length()) optJSONObject(i)?.let { out.add(f(it)) }
    return out
}
