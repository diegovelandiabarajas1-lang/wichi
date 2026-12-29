package com.diegovelandia.opencodemovil

import android.app.Application
import android.content.Context
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import org.json.JSONObject
import android.net.Uri
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.util.Base64
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.ByteArrayOutputStream

data class SessionInfo(
    val id: String,
    val title: String,
    val updated: Long,
    val directory: String,
    val model: String,
    val archived: Boolean = false,
    val agent: String = "",
    /** Modo de la conversación: "plan" (solo lectura), "auto" (ejecuta todo sin preguntar) o "" (Build, el normal). */
    val modo: String = "",
    /** Modo Equipo (orquestador + hasta 5 agentes): apagado por defecto. */
    val equipo: Boolean = false,
)

/** Un agente de Wichi (de fábrica o de tu perfil) que se puede elegir en la conversación. */
data class AgenteOpcion(val id: String, val nombre: String, val descripcion: String)

data class ModelInfo(val id: String, val providerID: String, val name: String)

data class Attachment(val name: String, val mime: String, val dataUri: String?, val inlineText: String?, val uri: Uri? = null)

data class PermissionReq(
    val id: String,
    val sessionID: String,
    val action: String,
    val resources: List<String>,
    val message: String,
)

sealed class ChatItem {
    abstract val key: String

    data class User(override val key: String, val text: String, val files: List<String> = emptyList()) : ChatItem()
    data class Text(override val key: String, val text: String) : ChatItem()
    data class Reasoning(override val key: String, val text: String) : ChatItem()
    data class Tool(override val key: String, val name: String, val status: String, val detail: String, val summary: String = "") : ChatItem()
    data class Note(override val key: String, val text: String) : ChatItem()
}

sealed class Screen {
    data object Connect : Screen()
    data object Sessions : Screen()
    data class Chat(val id: String) : Screen()
    data object Settings : Screen()
    data object Home : Screen()
    data object Setup : Screen()
    data object Usage : Screen()
    /** «Hola, crea una cuenta» / «Iniciar sesión». */
    data object Account : Screen()
    /** Conectar a tu propio Wichi de PC vía Tailscale. */
    data object ConectarPc : Screen()
}

class AppViewModel(app: Application) : AndroidViewModel(app) {
    /** Modo de voz tipo asistente («Hablar con Wichi»). */
    val voz = Voz(app, this)
    val hey = HeyWichi(app, this)
    val identidad = Identidad(app, this)
    /** Lo último dictado por voz y el perfil de quien lo dijo. */
    var porVoz: Pair<String, String?>? = null

    /** Novedades desde la última versión vista (0.5.56): se llena una sola vez, al arrancar, sin bloquear la app. */
    var novedades by mutableStateOf<List<Novedades.Release>>(emptyList())

    init {
        viewModelScope.launch {
            try {
                novedades = Novedades.pendientes(app)
            } catch (_: Throwable) {
                // Sin internet o lo que sea: no se muestra el aviso esta vez, nada más.
            }
        }
    }

    /** Se llama al cerrar el aviso de novedades (ya se marcó la versión como vista al consultarla). */
    fun cerrarNovedades() { novedades = emptyList() }

    override fun onCleared() {
        hey.parar()
        voz.liberar()
        super.onCleared()
    }

    // ───────── Acciones del teléfono pedidas por el agente en el chat escrito ─────────
    /** La acción que espera tu «Sí» o «No» (se muestra como un aviso sobre el chat). */
    var accionChat by mutableStateOf<Accion?>(null)
    private val colaChat = kotlin.collections.ArrayDeque<Accion>()
    private var ultimaAccionada: String? = null
    private val sesionesConProtocolo = HashSet<String>()

    /** Cuando el agente termina: si su respuesta trae líneas «ACCION:», las prepara una por una (cada una con tu permiso), igual que por voz. */
    private fun accionesDelChat() {
        if (voz.activo || accionChat != null) return
        val ultimo = items.lastOrNull { it is ChatItem.Text } as? ChatItem.Text ?: return
        if (ultimo.key == ultimaAccionada) return
        ultimaAccionada = ultimo.key
        val frases = Acciones.separarAcciones(ultimo.text).second
        if (frases.isEmpty()) return
        colaChat.clear()
        frases.mapNotNull { Acciones.interpretar(getApplication(), it) }.forEach { colaChat.add(it) }
        siguienteAccionChat()
    }

    private fun siguienteAccionChat() {
        while (true) {
            val a = colaChat.removeFirstOrNull() ?: run { accionChat = null; return }
            if (a.soloDecir) { avisoAccion(a.pregunta); continue }
            if (!a.confirmar) { ejecutarAccionChat(a); continue }
            accionChat = a
            return
        }
    }

    fun responderAccionChat(si: Boolean) {
        val a = accionChat ?: return
        accionChat = null
        if (!si) { colaChat.clear(); return }
        ejecutarAccionChat(a) { siguienteAccionChat() }
    }

    private fun avisoAccion(t: String) {
        if (t.isNotBlank()) android.widget.Toast.makeText(getApplication(), t, android.widget.Toast.LENGTH_LONG).show()
    }

    private fun ejecutarAccionChat(a: Accion, luego: () -> Unit = {}) {
        viewModelScope.launch {
            val ok = try { a.ejecutar(getApplication()) } catch (_: Exception) { false }
            avisoAccion(if (ok) (a.dicho ?: a.listo) else (a.dicho ?: "No pude hacerlo en este teléfono."))
            luego()
        }
    }

    private val prefs = Prefs.conexion(app)   // cifrado con el Keystore de Android (ver Prefs.kt)

    // ───────── Cuenta de Wichi (nombre + contraseña = usuario y contraseña de Wichinion), solo en este teléfono ─────────
    private fun cargarUsuario(): Usuario? {
        val n = prefs.getString("cuenta_nombre", "") ?: ""
        val c = prefs.getString("cuenta_clave", "") ?: ""
        return if (n.isNotBlank() && c.isNotBlank()) Usuario(n, c) else null
    }
    var usuario by mutableStateOf(cargarUsuario())
    var cuentaError by mutableStateOf<String?>(null)

    private fun guardarUsuario(u: Usuario) {
        prefs.edit().putString("cuenta_nombre", u.nombre).putString("cuenta_clave", u.clave).apply()
        usuario = u
        cuentaError = null
        screen = Screen.Home
    }

    /** Crea la cuenta (con repetir contraseña) y pasa a «¿Dónde lo hospedamos?». */
    fun crearCuenta(nombre: String, clave: String, repetir: String): Boolean {
        val err = Cuenta.validar(nombre, clave, repetir)
        if (err != null) { cuentaError = err; return false }
        guardarUsuario(Usuario(nombre.trim(), clave)); return true
    }

    /** Iniciar sesión: solo nombre y contraseña. Si ya hay una cuenta en este teléfono deben coincidir; si no, se usan como credenciales de tu Wichinion. */
    fun iniciarSesion(nombre: String, clave: String): Boolean {
        val err = Cuenta.validar(nombre, clave)
        if (err != null) { cuentaError = err; return false }
        val u = usuario
        if (u != null && (u.nombre != nombre.trim() || u.clave != clave)) { cuentaError = "El nombre o la contraseña no coinciden con la cuenta de este teléfono."; return false }
        guardarUsuario(Usuario(nombre.trim(), clave)); return true
    }

    /** Cierra la sesión: olvida la cuenta de este teléfono (no borra tus servidores guardados). */
    fun cerrarSesion() {
        prefs.edit().remove("cuenta_nombre").remove("cuenta_clave").apply()
        usuario = null
        disconnect()
        screen = Screen.Account
    }

    var screen by mutableStateOf<Screen>(Screen.Connect)
    var api by mutableStateOf<Api?>(null)
    var serverUrl by mutableStateOf(prefs.getString("url", Servers.LOCAL_URL) ?: Servers.LOCAL_URL)
    var password by mutableStateOf(prefs.getString("password", "") ?: "")
    var serverName by mutableStateOf("Wichi Local")
    var serverKind by mutableStateOf("local")
    /** El usuario con el que se conecta al servidor activo («opencode» salvo en tu propio Wichinion). */
    var serverUser by mutableStateOf("opencode")
    /** Modo para el que falta configurar el servidor (muestra el asistente guiado). */
    var setupKind by mutableStateOf<String?>(null)
    /** Carpeta de una sesión nueva que se creará en cuanto conecte el servidor elegido. */
    private var pendingNewDir: String? = null
    /** null = aún no se sabe; true = el servidor no tiene clave de NVIDIA; false = ya la tiene. */
    var needsKey by mutableStateOf<Boolean?>(null)
    /** La pantalla de bienvenida (guía de la clave) se puede omitir con «Ahora no». */
    var welcomeDismissed by mutableStateOf(false)
    /** Cada vez que sube, se abre el panel lateral. */
    var drawerRequest by mutableStateOf(0)
    /** Mientras la app devuelve la clave guardada a un servidor reiniciado, no se muestra la bienvenida. */
    var restaurandoClave by mutableStateOf(false)
    /** Avisos de lo que se restauró tras un reinicio del servidor (se muestran una vez). */
    var restauroClave by mutableStateOf(false)
    var restauroChats by mutableStateOf(0)
    private var restaurando = false
    private val yaIntentadas = HashSet<String>()
    /** true si la clave del servidor la puso esta app. Con clave de NVIDIA en el servidor, la app crea las sesiones con un modelo de NVIDIA (si no, el servidor podría usar otro proveedor sin créditos). */
    private var appManagedKey = false
    private var preferredModel: ModelInfo? = null
    /** Mensaje que no se pudo enviar por falta de clave; se reenvía al guardarla. */
    private var pendingText: String? = null
    /** Aviso de que la clave se guardó (se muestra una vez en el chat). */
    var keySavedNote by mutableStateOf(false)
    var servers by mutableStateOf(Servers.load(prefs))
    var connecting by mutableStateOf(false)
    /** true si el servidor/motor local está respondiendo. */
    val servidorEncendido get() = api != null && !offline && !connecting
    var error by mutableStateOf<String?>(null)

    var sessions by mutableStateOf<List<SessionInfo>>(emptyList())
    var loadingSessions by mutableStateOf(false)

    var current by mutableStateOf<SessionInfo?>(null)
    val items = mutableStateListOf<ChatItem>()
    var busy by mutableStateOf(false)
    var tokensLine by mutableStateOf("")
    val permissions = mutableStateListOf<PermissionReq>()
    var models by mutableStateOf<List<ModelInfo>>(emptyList())
    var commands by mutableStateOf<List<Pair<String, String>>>(emptyList())

    private var eventsJob: Job? = null
    private var lastDirectory by mutableStateOf(prefs.getString("dir", "/workspace") ?: "/workspace")
    val defaultDirectory get() = lastDirectory

    init {
        // Siempre asegurar al menos el servidor local por defecto.
        if (servers.isEmpty()) {
            val pw = prefs.getString("local_password", "") ?: ""
            val local = Server("Wichi Local", Servers.LOCAL_URL, pw, "local", "opencode")
            servers = listOf(local)
            Servers.save(prefs, servers)
        }
        servers.firstOrNull { it.url == serverUrl }?.let { serverName = it.name; serverKind = it.kind; serverUser = it.user }
        serverName = servers.firstOrNull { it.url == serverUrl }?.name ?: "Wichi Local"
        serverKind = servers.firstOrNull { it.url == serverUrl }?.kind ?: "local"
        // La cuenta local usa la contraseña generada en este teléfono: es la única que el motor acepta.
        val claveLocal = LocalMotorService.tokenLocal(app)
        servers = servers.map { if (esMotorLocal(it.url)) it.copy(password = claveLocal) else it }
        Servers.save(prefs, servers)
        if (esMotorLocal(serverUrl)) { password = claveLocal; serverUser = "opencode" }
        // Iniciar el motor Wichinion local embebido en este celular.
        iniciarMotorLocal()
        if (serverUrl.isNotBlank() && password.isNotBlank()) connect()
        else if (servers.isEmpty()) screen = if (usuario == null) Screen.Account else Screen.Home
    }

    /** Inicia el servicio de Wichinion local embebido en el celular (corre en 127.0.0.1:4097). */
    private fun iniciarMotorLocal() {
        try {
            val intent = android.content.Intent(getApplication<Application>(), LocalMotorService::class.java)
            getApplication<Application>().startService(intent)
        } catch (_: Exception) {
            // Si no se puede iniciar, la app seguirá intentando conectar y fallará con un mensaje claro.
        }
    }

    /** true cuando se perdió el contacto con el motor local (se muestra una franja, no un aviso). */
    private var offlineState by mutableStateOf(false)
    var offline: Boolean
        get() = offlineState
        set(value) {
            if (value && !offlineState) pcOffDialog = true
            if (!value) pcOffDialog = false
            offlineState = value
        }

    /** Ventana «El motor local no está disponible». */
    var pcOffDialog by mutableStateOf(false)

    private fun isNetwork(e: Throwable) =
        e is java.io.IOException && e !is java.io.FileNotFoundException

    fun fail(e: Throwable) {
        if (e !is ApiError && isNetwork(e)) {
            offline = true
            if (screen == Screen.Connect) {
                error = if (serverKind == "pc") "No pude conectar con tu PC. Enciende Wichi en el PC y comprueba que estén en la misma red o con Tailscale abierto. Si cambió de dirección, vuelve a escanear el QR."
                else "No se pudo conectar al motor local en $serverUrl. Asegúrate de que Wichi esté ejecutándose en este celular."
            }
            return
        }
        error = when (e) {
            is ApiError -> e.message
            else -> e.message ?: e.javaClass.simpleName
        }
    }

    /** Al volver la app a primer plano: reconectar los eventos y refrescar lo que se ve. */
    fun onForeground() {
        iniciarMotorLocal()   // se apaga solo al dejar la app: aquí vuelve
        val a = api ?: return
        viewModelScope.launch {
            if (esMotorLocal(a.base)) { var intentos = 0; while (intentos++ < 20 && !a.reachable()) delay(250) }
            if (api !== a) return@launch
            if (needsKey == null) checkKey()
            startEvents()
            val c = current
            if (c != null) refreshChat(c.id) else loadSessions()
        }
    }

    // ───────── Conexión ─────────

    private fun esMotorLocal(url: String) = url.trim().trimEnd('/') == Servers.LOCAL_URL

    fun connect() {
        if (esMotorLocal(serverUrl)) { password = LocalMotorService.tokenLocal(getApplication()); serverUser = "opencode" }
        val a = Api(serverUrl, password, serverUser)
        connecting = true
        error = null
        viewModelScope.launch {
            try {
                // El motor de este teléfono puede tardar un instante en abrir el puerto.
                if (esMotorLocal(a.base)) { var intentos = 0; while (intentos++ < 20 && !a.reachable()) delay(250) }
                a.get("/api/info")
                api = a
                offline = false
                prefs.edit().putString("url", a.base).putString("password", password).apply()
                serverUrl = a.base
                val nombre = serverName.ifBlank { "Wichi Local" }
                servers = servers.filterNot { it.url == a.base } + Server(nombre, a.base, password, serverKind, serverUser)
                Servers.save(prefs, servers)
                serverName = nombre
                screen = Screen.Home
                startEvents()
                loadSessions()
                checkKeyNow()
                pendingNewDir?.let { d -> pendingNewDir = null; newSession(d) }
            } catch (e: Throwable) {
                pendingNewDir = null
                screen = Screen.Connect
                fail(e)
            } finally {
                connecting = false
            }
        }
    }

    fun pickServer(s: Server) {
        serverKind = s.kind
        serverUser = s.user
        serverName = s.name
        serverUrl = s.url
        password = s.password
        connect()
    }

    /** Crear una sesión: usa el servidor local embebido en este celular. */
    fun startSession(directory: String) {
        lastDirectory = directory
        prefs.edit().putString("dir", directory).apply()
        // Vinculado a un PC: las conversaciones nuevas van a ese PC. Sin vincular, al motor de este celular.
        if (api != null && serverKind == "pc") { newSession(directory); return }
        val destino = servers.firstOrNull { it.kind == "local" }
        if (destino == null) { pendingNewDir = directory; return }
        if (api != null && serverUrl == destino.url) { newSession(directory); return }
        pendingNewDir = directory
        pickServer(destino)
    }

    /** Crea una sesión en una cuenta concreta (el nombre lo puso la persona; el modo solo es el tipo). */
    fun startSessionOn(destino: Server, directory: String) {
        lastDirectory = directory
        prefs.edit().putString("dir", directory).apply()
        if (api != null && serverUrl == destino.url) { newSession(directory); return }
        pendingNewDir = directory
        pickServer(destino)
    }

    /** Un nombre de cuenta que no se repita: «Casa», «Casa 2», «Casa 3»… */
    fun nombreLibre(base: String, ignorar: Server? = null): String {
        val b = base.trim()
        val usados = servers.filter { it != ignorar }.map { it.name.trim().lowercase() }.toSet()
        if (b.lowercase() !in usados) return b
        var n = 2
        while ("$b $n".lowercase() in usados) n++
        return "$b $n"
    }

    /** Añade una cuenta local (Wichinion embebido en este celular). */
    fun addAccountLocal(nombre: String, url: String, pw: String) {
        val limpia = url.trim().let { if (it.startsWith("http")) it else "http://$it" }.trimEnd('/')
        val nombreFinal = nombreLibre(nombre.ifBlank { Servers.defaultName(limpia) })
        setupKind = null
        pickServer(Server(nombreFinal, limpia, pw.trim(), "local", "opencode"))
    }

    /** Cambia el nombre de una cuenta (solo el nombre: la dirección y el tipo no se tocan). */
    fun renameServer(s: Server, nuevo: String) {
        val n = nombreLibre(nuevo.ifBlank { s.name }, ignorar = s)
        servers = servers.map { if (it.url == s.url) it.copy(name = n) else it }
        Servers.save(prefs, servers)
        if (serverUrl == s.url) serverName = n
    }

    /** Guarda lo que el asistente guiado reunió (dirección + contraseña) y conecta al motor local. */
    fun finishSetup(url: String, pw: String, nombre: String? = null, user: String = "opencode", kind: String = "local") {
        val limpia = url.trim().let { if (it.startsWith("http")) it else "http://$it" }.trimEnd('/')
        setupKind = null
        pickServer(Server(nombreLibre(nombre ?: "Wichi Local"), limpia, pw.trim(), kind, user.ifBlank { "opencode" }))
    }

    /** Pregunta al servidor si ya tiene una clave de NVIDIA (sin leer la clave). */
    fun checkKey() {
        viewModelScope.launch { checkKeyNow() }
    }

    private suspend fun checkKeyNow() {
        val a = api ?: return
        // Vinculado a un PC: las claves y el modelo los decide el PC; el celular es solo el cliente.
        if (serverKind == "pc") {
            needsKey = false
            try { fetchModels() } catch (_: Throwable) {}
            return
        }
        // El servidor recién despertado puede tardar en tener listo este dato: se reintenta unos segundos.
        for (intento in 1..4) {
            try {
                val r = a.get("/api/integration/nvidia")
                val con = r?.obj("data")?.arr("connections") ?: org.json.JSONArray()
                needsKey = con.length() == 0
                if (needsKey == true && esEfimero(a.base)) {
                    // El servidor se reinició y perdió la clave: se vuelve a poner la que la persona ya había dado.
                    val guardada = Secretos.clave(ctx(), a.base)
                    if (guardada != null) {
                        restaurandoClave = true
                        saveNvidiaKey(guardada, silencioso = true)
                        return
                    }
                }
                appManagedKey = con.length() > 0 && con.optJSONObject(0)?.optString("label") == "OpenCode Móvil"
                if (needsKey == false) {
                    fetchModels()
                    Secretos.clave(ctx(), a.base)?.let { dejarClaveParaScripts(a, it) }
                }
                return
            } catch (_: Throwable) {
                delay(2500)
            }
        }
    }

    private var firstMessage: String? = null

    /** Desde el inicio: crea una sesión en el motor local y envía el primer mensaje. */
    fun startWith(text: String) {
        val t = text.trim()
        firstMessage = t.ifEmpty { if (attachments.isNotEmpty()) "Mira el archivo adjunto." else null } ?: return
        startSession(defaultDirectory)
    }

    /** Igual que [startWith], pero en la cuenta que la persona eligió por su nombre. */
    fun startWithOn(destino: Server, text: String) {
        val t = text.trim()
        firstMessage = t.ifEmpty { if (attachments.isNotEmpty()) "Mira el archivo adjunto." else null } ?: return
        lastDirectory = defaultDirectory
        prefs.edit().putString("dir", defaultDirectory).apply()
        if (api != null && serverUrl == destino.url) { newSession(defaultDirectory); return }
        pendingNewDir = defaultDirectory
        pickServer(destino)
    }

    fun forgetServer(s: Server) {
        Respaldo.borrarTodo(ctx(), s.url)
        Secretos.borrar(ctx(), s.url)
        servers = servers.filterNot { it.url == s.url }
        Servers.save(prefs, servers)
    }

    fun handleLink(text: String): Boolean {
        // Regreso del inicio de sesión de Spotify (opencodemovil://spotify?code=…)
        if (text.startsWith(Spotify.REDIRECT)) {
            viewModelScope.launch { Spotify.recibir(getApplication(), text) }
            return true
        }
        if (Emparejar.esEnlace(text)) { emparejar(text); return true }
        val s = Servers.parseLink(text) ?: return false
        pickServer(s)
        return true
    }

    /** Progreso o error de «Conectar mi Wichi». */
    var avisoVinculo by mutableStateOf<String?>(null)
    var vinculando by mutableStateOf(false)
    val vinculadoConPc get() = serverKind == "pc" && api != null

    fun usarEsteCelular() {
        servers.firstOrNull { it.kind == "local" }?.let { pickServer(it) }
    }

    fun emparejar(texto: String) {
        screen = Screen.ConectarPc
        if (vinculando) return
        val e = Emparejar.leer(texto)
        if (e == null) { avisoVinculo = "Ese QR no es de Wichi."; return }
        if (e.vence > 0 && System.currentTimeMillis() / 1000 > e.vence) {
            avisoVinculo = "Ese código ya caducó. En el PC pulsa «Generar otro código» y escanéalo."
            return
        }
        vinculando = true
        viewModelScope.launch {
            when (val r = Emparejar.canjear(e) { avisoVinculo = it }) {
                is Emparejar.Resultado.Vinculado -> {
                    avisoVinculo = null
                    welcomeDismissed = true
                    finishSetup(r.url, r.clave, r.nombre, r.usuario, "pc")
                    screen = Screen.Home
                }
                is Emparejar.Resultado.Fallo -> avisoVinculo = r.mensaje
            }
            vinculando = false
        }
    }

    fun disconnect() {
        eventsJob?.cancel()
        api = null
        password = ""
        prefs.edit().remove("password").apply()
        sessions = emptyList()
        items.clear()
        current = null
        screen = Screen.Connect
    }

    /** Al salir de la app: el motor local sigue corriendo en segundo plano. */
    fun onBackground() {
        // No hay que apagar nada: el motor local sigue en el celular.
    }

    private fun startEvents() {
        eventsJob?.cancel()
        val a = api ?: return
        eventsJob = viewModelScope.launch {
            while (api === a) {
                try {
                    a.events().collect { offline = false; handleEvent(it) }
                } catch (e: kotlinx.coroutines.CancellationException) {
                    throw e
                } catch (_: Throwable) {
                }
                if (api !== a) break
                offline = true
                delay(3000)
                current?.let { refreshChat(it.id) }
            }
        }
    }

    // ───────── Sesiones ─────────
    fun loadSessions() {
        val a = api ?: return
        loadingSessions = true
        viewModelScope.launch {
            try {
                val r = a.get("/api/session?limit=200&order=desc")
                val todas = r?.arr("data")?.mapObjects { parseSession(it) } ?: emptyList()
                sessions = todas.filterNot { it.archived }
                offline = false
                anotarConsumo(todas)
                loadAllPending()
                if (commands.isEmpty()) loadCommands(lastDirectory.ifBlank { "/workspace" })
                // Servidor gratuito reiniciado: vuelven las conversaciones que la app tenía copiadas.
                if (restaurarFaltantes(a, todas.map { it.id }.toSet()) > 0) {
                    val r2 = a.get("/api/session?limit=200&order=desc")
                    sessions = (r2?.arr("data")?.mapObjects { parseSession(it) } ?: emptyList()).filterNot { it.archived }
                }
            } catch (e: Throwable) {
                fail(e)
            } finally {
                loadingSessions = false
            }
        }
    }

    private fun parseSession(o: JSONObject): SessionInfo {
        val m = o.obj("model")
        return SessionInfo(
            id = o.str("id"),
            title = o.str("title").ifBlank { "Sin título" },
            updated = o.obj("time")?.optLong("updated") ?: 0L,
            directory = o.obj("location")?.str("directory") ?: "",
            model = if (m != null) m.str("providerID") + "/" + m.str("id") else "",
            archived = o.optBoolean("archived", false) || (o.obj("time")?.has("archived") == true),
            agent = o.str("agent"),
            modo = o.str("modo").let { if (it == "plan" || it == "auto") it else "" },
            equipo = o.optBoolean("equipo", false),
        )
    }

    fun newSession(directory: String) {
        val a = api ?: return
        lastDirectory = directory
        prefs.edit().putString("dir", directory).apply()
        viewModelScope.launch {
            try {
                val body = JSONObject().put("location", JSONObject().put("directory", directory))
                preferredModel?.takeIf { needsKey == false }?.let { m -> body.put("model", JSONObject().put("id", m.id).put("providerID", m.providerID)) }
                val r = a.post("/api/session", body)
                val s = r?.obj("data")?.let { parseSession(it) } ?: return@launch
                openSession(s)
                loadSessions()
                firstMessage?.let { m -> firstMessage = null; send(m) }
            } catch (e: Throwable) {
                fail(e)
            }
        }
    }

    fun renameSession(id: String, title: String) {
        val a = api ?: return
        val nuevo = title.trim()
        if (nuevo.isEmpty()) return
        viewModelScope.launch {
            try {
                a.patch("/api/session/$id", JSONObject().put("title", nuevo))
                sessions = sessions.map { if (it.id == id) it.copy(title = nuevo) else it }
            } catch (e: Throwable) {
                fail(e)
            }
        }
    }

    fun archiveSession(id: String) {
        val a = api ?: return
        viewModelScope.launch {
            try {
                a.patch("/api/session/$id", JSONObject().put("archived", true))
                sessions = sessions.filterNot { it.id == id }
            } catch (e: Throwable) {
                fail(e)
            }
        }
    }

    private fun ctx() = getApplication<Application>()

    /** En el modo local el motor corre en este celular, así no hay pérdida de datos por reinicio externo. */
    private fun esEfimero(url: String) = true

    /** Copia la conversación en el teléfono (respaldo local opcional). */
    fun respaldar(id: String) {
        val a = api ?: return
        if (!esEfimero(a.base) || id.isBlank()) return
        viewModelScope.launch {
            try {
                delay(900) // deja que el servidor termine de guardar
                val d = a.get("/api/experimental/session/$id/export")?.obj("data") ?: return@launch
                withContext(Dispatchers.IO) { Respaldo.guardar(ctx(), a.base, id, d.toString()) }
            } catch (_: Throwable) {
            }
        }
    }

    /** Devuelve al servidor las conversaciones que la app tiene copiadas y él ya no conoce. */
    private suspend fun restaurarFaltantes(a: Api, enServidor: Set<String>): Int {
        if (!esEfimero(a.base) || restaurando) return 0
        val faltan = withContext(Dispatchers.IO) { Respaldo.lista(ctx(), a.base) }.filterKeys { it !in enServidor && it !in yaIntentadas }
        if (faltan.isEmpty()) return 0
        restaurando = true
        var n = 0
        try {
            for ((id, f) in faltan) {
                yaIntentadas.add(id)
                try {
                    val json = withContext(Dispatchers.IO) { f.readText() }
                    a.post("/api/experimental/session/import", JSONObject(json))
                    n++
                } catch (_: Throwable) {
                }
            }
        } finally {
            restaurando = false
        }
        if (n > 0) restauroChats += n
        return n
    }

    fun deleteSession(id: String) {
        val a = api ?: return
        viewModelScope.launch {
            try {
                a.delete("/api/session/$id")
                sessions = sessions.filterNot { it.id == id }
                withContext(Dispatchers.IO) { Respaldo.borrar(ctx(), a.base, id) }
            } catch (e: Throwable) {
                fail(e)
            }
        }
    }

    // ───────── Chat ─────────
    fun openSession(s: SessionInfo) {
        current = s
        items.clear()
        older.clear()
        olderCursor = null
        busy = false
        tokensLine = ""
        screen = Screen.Chat(s.id)
        refreshChat(s.id)
        api?.let { a -> if (esEfimero(a.base) && !Respaldo.existe(ctx(), a.base, s.id)) respaldar(s.id) }
        loadPending(s.id)
        loadCommands(s.directory)
        loadEntregas()
    }

    fun closeChat() {
        current?.id?.let { respaldar(it) }
        screen = Screen.Home
        current = null
        items.clear()
        loadSessions()
    }

    /** Mensajes anteriores a la ventana reciente (se piden bajo demanda). */
    var olderCursor by mutableStateOf<String?>(null)
    val older = mutableStateListOf<ChatItem>()
    var loadingOlder by mutableStateOf(false)

    private fun parseMessages(arr: org.json.JSONArray, out: MutableList<ChatItem>, updateTokens: Boolean) {
        arr.forEachObject { m ->
            when (m.str("type")) {
                "user" -> {
                    val nombres = ArrayList<String>()
                    m.arr("files").forEachObject { f -> nombres.add(f.str("name").ifBlank { "archivo" }) }
                    out.add(ChatItem.User(m.str("id"), Acciones.quitarProtocolo(m.str("text")), nombres))
                }
                "assistant" -> {
                    val content = m.arr("content")
                    for (i in 0 until content.length()) {
                        val p = content.optJSONObject(i) ?: continue
                        val key = m.str("id") + ":" + i
                        when (val t = p.str("type")) {
                            "text" -> out.add(ChatItem.Text(key, p.str("text")))
                            "reasoning" -> out.add(ChatItem.Reasoning(key, p.str("text")))
                            else -> out.add(
                                ChatItem.Tool(key, toolName(p, t), toolStatus(p), toolDetail(p), summarize(p.obj("state")?.obj("input")))
                            )
                        }
                    }
                    val tk = m.obj("tokens")
                    if (updateTokens && tk != null) tokensLine = "tokens: ${tk.optLong("input")} entrada · ${tk.optLong("output")} salida"
                }
                "idle" -> if (m.str("outcome") == "failed") out.add(ChatItem.Note(m.str("id"), "La ejecución terminó con error."))
                else -> {}
            }
        }
    }

    private fun reversed(arr: org.json.JSONArray): org.json.JSONArray {
        val out = org.json.JSONArray()
        for (i in arr.length() - 1 downTo 0) out.put(arr.get(i))
        return out
    }

    private fun refreshChat(id: String) {
        val a = api ?: return
        viewModelScope.launch {
            try {
                // Los más NUEVOS primero (si no, en sesiones largas se verían los más antiguos).
                val r = a.get("/api/session/$id/message?order=desc&limit=100")
                val list = ArrayList<ChatItem>()
                parseMessages(reversed(r?.arr("data") ?: org.json.JSONArray()), list, true)
                if (current?.id == id) {
                    items.clear()
                    items.addAll(list)
                    // el mensaje que espera a que se guarde la clave sigue visible
                    pendingText?.let { p -> items.add(ChatItem.User("local:retenido", p)) }
                    older.clear()
                    olderCursor = if ((r?.arr("data")?.length() ?: 0) >= 100) r?.obj("cursor")?.str("next")?.ifBlank { null } else null
                }
                val sess = a.get("/api/session/$id")?.obj("data")
                if (sess != null && current?.id == id) current = parseSession(sess)
                offline = false
            } catch (e: Throwable) {
                fail(e)
            }
        }
    }

    fun loadOlder() {
        val a = api ?: return
        val id = current?.id ?: return
        val c = olderCursor ?: return
        if (loadingOlder) return
        loadingOlder = true
        viewModelScope.launch {
            try {
                // Con cursor no se pasa «order»: el cursor ya lleva la dirección.
                val r = a.get("/api/session/$id/message?limit=100&cursor=" + Api.enc(c))
                val list = ArrayList<ChatItem>()
                parseMessages(reversed(r?.arr("data") ?: org.json.JSONArray()), list, false)
                if (current?.id == id) {
                    older.addAll(0, list)
                    olderCursor = if ((r?.arr("data")?.length() ?: 0) >= 100) r?.obj("cursor")?.str("next")?.ifBlank { null } else null
                }
            } catch (e: Throwable) {
                fail(e)
            } finally {
                loadingOlder = false
            }
        }
    }

    private fun toolName(p: JSONObject, fallback: String): String {
        for (k in listOf("name", "tool", "toolName", "title")) {
            val v = p.str(k)
            if (v.isNotBlank()) return v
        }
        return fallback
    }

    private fun toolStatus(p: JSONObject): String {
        for (k in listOf("status", "state", "outcome")) {
            val v = p.opt(k)
            if (v is String && v.isNotBlank()) return v
            if (v is JSONObject) {
                val s = v.str("status")
                if (s.isNotBlank()) return s
            }
        }
        return ""
    }

    /** Una línea corta de lo que hace la herramienta (comando, archivo, patrón…). */
    private fun summarize(input: JSONObject?): String {
        if (input == null) return ""
        for (k in listOf("command", "filePath", "path", "file", "pattern", "url", "query", "description", "prompt")) {
            val v = input.str(k)
            if (v.isNotBlank()) return v.replace("\n", " ").take(90)
        }
        val keys = input.keys()
        while (keys.hasNext()) {
            val v = input.optString(keys.next())
            if (v.isNotBlank()) return v.replace("\n", " ").take(90)
        }
        return ""
    }

    private fun toolDetail(p: JSONObject): String {
        val st = p.obj("state")
        val sb = StringBuilder()
        st?.obj("input")?.let { sb.append(it.toString(2).take(900)) }
        st?.arr("content")?.forEachObject { c ->
            if (c.str("type") == "text") sb.append("\n\n").append(c.str("text").take(1200))
        }
        return sb.toString().ifBlank { p.toString().take(1500) }
    }

    /** Permisos pendientes de CUALQUIER sesión (el servidor los pide por carpeta de trabajo). */
    fun loadAllPending() {
        val a = api ?: return
        val dirs = (sessions.map { it.directory } + listOf(defaultDirectory, "/workspace"))
            .filter { it.isNotBlank() }.distinct().take(6)
        viewModelScope.launch {
            for (d in dirs) {
                try {
                    val r = a.get("/api/permission/request?" + Api.locationQuery(d))
                    r?.arr("data")?.forEachObject { addPermission(it) }
                } catch (_: Throwable) {
                }
            }
        }
    }

    fun sessionTitle(id: String): String =
        sessions.firstOrNull { it.id == id }?.title ?: current?.takeIf { it.id == id }?.title ?: id.take(14)

    private fun loadPending(id: String) {
        val a = api ?: return
        viewModelScope.launch {
            try {
                val r = a.get("/api/session/$id/permission")
                r?.arr("data")?.forEachObject { addPermission(it) }
            } catch (_: Throwable) {
            }
        }
    }

    private fun loadCommands(directory: String) {
        val a = api ?: return
        viewModelScope.launch {
            try {
                val r = a.get("/api/command?" + Api.locationQuery(directory.ifBlank { "/workspace" }))
                commands = r?.arr("data")?.mapObjects { it.str("name") to it.str("description") } ?: emptyList()
            } catch (_: Throwable) {
            }
        }
    }

    fun loadModels() {
        if (api == null || models.isNotEmpty()) return
        viewModelScope.launch {
            try {
                fetchModels()
            } catch (e: Throwable) {
                fail(e)
            }
        }
    }

    private suspend fun fetchModels() {
        val a = api ?: return
        // Solo proveedores realmente activos en el servidor (los «auto» no tienen clave).
        // NVIDIA cuenta como activo si el servidor ya tiene su clave, aunque figure como «auto» (el servidor lo deja así).
        val provs = a.get("/api/provider")?.arr("data")?.mapObjects {
            val id = it.str("id")
            if (it.str("activation") == "enabled" || (id == "nvidia" && needsKey == false)) id else null
        }?.filterNotNull()?.toSet() ?: emptySet()
        val r = a.get("/api/model?types=chat")
        models = r?.arr("data")?.mapObjects {
            if (it.optBoolean("enabled", true) && (provs.isEmpty() || it.str("providerID") in provs))
                ModelInfo(it.str("id"), it.str("providerID"), it.str("name")) else null
        }?.filterNotNull()?.sortedBy { if (it.providerID == "nvidia") 0 else 1 } ?: emptyList()
        val nv = models.filter { it.providerID == "nvidia" }
        preferredModel = if (serverKind == "pc") null else nv.firstOrNull { it.id.contains("lightning") } ?: nv.firstOrNull { it.id.contains("nemotron") } ?: nv.firstOrNull() ?: models.firstOrNull()
    }

    // ───────── Agentes (de la cuenta, en el servidor) ─────────
    var agentes by mutableStateOf<List<AgenteOpcion>>(emptyList())
        private set
    var agenteActivo by mutableStateOf("wichi")
        private set

    /** Pide al servidor los agentes disponibles. Si el servidor no admite perfiles, la lista queda vacía y no se muestra el selector. */
    fun cargarAgentes() {
        val a = api ?: return
        viewModelScope.launch {
            try {
                val d = a.get("/api/wichi/perfil")?.optJSONObject("data") ?: return@launch
                val perfil = d.optJSONObject("perfil")
                agenteActivo = perfil?.optString("agenteActivo", "wichi")?.ifBlank { "wichi" } ?: "wichi"
                val base = d.optJSONArray("agentesBase")?.mapObjects { it } ?: emptyList()
                val propios = perfil?.optJSONArray("agentes")?.mapObjects { it } ?: emptyList()
                agentes = (base + propios).filter { !it.optBoolean("oculto", false) }
                    .map { AgenteOpcion(it.str("id"), it.str("nombre").ifBlank { it.str("id") }, it.str("descripcion")) }
            } catch (_: Throwable) { agentes = emptyList() }
        }
    }

    /** Cambia el agente de esta conversación (vale desde el siguiente mensaje). */
    fun cambiarAgente(id: String, despues: (() -> Unit)? = null) {
        val a = api ?: return
        val s = current ?: return
        viewModelScope.launch {
            try {
                a.call("PATCH", "/api/session/${s.id}", JSONObject().put("agent", id))
                current = s.copy(agent = id)
                despues?.invoke()
            } catch (e: Throwable) { fail(e) }
        }
    }

    /**
     * Modo de la conversación: "plan" (solo lectura: no escribe ni ejecuta), "build" (el normal: pregunta lo que no le hayas permitido)
     * o "auto" (ejecuta todo sin preguntar). Vale desde la siguiente llamada del agente, aunque esté trabajando.
     */
    fun cambiarModo(modo: String) {
        val a = api ?: return
        val s = current ?: return
        viewModelScope.launch {
            try {
                a.call("PATCH", "/api/session/${s.id}", JSONObject().put("modo", modo))
                current = s.copy(modo = if (modo == "build") "" else modo)
            } catch (e: Throwable) { fail(e) }
        }
    }

    /** Estado del equipo de la conversación abierta (orquestador y miembros), tal como lo manda el servidor. */
    var equipoInfo by mutableStateOf<JSONObject?>(null)

    /** Enciende o apaga el modo Equipo de esta conversación (apagado por defecto: un equipo gasta bastantes más tokens). */
    fun cambiarEquipo(on: Boolean) {
        val a = api ?: return
        val s = current ?: return
        viewModelScope.launch {
            try {
                a.call("PATCH", "/api/session/${s.id}", JSONObject().put("equipo", on))
                current = s.copy(equipo = on)
                if (on) cargarEquipo() else equipoInfo = null
            } catch (e: Throwable) { fail(e) }
        }
    }

    fun cargarEquipo() {
        val a = api ?: return
        val s = current ?: return
        if (!s.equipo) return
        viewModelScope.launch {
            try { equipoInfo = a.get("/api/session/${s.id}/equipo")?.optJSONObject("data") } catch (e: Throwable) { /* servidor anterior al modo Equipo */ }
        }
    }

    /** Aprueba el plan del Planificador: pasa al agente normal y le pide que lo ejecute. */
    fun aprobarPlan() = cambiarAgente("wichi") { send("El plan está aprobado. Ejecútalo paso a paso y ve marcando cada paso en la lista (todo).") }

    fun switchModel(m: ModelInfo) {
        val a = api ?: return
        val s = current ?: return
        viewModelScope.launch {
            try {
                val body = JSONObject().put("model", JSONObject().put("id", m.id).put("providerID", m.providerID))
                a.post("/api/session/${s.id}/model", body)
                current = s.copy(model = m.providerID + "/" + m.id)
            } catch (e: Throwable) {
                fail(e)
            }
        }
    }

    val attachments = mutableStateListOf<Attachment>()
    var attaching by mutableStateOf(false)

    /** Lee las imágenes/archivos elegidos: las fotos se reducen y van como imagen; el texto se pega en el mensaje. */
    fun attach(uris: List<Uri>) {
        val cr = getApplication<Application>().contentResolver
        attaching = true
        viewModelScope.launch {
            try {
                for (u in uris.take(6)) {
                    val a = withContext(Dispatchers.IO) { leerAdjunto(cr, u) }
                    if (a != null) attachments.add(a) else items.add(ChatItem.Note("adj:" + System.nanoTime(), "No se pudo adjuntar un archivo (muy grande o ilegible)."))
                }
            } finally {
                attaching = false
            }
        }
    }

    private fun leerAdjunto(cr: android.content.ContentResolver, u: Uri): Attachment? {
        val mime = cr.getType(u) ?: "application/octet-stream"
        var nombre = "archivo"
        cr.query(u, arrayOf(android.provider.OpenableColumns.DISPLAY_NAME), null, null, null)?.use { c ->
            if (c.moveToFirst()) nombre = c.getString(0) ?: nombre
        }
        if (mime.startsWith("image/")) {
            val o = BitmapFactory.Options().apply { inJustDecodeBounds = true }
            cr.openInputStream(u)?.use { BitmapFactory.decodeStream(it, null, o) }
            var muestra = 1
            while (maxOf(o.outWidth, o.outHeight) / muestra > 2000) muestra *= 2
            val bmp = cr.openInputStream(u)?.use { BitmapFactory.decodeStream(it, null, BitmapFactory.Options().apply { inSampleSize = muestra }) } ?: return null
            val salida = ByteArrayOutputStream()
            bmp.compress(Bitmap.CompressFormat.JPEG, 85, salida)
            if (salida.size() > 6_000_000) return null
            val nom = nombre.substringBeforeLast('.') + ".jpg"
            return Attachment(nom, "image/jpeg", "data:image/jpeg;base64," + Base64.encodeToString(salida.toByteArray(), Base64.NO_WRAP), null)
        }
        var tam = -1L
        cr.query(u, arrayOf(android.provider.OpenableColumns.SIZE), null, null, null)?.use { c -> if (c.moveToFirst() && !c.isNull(0)) tam = c.getLong(0) }
        val ext = nombre.substringAfterLast('.', "").lowercase()
        val esTexto = mime.startsWith("text/") || mime == "application/json" || mime == "application/xml" ||
            ext in setOf("md", "txt", "kt", "js", "ts", "py", "c", "h", "cpp", "java", "json", "csv", "html", "css", "xml", "yml", "yaml", "sh", "ps1", "esl", "n", "log", "sql")
        if (!esTexto) {
            // Cualquier otro archivo viaja al servidor (carpeta subidas) y el agente lo abre con sus herramientas.
            if (tam > 40_000_000) return null
            val chico = if (tam in 0..6_000_000) cr.openInputStream(u)?.use { it.readBytes() } else null
            return Attachment(nombre, mime, chico?.let { "data:$mime;base64," + Base64.encodeToString(it, Base64.NO_WRAP) }, null, u)
        }
        val bytes = cr.openInputStream(u)?.use { it.readBytes() } ?: return null
        val textual = mime.startsWith("text/") || mime == "application/json" || mime == "application/xml" ||
            nombre.substringAfterLast('.', "").lowercase() in setOf("md", "txt", "kt", "js", "ts", "py", "c", "h", "cpp", "java", "json", "csv", "html", "css", "xml", "yml", "yaml", "sh", "ps1", "esl", "n", "log", "sql")
        if (textual) {
            if (bytes.size > 150_000) return null
            return Attachment(nombre, mime, null, String(bytes, Charsets.UTF_8))
        }
        return null
    }

    fun send(text: String) {
        val a = api ?: return
        val s = current ?: return
        val pendientes = attachments.toList()
        var t = text.trim()
        if (t.isEmpty() && pendientes.isEmpty()) return
        // Solo lleva perfil el texto que se dijo por voz: lo escrito no hereda el trato de la última persona.
        // La voz manda; sin ella, el perfil que elegiste a mano. "" = otra persona: ninguno.
        val hablante = (porVoz?.takeIf { it.first.trim() == t }?.second ?: identidad.activo).ifEmpty { null }
        porVoz = null
        // La clave de NVIDIA viaja en el mensaje: se guarda en el servidor y NO se manda al modelo.
        val claveEnMensaje = Regex("nvapi-[A-Za-z0-9_\\-]{20,}").find(t)?.value
        if (claveEnMensaje != null) {
            items.add(ChatItem.User("local:" + System.nanoTime(), "nvapi-••••••••••••"))
            val resto = t.replace(claveEnMensaje, "").trim()
            pendingText = pendingText ?: resto.ifBlank { null }
            saveNvidiaKey(claveEnMensaje)
            return
        }
        if (needsKey == true && !t.startsWith("/")) {
            pendingText = t
            items.add(ChatItem.User("local:" + System.nanoTime(), t))
            return
        }
        // los archivos de texto viajan dentro del mensaje, bien marcados
        val inline = pendientes.filter { it.inlineText != null }
        if (inline.isNotEmpty()) {
            t += inline.joinToString("") { "\n\n[Archivo adjunto: ${it.name}]\n```\n${it.inlineText}\n```" }
        }
        val archivos = org.json.JSONArray()
        pendientes.filter { it.dataUri != null }.forEach { archivos.put(JSONObject().put("uri", it.dataUri).put("name", it.name)) }
        val nombres = pendientes.map { it.name }
        attachments.clear()
        if (t.isEmpty()) t = "Mira el archivo adjunto."
        busy = true
        viewModelScope.launch {
            try {
                if (t.startsWith("/")) {
                    val name = t.substring(1).substringBefore(' ')
                    val rest = t.substringAfter(' ', "").trim()
                    items.add(ChatItem.User("local:" + System.nanoTime(), t))
                    a.post("/api/session/${s.id}/command", JSONObject().put("name", name).put("text", rest))
                } else {
                    items.add(ChatItem.User("local:" + System.nanoTime(), Acciones.quitarProtocolo(text.trim()).ifEmpty { t }, nombres))
                    asegurarModeloNvidia(a, s)
                    val cr = getApplication<Application>().contentResolver
                    val dir = s.directory.ifBlank { "/workspace" }.trimEnd('/')
                    for (adj in pendientes.filter { it.uri != null }) {
                        val bytes = withContext(Dispatchers.IO) { cr.openInputStream(adj.uri!!)?.use { it.readBytes() } } ?: continue
                        val limpio = adj.name.replace(Regex("[\\/:*?\"<>|]"), "_")
                        val ruta = "$dir/subidas/$limpio"
                        a.putBytes("/api/experimental/fs/write?path=" + Api.enc(ruta), bytes)
                        t += "\n\n[Archivo subido al servidor: $ruta]"
                    }
                    // La primera vez que escribes en una conversación, el agente recibe (oculto) cómo pedir acciones del teléfono.
                    val enviado = if (Acciones.tieneProtocolo(t) || !sesionesConProtocolo.add(s.id)) t else Acciones.PROTOCOLO_CHAT + "\n" + t
                    val body = JSONObject().put("text", enviado).put("metadata", JSONObject().put("hablante", hablante ?: JSONObject.NULL))
                    if (archivos.length() > 0) body.put("files", archivos)
                    a.post("/api/session/${s.id}/prompt", body)
                }
            } catch (e: Throwable) {
                busy = false
                items.add(ChatItem.Note("err:" + System.nanoTime(), "No se pudo enviar: " + (e.message ?: "error")))
            }
        }
    }

    /**
     * Si la conversación quedó con el modelo gratuito de un servidor anterior (por ejemplo, se creó mientras el servidor
     * despertaba y aún no se conocían los modelos), la pasa al modelo de NVIDIA antes de enviar.
     */
    private suspend fun asegurarModeloNvidia(a: Api, s: SessionInfo) {
        try {
            if (needsKey == null) checkKeyNow()
            if (needsKey != false) return
            // Se pregunta al servidor el modelo REAL de la conversación (el texto local puede no traer el proveedor).
            val real = a.get("/api/session/${s.id}")?.obj("data")?.obj("model")?.str("providerID").orEmpty()
            if (real == "nvidia") return
            if (preferredModel == null) fetchModels()
            val m = preferredModel ?: return
            a.post("/api/session/${s.id}/model", JSONObject().put("model", JSONObject().put("id", m.id).put("providerID", m.providerID)))
            current = current?.copy(model = m.providerID + "/" + m.id)
        } catch (_: Throwable) {
        }
    }

    // ───────── Consumo de tokens ─────────
    val consumo: Consumo by lazy { Consumo(java.io.File(getApplication<Application>().filesDir, "consumo.json")) }
    var consumoVersion by mutableStateOf(0)
    var consumoLeyendo by mutableStateOf(false)

    fun openUsage() {
        screen = Screen.Usage
        actualizarConsumo(false)
    }

    fun closeUsage() {
        screen = Screen.Home
    }

    /** Lee las conversaciones del servidor activo y anota el consumo de tokens de cada mensaje del agente. */
    fun actualizarConsumo(forzar: Boolean) {
        val a = api ?: return
        if (consumoLeyendo) return
        consumoLeyendo = true
        viewModelScope.launch {
            try {
                val r = a.get("/api/session?limit=500&order=desc")
                val todas = r?.arr("data")?.mapObjects { parseSession(it) } ?: emptyList()
                if (consumo.escanear(a, serverName.ifBlank { Servers.defaultName(a.base) }, todas, forzar = forzar)) consumoVersion++
            } catch (_: Throwable) {
            } finally {
                consumoLeyendo = false
            }
        }
    }

    fun borrarConsumo() {
        consumo.borrar()
        consumoVersion++
        actualizarConsumo(true)
    }

    /** En segundo plano, sin avisos: al conectar y al terminar cada turno se anota el gasto. */
    private fun anotarConsumo(sesiones: List<SessionInfo>, soloId: String? = null) {
        val a = api ?: return
        val nombre = serverName.ifBlank { Servers.defaultName(a.base) }
        viewModelScope.launch {
            try {
                if (consumo.escanear(a, nombre, sesiones, soloId)) consumoVersion++
            } catch (_: Throwable) {
            }
        }
    }

    // ───────── Archivos que el agente deja en «entregas» ─────────
    val entregas = mutableStateListOf<String>()
    var entregaImagen by mutableStateOf<Pair<String, Bitmap>?>(null)
    private var entregaBytes: ByteArray? = null

    fun loadEntregas() {
        val a = api ?: return
        viewModelScope.launch {
            try {
                val dir = (current?.directory ?: "").ifBlank { "/workspace" }.trimEnd('/')
                val r = a.get("/api/fs/list?path=" + Api.enc("$dir/entregas"))
                val nombres = r?.arr("data")?.mapObjects { if (it.str("type") == "file") it.str("path").substringAfterLast('/') else null }
                    ?.filterNotNull()?.sorted() ?: emptyList()
                entregas.clear(); entregas.addAll(nombres)
            } catch (_: Throwable) {
            }
        }
    }

    private fun mimeDe(nombre: String): String = when (nombre.substringAfterLast('.', "").lowercase()) {
        "png" -> "image/png"; "jpg", "jpeg" -> "image/jpeg"; "webp" -> "image/webp"; "gif" -> "image/gif"
        "pdf" -> "application/pdf"; "txt", "md", "log" -> "text/plain"; "csv" -> "text/csv"; "json" -> "application/json"
        "html" -> "text/html"; "zip" -> "application/zip"; "mp3" -> "audio/mpeg"; "mp4" -> "video/mp4"
        "docx" -> "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
        "xlsx" -> "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
        else -> "application/octet-stream"
    }

    /** Descarga un archivo de «entregas»: las imágenes se muestran; lo demás se guarda en Descargas. */
    fun verEntrega(nombre: String) {
        val a = api ?: return
        viewModelScope.launch {
            try {
                val dir = (current?.directory ?: "").ifBlank { "/workspace" }.trimEnd('/')
                // La ruta es relativa a la carpeta de la sesión (location); con «workspace/…» daba 404.
                val bytes = a.getBytes("/api/fs/read/entregas/" + Api.encPath(nombre) + "?" + Api.locationQuery(dir))
                val mime = mimeDe(nombre)
                if (mime.startsWith("image/")) {
                    val bmp = withContext(Dispatchers.Default) { BitmapFactory.decodeByteArray(bytes, 0, bytes.size) }
                    if (bmp != null) { entregaBytes = bytes; entregaImagen = nombre to bmp; return@launch }
                }
                guardarEnDescargas(nombre, bytes)
            } catch (e: Throwable) {
                fail(e)
            }
        }
    }

    fun guardarImagenVista() {
        val (nombre, _) = entregaImagen ?: return
        entregaBytes?.let { guardarEnDescargas(nombre, it) }
    }

    private fun guardarEnDescargas(nombre: String, bytes: ByteArray) {
        val c = ctx()
        try {
            if (android.os.Build.VERSION.SDK_INT >= 29) {
                val v = android.content.ContentValues().apply {
                    put(android.provider.MediaStore.Downloads.DISPLAY_NAME, nombre)
                    put(android.provider.MediaStore.Downloads.MIME_TYPE, mimeDe(nombre))
                    put(android.provider.MediaStore.Downloads.RELATIVE_PATH, "Download/Wichi")
                }
                val uri = c.contentResolver.insert(android.provider.MediaStore.Downloads.EXTERNAL_CONTENT_URI, v) ?: throw java.io.IOException("No se pudo crear el archivo")
                c.contentResolver.openOutputStream(uri)?.use { it.write(bytes) }
                android.widget.Toast.makeText(c, "Guardado en Descargas/Wichi: $nombre", android.widget.Toast.LENGTH_LONG).show()
            } else {
                val f = java.io.File(c.getExternalFilesDir(android.os.Environment.DIRECTORY_DOWNLOADS), nombre)
                f.writeBytes(bytes)
                android.widget.Toast.makeText(c, "Guardado en ${f.absolutePath}", android.widget.Toast.LENGTH_LONG).show()
            }
        } catch (e: Throwable) {
            error = "No se pudo guardar el archivo: " + (e.message ?: "error")
        }
    }

    // ───────── Conectores (servidores MCP) ─────────
    data class Conector(val name: String, val estado: String, val detalle: String)

    val conectores = mutableStateListOf<Conector>()
    var conectorMsg by mutableStateOf<String?>(null)

    fun loadConectores() {
        val a = api ?: return
        viewModelScope.launch {
            try {
                val lista = a.get("/api/mcp")?.arr("data")?.mapObjects {
                    val st = it.opt("status")
                    val (estado, det) = if (st is JSONObject) st.str("status") to st.str("error") else st.toString() to ""
                    Conector(it.str("name"), estado, det)
                } ?: emptyList()
                conectores.clear(); conectores.addAll(lista)
            } catch (e: Throwable) {
                conectorMsg = "No se pudo leer los conectores: " + (e.message ?: "error")
            }
        }
    }

    private fun guardarCopiaConectores(nombre: String, url: String, llave: String, quitar: Boolean = false) {
        val a = api ?: return
        if (!esEfimero(a.base)) return
        val actual = try { org.json.JSONArray(Secretos.conectores(ctx(), a.base) ?: "[]") } catch (_: Throwable) { org.json.JSONArray() }
        val nuevo = org.json.JSONArray()
        actual.forEachObject { if (it.str("name") != nombre) nuevo.put(it) }
        if (!quitar) nuevo.put(JSONObject().put("name", nombre).put("url", url).put("token", llave))
        Secretos.guardarConectores(ctx(), a.base, nuevo.toString())
    }

    private fun configConector(url: String, llave: String): JSONObject {
        val cfg = JSONObject().put("type", "remote").put("url", url)
        if (llave.isNotBlank()) cfg.put("headers", JSONObject().put("Authorization", if (llave.startsWith("Bearer ", true)) llave else "Bearer $llave"))
        return JSONObject().put("config", cfg)
    }

    fun agregarConector(nombre: String, url: String, llave: String) {
        val a = api ?: return
        val n = nombre.trim().replace(Regex("[^A-Za-z0-9_-]"), "-")
        val u = url.trim()
        if (n.isEmpty() || !u.startsWith("http")) { conectorMsg = "Escribe un nombre y una dirección que empiece por http."; return }
        viewModelScope.launch {
            try {
                a.put("/api/experimental/mcp/" + Api.encPath(n), configConector(u, llave.trim()))
                try { a.post("/api/experimental/mcp/" + Api.encPath(n) + "/connect") } catch (_: Throwable) {}
                guardarCopiaConectores(n, u, llave.trim())
                conectorMsg = "Conector «$n» agregado."
                loadConectores()
            } catch (e: Throwable) {
                conectorMsg = "No se pudo agregar: " + (e.message ?: "error")
            }
        }
    }

    fun quitarConector(nombre: String) {
        val a = api ?: return
        viewModelScope.launch {
            try {
                a.delete("/api/experimental/mcp/" + Api.encPath(nombre))
                guardarCopiaConectores(nombre, "", "", quitar = true)
                loadConectores()
            } catch (e: Throwable) {
                conectorMsg = "No se pudo quitar: " + (e.message ?: "error")
            }
        }
    }

    /** Si Render reinició y perdió los conectores, se vuelven a poner los que la persona ya había agregado. */
    private suspend fun restaurarConectores(a: Api) {
        try {
            if (!esEfimero(a.base)) return
            val guardados = org.json.JSONArray(Secretos.conectores(ctx(), a.base) ?: return)
            if (guardados.length() == 0) return
            val hay = a.get("/api/mcp")?.arr("data")?.length() ?: 0
            if (hay > 0) return
            guardados.forEachObject {
                try {
                    a.put("/api/experimental/mcp/" + Api.encPath(it.str("name")), configConector(it.str("url"), it.str("token")))
                } catch (_: Throwable) {}
            }
        } catch (_: Throwable) {
        }
    }

    /** Los scripts del agente (por ejemplo, crear imágenes con NVIDIA) leen la clave de este archivo del servidor. */
    private suspend fun dejarClaveParaScripts(a: Api, k: String) {
        try { a.putBytes("/api/experimental/fs/write?path=" + Api.enc("/root/.wichi/nvidia.key"), k.toByteArray()) } catch (_: Throwable) {}
    }

    var keyMsg by mutableStateOf<String?>(null)

    /** Guarda una clave de NVIDIA en este teléfono (para que el motor local la use con NVIDIA NIM). */
    fun saveNvidiaKey(key: String, silencioso: Boolean = false, proveedor: String = "nvidia") {
        val a = api ?: return
        val k = key.trim()
        if (k.isEmpty()) return
        viewModelScope.launch {
            try {
                a.post("/api/integration/nvidia/connect/key", JSONObject().put("key", k).put("label", "OpenCode Móvil").put("provider", proveedor))
                // Solo la de NVIDIA se recuerda por servidor (se usa para restaurarla y para los scripts del agente).
                if (proveedor == "nvidia") Secretos.guardarClave(ctx(), serverUrl, k)
                keyMsg = "Clave de " + ProveedorClave.por(proveedor).nombre + " guardada."
                models = emptyList()
                needsKey = false
                if (silencioso) restauroClave = true else keySavedNote = true
                try { fetchModels() } catch (_: Throwable) {}
                preferredModel?.let { m -> if (current != null) switchModel(m) }
                pendingText?.let { p -> pendingText = null; send(p) }
            } catch (e: Throwable) {
                keyMsg = "No se pudo guardar la clave: " + (e.message ?: "error")
            } finally {
                restaurandoClave = false
            }
        }
    }

    // ───────── Integraciones con servicios de terceros ─────────
    /** Lista de integraciones configuradas (solo nombres, sin secretos). */
    var integracionesConfiguradas by mutableStateOf(emptyList<String>())
    var integracionMsg by mutableStateOf<String?>(null)

    /** Carga qué integraciones tiene configuradas el servidor. */
    fun loadIntegraciones() {
        val a = api ?: return
        viewModelScope.launch {
            try {
                var arr = a.get("/api/wichi/integraciones")?.obj("data") ?: org.json.JSONObject()
                val nombres = mutableListOf<String>()
                val it = arr.keys()
                while (it.hasNext()) nombres.add(it.next())
                integracionesConfiguradas = nombres
            } catch (e: Throwable) {
                integracionMsg = "No se pudo leer integraciones: " + (e.message ?: "error")
            }
        }
    }

    /** Guarda las credenciales de una integración (whatsapp, kaggle, slack, googlemaps, copilot, discord…). */
    fun guardarIntegracion(nombre: String, campos: Map<String, String>) {
        val a = api ?: return
        val obj = org.json.JSONObject()
        campos.forEach { (k, v) -> obj.put(k, v) }
        viewModelScope.launch {
            try {
                a.put("/api/wichi/integracion/" + nombre, obj)
                integracionMsg = "✓ «$nombre» configurada."
                loadIntegraciones()
            } catch (e: Throwable) {
                integracionMsg = "No se pudo guardar «$nombre»: " + (e.message ?: "error")
            }
        }
    }

    /** Elimina una integración configurada. */
    fun quitarIntegracion(nombre: String) {
        val a = api ?: return
        viewModelScope.launch {
            try {
                a.delete("/api/wichi/integracion/" + nombre)
                integracionMsg = "«$nombre» eliminada."
                loadIntegraciones()
            } catch (e: Throwable) {
                integracionMsg = "No se pudo eliminar «$nombre»: " + (e.message ?: "error")
            }
        }
    }

    fun openSettings() { keyMsg = null; screen = Screen.Settings }
    fun closeSettings() { screen = Screen.Home }
    fun openHistory() { screen = Screen.Sessions }

    /** «Nueva conversación»: vuelve al inicio para escribir una nueva. */
    fun newChat() {
        current = null
        items.clear()
        screen = Screen.Home
    }

    fun interrupt() {
        val a = api ?: return
        val s = current ?: return
        viewModelScope.launch {
            try {
                a.post("/api/session/${s.id}/interrupt")
            } catch (e: Throwable) {
                fail(e)
            }
        }
    }

    fun replyPermission(p: PermissionReq, decision: String) {
        val a = api ?: return
        permissions.removeAll { it.id == p.id }
        viewModelScope.launch {
            try {
                a.post("/api/session/${p.sessionID}/permission/${p.id}/reply", JSONObject().put("decision", decision))
            } catch (e: Throwable) {
                fail(e)
            }
        }
    }

    private fun addPermission(o: JSONObject) {
        val id = o.str("id")
        if (id.isBlank() || permissions.any { it.id == id }) return
        val res = o.arr("resources")
        permissions.add(
            PermissionReq(
                id = id,
                sessionID = o.str("sessionID"),
                action = o.str("action"),
                resources = (0 until res.length()).map { res.optString(it) },
                message = o.str("message"),
            )
        )
    }

    // ───────── Eventos en directo ─────────
    private fun upsert(key: String, make: (ChatItem?) -> ChatItem) {
        val i = items.indexOfLast { it.key == key }
        if (i >= 0) items[i] = make(items[i]) else items.add(make(null))
    }

    private fun handleEvent(ev: JSONObject) {
        val type = ev.str("type")
        val data = ev.obj("data") ?: JSONObject()
        val sid = data.str("sessionID")

        if (sid.isNotBlank() && (type == "session.execution.succeeded" || type == "session.execution.failed" || type == "session.execution.interrupted")) respaldar(sid)

        if (type.startsWith("permission.")) {
            val req = data.obj("request") ?: data
            if (type == "permission.asked") {
                addPermission(req)
            } else if (type == "permission.replied") {
                val id = data.str("requestID").ifBlank { data.str("id") }
                permissions.removeAll { it.id == id }
            }
            return
        }

        if (type.startsWith("session.execution.") && sid != current?.id) {
            if (screen is Screen.Sessions || screen is Screen.Home) loadSessions()
            return
        }
        if (sid.isBlank() || sid != current?.id) return

        val mid = data.str("assistantMessageID")
        val ord = data.optInt("ordinal", 0)
        when (type) {
            "session.team.changed" -> { val on = data.optBoolean("activo", false); current = current?.copy(equipo = on); if (!on) equipoInfo = null }
            "session.team.updated" -> equipoInfo = data.optJSONObject("equipo")
            "session.mode.changed" -> current = current?.copy(modo = data.str("modo").let { if (it == "plan" || it == "auto") it else "" })
            "session.execution.started" -> busy = true
            "session.execution.succeeded", "session.execution.failed", "session.execution.interrupted" -> {
                busy = false
                if (type == "session.execution.succeeded") viewModelScope.launch { delay(900); accionesDelChat() }
                loadEntregas()
                anotarConsumo(sessions, sid)
                viewModelScope.launch {
                    delay(300)
                    refreshChat(sid)
                }
            }
            "session.text.started" -> upsert("live:text:$mid:$ord") { ChatItem.Text("live:text:$mid:$ord", "") }
            "session.text.delta" -> upsert("live:text:$mid:$ord") {
                ChatItem.Text("live:text:$mid:$ord", ((it as? ChatItem.Text)?.text ?: "") + data.str("delta"))
            }
            "session.reasoning.started" -> upsert("live:think:$mid:$ord") { ChatItem.Reasoning("live:think:$mid:$ord", "") }
            "session.reasoning.delta" -> upsert("live:think:$mid:$ord") {
                ChatItem.Reasoning("live:think:$mid:$ord", ((it as? ChatItem.Reasoning)?.text ?: "") + data.str("delta"))
            }
            "session.tool.input.started" -> {
                val k = "live:tool:" + toolKey(data)
                upsert(k) { ChatItem.Tool(k, data.str("name").ifBlank { "herramienta" }, "preparando", "", "") }
            }
            "session.tool.called" -> {
                val k = "live:tool:" + toolKey(data)
                val inp = data.obj("input") ?: data.obj("state")?.obj("input")
                upsert(k) {
                    val old = it as? ChatItem.Tool
                    ChatItem.Tool(
                        k,
                        old?.name?.takeIf { n -> n != "herramienta" } ?: toolName(data, "herramienta"),
                        "ejecutando",
                        inp?.toString(2)?.take(900) ?: old?.detail ?: "",
                        summarize(inp),
                    )
                }
            }
            "session.tool.success", "session.tool.failed" -> {
                val k = "live:tool:" + toolKey(data)
                val status = if (type.endsWith("success")) "listo" else "falló"
                upsert(k) {
                    val old = it as? ChatItem.Tool
                    val out = StringBuilder(old?.detail ?: "")
                    data.arr("content").forEachObject { c -> if (c.str("type") == "text") out.append("\n\n").append(c.str("text").take(1200)) }
                    ChatItem.Tool(k, old?.name ?: toolName(data, "herramienta"), status, out.toString().ifBlank { data.toString().take(1500) }, old?.summary ?: "")
                }
            }
        }
    }

    private fun toolKey(d: JSONObject): String {
        for (k in listOf("callID", "toolCallID", "id", "toolID")) {
            val v = d.str(k)
            if (v.isNotBlank()) return v
        }
        return d.str("assistantMessageID") + ":" + d.optInt("ordinal", 0)
    }
}
