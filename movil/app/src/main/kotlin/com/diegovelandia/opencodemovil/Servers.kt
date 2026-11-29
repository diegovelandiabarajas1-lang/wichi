package com.diegovelandia.opencodemovil

import android.content.SharedPreferences
import android.net.Uri
import org.json.JSONArray
import org.json.JSONObject

/** Un backend guardado (un PC, o más adelante un servidor 24/7). */
/** kind: «cowork» (servidor en la nube: Render) o «vps» (el VPS propio del usuario). user: el usuario de Wichinion (el nombre de la cuenta; «opencode» en los servidores de siempre). */
data class Server(val name: String, val url: String, val password: String, val kind: String = "cowork", val user: String = "opencode")

object Servers {
    fun load(prefs: SharedPreferences): List<Server> {
        val out = ArrayList<Server>()
        try {
            val arr = JSONArray(prefs.getString("servidores", "[]"))
            for (i in 0 until arr.length()) {
                val o = arr.getJSONObject(i)
                // «local» (el PC del usuario) ya no existe: esas cuentas pasan a ser «Mi VPS» (se conservan, no se borran).
                val k = o.optString("kind", "cowork").let { if (it == "cowork") "cowork" else "vps" }
                out.add(Server(o.optString("name"), o.optString("url"), o.optString("password"), k, o.optString("user", "opencode").ifBlank { "opencode" }))
            }
        } catch (_: Exception) {
        }
        // Migración: la conexión única de versiones anteriores pasa a ser el primer servidor guardado.
        val oldUrl = prefs.getString("url", "") ?: ""
        val oldPw = prefs.getString("password", "") ?: ""
        if (out.isEmpty() && oldUrl.isNotBlank() && oldPw.isNotBlank()) out.add(Server(defaultName(oldUrl), oldUrl, oldPw, if (oldUrl.startsWith("https://")) "cowork" else "vps"))
        return out
    }

    fun save(prefs: SharedPreferences, list: List<Server>) {
        val arr = JSONArray()
        list.forEach { arr.put(JSONObject().put("name", it.name).put("url", it.url).put("password", it.password).put("kind", it.kind).put("user", it.user)) }
        prefs.edit().putString("servidores", arr.toString()).apply()
    }

    fun defaultName(url: String): String =
        try { Uri.parse(url).host ?: url } catch (_: Exception) { url }

    /** El enlace que lleva el QR de un servidor (incluye su contraseña: mostrarlo solo a quien debe conectarse). */
    fun link(s: Server): String =
        "opencodemovil://conectar?u=" + Uri.encode(s.url) + "&p=" + Uri.encode(s.password) + "&n=" + Uri.encode(s.name) + "&k=" + s.kind + (if (s.user != "opencode") "&w=" + Uri.encode(s.user) else "")

    /** opencodemovil://conectar?u=<url>&p=<contraseña>&n=<nombre>&k=<cowork|vps>&w=<usuario> (lo que lleva el QR). */
    fun parseLink(text: String): Server? {
        return try {
            val u = Uri.parse(text.trim())
            if (u.scheme != "opencodemovil") return null
            val url = u.getQueryParameter("u") ?: return null
            val pw = u.getQueryParameter("p") ?: return null
            Server(u.getQueryParameter("n")?.ifBlank { null } ?: defaultName(url), url, pw, if (u.getQueryParameter("k") == "cowork") "cowork" else "vps", u.getQueryParameter("w")?.ifBlank { null } ?: "opencode")
        } catch (_: Exception) {
            null
        }
    }
}
