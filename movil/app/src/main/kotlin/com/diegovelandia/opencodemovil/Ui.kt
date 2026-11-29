@file:OptIn(ExperimentalMaterial3Api::class, ExperimentalFoundationApi::class)

package com.diegovelandia.opencodemovil

import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Switch
import androidx.compose.material3.DrawerValue
import androidx.compose.material3.ModalDrawerSheet
import androidx.compose.material3.ModalNavigationDrawer
import androidx.compose.material3.rememberDrawerState
import androidx.compose.runtime.rememberCoroutineScope
import kotlinx.coroutines.launch
import androidx.compose.ui.platform.LocalContext
import com.google.mlkit.vision.codescanner.GmsBarcodeScannerOptions
import com.google.mlkit.vision.codescanner.GmsBarcodeScanning
import com.google.mlkit.vision.barcode.common.Barcode
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.background
import androidx.compose.foundation.combinedClickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.material3.FilterChip
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.FloatingActionButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.ime
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.text.input.VisualTransformation
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

@Composable
fun App(vm: AppViewModel) {
    val drawerState = rememberDrawerState(DrawerValue.Closed)
    val scope = rememberCoroutineScope()
    val conPanel = (vm.screen is Screen.Home && !(vm.needsKey == true && !vm.welcomeDismissed && !vm.restaurandoClave)) || vm.screen is Screen.Chat || vm.screen is Screen.Sessions || vm.screen is Screen.Usage
    LaunchedEffect(vm.drawerRequest) { if (vm.drawerRequest > 0) drawerState.open() }
    BackHandler(drawerState.isOpen) { scope.launch { drawerState.close() } }
    ModalNavigationDrawer(
        drawerState = drawerState,
        gesturesEnabled = conPanel,
        drawerContent = {
            ModalDrawerSheet(drawerContainerColor = MaterialTheme.colorScheme.surface, modifier = Modifier.width(310.dp)) {
                PanelLateral(vm) { scope.launch { drawerState.close() } }
            }
        },
    ) {
        when (val s = vm.screen) {
            Screen.Connect -> ConnectScreen(vm)
            Screen.Sessions -> SessionsScreen(vm)
            is Screen.Chat -> ChatScreen(vm, s.id)
            Screen.Settings -> SettingsScreen(vm)
            Screen.Setup -> ServerSetupScreen(vm)
            Screen.Account -> CuentaScreen(vm)
            Screen.Hosting -> HostingScreen(vm)
            Screen.Vps -> VpsScreen(vm)
            Screen.Usage -> ConsumoScreen(vm)
            Screen.Home -> if (vm.needsKey == true && !vm.welcomeDismissed && !vm.restaurandoClave) WelcomeKey(vm) else HomeScreen(vm)
        }
    }
    if (vm.pcOffDialog) {
        AlertDialog(
            onDismissRequest = { vm.pcOffDialog = false },
            title = { Text("Servidor desconectado") },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    if (vm.isCloudServer) {
                        Text("Lo siento, el servidor en la nube está dormido o desconectado.")
                        Text("Pulsa Encender: despertarlo tarda cerca de 1 minuto.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    } else {
                        Text("Lo siento, tu servidor está apagado o desconectado.")
                        Text("Revisa que esté encendido y que tengas internet, y pulsa Reintentar.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                }
            },
            confirmButton = {
                TextButton(onClick = {
                    vm.pcOffDialog = false
                    if (vm.isCloudServer) vm.wakeAndConnect()
                    else if (vm.screen == Screen.Connect) vm.connect() else vm.onForeground()
                }) { Text(if (vm.isCloudServer) "Encender" else "Reintentar") }
            },
            dismissButton = { TextButton(onClick = { vm.pcOffDialog = false }) { Text("Cerrar") } },
        )
    }
    if (vm.waking) {
        AlertDialog(
            onDismissRequest = {},
            title = { Text("Encendiendo el servidor…") },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                    Text("El servidor gratuito estaba dormido. Puede tardar cerca de 1 minuto.")
                    LinearProgressIndicator(Modifier.fillMaxWidth())
                }
            },
            confirmButton = {},
        )
    }
    // Los permisos se muestran en cualquier pantalla: un agente puede quedar esperando en otra sesión.
    // Con la pantalla de voz abierta, Wichi te lo pregunta ahí (hablando y con botones).
    VozHost(vm)
    // Acción del teléfono que pidió el agente en el chat escrito: se hace solo con tu «Sí».
    vm.accionChat?.let { a ->
        AlertDialog(
            onDismissRequest = { vm.responderAccionChat(false) },
            title = { Text("Wichi") },
            text = { Text(a.pregunta) },
            confirmButton = { TextButton(onClick = { vm.responderAccionChat(true) }) { Text("Sí") } },
            dismissButton = { TextButton(onClick = { vm.responderAccionChat(false) }) { Text("No") } },
        )
    }
    if (vm.screen != Screen.Connect && !vm.voz.activo) vm.permissions.firstOrNull()?.let { p ->
        AlertDialog(
            onDismissRequest = {},
            title = { Text("El agente pide permiso") },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    Text("Sesión: " + vm.sessionTitle(p.sessionID), style = MaterialTheme.typography.labelMedium)
                    Text(p.action, style = MaterialTheme.typography.titleMedium)
                    if (p.message.isNotBlank()) Text(p.message)
                    p.resources.take(6).forEach { Text(it, fontFamily = FontFamily.Monospace, fontSize = 13.sp) }
                    if (vm.permissions.size > 1) Text("Hay ${vm.permissions.size - 1} más en espera.", style = MaterialTheme.typography.labelSmall)
                }
            },
            confirmButton = {
                Row {
                    TextButton(onClick = { vm.replyPermission(p, "reject") }) { Text("Rechazar") }
                    TextButton(onClick = { vm.replyPermission(p, "always") }) { Text("Siempre") }
                    TextButton(onClick = { vm.replyPermission(p, "once") }) { Text("Una vez") }
                }
            },
        )
    }
    vm.error?.let { msg ->
        if (vm.screen != Screen.Connect) {
            AlertDialog(
                onDismissRequest = { vm.error = null },
                confirmButton = { TextButton(onClick = { vm.error = null }) { Text("Cerrar") } },
                title = { Text("Aviso") },
                text = { Text(msg) },
            )
        }
    }
    if (vm.novedades.isNotEmpty()) {
        NovedadesDialog(vm.novedades) { vm.cerrarNovedades() }
    }
}

// ───────────────────────── Conexión ─────────────────────────
@Composable
fun ConnectScreen(vm: AppViewModel) {
    val ctx = LocalContext.current
    fun escanear() {
        val opts = GmsBarcodeScannerOptions.Builder().setBarcodeFormats(Barcode.FORMAT_QR_CODE).build()
        GmsBarcodeScanning.getClient(ctx, opts).startScan()
            .addOnSuccessListener { b -> if (!vm.handleLink(b.rawValue ?: "")) vm.error = "Ese QR no es de Wichi." }
            .addOnFailureListener { e -> vm.error = "No se pudo abrir el escáner de QR: " + (e.message ?: "error") }
    }
    Scaffold { pad ->
        Column(
            Modifier.padding(pad).padding(24.dp).fillMaxSize().verticalScroll(rememberScrollState()),
            verticalArrangement = Arrangement.Center,
        ) {
            Text("Wichi", style = MaterialTheme.typography.headlineMedium)
            Spacer(Modifier.height(4.dp))
            Text(
                "Conecta con tu servidor Wichinion (en Render o en tu VPS). La clave de NVIDIA se queda en el servidor.",
                style = MaterialTheme.typography.bodyMedium,
            )
            if (vm.servers.any { it.kind == "cowork" }) {
                Spacer(Modifier.height(16.dp))
                Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(14.dp), modifier = Modifier.fillMaxWidth()) {
                    InterruptorServidor(vm)
                }
            }
            if (vm.servers.isNotEmpty()) {
                Spacer(Modifier.height(20.dp))
                Text("Servidores guardados", style = MaterialTheme.typography.labelLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
                vm.servers.forEach { s ->
                    Surface(
                        color = MaterialTheme.colorScheme.surfaceContainer,
                        shape = RoundedCornerShape(14.dp),
                        modifier = Modifier.fillMaxWidth().padding(top = 8.dp)
                            .combinedClickable(onClick = { vm.pickServer(s) }, onLongClick = { vm.forgetServer(s) }),
                    ) {
                        Column(Modifier.padding(14.dp)) {
                            Text(s.name, style = MaterialTheme.typography.titleMedium)
                            Text(s.url, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                    }
                }
                Text("Toca para conectar · mantén pulsado para olvidar", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant, modifier = Modifier.padding(top = 6.dp))
            }
            Spacer(Modifier.height(20.dp))
            OutlinedTextField(
                value = vm.serverName,
                onValueChange = { vm.serverName = it },
                label = { Text("Nombre (opcional)") },
                placeholder = { Text("Mi VPS") },
                singleLine = true,
                modifier = Modifier.fillMaxWidth(),
            )
            Spacer(Modifier.height(12.dp))
            OutlinedTextField(
                value = vm.serverUrl,
                onValueChange = { vm.serverUrl = it },
                label = { Text("Dirección del servidor") },
                placeholder = { Text("https://wichi.midominio.com") },
                singleLine = true,
                modifier = Modifier.fillMaxWidth(),
            )
            Spacer(Modifier.height(12.dp))
            var showPw by remember { mutableStateOf(false) }
            OutlinedTextField(
                value = vm.password,
                onValueChange = { vm.password = it.trim() },
                label = { Text("Contraseña del servidor") },
                singleLine = true,
                visualTransformation = if (showPw) VisualTransformation.None else PasswordVisualTransformation(),
                trailingIcon = { TextButton(onClick = { showPw = !showPw }) { Text(if (showPw) "Ocultar" else "Ver") } },
                modifier = Modifier.fillMaxWidth(),
            )
            Spacer(Modifier.height(16.dp))
            Button(
                onClick = { vm.connect() },
                enabled = !vm.connecting && vm.serverUrl.isNotBlank() && vm.password.isNotBlank(),
                modifier = Modifier.fillMaxWidth(),
            ) {
                if (vm.connecting) CircularProgressIndicator(Modifier.height(18.dp), strokeWidth = 2.dp)
                else Text("Conectar")
            }
            FilledTonalButton(onClick = { escanear() }, modifier = Modifier.fillMaxWidth().padding(top = 8.dp)) { Text("Escanear QR de conexión") }
            vm.error?.let {
                Spacer(Modifier.height(12.dp))
                Text(it, color = MaterialTheme.colorScheme.error)
            }
        }
    }
}

// ───────────────────────── Sesiones ─────────────────────────
@Composable
fun SessionsScreen(vm: AppViewModel) {
    BackHandler { vm.screen = Screen.Home }
    var newDialog by remember { mutableStateOf(false) }
    var actions by remember { mutableStateOf<SessionInfo?>(null) }
    var toRename by remember { mutableStateOf<SessionInfo?>(null) }
    var toDelete by remember { mutableStateOf<SessionInfo?>(null) }
    var menu by remember { mutableStateOf(false) }
    var query by rememberSaveable { mutableStateOf("") }
    val fmt = remember { SimpleDateFormat("d MMM, h:mm a", Locale.getDefault()) }
    val shown = remember(vm.sessions, query) {
        if (query.isBlank()) vm.sessions
        else vm.sessions.filter { it.title.contains(query, true) || it.directory.contains(query, true) || it.model.contains(query, true) }
    }

    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Historial") },
                navigationIcon = { TextButton(onClick = { vm.screen = Screen.Home }) { androidx.compose.material3.Icon(androidx.compose.ui.res.painterResource(R.drawable.ic_volver), contentDescription = "Volver", modifier = Modifier.size(26.dp)) } },
                actions = {
                    TextButton(onClick = { vm.loadSessions() }) { Text("Actualizar") }
                    Box {
                        TextButton(onClick = { menu = true }) { Text("⋮") }
                        DropdownMenu(expanded = menu, onDismissRequest = { menu = false }) {
                            DropdownMenuItem(text = { Text("Ajustes y avisos") }, onClick = { menu = false; vm.openSettings() })
                            DropdownMenuItem(text = { Text("Cambiar de servidor") }, onClick = { menu = false; vm.disconnect() })
                        }
                    }
                },
            )
        },
        floatingActionButton = {
            FloatingActionButton(onClick = { newDialog = true }) { Text("＋") }
        },
    ) { pad ->
        Column(Modifier.padding(pad).fillMaxSize()) {
            OfflineBanner(vm.offline)
            if (vm.loadingSessions) LinearProgressIndicator(Modifier.fillMaxWidth())
            OutlinedTextField(
                value = query,
                onValueChange = { query = it },
                placeholder = { Text("Buscar sesión") },
                singleLine = true,
                shape = RoundedCornerShape(24.dp),
                trailingIcon = { if (query.isNotEmpty()) TextButton(onClick = { query = "" }) { Text("✕") } },
                modifier = Modifier.fillMaxWidth().padding(horizontal = 12.dp, vertical = 6.dp),
            )
            if (shown.isEmpty() && !vm.loadingSessions) {
                Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
                    Text(if (query.isBlank()) "Aún no hay sesiones. Pulsa ＋ para crear una." else "Ninguna sesión coincide.")
                }
            }
            LazyColumn(Modifier.fillMaxSize(), contentPadding = androidx.compose.foundation.layout.PaddingValues(bottom = 96.dp)) {
                items(shown, key = { it.id }) { s ->
                    Column(
                        Modifier.fillMaxWidth()
                            .combinedClickable(onClick = { vm.openSession(s) }, onLongClick = { actions = s })
                            .padding(horizontal = 16.dp, vertical = 12.dp),
                    ) {
                        Text(s.title, style = MaterialTheme.typography.titleMedium, maxLines = 1, overflow = TextOverflow.Ellipsis)
                        Text(
                            fmt.format(Date(s.updated)) + " · " + s.directory + " · " + s.model.substringAfterLast('/'),
                            style = MaterialTheme.typography.bodySmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis,
                        )
                    }
                    HorizontalDivider()
                }
            }
        }
    }

    if (newDialog) {
        var dir by rememberSaveable { mutableStateOf(vm.defaultDirectory) }
        var cuentaUrl by rememberSaveable { mutableStateOf(vm.serverUrl) }
        AlertDialog(
            onDismissRequest = { newDialog = false },
            title = { Text("Nueva sesión") },
            text = {
                Column {
                    Text("Cuenta:", style = MaterialTheme.typography.labelLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                        vm.servers.forEach { s ->
                            FilterChip(selected = cuentaUrl == s.url, onClick = { cuentaUrl = s.url }, label = { Text(iconoTipo(s.kind) + " " + s.name) })
                        }
                    }
                    Spacer(Modifier.height(10.dp))
                    Text("Carpeta de trabajo dentro del servidor (por ejemplo /workspace):")
                    Spacer(Modifier.height(8.dp))
                    OutlinedTextField(value = dir, onValueChange = { dir = it }, singleLine = true)
                }
            },
            confirmButton = {
                TextButton(onClick = {
                    newDialog = false
                    val destino = vm.servers.firstOrNull { it.url == cuentaUrl }
                    if (destino != null) vm.startSessionOn(destino, dir.trim().ifBlank { "/workspace" }) else vm.startSession(vm.serverKind, dir.trim().ifBlank { "/workspace" })
                }) { Text("Crear") }
            },
            dismissButton = { TextButton(onClick = { newDialog = false }) { Text("Cancelar") } },
        )
    }
    actions?.let { s ->
        AlertDialog(
            onDismissRequest = { actions = null },
            title = { Text(s.title, maxLines = 2, overflow = TextOverflow.Ellipsis) },
            text = {
                Column {
                    TextButton(onClick = { toRename = s; actions = null }, modifier = Modifier.fillMaxWidth()) { Text("Renombrar") }
                    TextButton(onClick = { vm.archiveSession(s.id); actions = null }, modifier = Modifier.fillMaxWidth()) { Text("Archivar (ocultar de la lista)") }
                    TextButton(onClick = { toDelete = s; actions = null }, modifier = Modifier.fillMaxWidth()) { Text("Borrar", color = MaterialTheme.colorScheme.error) }
                }
            },
            confirmButton = { TextButton(onClick = { actions = null }) { Text("Cerrar") } },
        )
    }
    toRename?.let { s ->
        var nombre by rememberSaveable(s.id) { mutableStateOf(s.title) }
        AlertDialog(
            onDismissRequest = { toRename = null },
            title = { Text("Renombrar sesión") },
            text = { OutlinedTextField(value = nombre, onValueChange = { nombre = it }, singleLine = true) },
            confirmButton = { TextButton(onClick = { vm.renameSession(s.id, nombre); toRename = null }, enabled = nombre.isNotBlank()) { Text("Guardar") } },
            dismissButton = { TextButton(onClick = { toRename = null }) { Text("Cancelar") } },
        )
    }
    toDelete?.let { s ->
        AlertDialog(
            onDismissRequest = { toDelete = null },
            title = { Text("¿Borrar sesión?") },
            text = { Text("«${s.title}» se borrará del servidor y no se puede deshacer.") },
            confirmButton = { TextButton(onClick = { vm.deleteSession(s.id); toDelete = null }) { Text("Borrar") } },
            dismissButton = { TextButton(onClick = { toDelete = null }) { Text("Cancelar") } },
        )
    }
}

// ───────────────────────── Ajustes ─────────────────────────
@Composable
fun SettingsScreen(vm: AppViewModel) {
    BackHandler { vm.closeSettings() }
    val ctx = LocalContext.current
    var avisos by remember { mutableStateOf(Avisos.habilitado(ctx)) }
    var clave by remember { mutableStateOf("") }
    var showKey by remember { mutableStateOf(false) }
    var verQr by remember { mutableStateOf<Server?>(null) }
    val permiso = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { ok ->
        if (ok) { Avisos.fijar(ctx, true); avisos = true } else avisos = false
    }
    verQr?.let { CompartirQrDialog(it) { verQr = null } }
    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Ajustes") },
                navigationIcon = { TextButton(onClick = { vm.closeSettings() }) { Text("←", fontSize = 26.sp) } },
            )
        },
    ) { pad ->
        Column(Modifier.padding(pad).padding(16.dp).fillMaxSize().verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(14.dp)) {
            Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
                Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Column(Modifier.weight(1f)) {
                            Text("Avisarme del agente", style = MaterialTheme.typography.titleMedium)
                            Text("Una notificación cuando termine o pida permiso, aunque la app esté cerrada.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        Switch(checked = avisos, onCheckedChange = { on ->
                            if (!on) { Avisos.fijar(ctx, false); avisos = false }
                            else if (android.os.Build.VERSION.SDK_INT >= 33 &&
                                androidx.core.content.ContextCompat.checkSelfPermission(ctx, android.Manifest.permission.POST_NOTIFICATIONS) != android.content.pm.PackageManager.PERMISSION_GRANTED
                            ) permiso.launch(android.Manifest.permission.POST_NOTIFICATIONS)
                            else { Avisos.fijar(ctx, true); avisos = true }
                        })
                    }
                    Text("Con servidores en la nube (Render o tu VPS con HTTPS) no hay avisos con la app cerrada, para que el servidor pueda dormirse y no gaste horas gratis. Usa una notificación fija pequeña.", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
            }
            Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
                Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text("Mi clave de NVIDIA", style = MaterialTheme.typography.titleMedium)
                    Text(
                        "Se guarda en el servidor «${vm.serverName.ifBlank { vm.serverUrl }}» (no en el teléfono) y Wichinion la usará para los modelos de NVIDIA. " +
                            "Si ese servidor es el PC de otra persona, le cambiarías su clave: úsalo solo en tu propio servidor.",
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                    OutlinedTextField(
                        value = clave,
                        onValueChange = { clave = it.trim() },
                        label = { Text("nvapi-…") },
                        singleLine = true,
                        visualTransformation = if (showKey) VisualTransformation.None else PasswordVisualTransformation(),
                        trailingIcon = { TextButton(onClick = { showKey = !showKey }) { Text(if (showKey) "Ocultar" else "Ver") } },
                        modifier = Modifier.fillMaxWidth(),
                    )
                    Button(onClick = { vm.saveNvidiaKey(clave); clave = "" }, enabled = clave.length > 10) { Text("Guardar en el servidor") }
                    vm.keyMsg?.let { Text(it, style = MaterialTheme.typography.bodySmall) }
                }
            }
            vm.usuario?.let { u ->
                Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
                    Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text("Mi cuenta", style = MaterialTheme.typography.titleMedium)
                        Text(
                            "Sesión iniciada como «${u.nombre}». Tu nombre y tu contraseña son también el usuario y la contraseña de tu servidor Wichinion. Se guardan solo en este teléfono.",
                            style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
                        )
                        TextButton(onClick = { vm.cerrarSesion() }) { Text("Cerrar sesión") }
                    }
                }
            }
            ActualizacionesSection()
            HistorialVersiones()
            MusicaSection(vm)
            ConectoresSection(vm)
            PantallaIntegracionesVisuales(vm)
            Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
                Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    var añadirCuenta by remember { mutableStateOf(false) }
                    var renombrar by remember { mutableStateOf<Server?>(null) }
                    if (añadirCuenta) AddAccountDialog(vm) { añadirCuenta = false }
                    renombrar?.let { RenameAccountDialog(vm, it) { renombrar = null } }
                    Text("Cuentas", style = MaterialTheme.typography.titleMedium)
                    Text("Cada cuenta lleva el nombre que tú le pongas. Cloud o Mi VPS solo indica el tipo de conexión.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    if (vm.servers.isEmpty()) Text("Ninguna todavía.", style = MaterialTheme.typography.bodySmall)
                    vm.servers.forEach { s ->
                        Row(verticalAlignment = Alignment.CenterVertically) {
                            Column(Modifier.weight(1f)) {
                                Text(iconoTipo(s.kind) + " " + s.name)
                                Text(s.url, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                            TextButton(onClick = { renombrar = s }) { Text("Renombrar") }
                            TextButton(onClick = { verQr = s }) { Text("QR") }
                            TextButton(onClick = { vm.forgetServer(s) }) { Text("Olvidar") }
                        }
                    }
                    FilledTonalButton(onClick = { añadirCuenta = true }, modifier = Modifier.fillMaxWidth()) { Text("＋ Añadir cuenta") }
                }
            }
        }
    }
}

@Composable
fun ChatScreen(vm: AppViewModel, id: String) {
    BackHandler { vm.closeChat() }
    var input by rememberSaveable { mutableStateOf("") }
    var modelDialog by remember { mutableStateOf(false) }
    var cmdMenu by remember { mutableStateOf(false) }
    var agentMenu by remember { mutableStateOf(false) }
    var modoMenu by remember { mutableStateOf(false) }
    var autoDialog by remember { mutableStateOf(false) }
    var equipoDialog by remember { mutableStateOf(false) }
    LaunchedEffect(vm.api) { vm.cargarAgentes() }
    val picker = rememberLauncherForActivityResult(ActivityResultContracts.GetMultipleContents()) { uris -> if (uris.isNotEmpty()) vm.attach(uris) }
    val listState = rememberLazyListState()
    val rows = remember(vm.older.toList(), vm.items.toList()) { buildRows(vm.older + vm.items) }
    val last = vm.items.lastOrNull()
    val lastSize = when (last) {
        is ChatItem.Text -> last.text.length
        is ChatItem.Reasoning -> last.text.length
        else -> 0
    }
    // Se pega al final salvo que el usuario haya subido a leer.
    var stick by remember { mutableStateOf(true) }
    LaunchedEffect(listState) {
        snapshotFlow { listState.isScrollInProgress to listState.canScrollForward }.collect { (moving, canFwd) ->
            if (moving) stick = !canFwd
        }
    }
    val imeBottom = WindowInsets.ime.getBottom(LocalDensity.current)
    LaunchedEffect(rows.size, lastSize, vm.olderCursor, imeBottom) {
        if (stick && rows.isNotEmpty()) {
            val total = maxOf(listState.layoutInfo.totalItemsCount, rows.size + (if (vm.olderCursor != null) 1 else 0))
            // offset enorme = llegar al FINAL del último elemento aunque sea más alto que la pantalla
            listState.scrollToItem(total - 1, 1_000_000)
        }
    }

    Scaffold(
        topBar = {
            TopAppBar(
                colors = androidx.compose.material3.TopAppBarDefaults.topAppBarColors(containerColor = MaterialTheme.colorScheme.background),
                title = {
                    Column {
                        Text(vm.current?.title ?: "Sesión", maxLines = 1, overflow = TextOverflow.Ellipsis, style = MaterialTheme.typography.titleMedium)
                        Text(
                            vm.current?.model?.substringAfterLast('/')?.ifBlank { "modelo por defecto" } ?: "",
                            style = MaterialTheme.typography.labelSmall,
                            color = MaterialTheme.colorScheme.onSurfaceVariant,
                            maxLines = 1,
                        )
                    }
                },
                navigationIcon = { TextButton(onClick = { vm.closeChat() }) { androidx.compose.material3.Icon(androidx.compose.ui.res.painterResource(R.drawable.ic_volver), contentDescription = "Volver", modifier = Modifier.size(26.dp)) } },
                actions = {
                    // Equipo: un orquestador reparte un proyecto complejo entre hasta 5 agentes (apagado por defecto)
                    if (vm.current != null && vm.current?.modo != "plan") {
                        val eq = vm.current?.equipo == true
                        val n = if (eq) (vm.equipoInfo?.optJSONArray("miembros")?.length() ?: 0) else 0
                        TextButton(onClick = { if (eq) vm.cargarEquipo(); equipoDialog = true }) {
                            val ce = if (eq) Color(0xFF9EE29E) else MaterialTheme.colorScheme.onSurfaceVariant
                            androidx.compose.material3.Icon(androidx.compose.ui.res.painterResource(R.drawable.ic_equipo), contentDescription = null, tint = ce, modifier = Modifier.size(20.dp))
                            Text(" Equipo" + if (n > 0) " $n" else "", color = ce)
                        }
                    }
                    // Modo de la conversación: Plan (solo lectura) / Build (el normal) / Auto (ejecuta todo sin preguntar)
                    if (vm.current != null) {
                        val modo = vm.current?.modo.orEmpty().let { if (it == "plan" || it == "auto") it else "build" }
                        Box {
                            TextButton(onClick = { modoMenu = true }) {
                                val cm = when (modo) { "plan" -> Color(0xFF9CC4FF); "auto" -> Color(0xFFFFB27A); else -> MaterialTheme.colorScheme.primary }
                                androidx.compose.material3.Icon(
                                    androidx.compose.ui.res.painterResource(when (modo) { "plan" -> R.drawable.ic_plan; "auto" -> R.drawable.ic_auto; else -> R.drawable.ic_build }),
                                    contentDescription = null, tint = cm, modifier = Modifier.size(20.dp),
                                )
                                Text(" " + when (modo) { "plan" -> "Plan"; "auto" -> "Auto"; else -> "Build" }, color = cm)
                            }
                            DropdownMenu(expanded = modoMenu, onDismissRequest = { modoMenu = false }) {
                                listOf(
                                    Triple("plan", "Plan", "Solo lectura: explora y propone un plan. No escribe, no ejecuta comandos ni usa la VM o el navegador."),
                                    Triple("build", "Build", "El normal: ejecuta lo que ya le dijiste «Sí» o «Siempre»; lo demás te lo pregunta."),
                                    Triple("auto", "Auto", "Ejecuta todo sin preguntarte (comandos, archivos, VM, navegador)."),
                                ).forEach { (id, nombre, desc) ->
                                    DropdownMenuItem(
                                        text = { Column { Text(nombre + if (id == modo) "  ✓" else ""); Text(desc, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant) } },
                                        onClick = {
                                            modoMenu = false
                                            if (id != modo) { if (id == "auto") autoDialog = true else vm.cambiarModo(id) }
                                        },
                                    )
                                }
                            }
                        }
                    }
                    if (vm.agentes.isNotEmpty()) {
                        val ag = vm.current?.agent?.ifBlank { vm.agenteActivo } ?: vm.agenteActivo
                        if (ag == "planificar" && !vm.busy) TextButton(onClick = { vm.aprobarPlan() }) { Text("✓ Aprobar plan") }
                        Box {
                            TextButton(onClick = { agentMenu = true }) { Text("Agente: " + (vm.agentes.firstOrNull { it.id == ag }?.nombre ?: ag)) }
                            DropdownMenu(expanded = agentMenu, onDismissRequest = { agentMenu = false }) {
                                vm.agentes.forEach { a ->
                                    DropdownMenuItem(
                                        text = { Column { Text(a.nombre); if (a.descripcion.isNotBlank()) Text(a.descripcion, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant) } },
                                        onClick = { agentMenu = false; vm.cambiarAgente(a.id) },
                                    )
                                }
                            }
                        }
                    }
                    TextButton(onClick = { vm.loadModels(); modelDialog = true }) { Text("Modelo") }
                },
            )
        },
        modifier = Modifier.imePadding(),
        bottomBar = {
            Column(Modifier.navigationBarsPadding().padding(horizontal = 10.dp, vertical = 6.dp)) {
                KeyCard(vm)
                EntregasBar(vm)
                if (vm.tokensLine.isNotBlank()) {
                    Text(vm.tokensLine, Modifier.padding(start = 12.dp, bottom = 2.dp), style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                Composer(vm, input, { input = it }, "Escribe o usa el ＋", onSend = { vm.send(input); input = "" })
            }
        },
    ) { pad ->
        Column(Modifier.padding(pad).fillMaxSize()) {
            OfflineBanner(vm.offline)
            if (vm.busy) LinearProgressIndicator(Modifier.fillMaxWidth())
            Box(Modifier.fillMaxSize()) {
                LazyColumn(
                    state = listState,
                    modifier = Modifier.fillMaxSize(),
                    contentPadding = androidx.compose.foundation.layout.PaddingValues(horizontal = 16.dp, vertical = 12.dp),
                    verticalArrangement = Arrangement.spacedBy(22.dp),
                ) {
                    if (vm.olderCursor != null) {
                        item(key = "older-button") {
                            TextButton(onClick = { stick = false; vm.loadOlder() }, modifier = Modifier.fillMaxWidth()) {
                                Text(if (vm.loadingOlder) "Cargando…" else "Cargar mensajes anteriores")
                            }
                        }
                    }
                    items(rows, key = { it.key }) { row ->
                        when (row) {
                            is Row2.One -> ChatBubble(row.item)
                            is Row2.Work -> WorkGroup(row.items)
                        }
                    }
                    if (vm.busy && !((rows.lastOrNull() as? Row2.One)?.item is ChatItem.Text)) item(key = "pensando") { PensandoIndicator() }
                }
                if (!stick && rows.isNotEmpty()) {
                    FilledTonalButton(
                        onClick = { stick = true },
                        modifier = Modifier.align(Alignment.BottomEnd).padding(12.dp),
                    ) { Text("↓ Al final") }
                }
            }
        }
    }

    if (modelDialog) ModelDialog(vm) { modelDialog = false }

    if (equipoDialog) {
        val eq = vm.current?.equipo == true
        val info = vm.equipoInfo
        AlertDialog(
            onDismissRequest = { equipoDialog = false },
            title = { Text(if (eq) "Equipo de esta conversación" else "¿Activar el modo Equipo?") },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    if (!eq) {
                        Text("Wichi pasa a ser el orquestador: puede lanzar hasta 5 agentes (cada uno con su tarea y su zona de archivos; hasta 3 con su propia pantalla de la VM) y TODO pasa por él: los agentes no se hablan entre sí, le piden las cosas a él y él decide.")
                        Text("Úsalo solo en proyectos complejos: un equipo gasta bastantes más tokens que un solo agente (hay un tope de tokens y de rondas). Los miembros heredan tu modo y nunca pueden más que tú.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    } else {
                        val ms = info?.optJSONArray("miembros")
                        if (ms == null || ms.length() == 0) Text("Todavía no hay miembros. Pídele a Wichi un proyecto grande y repartirá el trabajo; aquí verás quién hace qué.", style = MaterialTheme.typography.bodySmall)
                        else for (i in 0 until ms.length()) {
                            val m = ms.getJSONObject(i)
                            val estado = when (m.optString("estado")) { "trabajando" -> "en curso: trabajando"; "en-cola" -> "en cola"; "esperando" -> "en pausa: esperando respuesta"; "listo" -> "✓ listo"; "fallo" -> "✗ falló"; "detenido" -> "■ detenido"; else -> m.optString("estado") }
                            val zona = m.optJSONArray("zona")?.let { z -> (0 until z.length()).joinToString(", ") { z.getString(it) } }.orEmpty()
                            Column {
                                Text(m.optString("nombre") + if (m.optString("rol").isNotBlank()) " · " + m.optString("rol") else "", fontWeight = androidx.compose.ui.text.font.FontWeight.SemiBold)
                                Text(estado + (if (m.optBoolean("vm")) " · VM" else "") + (if (zona.isNotBlank()) " · zona $zona" else " · solo lectura") + " · ${m.optLong("tokens") / 1000} k tokens", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                            }
                        }
                        if (info != null) Text("Rondas ${info.optLong("rondas")}/${info.optLong("maxRondas")} · tokens ${info.optLong("tokens") / 1000} k de ${info.optLong("maxTokens") / 1000} k" + if (info.optBoolean("limite")) " · aviso: tope alcanzado" else "", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                }
            },
            confirmButton = { TextButton(onClick = { equipoDialog = false; if (!eq) vm.cambiarEquipo(true) }) { Text(if (eq) "Cerrar" else "Sí, activar equipo") } },
            dismissButton = { if (eq) TextButton(onClick = { equipoDialog = false; vm.cambiarEquipo(false) }) { Text("Apagar el equipo") } else TextButton(onClick = { equipoDialog = false }) { Text("Cancelar") } },
        )
    }

    if (autoDialog) {
        AlertDialog(
            onDismissRequest = { autoDialog = false },
            title = { Text("¿Pasar a modo Auto?") },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    Text("En modo Auto, Wichi podrá ejecutar comandos, crear y borrar archivos, usar la VM y tu navegador SIN preguntarte, incluso después de leer páginas de internet (que podrían intentar engañarlo). Solo seguirá preguntando al escribir archivos de configuración del agente.")
                    Text("Úsalo en carpetas que no te importe perder. Puedes volver a Build o Plan cuando quieras.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
            },
            confirmButton = { TextButton(onClick = { autoDialog = false; vm.cambiarModo("auto") }) { Text("Sí, modo Auto") } },
            dismissButton = { TextButton(onClick = { autoDialog = false }) { Text("Cancelar") } },
        )
    }

}

@Composable
fun ChatBubble(item: ChatItem) {
    when (item) {
        is ChatItem.User -> Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.CenterEnd) {
            Surface(
                color = MaterialTheme.colorScheme.surfaceContainerHigh,
                shape = RoundedCornerShape(24.dp),
                modifier = Modifier.widthIn(max = 320.dp),
            ) {
                SelectionContainer {
                    Column(Modifier.padding(horizontal = 18.dp, vertical = 12.dp)) {
                        if (item.text.isNotBlank()) Text(item.text.substringBefore("\n\n[Archivo "), style = MaterialTheme.typography.bodyLarge.copy(fontSize = 16.sp, lineHeight = 24.sp))
                        item.files.forEach { Text("Archivo: $it", style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant) }
                    }
                }
            }
        }
        is ChatItem.Text -> {
            val ctx = LocalContext.current
            // Las líneas «ACCION: …» son para la app, no para leerlas.
            val mostrado = remember(item.text) { Acciones.separarAcciones(item.text).first }
            Column(Modifier.fillMaxWidth()) {
                androidx.compose.foundation.Image(androidx.compose.ui.res.painterResource(R.drawable.wichi_w), contentDescription = null, modifier = Modifier.padding(bottom = 6.dp).size(24.dp))
                SelectionContainer { RichText(mostrado) }
                TextButton(onClick = { copiarAlPortapapeles(ctx, mostrado) }, contentPadding = PaddingValues(horizontal = 0.dp, vertical = 2.dp)) {
                    Text("⧉  Copiar", style = MaterialTheme.typography.labelLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
            }
        }
        is ChatItem.Reasoning -> {
            var open by remember { mutableStateOf(false) }
            Column(Modifier.fillMaxWidth().combinedClickable(onClick = { open = !open })) {
                Text(if (open) "Ocultar razonamiento  ▴" else "Mostrar razonamiento  ▾", style = MaterialTheme.typography.labelLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
                if (open) Text(item.text, Modifier.padding(top = 6.dp), style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        }
        is ChatItem.Tool -> {
            var open by remember { mutableStateOf(false) }
            Card(
                shape = RoundedCornerShape(16.dp),
                colors = CardDefaults.cardColors(containerColor = MaterialTheme.colorScheme.surfaceContainerHigh),
                modifier = Modifier.fillMaxWidth().combinedClickable(onClick = { open = !open }),
            ) {
                Column(Modifier.padding(12.dp)) {
                    Text("Herramienta: ${item.name}" + if (item.status.isNotBlank()) " · ${statusEs(item.status)}" else "", style = MaterialTheme.typography.labelLarge)
                    if (item.summary.isNotBlank() && !open) {
                        Text(item.summary, fontFamily = FontFamily.Monospace, fontSize = 11.sp, maxLines = 1, overflow = TextOverflow.Ellipsis)
                    }
                    if (open) Text(item.detail, fontFamily = FontFamily.Monospace, fontSize = 11.sp)
                }
            }
        }
        is ChatItem.Note -> Surface(color = MaterialTheme.colorScheme.errorContainer, shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
            Text(item.text, Modifier.padding(14.dp), color = MaterialTheme.colorScheme.onErrorContainer, style = MaterialTheme.typography.bodyMedium)
        }
    }
}

/** Filas visibles: un mensaje suelto, o un grupo plegado de razonamientos + herramientas seguidos. */
sealed class Row2 {
    abstract val key: String
    data class One(val item: ChatItem) : Row2() { override val key get() = item.key }
    data class Work(val items: List<ChatItem>) : Row2() { override val key get() = "work:" + items.first().key }
}

fun buildRows(all: List<ChatItem>): List<Row2> {
    val out = ArrayList<Row2>()
    var run = ArrayList<ChatItem>()
    fun flush() {
        if (run.isNotEmpty()) { out.add(Row2.Work(run)); run = ArrayList() }
    }
    for (it in all) {
        if (it is ChatItem.Reasoning || it is ChatItem.Tool) run.add(it) else { flush(); out.add(Row2.One(it)) }
    }
    flush()
    return out
}

fun statusEs(s: String) = when (s) {
    "completed", "success", "listo" -> "listo"
    "running", "pending", "ejecutando" -> "ejecutando…"
    "preparando" -> "preparando…"
    "error", "failed", "falló" -> "falló"
    else -> s
}

@Composable
fun WorkGroup(items: List<ChatItem>) {
    var open by rememberSaveable(items.first().key) { mutableStateOf(false) }
    val tools = items.filterIsInstance<ChatItem.Tool>()
    val running = tools.any { statusEs(it.status).let { s -> s.startsWith("ejecutando") || s.startsWith("preparando") } }
    val failed = tools.count { statusEs(it.status) == "falló" }
    val title = buildString {
        if (tools.isNotEmpty()) append("${tools.size} ${if (tools.size == 1) "herramienta" else "herramientas"}")
        if (items.any { it is ChatItem.Reasoning }) { if (isNotEmpty()) append(" · "); append("razonamiento") }
        if (failed > 0) append(" · $failed fallaron")
        if (running) append(" · ejecutando…")
    }
    Surface(
        color = Color.Transparent,
        shape = RoundedCornerShape(20.dp),
        border = androidx.compose.foundation.BorderStroke(1.dp, MaterialTheme.colorScheme.outlineVariant),
        modifier = if (open) Modifier.fillMaxWidth() else Modifier,
    ) {
        Column(Modifier.combinedClickable(onClick = { open = !open }).padding(horizontal = 14.dp, vertical = 8.dp)) {
            Text(title + if (open) "  ▴" else "  ▾", style = MaterialTheme.typography.labelLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
            val lastTool = tools.lastOrNull()
            if (!open && lastTool != null && lastTool.summary.isNotBlank()) {
                Text(lastTool.name + " · " + lastTool.summary, fontFamily = FontFamily.Monospace, fontSize = 11.sp, maxLines = 1, overflow = TextOverflow.Ellipsis, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
            if (open) {
                Spacer(Modifier.height(8.dp))
                Column(verticalArrangement = Arrangement.spacedBy(6.dp)) { items.forEach { ChatBubble(it) } }
            }
        }
    }
}

@Composable
fun OfflineBanner(offline: Boolean) {
    if (!offline) return
    Surface(color = MaterialTheme.colorScheme.errorContainer, modifier = Modifier.fillMaxWidth()) {
        Text(
            "Sin conexión con el PC. Reintentando…",
            Modifier.padding(horizontal = 12.dp, vertical = 6.dp),
            style = MaterialTheme.typography.labelMedium,
            color = MaterialTheme.colorScheme.onErrorContainer,
        )
    }
}

@Composable
fun ModelDialog(vm: AppViewModel, onClose: () -> Unit) {
    var q by remember { mutableStateOf("") }
    val shown = remember(vm.models, q) {
        vm.models.filter { q.isBlank() || it.name.contains(q, true) || it.id.contains(q, true) }.take(80)
    }
    AlertDialog(
        onDismissRequest = onClose,
        title = { Text("Elegir modelo") },
        text = {
            Column {
                OutlinedTextField(value = q, onValueChange = { q = it }, label = { Text("Buscar") }, singleLine = true)
                if (vm.models.isEmpty()) {
                    Spacer(Modifier.height(12.dp)); CircularProgressIndicator()
                }
                LazyColumn(Modifier.height(320.dp)) {
                    items(shown, key = { it.providerID + "/" + it.id }) { m ->
                        Column(Modifier.fillMaxWidth().combinedClickable(onClick = { vm.switchModel(m); onClose() }).padding(vertical = 8.dp)) {
                            Text(m.name, style = MaterialTheme.typography.bodyLarge)
                            Text(m.providerID + " · " + m.id, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        }
                        HorizontalDivider()
                    }
                }
            }
        },
        confirmButton = { TextButton(onClick = onClose) { Text("Cerrar") } },
    )
}
