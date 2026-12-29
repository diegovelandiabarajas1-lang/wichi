package com.diegovelandia.opencodemovil

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.unit.dp
import com.google.mlkit.vision.codescanner.GmsBarcodeScannerOptions
import com.google.mlkit.vision.codescanner.GmsBarcodeScanning
import com.google.mlkit.vision.barcode.common.Barcode

/** El ícono del tipo de cuenta (ahora solo «local»). */
fun iconoTipo(kind: String) = "Wichi:"

/** Añadir una cuenta local (Wichinion embebido en este celular). */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun AddAccountDialog(vm: AppViewModel, onClose: () -> Unit) {
    val ctx = LocalContext.current
    var nombre by rememberSaveable { mutableStateOf("") }
    var direccion by rememberSaveable { mutableStateOf(Servers.LOCAL_URL) }
    var clave by rememberSaveable { mutableStateOf("") }
    var mostrar by remember { mutableStateOf(false) }
    var aviso by remember { mutableStateOf<String?>(null) }

    fun escanear() {
        val opts = GmsBarcodeScannerOptions.Builder().setBarcodeFormats(Barcode.FORMAT_QR_CODE).build()
        GmsBarcodeScanning.getClient(ctx, opts).startScan()
            .addOnSuccessListener { b ->
                if (Emparejar.esEnlace(b.rawValue ?: "")) { onClose(); vm.emparejar(b.rawValue ?: ""); return@addOnSuccessListener }
                val s = Servers.parseLink(b.rawValue ?: "")
                if (s == null) aviso = "Ese QR no es de Wichi."
                else {
                    val n = nombre.ifBlank { s.name }
                    onClose()
                    vm.addAccountLocal(n, s.url, s.password)
                }
            }
            .addOnFailureListener { e -> aviso = "No se pudo abrir el escáner: " + (e.message ?: "error") }
    }

    AlertDialog(
        onDismissRequest = onClose,
        title = { Text("Añadir cuenta local") },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
                OutlinedTextField(
                    value = nombre,
                    onValueChange = { nombre = it; aviso = null },
                    label = { Text("Nombre de la cuenta") },
                    placeholder = { Text("El que tú quieras") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )
                OutlinedTextField(
                    value = direccion,
                    onValueChange = { direccion = it.trim(); aviso = null },
                    label = { Text("Dirección") },
                    placeholder = { Text("http://127.0.0.1:4097") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )
                OutlinedTextField(
                    value = clave,
                    onValueChange = { clave = it.trim(); aviso = null },
                    label = { Text("Contraseña") },
                    singleLine = true,
                    visualTransformation = if (mostrar) VisualTransformation.None else PasswordVisualTransformation(),
                    trailingIcon = { TextButton(onClick = { mostrar = !mostrar }) { Text(if (mostrar) "Ocultar" else "Ver") } },
                    modifier = Modifier.fillMaxWidth(),
                )
                aviso?.let { Text(it, color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodySmall) }
                TextButton(onClick = { escanear() }) { Text("Mejor escanear un QR") }
            }
        },
        confirmButton = {
            TextButton(
                enabled = direccion.isNotBlank() && clave.isNotBlank(),
                onClick = {
                    onClose()
                    vm.addAccountLocal(nombre, direccion, clave)
                },
            ) { Text("Añadir y conectar") }
        },
        dismissButton = { TextButton(onClick = onClose) { Text("Cancelar") } },
    )
}

/** Cambiar el nombre de una cuenta ya guardada. */
@Composable
fun RenameAccountDialog(vm: AppViewModel, s: Server, onClose: () -> Unit) {
    var nombre by rememberSaveable(s.url) { mutableStateOf(s.name) }
    AlertDialog(
        onDismissRequest = onClose,
        title = { Text("Renombrar cuenta") },
        text = {
            OutlinedTextField(value = nombre, onValueChange = { nombre = it }, label = { Text("Nombre") }, singleLine = true, modifier = Modifier.fillMaxWidth())
        },
        confirmButton = { TextButton(enabled = nombre.isNotBlank(), onClick = { vm.renameServer(s, nombre); onClose() }) { Text("Guardar") } },
        dismissButton = { TextButton(onClick = onClose) { Text("Cancelar") } },
    )
}

/** Selector de cuenta (va dentro de la barra de escritura): muestra el nombre que puso la persona. */
@Composable
fun CuentaChip(vm: AppViewModel, elegida: Server?, onPick: (Server) -> Unit, onAdd: () -> Unit) {
    var abierto by remember { mutableStateOf(false) }
    Box {
        Surface(
            shape = RoundedCornerShape(16.dp),
            color = MaterialTheme.colorScheme.surfaceContainerHighest,
            modifier = Modifier.clickable { abierto = true },
        ) {
            Text(
                (elegida?.let { iconoTipo(it.kind) + " " + it.name } ?: "Cuenta") + "  ▾",
                Modifier.padding(horizontal = 12.dp, vertical = 8.dp),
                style = MaterialTheme.typography.labelLarge,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
        }
        DropdownMenu(expanded = abierto, onDismissRequest = { abierto = false }) {
            vm.servers.forEach { s ->
                DropdownMenuItem(
                    text = { Column { Text(iconoTipo(s.kind) + " " + s.name); Text(if (s.kind == "pc") "En tu PC" else "Local", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant) } },
                    onClick = { abierto = false; onPick(s) },
                )
            }
            DropdownMenuItem(text = { Text("＋ Añadir cuenta…") }, onClick = { abierto = false; onAdd() })
        }
    }
}
