package com.diegovelandia.opencodemovil

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import org.json.JSONArray
import org.json.JSONObject
import java.io.File
import java.time.DayOfWeek
import java.time.LocalDate
import java.time.YearMonth
import java.time.ZoneId
import java.time.format.TextStyle
import java.time.temporal.TemporalAdjusters
import java.util.Locale

/** Un mensaje del agente con su consumo. La clave es «servidor|id del mensaje», así no se cuenta dos veces. */
data class Reg(val t: Long, val i: Long, val o: Long, val r: Long, val cr: Long, val cw: Long, val c: Double, val m: String, val s: String)

class Tot {
    var i = 0L; var o = 0L; var r = 0L; var cr = 0L; var cw = 0L; var c = 0.0; var n = 0
    val total get() = i + o + r
    fun add(x: Reg) { i += x.i; o += x.o; r += x.r; cr += x.cr; cw += x.cw; c += x.c; n++ }
}

class Periodo(val etiqueta: String, val desde: Long, val hasta: Long, val t: Tot)

/**
 * Libro de consumo: guarda en el teléfono el gasto de tokens de cada mensaje del agente. Un servidor gratuito (Cowork)
 * pierde sus datos al reiniciar; este libro conserva el historial semanal, mensual y anual.
 */
class Consumo(private val archivo: File) {
    private val regs = HashMap<String, Reg>()
    private val leido = HashMap<String, Long>()

    init { cargar() }

    @Synchronized private fun cargar() {
        try {
            if (!archivo.exists()) return
            val j = JSONObject(archivo.readText())
            val a = j.optJSONArray("r") ?: JSONArray()
            for (k in 0 until a.length()) {
                val x = a.optJSONArray(k) ?: continue
                regs[x.getString(0)] = Reg(x.getLong(1), x.getLong(2), x.getLong(3), x.getLong(4), x.getLong(5), x.getLong(6), x.getDouble(7), x.getString(8), x.getString(9))
            }
            val s = j.optJSONObject("s")
            s?.keys()?.forEach { leido[it] = s.optLong(it) }
        } catch (_: Throwable) {
            regs.clear(); leido.clear()
        }
    }

    @Synchronized private fun guardar() {
        try {
            val a = JSONArray()
            regs.forEach { (k, x) -> a.put(JSONArray().put(k).put(x.t).put(x.i).put(x.o).put(x.r).put(x.cr).put(x.cw).put(x.c).put(x.m).put(x.s)) }
            val s = JSONObject()
            leido.forEach { (k, v) -> s.put(k, v) }
            archivo.writeText(JSONObject().put("r", a).put("s", s).toString())
        } catch (_: Throwable) {
        }
    }

    @get:Synchronized val cantidad get() = regs.size

    /** Lee los mensajes de las conversaciones que cambiaron desde la última vez y anota su consumo. true si algo cambió. */
    suspend fun escanear(a: Api, servidor: String, sesiones: List<SessionInfo>, soloId: String? = null, forzar: Boolean = false): Boolean {
        var cambio = false
        for (s in sesiones) {
            if (soloId != null && s.id != soloId) continue
            val k = "$servidor|${s.id}"
            if (soloId == null && !forzar && synchronized(this) { leido[k] } == s.updated) continue
            try {
                leerSesion(a, servidor, s.id)
                synchronized(this) { leido[k] = s.updated }
                cambio = true
            } catch (_: Throwable) {
                // se reintenta en el próximo escaneo
            }
        }
        if (cambio) guardar()
        return cambio
    }

    private suspend fun leerSesion(a: Api, servidor: String, id: String) {
        var cursor = ""
        for (pagina in 0 until 30) {
            val q = if (cursor.isNotEmpty()) "limit=100&cursor=" + Api.enc(cursor) else "order=desc&limit=100"
            val r = a.get("/api/session/$id/message?$q")
            val data = r?.arr("data") ?: JSONArray()
            data.forEachObject { anotar(servidor, it) }
            val sig = if (data.length() >= 100) r?.obj("cursor")?.str("next").orEmpty() else ""
            if (sig.isEmpty()) break
            cursor = sig
        }
    }

    @Synchronized private fun anotar(servidor: String, m: JSONObject) {
        if (m.str("type") != "assistant") return
        val tk = m.obj("tokens")
        val costo = m.optDouble("cost", 0.0).let { if (it.isNaN()) 0.0 else it }
        if (tk == null && costo == 0.0) return
        val tiempo = m.obj("time")
        val t = tiempo?.optLong("completed", 0L)?.takeIf { it > 0 } ?: tiempo?.optLong("created", 0L) ?: 0L
        val cache = tk?.obj("cache")
        val x = Reg(
            t, tk?.optLong("input") ?: 0L, tk?.optLong("output") ?: 0L, tk?.optLong("reasoning") ?: 0L,
            cache?.optLong("read") ?: 0L, cache?.optLong("write") ?: 0L, costo, m.obj("model")?.str("id").orEmpty(), servidor,
        )
        if (t <= 0 || x.i + x.o + x.r + x.cr + x.cw == 0L) return
        regs[servidor + "|" + m.str("id")] = x
    }

    @Synchronized fun borrar() {
        regs.clear(); leido.clear(); guardar()
    }

    // ───────── Resúmenes ─────────
    @Synchronized fun entre(desde: Long, hasta: Long): Tot {
        val t = Tot()
        regs.values.forEach { if (it.t in desde until hasta) t.add(it) }
        return t
    }

    @Synchronized fun porModelo(desde: Long, hasta: Long): List<Pair<String, Tot>> {
        val m = HashMap<String, Tot>()
        regs.values.forEach { if (it.t in desde until hasta) m.getOrPut(it.m.ifBlank { "desconocido" }) { Tot() }.add(it) }
        return m.entries.map { it.key to it.value }.sortedByDescending { it.second.total }
    }

    @Synchronized fun porServidor(desde: Long, hasta: Long): List<Pair<String, Tot>> {
        val m = HashMap<String, Tot>()
        regs.values.forEach { if (it.t in desde until hasta) m.getOrPut(it.s) { Tot() }.add(it) }
        return m.entries.map { it.key to it.value }.sortedByDescending { it.second.total }
    }

    private val zona = ZoneId.systemDefault()
    private fun ms(d: LocalDate) = d.atStartOfDay(zona).toInstant().toEpochMilli()

    fun semanaActual(): Pair<Long, Long> {
        val l = LocalDate.now().with(TemporalAdjusters.previousOrSame(DayOfWeek.MONDAY))
        return ms(l) to ms(l.plusWeeks(1))
    }
    fun mesActual(): Pair<Long, Long> {
        val m = YearMonth.now()
        return ms(m.atDay(1)) to ms(m.plusMonths(1).atDay(1))
    }
    fun anioActual(): Pair<Long, Long> {
        val y = LocalDate.now().year
        return ms(LocalDate.of(y, 1, 1)) to ms(LocalDate.of(y + 1, 1, 1))
    }

    /** Totales por semana (lunes a domingo), por mes o por año, del más viejo al más reciente. */
    fun serie(tipo: String, cuantos: Int): List<Periodo> {
        val hoy = LocalDate.now()
        val es = Locale("es", "CO")
        return (cuantos - 1 downTo 0).map { k ->
            val a: LocalDate; val b: LocalDate; val et: String
            when (tipo) {
                "semana" -> {
                    a = hoy.with(TemporalAdjusters.previousOrSame(DayOfWeek.MONDAY)).minusWeeks(k.toLong()); b = a.plusWeeks(1)
                    et = "${a.dayOfMonth}/${a.monthValue}"
                }
                "mes" -> {
                    val ym = YearMonth.from(hoy).minusMonths(k.toLong())
                    a = ym.atDay(1); b = ym.plusMonths(1).atDay(1)
                    et = ym.month.getDisplayName(TextStyle.SHORT, es).replace(".", "") + (if (ym.monthValue == 1) " ${ym.year % 100}" else "")
                }
                else -> {
                    a = LocalDate.of(hoy.year - k, 1, 1); b = a.plusYears(1); et = a.year.toString()
                }
            }
            Periodo(et, ms(a), ms(b), entre(ms(a), ms(b)))
        }
    }
}

fun abrev(n: Long): String = when {
    n >= 1_000_000_000 -> String.format(Locale("es", "CO"), "%.2f G", n / 1e9)
    n >= 1_000_000 -> String.format(Locale("es", "CO"), "%.2f M", n / 1e6)
    n >= 1_000 -> String.format(Locale("es", "CO"), "%.1f k", n / 1e3)
    else -> n.toString()
}

private val ColEntrada = Color(0xFF4DAAFC)
private val ColSalida = Color(0xFF81C995)
private val ColRazon = Color(0xFFFDD663)

@Composable
private fun TarjetaConsumo(titulo: String, sub: String, t: Tot) {
    Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Text(titulo, style = MaterialTheme.typography.labelLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
            Text(abrev(t.total), fontSize = 34.sp, style = MaterialTheme.typography.headlineMedium)
            Text(sub, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            Spacer(Modifier.height(4.dp))
            Text("↓ ${abrev(t.i)} entrada  ·  ↑ ${abrev(t.o)} salida" + if (t.r > 0) "  ·  ${abrev(t.r)} razonamiento" else "", style = MaterialTheme.typography.bodySmall)
            if (t.cr > 0 || t.cw > 0) Text("caché: ${abrev(t.cr)} leída · ${abrev(t.cw)} escrita", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            if (t.c > 0) Text("≈ US$ " + String.format(Locale.US, "%.2f", t.c), style = MaterialTheme.typography.bodySmall)
        }
    }
}

@Composable
private fun Barras(titulo: String, serie: List<Periodo>) {
    val max = maxOf(1L, serie.maxOf { it.t.total })
    val alto = 110.dp
    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Text(titulo, style = MaterialTheme.typography.titleSmall)
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(3.dp), verticalAlignment = Alignment.Bottom) {
            serie.forEach { p ->
                Column(Modifier.weight(1f), horizontalAlignment = Alignment.CenterHorizontally, verticalArrangement = Arrangement.Bottom) {
                    if (p.t.total > 0) Text(abrev(p.t.total), fontSize = 8.sp, maxLines = 1, color = MaterialTheme.colorScheme.onSurfaceVariant, textAlign = TextAlign.Center)
                    Column(Modifier.height(alto), verticalArrangement = Arrangement.Bottom) {
                        listOf(p.t.r to ColRazon, p.t.o to ColSalida, p.t.i to ColEntrada).forEach { (v, c) ->
                            val h = alto * (v.toFloat() / max.toFloat())
                            if (v > 0) Box(Modifier.width(18.dp).height(maxOf(h, 1.dp)).background(c))
                        }
                    }
                    Text(p.etiqueta, fontSize = 8.sp, maxLines = 1, color = MaterialTheme.colorScheme.onSurfaceVariant, textAlign = TextAlign.Center)
                }
            }
        }
    }
}

@Composable
private fun TablaConsumo(cabecera: String, filas: List<Pair<String, Tot>>) {
    if (filas.isEmpty()) {
        Text("Sin datos en este período.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        return
    }
    Column {
        Row(Modifier.fillMaxWidth().padding(vertical = 4.dp)) {
            Text(cabecera, Modifier.weight(1f), style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
            Text("Mensajes", Modifier.width(64.dp), style = MaterialTheme.typography.labelMedium, textAlign = TextAlign.End, color = MaterialTheme.colorScheme.onSurfaceVariant)
            Text("Total", Modifier.width(64.dp), style = MaterialTheme.typography.labelMedium, textAlign = TextAlign.End, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
        HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
        filas.forEach { (n, t) ->
            Row(Modifier.fillMaxWidth().padding(vertical = 5.dp), verticalAlignment = Alignment.CenterVertically) {
                Text(n, Modifier.weight(1f), style = MaterialTheme.typography.bodySmall, maxLines = 2)
                Text(t.n.toString(), Modifier.width(64.dp), style = MaterialTheme.typography.bodySmall, textAlign = TextAlign.End)
                Text(abrev(t.total), Modifier.width(64.dp), style = MaterialTheme.typography.bodySmall, textAlign = TextAlign.End)
            }
        }
    }
}

/** Apartado «Consumo de tokens»: esta semana, este mes y este año, con gráficas y desglose. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun ConsumoScreen(vm: AppViewModel) {
    BackHandler { vm.closeUsage() }
    var borrar by remember { mutableStateOf(false) }
    @Suppress("UNUSED_VARIABLE") val version = vm.consumoVersion // recompone cuando cambia el libro
    val c = vm.consumo
    val sem = c.semanaActual(); val mes = c.mesActual(); val anio = c.anioActual()
    val nombreMes = java.time.LocalDate.now().month.getDisplayName(TextStyle.FULL, Locale("es", "CO")) + " " + java.time.LocalDate.now().year
    if (borrar) {
        AlertDialog(
            onDismissRequest = { borrar = false },
            title = { Text("Borrar el historial de consumo") },
            text = { Text("Se borra lo guardado en este teléfono. Se vuelve a calcular con lo que aún tenga el servidor.") },
            confirmButton = { TextButton(onClick = { vm.borrarConsumo(); borrar = false }) { Text("Borrar") } },
            dismissButton = { TextButton(onClick = { borrar = false }) { Text("Cancelar") } },
        )
    }
    Scaffold(
        topBar = {
            TopAppBar(
                title = { Text("Consumo de tokens") },
                navigationIcon = { TextButton(onClick = { vm.closeUsage() }) { Text("←", fontSize = 26.sp) } },
            )
        },
    ) { pad ->
        Column(Modifier.padding(pad).padding(16.dp).fillMaxWidth().verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(16.dp)) {
            Text(
                "${c.cantidad} mensajes del agente registrados en este teléfono." + (if (vm.consumoLeyendo) " Leyendo conversaciones…" else "") +
                    " Los servidores gratuitos (Cowork) borran sus datos al reiniciar; por eso el historial se guarda aquí.",
                style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Button(onClick = { vm.actualizarConsumo(true) }, enabled = !vm.consumoLeyendo) { Text("Actualizar") }
                FilledTonalButton(onClick = { borrar = true }) { Text("Borrar historial") }
            }
            TarjetaConsumo("Esta semana", "de lunes a domingo", c.entre(sem.first, sem.second))
            TarjetaConsumo("Este mes", nombreMes, c.entre(mes.first, mes.second))
            TarjetaConsumo("Este año", java.time.LocalDate.now().year.toString(), c.entre(anio.first, anio.second))
            Row(horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                listOf("entrada" to ColEntrada, "salida" to ColSalida, "razonamiento" to ColRazon).forEach { (n, col) ->
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Box(Modifier.width(10.dp).height(10.dp).background(col))
                        Text("  $n", style = MaterialTheme.typography.labelSmall)
                    }
                }
            }
            Barras("Semanas (últimas 12, desde el lunes indicado)", c.serie("semana", 12))
            Barras("Meses (últimos 12)", c.serie("mes", 12))
            Barras("Años", c.serie("anio", 4))
            Text("Este mes por modelo", style = MaterialTheme.typography.titleSmall)
            TablaConsumo("Modelo", c.porModelo(mes.first, mes.second))
            Text("Este año por servidor", style = MaterialTheme.typography.titleSmall)
            TablaConsumo("Servidor", c.porServidor(anio.first, anio.second))
        }
    }
}
