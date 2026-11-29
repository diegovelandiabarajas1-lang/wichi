@file:OptIn(ExperimentalMaterial3Api::class)

package com.diegovelandia.opencodemovil

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextField
import androidx.compose.material3.TextFieldDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import java.util.Calendar

private val Acento = Color(0xFF8AB4F8)

private fun grupoDe(ms: Long): String {
    val hoy = Calendar.getInstance().apply { set(Calendar.HOUR_OF_DAY, 0); set(Calendar.MINUTE, 0); set(Calendar.SECOND, 0); set(Calendar.MILLISECOND, 0) }.timeInMillis
    val dia = 86_400_000L
    return when {
        ms >= hoy -> "Hoy"
        ms >= hoy - dia -> "Ayer"
        ms >= hoy - 7 * dia -> "Últimos 7 días"
        else -> "Anteriores"
    }
}

@Composable
private fun Fila(texto: String, seleccionado: Boolean = false, pista: String? = null, icono: Int? = null, onClick: () -> Unit) {
    Surface(
        shape = RoundedCornerShape(24.dp),
        color = if (seleccionado) MaterialTheme.colorScheme.surfaceContainerHighest else Color.Transparent,
        modifier = Modifier.fillMaxWidth().clip(RoundedCornerShape(24.dp)).clickable(onClick = onClick),
    ) {
        Row(Modifier.padding(horizontal = 16.dp, vertical = 11.dp), verticalAlignment = Alignment.CenterVertically) {
            if (icono != null) {
                androidx.compose.foundation.Image(androidx.compose.ui.res.painterResource(icono), contentDescription = null, modifier = Modifier.size(32.dp))
                Spacer(Modifier.width(10.dp))
            }
            Text(texto, maxLines = 1, overflow = TextOverflow.Ellipsis, style = MaterialTheme.typography.bodyLarge, modifier = Modifier.weight(1f))
            if (pista != null) Text(pista, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
    }
}

/** Interruptor del servidor Cowork: muestra Encendido / Apagado / Encendiendo y permite despertarlo. */
@Composable
fun InterruptorServidor(vm: AppViewModel, modifier: Modifier = Modifier) {
    val ctx = androidx.compose.ui.platform.LocalContext.current
    val ocupado = vm.waking || vm.connecting
    val on = vm.servidorEncendido
    val estado = when { ocupado -> "Encendiendo…"; on -> "Encendido (ON)"; else -> "Apagado (OFF)" }
    Row(modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 6.dp), verticalAlignment = Alignment.CenterVertically) {
        Column(Modifier.weight(1f)) {
            Text("Servidor Cowork", style = MaterialTheme.typography.bodyLarge)
            Text(estado, style = MaterialTheme.typography.labelMedium, color = if (on) Color(0xFF81C995) else MaterialTheme.colorScheme.onSurfaceVariant)
        }
        androidx.compose.material3.Switch(
            checked = on || ocupado,
            enabled = !ocupado,
            onCheckedChange = { quiere ->
                if (quiere) vm.encenderServidor()
                else android.widget.Toast.makeText(ctx, "El servidor gratuito se duerme solo tras 15 min sin uso.", android.widget.Toast.LENGTH_LONG).show()
            },
        )
    }
}

/** Panel lateral deslizable: nueva conversación, servidores (Cowork/Local), recientes con búsqueda, y ajustes abajo. */
@Composable
fun PanelLateral(vm: AppViewModel, cerrar: () -> Unit) {
    var buscando by remember { mutableStateOf(false) }
    var consulta by remember { mutableStateOf("") }
    val lista = remember(vm.sessions, consulta) {
        val base = vm.sessions.filter { !it.archived }
        (if (consulta.isBlank()) base else base.filter { it.title.contains(consulta, true) || it.directory.contains(consulta, true) }).take(60)
    }
    Column(Modifier.fillMaxSize().statusBarsPadding().navigationBarsPadding().padding(top = 8.dp)) {
        // Cabecera
        Row(Modifier.fillMaxWidth().padding(horizontal = 20.dp, vertical = 8.dp), verticalAlignment = Alignment.CenterVertically) {
            androidx.compose.foundation.Image(
                painter = androidx.compose.ui.res.painterResource(R.drawable.logo_wichi),
                contentDescription = "Wichi",
                modifier = Modifier.size(34.dp).clip(CircleShape),
            )
            Spacer(Modifier.width(10.dp))
            Text("Wichi", style = MaterialTheme.typography.titleLarge, modifier = Modifier.weight(1f))
            Box(
                Modifier.size(40.dp).clip(CircleShape).clickable { buscando = !buscando; if (!buscando) consulta = "" },
                contentAlignment = Alignment.Center,
            ) { Text("Buscar", fontSize = 12.sp) }
        }
        if (buscando) {
            TextField(
                value = consulta,
                onValueChange = { consulta = it },
                placeholder = { Text("Buscar conversaciones") },
                singleLine = true,
                shape = RoundedCornerShape(24.dp),
                colors = TextFieldDefaults.colors(
                    focusedContainerColor = MaterialTheme.colorScheme.surfaceContainerHigh,
                    unfocusedContainerColor = MaterialTheme.colorScheme.surfaceContainerHigh,
                    focusedIndicatorColor = Color.Transparent,
                    unfocusedIndicatorColor = Color.Transparent,
                ),
                modifier = Modifier.fillMaxWidth().padding(horizontal = 12.dp, vertical = 4.dp),
            )
        }
        Column(Modifier.padding(horizontal = 10.dp)) {
            Fila("Nueva conversación", seleccionado = vm.screen is Screen.Home) { vm.newChat(); cerrar() }
            Fila("Historial completo", icono = R.drawable.icono_historial) { vm.openHistory(); cerrar() }
            Fila("Consumo de tokens", seleccionado = vm.screen is Screen.Usage, icono = R.drawable.icono_consumo) { vm.openUsage(); cerrar() }
        }
        Spacer(Modifier.height(10.dp))
        // Servidores (como los «cuadernos»)
        if (vm.servers.isNotEmpty()) {
            Text("Espacios", Modifier.padding(horizontal = 26.dp, vertical = 4.dp), style = MaterialTheme.typography.labelLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
            Column(Modifier.padding(horizontal = 10.dp)) {
                vm.servers.forEach { s ->
                    Fila(
                        (if (s.kind == "cowork") "Nube · " else "") + s.name,
                        icono = if (s.kind == "cowork") null else R.drawable.icono_vps,
                        seleccionado = s.url == vm.serverUrl,
                        pista = if (s.url == vm.serverUrl) "activo" else null,
                    ) { if (s.url != vm.serverUrl) vm.pickServer(s); cerrar() }
                }
            }
            Spacer(Modifier.height(10.dp))
        }
        // Recientes agrupadas
        Text("Recientes", Modifier.padding(horizontal = 26.dp, vertical = 4.dp), style = MaterialTheme.typography.labelLarge, color = MaterialTheme.colorScheme.onSurfaceVariant)
        val agrupadas = lista.groupBy { grupoDe(it.updated) }
        val orden = listOf("Hoy", "Ayer", "Últimos 7 días", "Anteriores")
        LazyColumn(Modifier.weight(1f).padding(horizontal = 10.dp), contentPadding = PaddingValues(bottom = 8.dp)) {
            if (lista.isEmpty()) item { Text(if (consulta.isBlank()) "Aún no hay conversaciones." else "Nada coincide.", Modifier.padding(16.dp), color = MaterialTheme.colorScheme.onSurfaceVariant) }
            orden.forEach { g ->
                val filas = agrupadas[g] ?: return@forEach
                item(key = "g$g") { Text(g, Modifier.padding(start = 16.dp, top = 10.dp, bottom = 2.dp), style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant) }
                items(filas, key = { it.id }) { s -> Fila(s.title, seleccionado = (vm.current?.id == s.id)) { vm.openSession(s); cerrar() } }
            }
        }
        HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
        if (vm.serverKind == "cowork") InterruptorServidor(vm)
        InterruptorHey(vm)
        // Pie: servidor activo y ajustes
        Row(Modifier.fillMaxWidth().padding(horizontal = 16.dp, vertical = 12.dp), verticalAlignment = Alignment.CenterVertically) {
            Box(Modifier.size(36.dp).clip(CircleShape).background(MaterialTheme.colorScheme.primary), contentAlignment = Alignment.Center) {
                Text((vm.serverName.firstOrNull()?.uppercaseChar() ?: 'O').toString(), color = MaterialTheme.colorScheme.onPrimary, fontWeight = FontWeight.Bold)
            }
            Spacer(Modifier.width(12.dp))
            Column(Modifier.weight(1f)) {
                Text(vm.serverName.ifBlank { "Servidor" }, maxLines = 1, overflow = TextOverflow.Ellipsis, style = MaterialTheme.typography.bodyLarge)
                Text(if (vm.serverKind == "cowork") "En la nube" else "Mi VPS", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
            Box(Modifier.size(44.dp).clip(CircleShape).clickable { vm.openSettings(); cerrar() }, contentAlignment = Alignment.Center) { Text("Ajustes", fontSize = 12.sp) }
        }
    }
}
