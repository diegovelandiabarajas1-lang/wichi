package com.diegovelandia.opencodemovil

import android.Manifest
import android.app.Application
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.speech.RecognitionListener
import android.speech.RecognizerIntent
import android.speech.SpeechRecognizer
import android.speech.tts.TextToSpeech
import android.speech.tts.UtteranceProgressListener
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.animation.core.RepeatMode
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.systemBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.alpha
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.scale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import java.util.Locale

/** Una pregunta que Wichi te hace en voz alta y también en pantalla: respondes diciendo «sí» / «no» o con los botones. */
class Pregunta(val titulo: String, val detalle: String, val alSi: () -> Unit, val alNo: () -> Unit)

/**
 * Modo de voz tipo asistente: escucha lo que dices, hace acciones del teléfono (abrir apps, música, alarmas…)
 * o se lo pregunta al agente, y te lo lee en voz alta. Antes de hacer algo te pide permiso, hablando y en pantalla.
 */
class Voz(private val app: Application, private val vm: AppViewModel) {
    enum class Estado { Inactivo, Escuchando, Pensando, Hablando }

    var activo by mutableStateOf(false)
    var estado by mutableStateOf(Estado.Inactivo)
    var dicho by mutableStateOf("")
    var respuesta by mutableStateOf("")
    var pregunta by mutableStateOf<Pregunta?>(null)
    var pedirMicrofono by mutableStateOf(false)

    private val main = Handler(Looper.getMainLooper())
    private var reconocedor: SpeechRecognizer? = null
    private var tts: TextToSpeech? = null
    private var ttsListo = false
    private var enCola: Pair<String, () -> Unit>? = null
    private var alHablar: (() -> Unit)? = null
    private var vigilante: Job? = null
    private var esperandoAgente = false
    private var permisoPreguntado: String? = null

    private fun tieneMicrofono() = app.checkSelfPermission(Manifest.permission.RECORD_AUDIO) == PackageManager.PERMISSION_GRANTED

    /** Abre el modo de voz (botón «Hablar», gesto de asistente o acceso directo del ícono). */
    fun abrir(inicial: String? = null) {
        if (!tieneMicrofono()) { activo = true; pedirMicrofono = true; return }
        pedirMicrofono = false
        if (activo && estado != Estado.Inactivo) return
        vm.hey.parar()
        activo = true
        dicho = ""; respuesta = ""; pregunta = null
        iniciarTts()
        vigilar()
        // «Hey Wichi, pon música»: lo que viene después del saludo ya es la primera orden.
        if (!inicial.isNullOrBlank()) { dicho = inicial; procesar(inicial) } else escuchar { procesar(it) }
    }

    fun cerrar() {
        vigilante?.cancel(); vigilante = null
        cola.clear()
        esperandoAgente = false
        reconocedor?.run { try { cancel(); destroy() } catch (_: Exception) {} }
        reconocedor = null
        tts?.stop()
        alHablar = null
        pregunta = null
        estado = Estado.Inactivo
        activo = false
        pedirMicrofono = false
        vm.hey.reanudar()
    }

    /** Al salir de la app deja de escuchar (el micrófono no funciona en segundo plano), pero termina de hablar. */
    fun alPausar() {
        if (estado == Estado.Escuchando) cerrar()
    }

    // ───────── Escuchar ─────────
    private fun escuchar(alTerminar: (String?) -> Unit) {
        if (!SpeechRecognizer.isRecognitionAvailable(app)) {
            hablar("Este teléfono no tiene reconocimiento de voz. Instala o activa la app de Google.") { cerrar() }
            return
        }
        reconocedor?.run { try { cancel(); destroy() } catch (_: Exception) {} }
        val r = SpeechRecognizer.createSpeechRecognizer(app)
        reconocedor = r
        estado = Estado.Escuchando
        dicho = ""
        var entregado = false
        fun fin(t: String?) { if (!entregado) { entregado = true; main.post { alTerminar(t) } } }
        r.setRecognitionListener(object : RecognitionListener {
            override fun onReadyForSpeech(params: Bundle?) {}
            override fun onBeginningOfSpeech() {}
            override fun onRmsChanged(rmsdB: Float) {}
            override fun onBufferReceived(buffer: ByteArray?) {}
            override fun onEndOfSpeech() {}
            override fun onEvent(eventType: Int, params: Bundle?) {}
            override fun onPartialResults(partialResults: Bundle?) {
                partialResults?.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION)?.firstOrNull()?.let { dicho = it }
            }
            override fun onResults(results: Bundle?) {
                val t = results?.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION)?.firstOrNull()?.trim()
                if (!t.isNullOrEmpty()) dicho = t
                fin(t)
            }
            override fun onError(error: Int) { fin(null) }
        })
        val i = Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
            .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
            .putExtra(RecognizerIntent.EXTRA_LANGUAGE, Locale.getDefault().toLanguageTag())
            .putExtra(RecognizerIntent.EXTRA_PARTIAL_RESULTS, true)
            .putExtra(RecognizerIntent.EXTRA_MAX_RESULTS, 3)
        try { r.startListening(i) } catch (_: Exception) { fin(null) }
    }

    // ───────── Hablar ─────────
    private fun iniciarTts() {
        if (tts != null) return
        tts = TextToSpeech(app) { st ->
            if (st == TextToSpeech.SUCCESS) {
                val t = tts ?: return@TextToSpeech
                val l = Locale.getDefault().takeIf { it.language == "es" } ?: Locale("es")
                if (t.setLanguage(l) < 0) t.setLanguage(Locale("es"))
                t.setOnUtteranceProgressListener(object : UtteranceProgressListener() {
                    override fun onStart(utteranceId: String?) {}
                    override fun onDone(utteranceId: String?) { main.post { val f = alHablar; alHablar = null; f?.invoke() } }
                    @Deprecated("Deprecated in Java")
                    override fun onError(utteranceId: String?) { main.post { val f = alHablar; alHablar = null; f?.invoke() } }
                })
                ttsListo = true
                enCola?.let { (txt, cb) -> enCola = null; hablar(txt, cb) }
            }
        }
    }

    /** Dice el texto en voz alta; al terminar (o si no hay voz) llama a `alTerminar`. */
    private fun hablar(texto: String, alTerminar: () -> Unit = {}) {
        respuesta = texto
        iniciarTts()
        if (!ttsListo) { enCola = texto to alTerminar; return }
        reconocedor?.run { try { cancel() } catch (_: Exception) {} }
        estado = Estado.Hablando
        alHablar = alTerminar
        val r = tts?.speak(texto, TextToSpeech.QUEUE_FLUSH, null, "wichi-" + System.nanoTime())
        if (r != TextToSpeech.SUCCESS) { alHablar = null; alTerminar() }
    }

    // ───────── Entender y actuar ─────────
    /** Acciones que el agente pidió en su respuesta: se hacen una tras otra, cada una con su permiso. */
    private val cola = kotlin.collections.ArrayDeque<String>()

    /** Termina una acción: sigue con la siguiente que pidió el agente; si no queda ninguna, sigue la conversación. */
    private fun terminarAccion() {
        val s = cola.removeFirstOrNull()
        if (s == null) continuar() else procesar(s, desdeAgente = true)
    }

    /**
     * Conversación continua: después de responder te vuelve a escuchar, sin salir al chat. Se cierra solo si no dices nada,
     * si te despides («gracias», «adiós», «eso es todo») o si tocas la X.
     */
    private fun continuar() {
        if (!activo) return
        escuchar { t ->
            when {
                t.isNullOrBlank() -> cerrar()
                Acciones.esDespedida(t) -> hablar("Hasta luego.") { cerrar() }
                else -> procesar(t)
            }
        }
    }

    private fun procesar(texto: String?, desdeAgente: Boolean = false) {
        if (texto.isNullOrBlank()) { if (desdeAgente) terminarAccion() else hablar("No te escuché. Inténtalo de nuevo.") { cerrar() }; return }
        val accion = Acciones.interpretar(app, texto)
        if (accion == null) { if (desdeAgente) terminarAccion() else alAgente(Acciones.limpiar(texto).ifBlank { texto }); return }
        if (accion.soloDecir) { hablar(accion.pregunta) { terminarAccion() }; return }
        val hacer = {
            estado = Estado.Pensando
            vm.viewModelScope.launch {
                val ok = try { accion.ejecutar(app) } catch (_: Exception) { false }
                val dice = if (ok) (accion.dicho ?: accion.listo) else (accion.dicho ?: "No pude hacerlo en este teléfono.")
                if (dice.isBlank()) terminarAccion() else hablar(dice) { terminarAccion() }
            }
            Unit
        }
        // Lo inofensivo (pausa, siguiente, volumen…) se hace sin preguntar; el resto pide permiso.
        if (!accion.confirmar) hacer()
        else preguntar(Pregunta(accion.pregunta, "", alSi = hacer, alNo = { cola.clear(); hablar("Vale, cancelado.") { continuar() } }))
    }

    /** La dice, escucha «sí» o «no» (hasta 2 intentos) y deja los botones en pantalla por si prefieres tocar. */
    private fun preguntar(p: Pregunta, intento: Int = 0) {
        pregunta = p
        fun escucharRespuesta(n: Int) {
            if (pregunta !== p) return
            escuchar { r ->
                if (pregunta !== p) return@escuchar
                when (r?.let { Acciones.siNo(it) }) {
                    true -> responder(true)
                    false -> responder(false)
                    null -> if (n < 1) hablar("Dime sí o no, o toca un botón.") { escucharRespuesta(n + 1) } else estado = Estado.Inactivo
                }
            }
        }
        hablar(p.titulo + (if (p.detalle.isNotBlank()) " " + p.detalle else "")) { escucharRespuesta(intento) }
    }

    /** Respuesta a la pregunta pendiente (voz o botón). */
    fun responder(si: Boolean) {
        val p = pregunta ?: return
        pregunta = null
        reconocedor?.run { try { cancel() } catch (_: Exception) {} }
        tts?.stop(); alHablar = null
        if (si) p.alSi() else p.alNo()
    }

    // ───────── Preguntarle al agente ─────────
    private fun alAgente(texto: String) {
        if (vm.screen == Screen.Connect || vm.screen == Screen.Account || vm.screen == Screen.Hosting || vm.screen == Screen.Vps || vm.screen == Screen.Setup) {
            hablar("Primero conecta tu servidor de Wichi.") { cerrar() }; return
        }
        estado = Estado.Pensando
        respuesta = "Pensando…"
        esperandoAgente = true
        // El agente recibe, ocultas en el chat, las instrucciones para poder pedir acciones del teléfono.
        val enviado = Acciones.PROTOCOLO + "\n" + texto
        if (vm.current != null) vm.send(enviado) else vm.startWith(vm.serverKind, enviado)
    }

    /** Vigila al agente: te lee la respuesta cuando termina y te pregunta en voz alta cuando pide permiso. */
    private fun vigilar() {
        vigilante?.cancel()
        vigilante = vm.viewModelScope.launch {
            var vioOcupado = false
            var espera = 0
            while (activo) {
                delay(400)
                if (!esperandoAgente) { vioOcupado = false; espera = 0; continue }
                // Permiso pedido por el agente: se pregunta hablando.
                val perm = vm.permissions.firstOrNull()
                if (perm != null && pregunta == null && permisoPreguntado != perm.id) {
                    permisoPreguntado = perm.id
                    reconocedor?.run { try { cancel() } catch (_: Exception) {} }
                    preguntar(
                        Pregunta(
                            "El agente pide permiso: " + perm.action + ".",
                            "¿Lo permito esta vez?",
                            alSi = { vm.replyPermission(perm, "once"); estado = Estado.Pensando; respuesta = "Pensando…" },
                            alNo = { vm.replyPermission(perm, "reject"); estado = Estado.Pensando; respuesta = "Pensando…" },
                        ),
                    )
                    continue
                }
                if (pregunta != null) continue
                if (vm.busy) { vioOcupado = true; continue }
                if (vioOcupado) {
                    esperandoAgente = false
                    delay(800)
                    val txt = vm.items.lastOrNull { it is ChatItem.Text } as? ChatItem.Text
                    // El agente puede pedir acciones del teléfono con líneas «ACCION: …»: no se leen, se hacen después de hablar.
                    val (hablado, acciones) = Acciones.separarAcciones(txt?.text.orEmpty())
                    val limpio = paraVoz(hablado)
                    cola.clear(); cola.addAll(acciones)
                    if (limpio.isBlank() && acciones.isEmpty()) hablar("Listo.") { continuar() }
                    else if (limpio.isBlank()) terminarAccion()
                    else hablar(limpio) { terminarAccion() }
                } else if (++espera > 60) {
                    // 24 s sin que el agente arranque (servidor dormido, sin conexión…)
                    esperandoAgente = false
                    hablar("No obtuve respuesta del servidor. Mira la conversación en la app.") { cerrar() }
                }
            }
        }
    }

    /** Quita el formato de la respuesta (código, enlaces, símbolos) para leerla en voz alta, y la acorta. */
    private fun paraVoz(md: String): String {
        var t = md.replace(Regex("```[\\s\\S]*?```"), " (hay código en la pantalla) ")
        t = t.replace(Regex("!?\\[([^\\]]*)\\]\\([^)]*\\)"), "$1")
        t = t.replace(Regex("https?://\\S+"), "un enlace")
        t = t.replace(Regex("[`*_#>|~]"), "").replace(Regex("^\\s*[-•]\\s+", RegexOption.MULTILINE), "")
        t = t.replace(Regex("\\s+"), " ").trim()
        return if (t.length > 600) t.take(600).substringBeforeLast(' ') + ". El resto está en la pantalla." else t
    }

    fun liberar() {
        cerrar()
        tts?.shutdown(); tts = null; ttsListo = false
    }
}

/** Pide el micrófono y muestra la pantalla de voz encima de todo. */
@Composable
fun VozHost(vm: AppViewModel) {
    val voz = vm.voz
    val pedir = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { ok ->
        voz.pedirMicrofono = false
        if (ok) voz.abrir() else voz.cerrar()
    }
    LaunchedEffect(voz.pedirMicrofono) { if (voz.pedirMicrofono) pedir.launch(Manifest.permission.RECORD_AUDIO) }
    if (voz.activo && !voz.pedirMicrofono) {
        Dialog(
            onDismissRequest = { voz.cerrar() },
            properties = DialogProperties(usePlatformDefaultWidth = false, decorFitsSystemWindows = false),
        ) {
            VozPantalla(voz)
        }
    }
}

@Composable
private fun VozPantalla(voz: Voz) {
    Surface(Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
        Column(
            Modifier.fillMaxSize().systemBarsPadding().padding(24.dp),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.End) {
                TextButton(onClick = { voz.cerrar() }) { Text("Cerrar") }
            }
            Column(
                Modifier.weight(1f).fillMaxWidth().verticalScroll(rememberScrollState()),
                horizontalAlignment = Alignment.CenterHorizontally,
                verticalArrangement = Arrangement.Center,
            ) {
                Orbe(voz.estado)
                Spacer(Modifier.height(28.dp))
                Text(
                    when (voz.estado) {
                        Voz.Estado.Escuchando -> "Te escucho…"
                        Voz.Estado.Pensando -> "Pensando…"
                        Voz.Estado.Hablando -> "Wichi"
                        Voz.Estado.Inactivo -> if (voz.pregunta != null) "Esperando tu respuesta" else "Listo"
                    },
                    style = MaterialTheme.typography.titleMedium,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                )
                if (voz.dicho.isNotBlank()) {
                    Spacer(Modifier.height(14.dp))
                    Text("«" + voz.dicho + "»", style = MaterialTheme.typography.headlineSmall, textAlign = TextAlign.Center)
                }
                if (voz.respuesta.isNotBlank() && voz.estado != Voz.Estado.Escuchando) {
                    Spacer(Modifier.height(14.dp))
                    Text(voz.respuesta, style = MaterialTheme.typography.bodyLarge, textAlign = TextAlign.Center, color = MaterialTheme.colorScheme.onSurfaceVariant)
                }
                if (voz.estado == Voz.Estado.Inactivo && voz.pregunta == null) {
                    Spacer(Modifier.height(20.dp))
                    Button(onClick = { voz.abrir() }) { Text("Hablar otra vez") }
                }
            }
            voz.pregunta?.let { p ->
                Surface(color = MaterialTheme.colorScheme.surfaceContainerHigh, shape = RoundedCornerShape(20.dp), modifier = Modifier.fillMaxWidth()) {
                    Column(Modifier.padding(18.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                        Text(p.titulo, style = MaterialTheme.typography.titleMedium)
                        if (p.detalle.isNotBlank()) Text(p.detalle, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        Row(horizontalArrangement = Arrangement.spacedBy(10.dp), modifier = Modifier.fillMaxWidth()) {
                            OutlinedButton(onClick = { voz.responder(false) }, modifier = Modifier.weight(1f)) { Text("No") }
                            Button(onClick = { voz.responder(true) }, modifier = Modifier.weight(1f)) { Text("Sí") }
                        }
                        Text("También puedes decir «sí» o «no».", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                }
            }
        }
    }
}

@Composable
private fun Orbe(estado: Voz.Estado) {
    val t = rememberInfiniteTransition(label = "orbe")
    val latido by t.animateFloat(
        initialValue = 0.9f, targetValue = 1.15f,
        animationSpec = infiniteRepeatable(tween(if (estado == Voz.Estado.Escuchando) 700 else 1100), RepeatMode.Reverse),
        label = "latido",
    )
    val escala = if (estado == Voz.Estado.Inactivo) 1f else latido
    Box(contentAlignment = Alignment.Center, modifier = Modifier.size(180.dp)) {
        Box(Modifier.size(170.dp).scale(escala).alpha(0.18f).clip(CircleShape).background(MaterialTheme.colorScheme.primary))
        Box(Modifier.size(120.dp).scale(1f + (escala - 1f) / 2).alpha(0.35f).clip(CircleShape).background(MaterialTheme.colorScheme.primary))
        Box(Modifier.size(70.dp).clip(CircleShape).background(MaterialTheme.colorScheme.primary))
    }
}
