@file:OptIn(ExperimentalMaterial3Api::class, ExperimentalFoundationApi::class)

package com.diegovelandia.opencodemovil

import android.content.ClipData
import android.content.ClipboardManager
import android.app.Activity
import android.content.ActivityNotFoundException
import android.content.Context
import android.content.Intent
import android.speech.RecognizerIntent
import android.widget.Toast
import androidx.compose.ui.window.PopupProperties
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.ExperimentalFoundationApi
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.combinedClickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TextField
import androidx.compose.material3.TextFieldDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import com.google.mlkit.vision.barcode.common.Barcode
import com.google.mlkit.vision.codescanner.GmsBarcodeScannerOptions
import com.google.mlkit.vision.codescanner.GmsBarcodeScanning
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

private val AcentoSuave = Color(0xFF8AB4F8)

fun copiarAlPortapapeles(ctx: Context, texto: String) {
    val cm = ctx.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
    cm.setPrimaryClip(ClipData.newPlainText("OpenCode", texto))
}

/** Barra de escritura en píldora: clip (adjuntar y comandos), campo, y botón de enviar/detener. */
@Composable
fun Composer(
    vm: AppViewModel,
    input: String,
    onInput: (String) -> Unit,
    placeholder: String,
    onSend: () -> Unit,
    modifier: Modifier = Modifier,
    modeChip: (@Composable () -> Unit)? = null,
) {
    val picker = rememberLauncherForActivityResult(ActivityResultContracts.GetMultipleContents()) { uris -> if (uris.isNotEmpty()) vm.attach(uris) }
    var plus by remember { mutableStateOf(false) }
    val ctx = LocalContext.current
    // Dictado: usa el reconocimiento de voz del teléfono (sin permisos extra) y agrega lo dicho al texto.
    val dictado = rememberLauncherForActivityResult(ActivityResultContracts.StartActivityForResult()) { r ->
        if (r.resultCode == Activity.RESULT_OK) {
            val dicho = r.data?.getStringArrayListExtra(RecognizerIntent.EXTRA_RESULTS)?.firstOrNull()?.trim().orEmpty()
            if (dicho.isNotEmpty()) onInput(if (input.isBlank()) dicho else input.trimEnd() + " " + dicho)
        }
    }
    fun dictar() {
        val i = Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
            .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
            .putExtra(RecognizerIntent.EXTRA_LANGUAGE, java.util.Locale.getDefault().toLanguageTag())
            .putExtra(RecognizerIntent.EXTRA_PROMPT, "Habla ahora…")
        try { dictado.launch(i) } catch (_: ActivityNotFoundException) {
            Toast.makeText(ctx, "Este teléfono no tiene dictado por voz instalado (app de Google).", Toast.LENGTH_LONG).show()
        }
    }
    val pedirMic = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { ok ->
        if (!ok) Toast.makeText(ctx, "Sin permiso de micrófono no puedo reconocerte.", Toast.LENGTH_LONG).show()
        else Toast.makeText(ctx, "Listo. Toca otra vez el micrófono.", Toast.LENGTH_SHORT).show()
    }
    // Con la voz activada en Ajustes graba y reconoce aquí; si no, es el dictado de siempre.
    fun hablar() = vm.identidad.hablar(
        alTexto = { dicho, hablante -> vm.porVoz = dicho to hablante; onInput(dicho); onSend() },
        dictado = { dictar() },
        conMicrofono = {
            val si = ctx.checkSelfPermission(android.Manifest.permission.RECORD_AUDIO) == android.content.pm.PackageManager.PERMISSION_GRANTED
            if (!si) pedirMic.launch(android.Manifest.permission.RECORD_AUDIO)
            si
        },
    )
    // Menú de «/»: al empezar el texto con / se muestran las skills y comandos que coinciden.
    val prefijo = if (input.startsWith("/") && !input.contains(' ') && !input.contains('\n')) input.drop(1) else null
    val sugeridos = if (prefijo == null) emptyList() else vm.commands.filter { it.first.startsWith(prefijo, true) } + vm.commands.filter { !it.first.startsWith(prefijo, true) && it.first.contains(prefijo, true) }
    Column(modifier) {
        if (vm.identidad.activo.isNotEmpty()) {
            Text("Perfil: ${vm.identidad.activoNombre}  ✕", Modifier.padding(start = 16.dp, bottom = 4.dp).clickable { vm.identidad.usar("", "") }, style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.primary)
        }
        if (vm.attachments.isNotEmpty() || vm.attaching) {
            Row(Modifier.horizontalScroll(rememberScrollState()).padding(start = 8.dp, bottom = 6.dp), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                vm.attachments.forEach { a ->
                    Surface(color = MaterialTheme.colorScheme.surfaceContainerHighest, shape = RoundedCornerShape(12.dp), modifier = Modifier.clickable { vm.attachments.remove(a) }) {
                        Text(a.name.take(24) + "  ✕", Modifier.padding(horizontal = 10.dp, vertical = 6.dp), style = MaterialTheme.typography.labelMedium)
                    }
                }
                if (vm.attaching) Text("Leyendo…", Modifier.padding(6.dp), style = MaterialTheme.typography.labelMedium)
            }
        }
        Surface(shape = RoundedCornerShape(28.dp), color = MaterialTheme.colorScheme.surfaceContainerHigh) {
            Column {
                Box {
                    TextField(
                        value = input,
                        onValueChange = onInput,
                        placeholder = { Text(placeholder, color = MaterialTheme.colorScheme.onSurfaceVariant) },
                        maxLines = 6,
                        modifier = Modifier.fillMaxWidth(),
                        colors = TextFieldDefaults.colors(
                            focusedContainerColor = Color.Transparent,
                            unfocusedContainerColor = Color.Transparent,
                            focusedIndicatorColor = Color.Transparent,
                            unfocusedIndicatorColor = Color.Transparent,
                        ),
                    )
                    DropdownMenu(
                        expanded = sugeridos.isNotEmpty(),
                        onDismissRequest = { },
                        properties = PopupProperties(focusable = false),
                        modifier = Modifier.heightIn(max = 320.dp),
                    ) {
                        sugeridos.forEach { (name, desc) ->
                            DropdownMenuItem(
                                text = { FilaComando(name, desc) },
                                onClick = { onInput("/$name ") },
                            )
                        }
                    }
                }
                Row(Modifier.padding(start = 8.dp, end = 8.dp, bottom = 8.dp), verticalAlignment = Alignment.CenterVertically) {
                    Box {
                        Box(
                            Modifier.size(34.dp).clip(CircleShape).clickable { plus = true },
                            contentAlignment = Alignment.Center,
                        ) {
                            androidx.compose.foundation.Image(
                                painter = androidx.compose.ui.res.painterResource(R.drawable.ic_clip),
                                contentDescription = "Adjuntar",
                                modifier = Modifier.size(18.dp),
                            )
                        }
                        DropdownMenu(expanded = plus, onDismissRequest = { plus = false }) {
                            DropdownMenuItem(
                                text = {
                                    Row(verticalAlignment = Alignment.CenterVertically) {
                                        androidx.compose.foundation.Image(androidx.compose.ui.res.painterResource(R.drawable.ic_clip), contentDescription = null, modifier = Modifier.size(18.dp))
                                        Spacer(Modifier.width(10.dp))
                                        Text("Adjuntar archivo o imagen")
                                    }
                                },
                                onClick = { plus = false; picker.launch("*/*") },
                            )
                            if (vm.commands.isNotEmpty()) androidx.compose.material3.HorizontalDivider()
                            vm.commands.forEach { (name, desc) ->
                                DropdownMenuItem(
                                    text = { FilaComando(name, desc) },
                                    onClick = { plus = false; onInput("/$name ") },
                                )
                            }
                        }
                    }
                    Spacer(Modifier.width(8.dp))
                    modeChip?.invoke()
                    Spacer(Modifier.weight(1f))
                    val puedeEnviar = input.isNotBlank() || vm.attachments.isNotEmpty()
                    if (vm.busy && vm.screen is Screen.Chat) {
                        Box(
                            Modifier.size(38.dp).clip(CircleShape).background(MaterialTheme.colorScheme.primary).clickable { vm.interrupt() },
                            contentAlignment = Alignment.Center,
                        ) { Text("■", color = MaterialTheme.colorScheme.onPrimary, fontSize = 16.sp) }
                    } else if (!puedeEnviar) {
                        // «Hablar con Wichi»: conversación por voz (abre apps, pone música, te pide permiso hablando…)
                        Box(
                            Modifier.height(34.dp).clip(CircleShape).background(MaterialTheme.colorScheme.primary).clickable { vm.voz.abrir() }.padding(horizontal = 14.dp),
                            contentAlignment = Alignment.Center,
                        ) { Text("Hablar", color = MaterialTheme.colorScheme.onPrimary, fontSize = 13.sp) }
                        Spacer(Modifier.width(8.dp))
                        Box(
                            Modifier.size(34.dp).clip(CircleShape).background(MaterialTheme.colorScheme.surfaceContainerHighest).clickable { hablar() },
                            contentAlignment = Alignment.Center,
                        ) {
                            androidx.compose.foundation.Image(
                                painter = androidx.compose.ui.res.painterResource(R.drawable.ic_mic),
                                contentDescription = "Dictar",
                                modifier = Modifier.size(19.dp),
                            )
                        }
                    } else {
                        Box(
                            Modifier.size(38.dp).clip(CircleShape).clickable(enabled = puedeEnviar) { onSend() },
                            contentAlignment = Alignment.Center,
                        ) {
                            androidx.compose.foundation.Image(
                                painter = androidx.compose.ui.res.painterResource(R.drawable.btn_enviar),
                                contentDescription = "Enviar",
                                modifier = Modifier.fillMaxSize(),
                            )
                        }
                    }
                }
            }
        }
    }
}

/** Selector de servidor local (ya no hay Cloud ni VPS: todo corre en este celular). */
@Composable
fun ModeChip(kind: String, onPick: (String) -> Unit) {
    Box {
        Surface(
            shape = RoundedCornerShape(16.dp),
            color = MaterialTheme.colorScheme.surfaceContainerHighest,
            modifier = Modifier.clickable { },
        ) {
            Text(
                "Local  ▾",
                Modifier.padding(horizontal = 12.dp, vertical = 8.dp),
                style = MaterialTheme.typography.labelLarge,
            )
        }
    }
}

// ───────────────────────── Inicio ─────────────────────────
@Composable
fun HomeScreen(vm: AppViewModel) {
    var input by rememberSaveable { mutableStateOf("") }
    var cuenta by remember(vm.serverUrl, vm.servers) { mutableStateOf(vm.servers.firstOrNull { it.url == vm.serverUrl }) }
    var añadirCuenta by remember { mutableStateOf(false) }
    if (añadirCuenta) AddAccountDialog(vm) { añadirCuenta = false }
    var menu by remember { mutableStateOf(false) }
    val fondo = Brush.radialGradient(
        colors = listOf(Color(0xFF1A2330), MaterialTheme.colorScheme.background),
        center = androidx.compose.ui.geometry.Offset(540f, 500f),
        radius = 1400f,
    )
    Box(Modifier.fillMaxSize().background(fondo)) {
        Column(Modifier.fillMaxSize().statusBarsPadding().navigationBarsPadding().imePadding()) {
            Row(Modifier.fillMaxWidth().padding(horizontal = 8.dp, vertical = 4.dp), verticalAlignment = Alignment.CenterVertically) {
                TextButton(onClick = { vm.drawerRequest++ }) { Text("☰", fontSize = 22.sp) }
                Spacer(Modifier.weight(1f))
                if (vm.offline) Text("sin conexión", style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.error)
                else Text(vm.serverName.ifBlank { "Conectado" }, style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                Spacer(Modifier.width(12.dp))
            }
            if (vm.restauroClave || vm.restauroChats > 0) {
                LaunchedEffect(vm.restauroClave, vm.restauroChats) { delay(7000); vm.restauroClave = false; vm.restauroChats = 0 }
                Surface(shape = RoundedCornerShape(16.dp), color = MaterialTheme.colorScheme.secondaryContainer, modifier = Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 4.dp)) {
                    Text(
                        "Tu servidor se había reiniciado: " + listOfNotNull(
                            if (vm.restauroChats > 0) "restauré ${vm.restauroChats} " + (if (vm.restauroChats == 1) "conversación" else "conversaciones") else null,
                            if (vm.restauroClave) "tu clave" else null,
                        ).joinToString(" y ") + ".",
                        Modifier.padding(12.dp),
                        style = MaterialTheme.typography.bodyMedium,
                    )
                }
            }
            Column(Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(horizontal = 20.dp), verticalArrangement = Arrangement.Center) {
                Text("¿En qué trabajamos hoy?", style = MaterialTheme.typography.headlineLarge, modifier = Modifier.padding(bottom = 20.dp))
                Composer(
                    vm = vm,
                    input = input,
                    onInput = { input = it },
                    placeholder = "Pregúntale a Wichi",
                    onSend = { val t = input; input = ""; val c = cuenta; if (c != null) vm.startWithOn(c, t) else vm.startWith(t) },
                    modeChip = { CuentaChip(vm, cuenta, onPick = { cuenta = it }, onAdd = { añadirCuenta = true }) },
                )
                Spacer(Modifier.height(14.dp))
                Row(Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    Surface(
                        shape = RoundedCornerShape(18.dp),
                        color = MaterialTheme.colorScheme.surfaceContainer,
                        modifier = Modifier.clickable { vm.screen = Screen.ConectarPc },
                    ) {
                        Column(horizontalAlignment = Alignment.CenterHorizontally, modifier = Modifier.padding(horizontal = 12.dp, vertical = 9.dp)) {
                            androidx.compose.foundation.Image(
                                painter = androidx.compose.ui.res.painterResource(R.drawable.logo_wichi),
                                contentDescription = "Conectar PC",
                                modifier = Modifier.size(24.dp),
                            )
                            Spacer(Modifier.height(4.dp))
                            Text("Conectar mi Wichi", style = MaterialTheme.typography.labelMedium, maxLines = 1)
                        }
                    }
                    listOf("Resume un archivo", "Depura un error", "Compara dos opciones", "Explícame este código").forEach { s ->
                        Surface(shape = RoundedCornerShape(18.dp), color = MaterialTheme.colorScheme.surfaceContainer, modifier = Modifier.clickable { input = "$s: " }) {
                            Text(s, Modifier.padding(horizontal = 14.dp, vertical = 9.dp), style = MaterialTheme.typography.labelLarge)
                        }
                    }
                }
                if (vm.sessions.isNotEmpty()) {
                    Spacer(Modifier.height(28.dp))
                    Text("Recientes", style = MaterialTheme.typography.labelLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    vm.sessions.take(4).forEach { s ->
                        Text(
                            s.title,
                            Modifier.fillMaxWidth().clickable { vm.openSession(s) }.padding(vertical = 11.dp),
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis,
                            style = MaterialTheme.typography.bodyLarge,
                        )
                    }
                    TextButton(onClick = { vm.openHistory() }, contentPadding = PaddingValues(0.dp)) { Text("Ver todo el historial →") }
                }
            }
        }
    }
}

// ───────────────────────── Avisos dentro del chat ─────────────────────────
/** Pide la clave de NVIDIA del usuario de forma amable; la clave se pega en un mensaje y no se manda al modelo. */
@Composable
fun KeyCard(vm: AppViewModel) {
    val uri = LocalUriHandler.current
    if (vm.keySavedNote) {
        LaunchedEffect(Unit) { delay(4000); vm.keySavedNote = false }
        Surface(shape = RoundedCornerShape(16.dp), color = MaterialTheme.colorScheme.secondaryContainer, modifier = Modifier.fillMaxWidth().padding(horizontal = 12.dp, vertical = 4.dp)) {
            Text("✓ Clave guardada solo en este servidor. Ya puedo responder.", Modifier.padding(12.dp), style = MaterialTheme.typography.bodyMedium)
        }
    } else if (vm.needsKey == true) {
        Surface(shape = RoundedCornerShape(16.dp), color = MaterialTheme.colorScheme.surfaceContainerHigh, modifier = Modifier.fillMaxWidth().padding(horizontal = 12.dp, vertical = 4.dp)) {
            Column(Modifier.padding(14.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                Text("Antes de empezar necesito tu clave de NVIDIA", style = MaterialTheme.typography.titleSmall)
                Text(
                    "Pégala aquí abajo en un mensaje (empieza por nvapi-). No la usará nadie más: se guarda solo en este servidor y no se envía al modelo.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
                TextButton(onClick = { uri.openUri("https://build.nvidia.com/settings/api-keys") }, contentPadding = PaddingValues(0.dp)) { Text("Conseguir mi clave gratis →") }
            }
        }
    }
}

/** «Pensando…» mientras el modelo trabaja y aún no hay respuesta visible. */
@Composable
fun PensandoIndicator() {
    val t = rememberInfiniteTransition(label = "pensando")
    val a by t.animateFloat(0.35f, 1f, infiniteRepeatable(tween(800), RepeatMode.Reverse), label = "alfa")
    Row(Modifier.padding(vertical = 4.dp), verticalAlignment = Alignment.CenterVertically) {
        androidx.compose.foundation.Image(androidx.compose.ui.res.painterResource(R.drawable.wichi_w), contentDescription = null, modifier = Modifier.size(20.dp).alpha(a))
        Spacer(Modifier.width(8.dp))
        Text("Pensando…", color = MaterialTheme.colorScheme.onSurfaceVariant, modifier = Modifier.alpha(a))
    }
}

// ───────────────────────── Bienvenida: guía de la clave ─────────────────────────
@Composable
internal fun PasoGuia(n: Int, titulo: String, texto: String, contenido: @Composable () -> Unit) {
    Surface(shape = RoundedCornerShape(20.dp), color = MaterialTheme.colorScheme.surfaceContainer, modifier = Modifier.fillMaxWidth()) {
        Row(Modifier.padding(16.dp), horizontalArrangement = Arrangement.spacedBy(14.dp)) {
            Box(Modifier.size(34.dp).clip(CircleShape).background(MaterialTheme.colorScheme.primary), contentAlignment = Alignment.Center) {
                Text("$n", color = MaterialTheme.colorScheme.onPrimary, fontWeight = FontWeight.Bold)
            }
            Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                Text(titulo, style = MaterialTheme.typography.titleMedium)
                Text(texto, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                contenido()
            }
        }
    }
}

/** Primera vez: tres pasos cortos para conseguir y guardar la clave personal de NVIDIA. */
@Composable
fun WelcomeKey(vm: AppViewModel) {
    val uri = LocalUriHandler.current
    val ctx = LocalContext.current
    var clave by rememberSaveable { mutableStateOf("") }
    var aviso by remember { mutableStateOf<String?>(null) }
    val fondo = Brush.radialGradient(
        colors = listOf(Color(0xFF1A2330), MaterialTheme.colorScheme.background),
        center = androidx.compose.ui.geometry.Offset(540f, 300f),
        radius = 1500f,
    )
    Box(Modifier.fillMaxSize().background(fondo)) {
        Column(
            Modifier.fillMaxSize().statusBarsPadding().navigationBarsPadding().imePadding().verticalScroll(rememberScrollState()).padding(20.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp),
        ) {
            Spacer(Modifier.height(12.dp))
            androidx.compose.foundation.Image(androidx.compose.ui.res.painterResource(R.drawable.wichi_w), contentDescription = null, modifier = Modifier.size(40.dp))
            // En el motor de este celular se puede elegir proveedor; un servidor remoto solo recibe la de NVIDIA desde aquí.
            val enCelular = vm.serverKind == "local"
            var elegido by rememberSaveable { mutableStateOf("nvidia") }
            var abierto by remember { mutableStateOf(false) }
            val p = ProveedorClave.por(elegido)
            Text("¡Hola! Solo falta un paso", style = MaterialTheme.typography.headlineMedium)
            Text(
                "Para que Wichi te responda necesitas tu propia clave de API. Recomendamos NVIDIA: es gratis y tarda unos 2 minutos.",
                style = MaterialTheme.typography.bodyLarge,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            if (enCelular) {
                Box {
                    FilledTonalButton(onClick = { abierto = true }) {
                        Text("Proveedor: " + p.nombre + (if (p.id == "nvidia") " (recomendado)" else "") + "  ▾")
                    }
                    androidx.compose.material3.DropdownMenu(expanded = abierto, onDismissRequest = { abierto = false }) {
                        ProveedorClave.TODOS.forEach { o ->
                            androidx.compose.material3.DropdownMenuItem(
                                text = { Text(o.nombre + if (o.id == "nvidia") " (recomendado)" else "") },
                                onClick = { elegido = o.id; abierto = false; clave = ""; aviso = null },
                            )
                        }
                    }
                }
            }
            PasoGuia(1, "Consigue tu clave de ${p.nombre}", p.pasos.joinToString("\n")) {
                FilledTonalButton(onClick = { uri.openUri(p.url) }) { Text("Abrir la página de claves") }
            }
            PasoGuia(2, "Pégala aquí", "Vuelve a esta app y pega la clave.") {
                OutlinedTextField(
                    value = clave,
                    onValueChange = { clave = it.trim(); aviso = null },
                    placeholder = { Text(p.prefijo + "…") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    TextButton(onClick = {
                        val cm = ctx.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
                        val t = cm.primaryClip?.getItemAt(0)?.text?.toString()?.trim() ?: ""
                        if (t.isNotEmpty()) clave = t else aviso = "No hay nada copiado todavía."
                    }) { Text("Pegar") }
                    Button(
                        enabled = clave.isNotBlank(),
                        onClick = {
                            val mal = p.validar(clave)
                            if (mal != null) aviso = mal
                            else { aviso = null; vm.saveNvidiaKey(clave, proveedor = p.id); clave = "" }
                        },
                    ) { Text("Guardar y empezar") }
                }
                (aviso ?: vm.keyMsg)?.let { Text(it, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant) }
            }
            if (!enCelular) TextButton(onClick = { vm.welcomeDismissed = true }) { Text("Ahora no") }
        }
    }
}


/** Primera frase de la descripción, a lo sumo ~48 caracteres (el menú de «/» es de una línea por comando). */
private fun descCorta(d: String): String {
    val t = d.replace("\r", " ").replace("\n", " ").trim()
    val i = t.indexOfAny(charArrayOf('.', ':'))
    val p = if (i > 8) t.substring(0, i) else t
    return if (p.length > 48) p.substring(0, 47).trimEnd() + "…" else p
}

/** Una línea por comando: nombre y, en gris y más pequeña, una frase corta. */
@Composable
private fun FilaComando(name: String, desc: String) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        Text("/$name", fontSize = 14.sp, fontWeight = FontWeight.Medium, maxLines = 1)
        val d = descCorta(desc)
        if (d.isNotBlank()) {
            Spacer(Modifier.width(8.dp))
            Text(d, fontSize = 12.sp, maxLines = 1, overflow = TextOverflow.Ellipsis, color = MaterialTheme.colorScheme.onSurfaceVariant, modifier = Modifier.weight(1f, fill = false))
        }
    }
}
