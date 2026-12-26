package com.diegovelandia.opencodemovil

import android.content.SharedPreferences
import android.net.Uri
import org.json.JSONArray
import org.json.JSONObject

/** Un servidor Wichinion.
 * kind: «local» (Wichinion embebido en este teléfono), «pc» (tu PC vía Tailscale) o «vps» (servidor propio). */
data class Server(val name: String, val url: String = "http://127.0.0.1:4097", val password: String, val kind: String = "local", val user: String = "opencode")

object Servers {
    const val LOCAL_URL = "http://127.0.0.1:4097"

    fun load(prefs: SharedPreferences): List<Server> {
        val out = ArrayList<Server>()
        try {
            val arr = JSONArray(prefs.getString("servidores", "[]"))
            for (i in 0 until arr.length()) {
                val o = arr.getJSONObject(i)
                val k = o.optString("kind", "local")
                if (k != "local" && k != "pc" && k != "vps") continue
                out.add(Server(o.optString("name"), o.optString("url", LOCAL_URL), o.optString("password"), k, o.optString("user", "opencode").ifBlank { "opencode" }))
            }
        } catch (_: Exception) {
        }
        // Siempre asegurar al menos el servidor local por defecto si no hay ninguno.
        if (out.isEmpty()) {
            val pw = prefs.getString("local_password", "") ?: ""
            out.add(Server("Wichi Local", LOCAL_URL, pw, "local", "opencode"))
        }
        return out
    }

    fun save(prefs: SharedPreferences, list: List<Server>) {
        val arr = JSONArray()
        list.forEach { arr.put(JSONObject().put("name", it.name).put("url", it.url).put("password", it.password).put("kind", it.kind).put("user", it.user)) }
        prefs.edit().putString("servidores", arr.toString()).apply()
    }

    fun defaultName(url: String): String =
        try { Uri.parse(url).host ?: url } catch (_: Exception) { url }

    /** El enlace QR para conectar otro dispositivo a este Wichinion (incluye su contraseña). */
    fun link(s: Server): String =
        "opencodemovil://conectar?u=" + Uri.encode(s.url) + "&p=" + Uri.encode(s.password) + "&n=" + Uri.encode(s.name) + "&k=" + s.kind + (if (s.user != "opencode") "&w=" + Uri.encode(s.user) else "")

    /** opencodemovil://conectar?u=<url>&p=<contraseña>&n=<nombre>&k=<local|pc|vps>&w=<usuario> (lo que lleva el QR). */
    fun parseLink(text: String): Server? {
        return try {
            val u = Uri.parse(text.trim())
            if (u.scheme != "opencodemovil") return null
            val url = u.getQueryParameter("u") ?: return null
            val pw = u.getQueryParameter("p") ?: return null
            val k = u.getQueryParameter("k") ?: "local"
            Server(u.getQueryParameter("n")?.ifBlank { null } ?: defaultName(url), url, pw, k, u.getQueryParameter("w")?.ifBlank { null } ?: "opencode")
        } catch (_: Exception) {
            null
        }
    }

    /** Tipo legible para mostrar al usuario. */
    fun tipoLabel(kind: String): String = when (kind) {
        "local" -> "Este celular"
        "pc" -> "Mi PC (Tailscale)"
        "vps" -> "Mi VPS"
        else -> kind
    }
}
