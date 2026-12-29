package com.diegovelandia.opencodemovil

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.os.Build
import android.os.IBinder
import androidx.core.app.NotificationCompat
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/** Estado compartido entre la app y el servicio de avisos. */
object Avisos {
    @Volatile var appVisible = false

    const val CANAL_FIJO = "vigilando"
    const val CANAL_AVISOS = "avisos"

    fun habilitado(c: Context) = Prefs.conexion(c).getBoolean("avisos", false)

    fun fijar(c: Context, on: Boolean) {
        Prefs.conexion(c).edit().putBoolean("avisos", on).apply()
        if (on) iniciar(c) else c.stopService(Intent(c, AvisosService::class.java))
    }

    fun iniciar(c: Context) {
        try {
            c.startForegroundService(Intent(c, AvisosService::class.java))
        } catch (_: Exception) {
            // Android puede negarlo si la app no está visible; se reintenta al abrirla.
        }
    }

    fun crearCanales(c: Context) {
        val nm = c.getSystemService(NotificationManager::class.java)
        nm.createNotificationChannel(NotificationChannel(CANAL_FIJO, "Conexión con el PC", NotificationManager.IMPORTANCE_MIN))
        nm.createNotificationChannel(NotificationChannel(CANAL_AVISOS, "Avisos del agente", NotificationManager.IMPORTANCE_HIGH))
    }
}

/** Mantiene abierto el flujo de eventos para avisar aunque la app esté cerrada o en segundo plano. */
class AvisosService : Service() {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private var job: Job? = null

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        Avisos.crearCanales(this)
        val abrir = PendingIntent.getActivity(this, 0, Intent(this, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        val n: Notification = NotificationCompat.Builder(this, Avisos.CANAL_FIJO)
            .setSmallIcon(android.R.drawable.stat_notify_sync_noanim)
            .setContentTitle("Wichi")
            .setContentText("Avisaré cuando el agente termine o pida permiso")
            .setContentIntent(abrir)
            .setOngoing(true)
            .build()
        if (Build.VERSION.SDK_INT >= 34) startForeground(1, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE) else startForeground(1, n)
        if (job?.isActive != true) job = scope.launch { vigilar() }
        return START_STICKY
    }

    override fun onDestroy() {
        scope.cancel()
        super.onDestroy()
    }

    private suspend fun vigilar() {
        val prefs = Prefs.conexion(this)
        var titulos = HashMap<String, String>()
        while (true) {
            val url = prefs.getString("url", "") ?: ""
            val pw = prefs.getString("password", "") ?: ""
            if (url.isBlank() || pw.isBlank()) { delay(10_000); continue }
            // Un servidor en la nube gratuito se duerme solo si nadie lo mantiene despierto: aquí no se vigila.
            if (url.startsWith("https://")) { delay(60_000); continue }
            // El motor de este teléfono avisa él mismo al terminar: no se le mantiene despierto desde aquí.
            if (url.trimEnd('/') == Servers.LOCAL_URL) { delay(60_000); continue }
            val api = Api(url, pw)
            try {
                api.events().collect { ev ->
                    val tipo = ev.str("type")
                    val data = ev.obj("data") ?: return@collect
                    val sid = data.str("sessionID")
                    when (tipo) {
                        "session.execution.succeeded", "session.execution.failed" -> {
                            if (Avisos.appVisible) return@collect
                            val t = titulos.getOrPut(sid) {
                                try { api.get("/api/session/$sid")?.obj("data")?.str("title") ?: "" } catch (_: Exception) { "" }
                            }.ifBlank { "tu sesión" }
                            avisar(sid.hashCode(), if (tipo.endsWith("succeeded")) "Terminó" else "Falló", t)
                        }
                        "permission.asked" -> {
                            if (Avisos.appVisible) return@collect
                            val req = data.obj("request") ?: data
                            avisar(("p" + req.str("id")).hashCode(), "El agente pide permiso", req.str("action").ifBlank { "Abre la app para responder" })
                        }
                    }
                }
            } catch (e: CancellationException) {
                throw e
            } catch (_: Throwable) {
            }
            delay(5_000)
        }
    }

    private fun avisar(id: Int, titulo: String, texto: String) {
        val abrir = PendingIntent.getActivity(this, id, Intent(this, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        val n = NotificationCompat.Builder(this, Avisos.CANAL_AVISOS)
            .setSmallIcon(android.R.drawable.stat_notify_chat)
            .setContentTitle(titulo)
            .setContentText(texto)
            .setContentIntent(abrir)
            .setAutoCancel(true)
            .build()
        getSystemService(NotificationManager::class.java).notify(id, n)
    }
}
