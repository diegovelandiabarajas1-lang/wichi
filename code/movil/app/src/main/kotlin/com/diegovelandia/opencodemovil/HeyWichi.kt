package com.diegovelandia.opencodemovil

import android.Manifest
import android.app.Application
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.speech.RecognitionListener
import android.speech.RecognizerIntent
import android.speech.SpeechRecognizer
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.launch
import java.text.Normalizer
import java.util.Locale

/**
 * «Hey Wichi» con la app abierta: mientras la app está en pantalla escucha en bucle y, al oír el saludo, abre el modo de voz
 * (y si dijiste algo después, «Hey Wichi, pon música», eso ya es la primera orden).
 * Usa el reconocimiento de voz del teléfono, así que gasta algo de batería y en algunos teléfonos puede sonar el pitido de
 * «escuchando» cada pocos segundos. Solo funciona con la app abierta: Android no deja escuchar siempre a una app normal.
 */
class HeyWichi(private val app: Application, private val vm: AppViewModel) {
    private val prefs = app.getSharedPreferences("hey_wichi", Context.MODE_PRIVATE)
    var activo by mutableStateOf(prefs.getBoolean("activo", false))
        private set

    /**
     * Cómo le llamas: viene del perfil de tu cuenta en el servidor («Mi Wichi» → «Cómo le hablas»), p. ej. «Jarvis» o «Dada».
     * Se guarda aquí para que funcione también sin conexión; se refresca cada vez que se empieza a escuchar.
     */
    var nombre by mutableStateOf(prefs.getString("nombre", "wichi")?.ifBlank { "wichi" } ?: "wichi")
        private set

    /** Guarda el nombre aquí y en el perfil de tu cuenta en el servidor (así el PC y el celular usan el mismo). */
    fun fijarNombre(n: String) {
        val limpio = n.trim().take(40)
        if (limpio.isEmpty()) return
        nombre = limpio
        prefs.edit().putString("nombre", limpio).apply()
        if (corriendo) diagnostico = "Escuchando… di «Hey $limpio»."
        val a = vm.api ?: return
        vm.viewModelScope.launch {
            try {
                val perfil = a.get("/api/wichi/perfil")?.optJSONObject("data")?.optJSONObject("perfil") ?: return@launch
                perfil.put("vozNombre", limpio)
                a.call("PUT", "/api/wichi/perfil", perfil)
            } catch (_: Exception) { /* sin conexión: queda guardado en el teléfono */ }
        }
    }

    private fun refrescarNombre() {
        val a = vm.api ?: return
        vm.viewModelScope.launch {
            try {
                val n = a.get("/api/wichi/perfil")?.optJSONObject("data")?.optJSONObject("perfil")?.optString("vozNombre", "")?.trim().orEmpty()
                if (n.isNotEmpty() && n != nombre) { nombre = n; prefs.edit().putString("nombre", n).apply(); if (corriendo) diagnostico = "Escuchando… di «Hey $n»." }
            } catch (_: Exception) { /* sin conexión o servidor sin perfiles: se queda el nombre guardado */ }
        }
    }

    /** true mientras de verdad está escuchando el saludo (se pausa mientras el modo de voz está abierto). */
    var escuchando by mutableStateOf(false)
        private set

    /** Lo último que oyó, o por qué no está escuchando: se ve bajo el interruptor para saber qué pasa. */
    var diagnostico by mutableStateOf("")
        private set

    private val main = Handler(Looper.getMainLooper())
    private var sr: SpeechRecognizer? = null
    private var corriendo = false
        set(v) { field = v; escuchando = v }

    private fun microfono() = app.checkSelfPermission(Manifest.permission.RECORD_AUDIO) == PackageManager.PERMISSION_GRANTED

    fun fijar(on: Boolean) {
        activo = on
        prefs.edit().putBoolean("activo", on).apply()
        if (on) arrancar() else parar()
    }

    fun alIniciarApp() { if (activo) arrancar() }
    fun alDetenerApp() = parar()

    /** Cuando se cierra el modo de voz, vuelve a escuchar el saludo (si la app sigue abierta). */
    fun reanudar() {
        main.postDelayed({ if (activo && Avisos.appVisible) arrancar() }, 1200)
    }

    private fun arrancar() {
        if (corriendo || !activo) return
        when {
            vm.voz.activo -> { diagnostico = "En pausa: el modo de voz está abierto."; return }
            !microfono() -> { diagnostico = "Falta el permiso del micrófono."; return }
            !SpeechRecognizer.isRecognitionAvailable(app) -> { diagnostico = "Este teléfono no tiene reconocimiento de voz disponible."; return }
        }
        diagnostico = "Escuchando… di «Hey $nombre»."
        corriendo = true
        refrescarNombre()
        ciclo()
    }

    private fun nombreError(e: Int) = when (e) {
        SpeechRecognizer.ERROR_NETWORK_TIMEOUT -> "sin respuesta de la red"
        SpeechRecognizer.ERROR_NETWORK -> "sin internet"
        SpeechRecognizer.ERROR_AUDIO -> "no pude usar el micrófono"
        SpeechRecognizer.ERROR_SERVER -> "error del servidor de voz"
        SpeechRecognizer.ERROR_CLIENT -> "error de la app"
        SpeechRecognizer.ERROR_RECOGNIZER_BUSY -> "el reconocedor está ocupado"
        SpeechRecognizer.ERROR_INSUFFICIENT_PERMISSIONS -> "faltan permisos"
        11 -> "el servicio de voz se desconectó"
        12, 13 -> "idioma no disponible en el reconocedor"
        10 -> "demasiadas peticiones seguidas"
        else -> "código $e"
    }

    fun parar() {
        corriendo = false
        main.removeCallbacksAndMessages(null)
        sr?.run { try { cancel(); destroy() } catch (_: Exception) {} }
        sr = null
    }

    private fun ciclo() {
        if (!corriendo) return
        sr?.run { try { destroy() } catch (_: Exception) {} }
        val r = SpeechRecognizer.createSpeechRecognizer(app)
        sr = r
        r.setRecognitionListener(object : RecognitionListener {
            override fun onReadyForSpeech(params: Bundle?) {}
            override fun onBeginningOfSpeech() {}
            override fun onRmsChanged(rmsdB: Float) {}
            override fun onBufferReceived(buffer: ByteArray?) {}
            override fun onEndOfSpeech() {}
            override fun onPartialResults(partialResults: Bundle?) {}
            override fun onEvent(eventType: Int, params: Bundle?) {}
            override fun onResults(results: Bundle?) {
                val t = results?.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION)?.firstOrNull()
                if (!t.isNullOrBlank()) diagnostico = "Oí: «$t»"
                if (!revisar(t)) siguiente(0)
            }
            override fun onError(error: Int) {
                // «no entendí nada» y «no dijiste nada» son normales cada pocos segundos: no se muestran.
                if (error != SpeechRecognizer.ERROR_NO_MATCH && error != SpeechRecognizer.ERROR_SPEECH_TIMEOUT) diagnostico = "Error del reconocedor: ${nombreError(error)}."
                siguiente(error)
            }
        })
        val i = Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
            .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
            .putExtra(RecognizerIntent.EXTRA_LANGUAGE, Locale.getDefault().toLanguageTag())
            .putExtra(RecognizerIntent.EXTRA_PARTIAL_RESULTS, false)
            .putExtra(RecognizerIntent.EXTRA_PREFER_OFFLINE, true)
            .putExtra(RecognizerIntent.EXTRA_SPEECH_INPUT_COMPLETE_SILENCE_LENGTH_MILLIS, 900L)
            .putExtra(RecognizerIntent.EXTRA_SPEECH_INPUT_POSSIBLY_COMPLETE_SILENCE_LENGTH_MILLIS, 700L)
        try { r.startListening(i) } catch (_: Exception) { siguiente(0) }
    }

    private fun siguiente(error: Int) {
        if (!corriendo) return
        main.postDelayed({ ciclo() }, if (error == SpeechRecognizer.ERROR_RECOGNIZER_BUSY) 1500L else 300L)
    }

    // «wichi» no es una palabra del diccionario: el reconocedor la escribe de muchas formas (Güichi, Huichi, Whichi, Wichy, Witchi…),
    // así que se compara por parecido, no con una lista fija.
    private fun limpia(s: String) = Normalizer.normalize(s.lowercase(), Normalizer.Form.NFD).replace(Regex("\\p{Mn}+"), "").filter { it.isLetter() }

    private fun distancia(a: String, b: String): Int {
        var prev = IntArray(b.length + 1) { it }
        for (i in 1..a.length) {
            val cur = IntArray(b.length + 1)
            cur[0] = i
            for (j in 1..b.length) cur[j] = minOf(prev[j] + 1, cur[j - 1] + 1, prev[j - 1] + if (a[i - 1] == b[j - 1]) 0 else 1)
            prev = cur
        }
        return prev[b.length]
    }

    private fun parecidoWichi(palabra: String): Boolean {
        val t = limpia(palabra).replace("sh", "ch").replace("tch", "ch").replace("gu", "w").replace("hu", "w")
            .replace("wh", "w").replace("v", "w").replace("y", "i").replace("ll", "i")
        return t.length in 3..7 && distancia(t, "wichi") <= 1
    }

    /** ¿Esta palabra es el nombre que le diste? «wichi» tiene su comparación especial; los demás nombres se comparan por parecido de letras. */
    private fun parecidoNombre(palabra: String): Boolean {
        val n = limpia(nombre)
        if (n.isEmpty() || n == "wichi") return parecidoWichi(palabra)
        val t = limpia(palabra)
        val tolerancia = if (n.length <= 4) 0 else 1   // nombres cortos: exactos, para no confundirlos con otras palabras
        return t.length in (n.length - 1)..(n.length + 1) && distancia(t, n) <= tolerancia
    }

    private fun esSaludo(palabra: String): Boolean {
        val t = limpia(palabra)
        return t in setOf("hey", "ey", "ei", "hei", "hay", "oye", "oiga", "ok", "okay", "hola", "jey", "he", "e") || (t.length in 2..4 && distancia(t, "hey") <= 1)
    }

    private fun revisar(texto: String?): Boolean {
        if (texto.isNullOrBlank()) return false
        val palabras = texto.trim().split(Regex("\\s+"))
        for (i in palabras.indices) {
            // «Wichi» en una palabra, o partida en dos («Wi chi», «Gui chi»)
            val consume = when {
                parecidoNombre(palabras[i]) -> 1
                i + 1 < palabras.size && parecidoNombre(palabras[i] + palabras[i + 1]) -> 2
                else -> continue
            }
            // «Hey Wichi…», o solo «Wichi» si la frase es muy corta
            if (!(i > 0 && esSaludo(palabras[i - 1])) && palabras.size > 2) continue
            // lo que dijiste después del saludo es la primera orden
            val resto = palabras.drop(i + consume).joinToString(" ").trim().trim(',', '.', ' ')
            parar()
            vm.voz.abrir(resto.ifBlank { null })
            return true
        }
        return false
    }
}

/** Interruptor «Hey Wichi» para el panel lateral (☰): se enciende y se apaga con un toque, igual que el del servidor. */
@Composable
fun InterruptorHey(vm: AppViewModel, modifier: Modifier = Modifier) {
    val ctx = LocalContext.current
    val pedir = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { ok -> if (ok) vm.hey.fijar(true) }
    val estado = when {
        !vm.hey.activo -> "Apagado (OFF)"
        vm.hey.escuchando -> "Escuchando (ON)"
        else -> "Activado (en pausa)"
    }
    Row(modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 6.dp), verticalAlignment = Alignment.CenterVertically) {
        Column(Modifier.weight(1f)) {
            Text("«Hey ${vm.hey.nombre.replaceFirstChar { it.uppercase() }}»", style = MaterialTheme.typography.bodyLarge)
            Text(
                estado, style = MaterialTheme.typography.labelMedium,
                color = if (vm.hey.activo) androidx.compose.ui.graphics.Color(0xFF81C995) else MaterialTheme.colorScheme.onSurfaceVariant,
            )
            if (vm.hey.activo && vm.hey.diagnostico.isNotBlank()) {
                Text(vm.hey.diagnostico, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant, maxLines = 3)
            }
        }
        Switch(
            checked = vm.hey.activo,
            onCheckedChange = { on ->
                if (on && ctx.checkSelfPermission(Manifest.permission.RECORD_AUDIO) != PackageManager.PERMISSION_GRANTED) pedir.launch(Manifest.permission.RECORD_AUDIO)
                else vm.hey.fijar(on)
            },
        )
    }
}

/** Interruptor de Ajustes para «Hey Wichi» con la app abierta. */
@Composable
fun HeyWichiSwitch(vm: AppViewModel) {
    val ctx = LocalContext.current
    val pedir = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { ok -> if (ok) vm.hey.fijar(true) }
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        Column(Modifier.weight(1f)) {
            val n = vm.hey.nombre.replaceFirstChar { it.uppercase() }
            Text("Decir «Hey $n»", style = MaterialTheme.typography.titleSmall)
            Text(
                "Con la app abierta, di «Hey $n» (o «Hey $n, pon música») y se abre el modo de voz. Usa el micrófono mientras la app está en pantalla. Puedes cambiar el nombre en tu cuenta (Mi Wichi, en Wichi para PC).",
                style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            if (vm.hey.activo && vm.hey.diagnostico.isNotBlank()) {
                Text(vm.hey.diagnostico, style = MaterialTheme.typography.labelSmall, color = androidx.compose.ui.graphics.Color(0xFF81C995), maxLines = 3)
            }
        }
        Switch(
            checked = vm.hey.activo,
            onCheckedChange = { on ->
                if (on && ctx.checkSelfPermission(Manifest.permission.RECORD_AUDIO) != PackageManager.PERMISSION_GRANTED) pedir.launch(Manifest.permission.RECORD_AUDIO)
                else vm.hey.fijar(on)
            },
        )
    }
}

/**
 * Nombre con el que llamas a Wichi: escríbelo, o dilo en voz alta y Google lo transcribe (abre el dictado de voz de Google del teléfono).
 * Se guarda también en tu cuenta (servidor), así el PC y el celular usan el mismo nombre.
 */
@Composable
fun NombreVozEditor(vm: AppViewModel) {
    var texto by remember(vm.hey.nombre) { mutableStateOf(vm.hey.nombre) }
    var msg by remember { mutableStateOf("") }
    val hablar = rememberLauncherForActivityResult(ActivityResultContracts.StartActivityForResult()) { r ->
        val t = r.data?.getStringArrayListExtra(RecognizerIntent.EXTRA_RESULTS)?.firstOrNull()?.trim().orEmpty()
        if (t.isNotEmpty()) {
            // quita un «hey» inicial por si dijiste «Hey Jarvis» en vez de solo «Jarvis»
            texto = t.replace(Regex("^(hey|ey|oye|ok|okay)\\s+", RegexOption.IGNORE_CASE), "").trim().ifEmpty { t }
            msg = "Google entendió: «$t». Revisa cómo lo escribió y pulsa Guardar."
        } else msg = "No oí nada. Inténtalo otra vez."
        vm.hey.reanudar()
    }
    Column(Modifier.fillMaxWidth().padding(top = 4.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Text("Nombre para llamarlo", style = MaterialTheme.typography.titleSmall)
        Text(
            "Escríbelo o dilo en voz alta y Google lo transcribe: «Jarvis», «Dada»… Mejor un nombre de 2 a 4 sílabas y poco común. Se guarda también en tu cuenta.",
            style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
        )
        OutlinedTextField(value = texto, onValueChange = { texto = it }, singleLine = true, modifier = Modifier.fillMaxWidth(), label = { Text("Nombre") })
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Button(onClick = {
                vm.hey.parar()
                try {
                    hablar.launch(
                        Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
                            .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
                            .putExtra(RecognizerIntent.EXTRA_PROMPT, "Di el nombre"),
                    )
                } catch (_: Exception) { msg = "Este teléfono no tiene el dictado de voz de Google."; vm.hey.reanudar() }
            }) { Text("Decirlo") }
            Button(onClick = { vm.hey.fijarNombre(texto); msg = "Guardado: ahora di «Hey ${texto.trim()}»." }, enabled = texto.isNotBlank()) { Text("Guardar") }
        }
        if (msg.isNotBlank()) Text(msg, style = MaterialTheme.typography.labelSmall, color = androidx.compose.ui.graphics.Color(0xFF81C995))
    }
}
