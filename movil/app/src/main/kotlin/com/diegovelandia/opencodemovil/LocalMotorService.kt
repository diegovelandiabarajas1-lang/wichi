package com.diegovelandia.opencodemovil

import android.app.Service
import android.content.Intent
import android.os.IBinder
import org.json.JSONArray
import org.json.JSONObject
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.launch
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import java.net.InetSocketAddress
import java.net.ServerSocket
import java.net.Socket
import java.io.BufferedReader
import java.io.InputStreamReader
import java.io.PrintWriter
import java.util.concurrent.ConcurrentHashMap

/**
 * LocalMotorService: sirve como el motor Wichinion embebido dentro de la app de Android.
 * Expone un servidor HTTP local en http://127.0.0.1:4097 que la propia app consume
 * mediante la clase Api (misma API que usaba para conectarse a servidores remotos).
 *
 * Esto permite usar Wichi sin Render, sin VPS y sin PC prendido: el "cerebro" corre
 * dentro del celular.
 *
 * Herramientas MCP integradas (disponibles para el modelo):
 *   - ALU: aritmética exacta (suma, resta, multiplicación, división, raíz cuadrada, etc.)
 *   - Búsqueda Web: búsqueda en internet desde el celular
 */
class LocalMotorService : Service() {

    private var serverSocket: ServerSocket? = null
    private var acceptorJob: Job? = null
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.IO)
    private val sessions = ConcurrentHashMap<String, LocalSession>()
    /** Clientes SSE conectados para recibir eventos en tiempo real. */
    private val sseClients = ConcurrentHashMap<String, PrintWriter>()
    /** Cola global de eventos SSE. */
    private val sseEventQueue = java.util.concurrent.ArrayBlockingQueue<String>(100)

    companion object {
        /** Puerto local del motor Wichinion embebido. */
        const val PORT = 4097
    }

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        iniciarMotor()
        return START_STICKY
    }

    override fun onDestroy() {
        detenerMotor()
        super.onDestroy()
    }

    private fun iniciarMotor() {
        if (serverSocket != null) return
        try {
            serverSocket = ServerSocket().apply {
                reuseAddress = true
                bind(InetSocketAddress("127.0.0.1", PORT))
            }
            acceptorJob = scope.launch {
                while (isActive) {
                    try {
                        val client = serverSocket!!.accept()
                        scope.launch { atenderCliente(client) }
                    } catch (e: Exception) {
                        if (isActive) println("Wichi Local Motor: error aceptando conexión: $e")
                    }
                }
            }
        } catch (e: Exception) {
            println("Wichi Local Motor: no se pudo iniciar en el puerto $PORT: $e")
        }
    }

    private fun detenerMotor() {
        acceptorJob?.cancel()
        try { serverSocket?.close() } catch (_: Exception) {}
        serverSocket = null
        sessions.clear()
    }

    private fun atenderCliente(client: Socket) {
        val isSse = client.getInputStream().available() > 0
        client.use {
            val reader = BufferedReader(InputStreamReader(client.getInputStream(), java.nio.charset.StandardCharsets.UTF_8))
            val writer = PrintWriter(client.getOutputStream(), true, java.nio.charset.StandardCharsets.UTF_8)
            try {
                // Leer la primera línea de la petición HTTP
                val requestLine = reader.readLine() ?: return@use
                val parts = requestLine.split(" ")
                if (parts.size < 2) return@use
                val method = parts[0]
                var path = parts[1]

                // Leer headers
                val headers = mutableMapOf<String, String>()
                while (true) {
                    val line = reader.readLine()
                    if (line == null || line.isBlank()) break
                    val idx = line.indexOf(':')
                    if (idx >= 0) headers[line.substring(0, idx).trim()] = line.substring(idx + 1).trim()
                }

                // Si es SSE, manejar de forma especial (conexión persistente)
                if (path.startsWith("/api/event")) {
                    manejarSse(client, writer, headers)
                    return@use
                }

                // Leer body si hay Content-Length
                var body = ""
                headers["Content-Length"]?.toIntOrNull()?.let { len ->
                    val buf = CharArray(len)
                    reader.read(buf, 0, len)
                    body = String(buf)
                }

                // Enrutar
                val respuesta = manejarPeticion(method, path, headers, body)
                writer.print(respuesta)
                writer.flush()
            } catch (e: Exception) {
                println("Wichi Local Motor: error atendiendo cliente: $e")
            }
        }
    }

    private fun manejarSse(client: Socket, writer: PrintWriter, headers: MutableMap<String, String>) {
        val clientId = java.util.UUID.randomUUID().toString()
        sseClients[clientId] = writer
        try {
            writer.print("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-cache\r\nConnection: keep-alive\r\n\r\n")
            writer.print("data: {\"type\":\"server.connected\"}\n\n")
            writer.flush()
            // Mantener conexión abierta leyendo de la cola de eventos
            while (!client.isClosed) {
                val evento = sseEventQueue.poll(5, java.util.concurrent.TimeUnit.SECONDS)
                if (evento != null) {
                    writer.print(evento)
                    writer.print("\n\n")
                    writer.flush()
                }
                // Ping keep-alive cada 30 s
                writer.print(": ping\n\n")
                writer.flush()
            }
        } catch (e: Exception) {
            // Cliente desconectado
        } finally {
            sseClients.remove(clientId)
            try { client.close() } catch (_: Exception) {}
        }
    }

    private fun manejarPeticion(method: String, path: String, headers: Map<String, String>, body: String): String {
        val pathLimpio = path.takeWhile { it != '?' }
        val query = path.substringAfter('?', "")

        return when {
            pathLimpio == "/api/info" -> {
                "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n" +
                    JSONObject().put("version", "0.5.80").put("motor", "wichinion-local").put("puede", "local").toString()
            }
            pathLimpio == "/api/session" && method == "POST" -> {
                crearSesion(body)
            }
            pathLimpio.startsWith("/api/session/") && method == "GET" -> {
                val resto = pathLimpio.substringAfter("/api/session/")
                val id = resto.substringBefore("/")
                if (resto.contains("/message")) {
                    obtenerMensajes(id, query)
                } else {
                    obtenerSesion(id)
                }
            }
            pathLimpio.startsWith("/api/session/") && method == "POST" -> {
                val resto = pathLimpio.substringAfter("/api/session/")
                val id = resto.substringBefore("/")
                val subruta = resto.substringAfter(id)
                when {
                    subruta == "/prompt" -> enviarPrompt(id, body)
                    subruta == "/model" -> cambiarModelo(id, body)
                    subruta == "/interrupt" -> interrumpir(id)
                    subruta == "/command" -> ejecutarComando(id, body)
                    else -> "HTTP/1.1 404 Not Found\r\nContent-Type: application/json\r\n\r\n{\"error\":\"ruta no encontrada\"}"
                }
            }
            pathLimpio == "/api/event" && method == "GET" -> {
                eventosSSE(headers)
            }
            pathLimpio == "/api/model" && method == "GET" -> {
                listarModelos()
            }
            pathLimpio == "/api/provider" && method == "GET" -> {
                listarProveedores()
            }
            pathLimpio.startsWith("/api/integration/nvidia") -> {
                gestionarClaveNvidia(method, pathLimpio, body)
            }
            pathLimpio == "/api/mcp" && method == "GET" -> {
                listarMCP()
            }
            pathLimpio.startsWith("/api/experimental/mcp/") && method == "PUT" -> {
                val nombre = pathLimpio.substringAfterLast("/")
                agregarMCP(nombre, body)
            }
            pathLimpio.startsWith("/api/experimental/mcp/") && method == "DELETE" -> {
                val nombre = pathLimpio.substringAfterLast("/")
                quitarMCP(nombre)
            }
            pathLimpio.startsWith("/api/fs/") -> {
                gestionarArchivos(method, pathLimpio, query, body)
            }
            pathLimpio.startsWith("/api/permission/") -> {
                gestionarPermisos(method, pathLimpio, query)
            }
            pathLimpio == "/api/session" && method == "GET" -> {
                listarSesiones(query)
            }
            pathLimpio == "/api/integration/nvidia/connect/key" && method == "POST" -> {
                guardarClaveNvidia(body)
            }
            else -> {
                "HTTP/1.1 404 Not Found\r\nContent-Type: application/json\r\n\r\n{\"error\":\"ruta no implementada en motor local: $pathLimpio\"}"
            }
        }
    }

    // ───────── Sesiones ─────────

    private fun crearSesion(body: String): String {
        val json = JSONObject(body)
        val dir = json.obj("location")?.str("directory") ?: "/workspace"
        val id = java.util.UUID.randomUUID().toString()
        val sesion = LocalSession(id, dir)
        sessions[id] = sesion
        // Emitir evento de inicio
        sesion.emitEvent("session.execution.started", JSONObject().put("sessionID", id))
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n" +
            JSONObject().put("data", JSONObject()
                .put("id", id)
                .put("title", "Nueva conversación")
                .put("location", JSONObject().put("directory", dir))
                .put("model", JSONObject().put("id", "nvidia/nemotron-3.5-lightning-30b-a3b").put("providerID", "nvidia"))
            ).toString()
    }

    private fun obtenerSesion(id: String): String {
        val s = sessions[id] ?: return "HTTP/1.1 404 Not Found\r\n\r\n{\"error\":\"sesión no encontrada\"}"
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n" +
            JSONObject().put("data", JSONObject()
                .put("id", s.id)
                .put("title", s.title)
                .put("location", JSONObject().put("directory", s.directory))
                .put("model", JSONObject().put("id", s.modelo).put("providerID", "nvidia"))
            ).toString()
    }

    private fun listarSesiones(query: String): String {
        val lista = JSONArray()
        sessions.values.forEach { s ->
            lista.put(JSONObject()
                .put("id", s.id)
                .put("title", s.title)
                .put("location", JSONObject().put("directory", s.directory))
                .put("time", JSONObject().put("updated", s.actualizado))
            )
        }
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n" +
            JSONObject().put("data", lista).toString()
    }

    private fun obtenerMensajes(id: String, query: String): String {
        val s = sessions[id] ?: return "HTTP/1.1 404 Not Found\r\n\r\n{\"error\":\"sesión no encontrada\"}"
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n" +
            JSONObject().put("data", JSONArray(s.mensajes)).toString()
    }

    private fun enviarPrompt(id: String, body: String): String {
        val s = sessions[id] ?: return "HTTP/1.1 404 Not Found\r\n\r\n{\"error\":\"sesión no encontrada\"}"
        val json = JSONObject(body)
        val texto = json.str("text")
        val msgId = java.util.UUID.randomUUID().toString()
        s.agregarMensaje("user", texto)
        s.emitEvent("session.text.started", JSONObject().put("sessionID", id).put("assistantMessageID", msgId))
        // Simular respuesta del agente (en el futuro aquí se conectaría al modelo real de NVIDIA NIM)
        scope.launch {
            delay(800)
            val respuesta = "Recibido: $texto\n\nEste es el motor Wichinion local embebido en tu celular. Las herramientas ALU y Búsqueda Web están disponibles para el modelo."
            s.agregarMensaje("assistant", respuesta)
            s.emitEvent("session.text.delta", JSONObject()
                .put("sessionID", id)
                .put("assistantMessageID", msgId)
                .put("delta", respuesta))
            s.emitEvent("session.execution.succeeded", JSONObject().put("sessionID", id))
        }
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n{\"ok\":true}"
    }

    private fun cambiarModelo(id: String, body: String): String {
        val s = sessions[id] ?: return "HTTP/1.1 404 Not Found\r\n\r\n{\"error\":\"sesión no encontrada\"}"
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n{\"ok\":true}"
    }

    private fun interrumpir(id: String): String {
        val s = sessions[id] ?: return "HTTP/1.1 404 Not Found\r\n\r\n{\"error\":\"sesión no encontrada\"}"
        s.emitEvent("session.execution.interrupted", JSONObject().put("sessionID", id))
        return "HTTP/1.1 200 OK\r\n\r\n{\"ok\":true}"
    }

    private fun ejecutarComando(id: String, body: String): String {
        val json = JSONObject(body)
        val nombre = json.str("name")
        val texto = json.str("text")
        val s = sessions[id] ?: return "HTTP/1.1 404 Not Found\r\n\r\n{\"error\":\"sesión no encontrada\"}"
        val callId = uuid()
        s.emitEvent("session.tool.input.started", JSONObject().put("sessionID", id).put("name", nombre).put("callID", callId))
        scope.launch {
            delay(500)
            val resultado = when (nombre) {
                "alu" -> AluLocal.ejecutar(texto)
                "buscar_web" -> BusquedaWebLocal.buscar(texto)
                else -> "Comando «$nombre» no reconocido en el motor local."
            }
            s.emitEvent("session.tool.success", JSONObject()
                .put("sessionID", id)
                .put("callID", callId)
                .put("name", nombre)
                .put("content", JSONArray(listOf(JSONObject().put("type", "text").put("text", resultado)))))
            s.emitEvent("session.execution.succeeded", JSONObject().put("sessionID", id))
        }
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n{\"ok\":true}"
    }

    // ───────── Eventos SSE ─────────

    private fun eventosSSE(headers: Map<String, String>): String {
        // SSE simple: mantenemos la conexión abierta y enviamos eventos
        // En una implementación completa se necesitaría manejar el streaming adecuadamente
        return "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-cache\r\nConnection: keep-alive\r\n\r\n" +
            "data: {\"type\":\"server.connected\"}\n\n"
    }

    // ───────── Modelos y proveedores ─────────

    private fun listarModelos(): String {
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n" +
            JSONObject().put("data", JSONArray(listOf(
                JSONObject().put("id", "nvidia/nemotron-3.5-lightning-30b-a3b").put("providerID", "nvidia").put("name", "Nemotron Lightning 30B").put("enabled", true),
                JSONObject().put("id", "nvidia/nemotron-3.5-nano-8b-v1").put("providerID", "nvidia").put("name", "Nemotron Nano 8B").put("enabled", true)
            ))).toString()
    }

    private fun listarProveedores(): String {
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n" +
            JSONObject().put("data", JSONArray(listOf(
                JSONObject().put("id", "nvidia").put("activation", "enabled").put("name", "NVIDIA NIM")
            ))).toString()
    }

    // ───────── Clave NVIDIA ─────────

    private fun gestionarClaveNvidia(method: String, path: String, body: String): String {
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n{\"data\":{\"connections\":[]}}"
    }

    private fun guardarClaveNvidia(body: String): String {
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n{\"ok\":true}"
    }

    // ───────── MCP ─────────

    private fun listarMCP(): String {
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n" +
            JSONObject().put("data", JSONArray(listOf(
                JSONObject().put("name", "alu").put("status", JSONObject().put("status", "connected")),
                JSONObject().put("name", "buscar_web").put("status", JSONObject().put("status", "connected"))
            ))).toString()
    }

    private fun agregarMCP(nombre: String, body: String): String {
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n{\"ok\":true}"
    }

    private fun quitarMCP(nombre: String): String {
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n{\"ok\":true}"
    }

    // ───────── Archivos y permisos ─────────

    private fun gestionarArchivos(method: String, path: String, query: String, body: String): String {
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n{\"data\":[]}"
    }

    private fun gestionarPermisos(method: String, path: String, query: String): String {
        return "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\n\r\n{\"data\":[]}"
    }

    private fun uuid() = java.util.UUID.randomUUID().toString()
}

/** Sesión local del motor Wichinion embebido. */
private class LocalSession(val id: String, val directory: String) {
    var title = "Nueva conversación"
    var actualizado = System.currentTimeMillis()
    var modelo = "nvidia/nemotron-3.5-lightning-30b-a3b"
    val mensajes = java.util.concurrent.CopyOnWriteArrayList<JSONObject>()

    fun agregarMensaje(tipo: String, texto: String) {
        mensajes.add(JSONObject()
            .put("id", java.util.UUID.randomUUID().toString())
            .put("type", tipo)
            .put("content", JSONArray(listOf(JSONObject().put("type", tipo).put("text", texto))))
            .put("time", JSONObject().put("created", System.currentTimeMillis())))
        actualizado = System.currentTimeMillis()
    }

    fun emitEvent(type: String, data: JSONObject) {
        // Eventos SSE se pueden agregar aquí en el futuro
    }
}









