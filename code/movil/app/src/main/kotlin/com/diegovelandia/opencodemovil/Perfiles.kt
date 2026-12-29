package com.diegovelandia.opencodemovil

import android.graphics.BitmapFactory
import android.util.Base64
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.compose.ui.window.Dialog
import androidx.compose.ui.window.DialogProperties
import org.json.JSONObject

/*
 * Gestión de perfiles (Wichi Identity): una tarjeta por persona, con imagen, nombre, descripción y una flecha para
 * entrar. La nota de conocimiento se edita en el PC (allí es un archivo de tu base de conocimiento).
 */

internal fun intereses(p: JSONObject) = p.optJSONArray("intereses")?.let { a -> (0 until a.length()).joinToString(", ") { a.getString(it) } }.orEmpty()

@Composable
fun PantallaPerfiles(vm: AppViewModel) {
    val id = vm.identidad
    if (!id.verPerfiles) return
    LaunchedEffect(vm.api) { id.refrescar() }
    Dialog(onDismissRequest = { if (id.abierto != null) id.abierto = null else id.verPerfiles = false }, properties = DialogProperties(usePlatformDefaultWidth = false, decorFitsSystemWindows = false)) {
        Surface(Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
            Column(Modifier.safeDrawingPadding().verticalScroll(rememberScrollState()).padding(16.dp), verticalArrangement = Arrangement.spacedBy(14.dp)) {
                val estado = id.estado
                val lista = estado?.optJSONArray("perfiles")
                val perfiles = (0 until (lista?.length() ?: 0)).map { lista!!.getJSONObject(it) }
                val elegido = perfiles.firstOrNull { it.optString("id") == id.abierto }
                Row(verticalAlignment = Alignment.CenterVertically) {
                    TextButton(onClick = { if (elegido != null) id.abierto = null else id.verPerfiles = false }) { Text("←", fontSize = 24.sp) }
                    Text(if (elegido != null) "Perfil" else "Perfiles", style = MaterialTheme.typography.titleLarge)
                }
                when {
                    estado == null -> Text("Para gestionar perfiles, conéctate al Wichi de tu PC (actualizado).", color = MaterialTheme.colorScheme.onSurfaceVariant)
                    elegido != null -> Detalle(id, elegido)
                    else -> {
                        Row(Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                            perfiles.forEach { Tarjeta(id, it) }
                            Marco(Modifier.clickable { id.nuevoPerfil() }) {
                                Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) { Text("+", fontSize = 72.sp, color = MaterialTheme.colorScheme.primary) }
                            }
                        }
                        if (perfiles.isEmpty()) Text("Toca el + para crear el primero.", color = MaterialTheme.colorScheme.onSurfaceVariant)
                    }
                }
            }
        }
    }
}

@Composable
private fun Marco(modificador: Modifier = Modifier, contenido: @Composable () -> Unit) {
    Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(24.dp), modifier = Modifier.width(200.dp).height(340.dp).clip(RoundedCornerShape(24.dp)).then(modificador)) { contenido() }
}

/** Lo de arriba: tu imagen, la portada creada con IA o la inicial. */
@Composable
private fun Cabecera(p: JSONObject, alto: Dp) {
    val dato = p.optString("imagen")
    val imagen = remember(dato) {
        if (dato.isEmpty()) null else try {
            val b = Base64.decode(dato.substringAfter(','), Base64.DEFAULT)
            BitmapFactory.decodeByteArray(b, 0, b.size)?.asImageBitmap()
        } catch (_: Exception) { null }
    }
    if (imagen != null) {
        Image(imagen, contentDescription = null, contentScale = ContentScale.Crop, modifier = Modifier.fillMaxWidth().height(alto))
        return
    }
    val portada = p.optJSONObject("portada")
    val colores = portada?.optJSONArray("colores")
    val simbolos = portada?.optJSONArray("simbolos")?.let { a -> (0 until a.length()).map { a.getString(it) }.filter { android.graphics.Paint().hasGlyph(it) }.joinToString(" ") }.orEmpty()
    val fondo = try {
        Brush.linearGradient(listOf(Color(android.graphics.Color.parseColor(colores!!.getString(0))), Color(android.graphics.Color.parseColor(colores.getString(1)))))
    } catch (_: Exception) {
        Brush.linearGradient(listOf(MaterialTheme.colorScheme.surfaceContainerHighest, MaterialTheme.colorScheme.surfaceContainerHighest))
    }
    Box(Modifier.fillMaxWidth().height(alto).background(fondo), contentAlignment = Alignment.Center) {
        Text(simbolos.ifEmpty { p.optString("nombre").take(1).uppercase() }, fontSize = 34.sp, color = Color.White)
    }
}

/** La etiqueta del nombre: una cinta con un punto de color. */
@Composable
private fun Nombre(texto: String) {
    Surface(color = MaterialTheme.colorScheme.surfaceContainerHighest, shape = RoundedCornerShape(8.dp), modifier = Modifier.padding(horizontal = 16.dp).fillMaxWidth()) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Box(Modifier.width(4.dp).height(32.dp).background(MaterialTheme.colorScheme.primary))
            Text(texto, Modifier.weight(1f).padding(horizontal = 8.dp), textAlign = TextAlign.Center, fontWeight = FontWeight.SemiBold, maxLines = 1, overflow = TextOverflow.Ellipsis)
        }
    }
}

@Composable
private fun Tarjeta(id: Identidad, p: JSONObject) {
    Marco {
        Column(Modifier.fillMaxSize(), horizontalAlignment = Alignment.CenterHorizontally) {
            Cabecera(p, 140.dp)
            Spacer(Modifier.height(12.dp))
            Nombre(p.optString("nombre") + if (p.optString("id") == id.activo) "  ✓" else "")
            Text(
                p.optString("descripcion").ifEmpty { intereses(p).ifEmpty { "Sin descripción todavía." } },
                Modifier.padding(horizontal = 14.dp, vertical = 10.dp),
                textAlign = TextAlign.Center, maxLines = 4, overflow = TextOverflow.Ellipsis,
                style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            Spacer(Modifier.weight(1f))
            FilledTonalButton(onClick = { id.abierto = p.optString("id") }, modifier = Modifier.padding(bottom = 12.dp)) { Text("→", fontSize = 18.sp) }
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun Detalle(id: Identidad, p: JSONObject) {
    val conVoz = p.optBoolean("tieneVoz")
    val activo = p.optString("id") == id.activo
    val elegir = rememberLauncherForActivityResult(ActivityResultContracts.GetContent()) { uri -> if (uri != null) id.ponerImagen(p, uri) }
    Box(Modifier.clip(RoundedCornerShape(20.dp))) { Cabecera(p, 170.dp) }
    Nombre(p.optString("nombre"))
    FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        if (activo) Button(onClick = { id.usar("", "") }) { Text("Dejar de usar") }
        else Button(onClick = { id.usarPerfil(p) }) { Text("Usar este perfil") }
        FilledTonalButton(onClick = { id.editar(p) }) { Text("Editar datos") }
        FilledTonalButton(onClick = { id.portada(p) }, enabled = !id.creandoPortada) { Text(if (id.creandoPortada) "Creando…" else "Portada con IA") }
        FilledTonalButton(onClick = { elegir.launch("image/*") }) { Text("Elegir imagen") }
        if (p.optString("imagen").isNotEmpty() || p.optJSONObject("portada") != null) TextButton(onClick = { id.quitarImagen(p) }) { Text("Quitar imagen") }
        if (id.modelosListos) FilledTonalButton(onClick = { id.anadirVoz(p) }) { Text(if (conVoz) "Volver a grabar la voz" else "Añadir su voz") }
        if (conVoz) TextButton(onClick = { id.olvidarVoz(p) }) { Text("Olvidar voz") }
        TextButton(onClick = { id.borrar(p) }) { Text("Borrar perfil", color = MaterialTheme.colorScheme.error) }
    }
    Seccion("Sus datos") {
        Dato("Descripción", p.optString("descripcion"))
        Dato("Cómo tratarlo", p.optString("trato"))
        Dato("Intereses", intereses(p))
        Dato("Voz", if (conVoz) "Wichi la reconoce" else "Sin voz registrada")
    }
    Seccion("Base de conocimiento") {
        Text(p.optString("nota").ifEmpty { "Sin nota todavía." })
        Text("Se edita en el PC, donde es un archivo de tu base de conocimiento. Se envía al modelo de IA cuando hablas como esta persona.", style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
}

@Composable
private fun Seccion(titulo: String, contenido: @Composable () -> Unit) {
    Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
        Column(Modifier.fillMaxWidth().padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(titulo, style = MaterialTheme.typography.titleMedium)
            contenido()
        }
    }
}

@Composable
private fun Dato(titulo: String, valor: String) {
    if (valor.isEmpty()) return
    Column {
        Text(titulo, style = MaterialTheme.typography.labelSmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        Text(valor)
    }
}
