package com.diegovelandia.opencodemovil

import android.annotation.SuppressLint
import android.app.Application
import android.media.AudioFormat
import android.media.AudioRecord
import android.media.MediaRecorder
import android.widget.Toast
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import androidx.lifecycle.viewModelScope
import com.k2fsa.sherpa.onnx.OfflineModelConfig
import com.k2fsa.sherpa.onnx.OfflineRecognizer
import com.k2fsa.sherpa.onnx.OfflineRecognizerConfig
import com.k2fsa.sherpa.onnx.OfflineWhisperModelConfig
import com.k2fsa.sherpa.onnx.SileroVadModelConfig
import com.k2fsa.sherpa.onnx.SpeakerEmbeddingExtractor
import com.k2fsa.sherpa.onnx.SpeakerEmbeddingExtractorConfig
import com.k2fsa.sherpa.onnx.Vad
import com.k2fsa.sherpa.onnx.VadModelConfig
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.net.HttpURLConnection
import java.net.URL
import java.security.MessageDigest

/*
 * Wichi Listener + Identity en el celular. La huella y el texto se calculan aquí; los perfiles viven en el Wichi
 * al que está conectado (así reconoce a quien se registró en el PC). El audio no se guarda ni se envía.
 */

private const val HZ = 16_000
private const val ID_HABLANTE = "campplus-zh-en-advanced" // el mismo que en el PC: huellas de otro modelo no se comparan
private const val GH = "https://github.com/k2-fsa/sherpa-onnx/releases/download"
private const val HF = "https://huggingface.co/csukuangfj/sherpa-onnx-whisper-base/resolve/main"

private class Modelo(val nombre: String, val url: String, val bytes: Long, val sha: String)

private val MODELOS = listOf(
    Modelo("hablante.onnx", "$GH/speaker-recongition-models/3dspeaker_speech_campplus_sv_zh_en_16k-common_advanced.onnx", 28281165, "53cab20ba8f2eb2f6e2d89ecc18e88ef3222169b61b4419cbc13666744a4574b"),
    Modelo("silero_vad.onnx", "$GH/asr-models/silero_vad.onnx", 643854, "9e2449e1087496d8d4caba907f23e0bd3f78d91fa552479bb9c23ac09cbb1fd6"),
    Modelo("base-encoder.int8.onnx", "$HF/base-encoder.int8.onnx", 29120534, "0b8fb1304b6109976038efff5ace81720e00386f3ff6b54ee8c75291ca0a1e11"),
    Modelo("base-decoder.int8.onnx", "$HF/base-decoder.int8.onnx", 130672026, "9759d217388a01b3a4c7c15533201067b48ae819c4daafc8624e64b9409dc02d"),
    Modelo("base-tokens.txt", "$HF/base-tokens.txt", 816730, "b34b360dbb493e781e479794586d661700670d65564001f23024971d1f2fa126"),
)

private class Oido(val texto: String, val huella: FloatArray, val segundos: Double)

private class Motor(private val carpeta: File) {
    private val hablante = SpeakerEmbeddingExtractor(config = SpeakerEmbeddingExtractorConfig(model = File(carpeta, "hablante.onnx").path, numThreads = 2))
    private val texto = OfflineRecognizer(
        config = OfflineRecognizerConfig(
            modelConfig = OfflineModelConfig(
                whisper = OfflineWhisperModelConfig(
                    encoder = File(carpeta, "base-encoder.int8.onnx").path,
                    decoder = File(carpeta, "base-decoder.int8.onnx").path,
                    language = "es",
                    task = "transcribe",
                ),
                tokens = File(carpeta, "base-tokens.txt").path,
                numThreads = 4,
            ),
        ),
    )

    fun soloHabla(audio: FloatArray): FloatArray {
        val vad = Vad(
            config = VadModelConfig(
                sileroVadModelConfig = SileroVadModelConfig(
                    model = File(carpeta, "silero_vad.onnx").path,
                    threshold = 0.5f, minSilenceDuration = 0.25f, minSpeechDuration = 0.25f, windowSize = 512, maxSpeechDuration = 60f,
                ),
                sampleRate = HZ,
            ),
        )
        val trozos = ArrayList<FloatArray>()
        fun recoger() { while (!vad.empty()) { trozos.add(vad.front().samples); vad.pop() } }
        var i = 0
        while (i + 512 <= audio.size) { vad.acceptWaveform(audio.copyOfRange(i, i + 512)); recoger(); i += 512 }
        vad.flush(); recoger()
        vad.release()
        return unir(trozos)
    }

    fun huella(habla: FloatArray): FloatArray {
        val s = hablante.createStream()
        s.acceptWaveform(habla, HZ)
        s.inputFinished()
        val h = if (hablante.isReady(s)) hablante.compute(s) else FloatArray(0)
        s.release()
        return h
    }

    private fun transcribir(audio: FloatArray): String {
        val partes = ArrayList<String>()
        var i = 0
        while (i < audio.size) { // Whisper admite 30 s por vez
            val s = texto.createStream()
            s.setOption("max_tokens_per_second", "20")
            s.acceptWaveform(audio.copyOfRange(i, minOf(audio.size, i + HZ * 29)), HZ)
            texto.decode(s)
            partes.add(texto.getResult(s).text.trim())
            s.release()
            i += HZ * 29
        }
        return partes.joinToString(" ").trim()
    }

    fun escuchar(audio: FloatArray): Oido {
        val habla = soloHabla(audio)
        if (habla.size < HZ / 2) return Oido("", FloatArray(0), 0.0)
        return Oido(transcribir(audio), huella(habla), habla.size.toDouble() / HZ)
    }
}

private fun unir(trozos: List<FloatArray>): FloatArray {
    val todo = FloatArray(trozos.sumOf { it.size })
    var p = 0
    for (t in trozos) { t.copyInto(todo, p); p += t.size }
    return todo
}

data class DatosPerfil(val nombre: String = "", val descripcion: String = "", val trato: String = "", val intereses: String = "") {
    fun json(): JSONObject = JSONObject().put("nombre", nombre).put("descripcion", descripcion).put("trato", trato).put("intereses", intereses)
}

sealed class DialogoVoz {
    class SiNo(val titulo: String, val texto: String, val si: String, val no: String, val r: CompletableDeferred<Boolean>) : DialogoVoz()
    class Datos(val titulo: String, val antes: DatosPerfil, val r: CompletableDeferred<DatosPerfil?>) : DialogoVoz()
    class Grabando(val titulo: String, val ayuda: String) : DialogoVoz() {
        var avance by mutableStateOf("Esperando tu voz…")
        @Volatile var listo = false
        @Volatile var cancelado = false
    }
}

class Identidad(private val app: Application, private val vm: AppViewModel) {
    var dialogo by mutableStateOf<DialogoVoz?>(null)
        private set
    /** Lo que respondió GET /api/voz; null si ese Wichi no tiene voz. */
    var estado by mutableStateOf<JSONObject?>(null)
        private set
    var descarga by mutableStateOf<Float?>(null)
        private set
    private var ocupado = false
    private var motor: Motor? = null
    private val carpeta = File(app.filesDir, "voz")

    /** La pantalla de perfiles a pantalla completa, y el perfil que se ve por dentro. */
    var verPerfiles by mutableStateOf(false)
    var abierto by mutableStateOf<String?>(null)
    var creandoPortada by mutableStateOf(false)
        private set
    private val prefs = app.getSharedPreferences("identidad", android.content.Context.MODE_PRIVATE)
    /** Perfil elegido a mano (Identity sin voz): acompaña a tus mensajes hasta que lo quites. */
    var activo by mutableStateOf(prefs.getString("id", "").orEmpty())
        private set
    var activoNombre by mutableStateOf(prefs.getString("nombre", "").orEmpty())
        private set

    fun usar(id: String, nombre: String) {
        activo = id; activoNombre = nombre
        prefs.edit().putString("id", id).putString("nombre", nombre).apply()
    }

    fun abrirPerfiles() { abierto = null; verPerfiles = true; lanzar { refrescar() } }

    val modelosListos get() = MODELOS.all { File(carpeta, it.nombre).length() == it.bytes }
    val totalMB = MODELOS.sumOf { it.bytes } / 1_000_000
    val modo get() = estado?.optString("modo") ?: "apagado"

    private fun aviso(t: String) = Toast.makeText(app, t, Toast.LENGTH_LONG).show()
    private fun lanzar(que: suspend () -> Unit) {
        vm.viewModelScope.launch {
            try { que() } catch (e: Throwable) { aviso("Voz: " + (e.message ?: "error")) }
        }
    }

    suspend fun refrescar() {
        estado = try { vm.api?.get("/api/voz")?.getJSONObject("data") } catch (_: Exception) { null }
    }

    /** Si la voz está activa graba, reconoce y entrega el texto; si no, usa el dictado del teléfono. */
    fun hablar(alTexto: (String, String?) -> Unit, dictado: () -> Unit, conMicrofono: () -> Boolean) {
        if (ocupado) return
        ocupado = true
        lanzar {
            try {
                refrescar()
                if (!modelosListos || (modo != "reconocer" && modo != "ofrecer")) { dictado(); return@lanzar }
                if (!conMicrofono()) return@lanzar
                val a = vm.api ?: return@lanzar
                val audio = grabar("Te escucho", "Habla y haz una pausa al terminar.", null) ?: return@lanzar
                val oido = withContext(Dispatchers.Default) { cargarMotor().escuchar(audio) }
                if (oido.texto.isEmpty()) { aviso("No te he oído. Vuelve a intentarlo."); return@lanzar }
                var hablante: String? = null
                if (oido.huella.isNotEmpty()) {
                    val r = a.post("/api/voz/escuchar", muestra(oido.huella, oido.segundos))?.getJSONObject("data")
                    when (r?.optString("estado")) {
                        "conocido" -> hablante = r.getJSONObject("perfil").getString("id")
                        "nuevo" -> hablante = ofrecer(r.getString("pendiente")) ?: ""   // "" = es otra persona: no hereda perfil
                        "ignorado" -> hablante = ""
                    }
                }
                alTexto(oido.texto, hablante)
            } finally {
                ocupado = false
            }
        }
    }

    private fun cargarMotor() = motor ?: Motor(carpeta).also { motor = it }
    private fun numeros(v: FloatArray) = JSONArray().also { a -> v.forEach { a.put(it.toDouble()) } }
    private fun muestra(v: FloatArray, segundos: Double) = JSONObject().put("vector", numeros(v)).put("modelo", ID_HABLANTE).put("segundos", segundos)

    private suspend fun siNo(titulo: String, texto: String, si: String, no: String): Boolean {
        val r = CompletableDeferred<Boolean>()
        dialogo = DialogoVoz.SiNo(titulo, texto, si, no, r)
        return r.await().also { dialogo = null }
    }

    private suspend fun datos(titulo: String, antes: DatosPerfil): DatosPerfil? {
        val r = CompletableDeferred<DatosPerfil?>()
        dialogo = DialogoVoz.Datos(titulo, antes, r)
        return r.await().also { dialogo = null }
    }

    /** Voz nueva: se pregunta a esa persona antes de contestarle. */
    private suspend fun ofrecer(pendiente: String): String? {
        val quiere = siNo(
            "No reconozco tu voz",
            "¿Quieres que Wichi te recuerde?\n\nSi aceptas, grabarás 20 segundos y se guardará una huella de tu voz, cifrada, en tu Wichi (no el audio). Sirve para tratarte como prefieras; no da permisos. Puedes borrarla en Ajustes.\n\nResponde la persona que habló.",
            "Sí, acepto", "No",
        )
        if (quiere) return registrar(pendiente)
        vm.api?.post("/api/voz/rechazar", JSONObject().put("pendiente", pendiente))
        return null
    }

    /** Graba 20 s (con el consentimiento ya dado) y crea un perfil, o añade la voz a [perfil]. */
    private suspend fun registrar(pendiente: String?, perfil: String? = null, deQuien: String = ""): String? {
        val a = vm.api ?: return null
        val d = if (perfil == null) datos("Tu perfil", DatosPerfil()) ?: return null else null
        val audio = grabar(
            "Grabando tu voz",
            "Lee en voz alta o cuenta algo durante 20 segundos:\n«Hola Wichi, soy yo. Hoy quiero organizar mi día, revisar lo pendiente y que me recuerdes lo importante. Me gusta que me hables claro y sin rodeos. Con esto ya deberías reconocerme cuando te hable.»",
            20,
        ) ?: return null
        val (segundos, huella) = withContext(Dispatchers.Default) {
            val m = cargarMotor()
            val habla = m.soloHabla(audio)
            (habla.size.toDouble() / HZ) to m.huella(habla)
        }
        if (segundos < 20 || huella.isEmpty()) { aviso("Solo oí ${segundos.toInt()} s de habla y hacen falta 20. No se guardó nada."); return null }
        val voz = muestra(huella, segundos)
        val r = if (perfil != null) a.put("/api/voz/perfil/$perfil", JSONObject().put("voz", voz).put("consiente", true))
        else a.post("/api/voz/perfil", d!!.json().put("consiente", true).put("pendiente", pendiente ?: JSONObject.NULL).put("voz", voz))
        aviso("Listo, ${d?.nombre ?: deQuien}: ya te reconozco.")
        return r?.getJSONObject("data")?.getString("id")
    }

    @SuppressLint("MissingPermission")
    private suspend fun grabar(titulo: String, ayuda: String, meta: Int?): FloatArray? {
        val d = DialogoVoz.Grabando(titulo, ayuda)
        dialogo = d
        vm.hey.parar() // el «Hey Wichi» usa el mismo micrófono
        try {
            var hablado = 0.0
            var callado = 0.0
            var total = 0.0
            val trozos = ArrayList<FloatArray>()
            withContext(Dispatchers.IO) {
                val min = AudioRecord.getMinBufferSize(HZ, AudioFormat.CHANNEL_IN_MONO, AudioFormat.ENCODING_PCM_16BIT)
                val mic = AudioRecord(MediaRecorder.AudioSource.VOICE_RECOGNITION, HZ, AudioFormat.CHANNEL_IN_MONO, AudioFormat.ENCODING_PCM_16BIT, maxOf(min, HZ * 2))
                check(mic.state == AudioRecord.STATE_INITIALIZED) { "No pude abrir el micrófono." }
                try {
                    mic.startRecording()
                    val buf = ShortArray(HZ / 10)
                    while (!d.listo && !d.cancelado) {
                        val n = mic.read(buf, 0, buf.size)
                        check(n >= 0) { "El micrófono dejó de responder." }
                        val f = FloatArray(n) { buf[it] / 32768f }
                        trozos.add(f)
                        val s = n.toDouble() / HZ
                        total += s
                        var suma = 0.0
                        for (x in f) suma += (x * x).toDouble()
                        if (n > 0 && Math.sqrt(suma / n) > 0.02) { hablado += s; callado = 0.0 } else callado += s
                        d.avance = if (meta != null) "${minOf(hablado, meta.toDouble()).toInt()} de $meta segundos de habla" else if (hablado > 0) "Oyendo…" else "Esperando tu voz…"
                        // Para el registro se junta un margen: el detector de habla descarta después los huecos.
                        val basta = if (meta != null) hablado >= meta * 1.3 || total >= 90 else (hablado >= 0.5 && callado >= 1.6) || total >= 30 || (hablado == 0.0 && total >= 8)
                        if (basta) break
                    }
                    mic.stop()
                } finally {
                    mic.release()
                }
            }
            return if (d.cancelado) null else unir(trozos)
        } finally {
            dialogo = null
            vm.hey.reanudar()
        }
    }

    // ───────── Ajustes ─────────
    fun descargar() {
        if (descarga != null) return
        descarga = 0f
        lanzar {
            try {
                withContext(Dispatchers.IO) {
                    carpeta.mkdirs()
                    var hecho = 0L
                    val total = MODELOS.sumOf { it.bytes }
                    for (m in MODELOS) {
                        val destino = File(carpeta, m.nombre)
                        if (destino.length() == m.bytes && sha(destino) == m.sha) { hecho += m.bytes; continue }
                        val parcial = File(carpeta, m.nombre + ".parcial")
                        val c = URL(m.url).openConnection() as HttpURLConnection
                        c.connectTimeout = 15_000
                        c.readTimeout = 60_000
                        try {
                            check(c.responseCode == 200) { "No se pudo descargar (${c.responseCode})." }
                            c.inputStream.use { de ->
                                parcial.outputStream().use { en ->
                                    val buf = ByteArray(1 shl 17)
                                    var ultimo = 0L
                                    while (true) {
                                        val n = de.read(buf)
                                        if (n < 0) break
                                        en.write(buf, 0, n)
                                        hecho += n
                                        if (hecho - ultimo > 1_000_000) { ultimo = hecho; descarga = hecho.toFloat() / total }
                                    }
                                }
                            }
                        } finally {
                            c.disconnect()
                        }
                        if (sha(parcial) != m.sha) { parcial.delete(); error("La descarga de ${m.nombre} no coincide con la original: no se usa.") }
                        check(parcial.renameTo(destino)) { "No pude guardar ${m.nombre}." }
                    }
                }
            } finally {
                descarga = null
            }
        }
    }

    private fun sha(f: File): String {
        val md = MessageDigest.getInstance("SHA-256")
        f.inputStream().use { s -> val b = ByteArray(1 shl 17); while (true) { val n = s.read(b); if (n < 0) break; md.update(b, 0, n) } }
        return md.digest().joinToString("") { "%02x".format(it) }
    }

    fun cambiarModo(nuevo: String, enterado: Boolean = false): Unit = lanzar {
        val r = vm.api?.put("/api/voz/modo", JSONObject().put("modo", nuevo).put("enterado", enterado))?.getJSONObject("data")
        val texto = r?.optString("aviso").orEmpty()
        if (texto.isNotEmpty()) { if (siNo("¿Dejar de ofrecer perfiles?", texto, "Entiendo, desactivar", "Cancelar")) cambiarModo(nuevo, true) }
        else refrescar()
    }

    fun nuevoPerfil() = lanzar {
        val d = datos("Nuevo perfil", DatosPerfil()) ?: return@lanzar
        abierto = vm.api?.post("/api/voz/perfil", d.json())?.getJSONObject("data")?.getString("id")
        refrescar()
    }

    fun anadirVoz(p: JSONObject) {
        if (ocupado) return
        ocupado = true
        lanzar {
            try {
                if (siNo("Antes de grabar", "La persona que va a hablar tiene que estar de acuerdo: se guardará una huella de su voz, cifrada, en tu Wichi.", "Está de acuerdo", "Cancelar")) {
                    registrar(null, p.getString("id"), p.optString("nombre"))
                }
                refrescar()
            } finally {
                ocupado = false
            }
        }
    }

    fun usarPerfil(p: JSONObject) = lanzar {
        usar(p.getString("id"), p.optString("nombre"))
        // con todo apagado Wichi no aplica ningún perfil: se enciende solo Identity, sin escuchar voces
        if (modo == "apagado") vm.api?.put("/api/voz/modo", JSONObject().put("modo", "perfiles"))
        refrescar()
    }

    fun editar(p: JSONObject) = lanzar {
        val d = datos("Editar perfil", DatosPerfil(p.optString("nombre"), p.optString("descripcion"), p.optString("trato"), intereses(p))) ?: return@lanzar
        vm.api?.put("/api/voz/perfil/${p.getString("id")}", d.json())
        refrescar()
    }

    fun portada(p: JSONObject) {
        if (creandoPortada) return
        creandoPortada = true
        lanzar {
            try {
                val ruta = "/api/voz/perfil/${p.getString("id")}"
                // el modelo puede tardar más de lo que espera una petición corriente
                vm.api?.postLento("$ruta/portada", JSONObject())
                if (p.optString("imagen").isNotEmpty()) vm.api?.put(ruta, JSONObject().put("imagen", ""))
                refrescar()
            } finally {
                creandoPortada = false
            }
        }
    }

    /** Una imagen tuya, reducida para que viaje con el perfil a tus otros aparatos. */
    fun ponerImagen(p: JSONObject, uri: android.net.Uri) = lanzar {
        val dato = withContext(Dispatchers.IO) {
            val cr = app.contentResolver
            val o = android.graphics.BitmapFactory.Options().apply { inJustDecodeBounds = true }
            cr.openInputStream(uri)?.use { android.graphics.BitmapFactory.decodeStream(it, null, o) }
            var muestra = 1
            while (maxOf(o.outWidth, o.outHeight) / muestra > 960) muestra *= 2
            val bmp = cr.openInputStream(uri)?.use { android.graphics.BitmapFactory.decodeStream(it, null, android.graphics.BitmapFactory.Options().apply { inSampleSize = muestra }) }
                ?: error("No pude abrir la imagen")
            val salida = java.io.ByteArrayOutputStream()
            bmp.compress(android.graphics.Bitmap.CompressFormat.JPEG, 80, salida)
            "data:image/jpeg;base64," + android.util.Base64.encodeToString(salida.toByteArray(), android.util.Base64.NO_WRAP)
        }
        vm.api?.put("/api/voz/perfil/${p.getString("id")}", JSONObject().put("imagen", dato))
        refrescar()
    }

    fun quitarImagen(p: JSONObject) = lanzar {
        vm.api?.put("/api/voz/perfil/${p.getString("id")}", JSONObject().put("imagen", "").put("portada", JSONObject()))
        refrescar()
    }
    fun olvidarVoz(p: JSONObject) = lanzar {
        if (!siNo("¿Olvidar la voz?", "${p.optString("nombre")} conserva su perfil, pero Wichi deja de reconocer su voz.", "Olvidar", "Cancelar")) return@lanzar
        vm.api?.put("/api/voz/perfil/${p.getString("id")}", JSONObject().put("olvidarVoz", true))
        refrescar()
    }

    fun borrar(p: JSONObject) = lanzar {
        if (!siNo("¿Borrar el perfil?", "Se borra el perfil de ${p.optString("nombre")} y su huella de voz. No se puede deshacer.", "Borrar", "Cancelar")) return@lanzar
        vm.api?.delete("/api/voz/perfil/${p.getString("id")}")
        if (activo == p.getString("id")) usar("", "")
        abierto = null
        refrescar()
    }
}

@Composable
fun IdentidadDialogos(vm: AppViewModel) {
    when (val d = vm.identidad.dialogo) {
        null -> {}
        is DialogoVoz.SiNo -> AlertDialog(
            onDismissRequest = { d.r.complete(false) },
            title = { Text(d.titulo) },
            text = { Text(d.texto) },
            confirmButton = { Button(onClick = { d.r.complete(true) }) { Text(d.si) } },
            dismissButton = { TextButton(onClick = { d.r.complete(false) }) { Text(d.no) } },
        )
        is DialogoVoz.Datos -> {
            var nombre by remember(d) { mutableStateOf(d.antes.nombre) }
            var descripcion by remember(d) { mutableStateOf(d.antes.descripcion) }
            var trato by remember(d) { mutableStateOf(d.antes.trato) }
            var intereses by remember(d) { mutableStateOf(d.antes.intereses) }
            AlertDialog(
                onDismissRequest = { d.r.complete(null) },
                title = { Text(d.titulo) },
                text = {
                    Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        OutlinedTextField(nombre, { nombre = it.take(40) }, label = { Text("Nombre") }, singleLine = true)
                        OutlinedTextField(descripcion, { descripcion = it.take(200) }, label = { Text("Descripción breve") })
                        OutlinedTextField(trato, { trato = it }, label = { Text("Cómo tratarte") })
                        OutlinedTextField(intereses, { intereses = it }, label = { Text("Intereses, separados por comas") })
                    }
                },
                confirmButton = { Button(enabled = nombre.isNotBlank(), onClick = { d.r.complete(DatosPerfil(nombre.trim(), descripcion, trato, intereses)) }) { Text("Continuar") } },
                dismissButton = { TextButton(onClick = { d.r.complete(null) }) { Text("Cancelar") } },
            )
        }
        is DialogoVoz.Grabando -> AlertDialog(
            onDismissRequest = { d.cancelado = true },
            title = { Text(d.titulo) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    Text(d.ayuda)
                    Text(d.avance, color = MaterialTheme.colorScheme.primary)
                }
            },
            confirmButton = { Button(onClick = { d.listo = true }) { Text("Listo") } },
            dismissButton = { TextButton(onClick = { d.cancelado = true }) { Text("Cancelar") } },
        )
    }
}

@Composable
fun SeccionVoz(vm: AppViewModel) {
    val id = vm.identidad
    LaunchedEffect(vm.api) { id.refrescar(); delay(10) }
    Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
        Column(Modifier.fillMaxWidth().padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text("Perfiles y voz", style = MaterialTheme.typography.titleMedium)
            val estado = id.estado
            if (estado == null) {
                Text("Conéctate al Wichi de tu PC (actualizado) para usar la voz.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                return@Column
            }
            if (!id.modelosListos) {
                Text("Para reconocer voces dentro de este celular hay que descargar unos modelos, una sola vez.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                val avance = id.descarga
                if (avance == null) Button(onClick = { id.descargar() }) { Text("Descargar (${id.totalMB} MB)") }
                else LinearProgressIndicator(progress = { avance }, modifier = Modifier.fillMaxWidth())
            }
            listOf("apagado" to "Apagado", "perfiles" to "Solo perfiles", "reconocer" to "Reconocer guardadas", "ofrecer" to "Reconocer y ofrecer perfil").forEach { (clave, nombre) ->
                if (clave == id.modo) Button(onClick = {}, modifier = Modifier.fillMaxWidth()) { Text(nombre) }
                else OutlinedButton(onClick = { id.cambiarModo(clave) }, modifier = Modifier.fillMaxWidth()) { Text(nombre) }
            }
            Button(onClick = { id.abrirPerfiles() }, modifier = Modifier.fillMaxWidth()) { Text("Ver perfiles") }
        }
    }
}
