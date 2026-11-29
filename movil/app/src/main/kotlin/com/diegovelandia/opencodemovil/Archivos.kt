package com.diegovelandia.opencodemovil

import androidx.compose.foundation.Image
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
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
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

private fun esImagen(n: String) = n.substringAfterLast('.', "").lowercase() in setOf("png", "jpg", "jpeg", "webp", "gif")

/** Franja sobre el cuadro de texto: archivos que el agente dejó en «entregas» (imágenes, documentos…). */
@Composable
fun EntregasBar(vm: AppViewModel) {
    var abierto by remember { mutableStateOf(false) }
    if (vm.entregas.isNotEmpty()) {
        Surface(
            color = MaterialTheme.colorScheme.surfaceContainerHigh,
            shape = RoundedCornerShape(20.dp),
            modifier = Modifier.padding(start = 6.dp, bottom = 6.dp).clickable { abierto = true },
        ) {
            Text(
                "${vm.entregas.size} archivo${if (vm.entregas.size == 1) "" else "s"} del agente",
                Modifier.padding(horizontal = 14.dp, vertical = 8.dp),
                style = MaterialTheme.typography.labelLarge,
            )
        }
    }
    if (abierto) {
        AlertDialog(
            onDismissRequest = { abierto = false },
            title = { Text("Archivos del agente") },
            text = {
                Column {
                    Text("Toca uno: las imágenes se muestran y lo demás se guarda en Descargas/Wichi.", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
                    LazyColumn(Modifier.heightIn(max = 360.dp).padding(top = 8.dp)) {
                        items(vm.entregas.toList(), key = { it }) { n ->
                            Row(Modifier.fillMaxWidth().clickable { abierto = false; vm.verEntrega(n) }.padding(vertical = 10.dp), verticalAlignment = Alignment.CenterVertically) {
                                Text(if (esImagen(n)) "img" else "doc", fontSize = 13.sp)
                                Text(n, Modifier.padding(start = 10.dp), maxLines = 2, overflow = TextOverflow.Ellipsis)
                            }
                        }
                    }
                }
            },
            confirmButton = { TextButton(onClick = { vm.loadEntregas() }) { Text("Actualizar") } },
            dismissButton = { TextButton(onClick = { abierto = false }) { Text("Cerrar") } },
        )
    }
    vm.entregaImagen?.let { (nombre, bmp) ->
        AlertDialog(
            onDismissRequest = { vm.entregaImagen = null },
            title = { Text(nombre, maxLines = 1, overflow = TextOverflow.Ellipsis) },
            text = {
                Image(bmp.asImageBitmap(), contentDescription = nombre, contentScale = ContentScale.Fit, modifier = Modifier.fillMaxWidth().heightIn(max = 420.dp))
            },
            confirmButton = { TextButton(onClick = { vm.guardarImagenVista() }) { Text("Guardar") } },
            dismissButton = { TextButton(onClick = { vm.entregaImagen = null }) { Text("Cerrar") } },
        )
    }
}

/** Ajustes → Conectores: servidores MCP remotos (APIs de otras apps) que el agente puede usar como herramientas. */
@Composable
fun ConectoresSection(vm: AppViewModel) {
    var nombre by remember { mutableStateOf("") }
    var url by remember { mutableStateOf("") }
    var llave by remember { mutableStateOf("") }
    var verLlave by remember { mutableStateOf(false) }
    LaunchedEffect(vm.api) { vm.loadConectores() }
    Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text("Conectores", style = MaterialTheme.typography.titleMedium)
            Text(
                "Conecta apps con API (servidores MCP) al servidor «${vm.serverName.ifBlank { vm.serverUrl }}»: el agente podrá usarlas como herramientas. " +
                    "La llave se guarda en el servidor y una copia en este teléfono, para volver a ponerla si Render reinicia.",
                style = MaterialTheme.typography.bodySmall,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            if (vm.conectores.isEmpty()) Text("Ninguno todavía.", style = MaterialTheme.typography.bodySmall)
            vm.conectores.forEach { c ->
                Row(verticalAlignment = Alignment.CenterVertically) {
                    Column(Modifier.weight(1f)) {
                        Text(c.name)
                        val ok = c.estado == "connected"
                        Text(
                            when (c.estado) { "connected" -> "Conectado"; "pending" -> "Conectando…"; "disabled" -> "Desactivado"; "needs_auth" -> "Falta autorización"; "failed" -> "Falló" + (if (c.detalle.isNotBlank()) ": " + c.detalle.take(80) else ""); else -> c.estado },
                            style = MaterialTheme.typography.labelSmall,
                            color = if (ok) Color(0xFF81C995) else MaterialTheme.colorScheme.onSurfaceVariant,
                        )
                    }
                    TextButton(onClick = { vm.quitarConector(c.name) }) { Text("Quitar") }
                }
            }
            OutlinedTextField(value = nombre, onValueChange = { nombre = it }, label = { Text("Nombre (ej. calendario)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(value = url, onValueChange = { url = it.trim() }, label = { Text("Dirección del MCP (https://…)") }, singleLine = true, modifier = Modifier.fillMaxWidth())
            OutlinedTextField(
                value = llave,
                onValueChange = { llave = it.trim() },
                label = { Text("Llave o token (opcional)") },
                singleLine = true,
                visualTransformation = if (verLlave) androidx.compose.ui.text.input.VisualTransformation.None else PasswordVisualTransformation(),
                trailingIcon = { TextButton(onClick = { verLlave = !verLlave }) { Text(if (verLlave) "Ocultar" else "Ver") } },
                modifier = Modifier.fillMaxWidth(),
            )
            Button(onClick = { vm.agregarConector(nombre, url, llave); llave = "" }, enabled = nombre.isNotBlank() && url.startsWith("http")) { Text("Agregar conector") }
            vm.conectorMsg?.let { Text(it, style = MaterialTheme.typography.bodySmall) }
        }
    }
}
