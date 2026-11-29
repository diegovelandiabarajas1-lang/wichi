@file:OptIn(ExperimentalMaterial3Api::class)

package com.diegovelandia.opencodemovil

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LifecycleEventEffect
import java.security.SecureRandom

/** Plantilla pública: un solo servicio gratuito por persona. Cambia el usuario si el repositorio se muda. */
const val PLANTILLA_RENDER = "https://render.com/deploy?repo=https://github.com/diegovelandiabarajas1-lang/ai-mobile-render"

private val DireccionRender = Regex("https://[A-Za-z0-9-]+\\.onrender\\.com")

/** Contraseña aleatoria fácil de pegar (sin símbolos ni letras que se confunden). */
fun generarClave(largo: Int = 20): String {
    val abc = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789"
    val r = SecureRandom()
    return buildString { repeat(largo) { append(abc[r.nextInt(abc.length)]) } }
}

private fun copiar(ctx: Context, texto: String) {
    (ctx.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager).setPrimaryClip(ClipData.newPlainText("Wichi", texto))
}

private fun leerPortapapeles(ctx: Context): String =
    (ctx.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager).primaryClip?.getItemAt(0)?.text?.toString()?.trim() ?: ""

/** Paso 1 de 2 (primera vez): crear su propio servidor gratuito en Render, guiado y sin tecnicismos. */
@Composable
fun ServerSetupScreen(vm: AppViewModel) {
    val ctx = LocalContext.current
    val uri = LocalUriHandler.current
    var clave by rememberSaveable { mutableStateOf(vm.usuario?.clave ?: generarClave()) }   // con cuenta, la contraseña en Render es la de tu cuenta
    var abierto by rememberSaveable { mutableStateOf(false) }
    var direccion by rememberSaveable { mutableStateOf("") }
    var aviso by remember { mutableStateOf<String?>(null) }

    // Al volver de Render: si se copió la dirección del servidor, la detecta sola.
    LifecycleEventEffect(Lifecycle.Event.ON_RESUME) {
        if (abierto && direccion.isBlank()) DireccionRender.find(leerPortapapeles(ctx))?.value?.let { direccion = it }
    }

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
            Text("Crea tu servidor gratis", style = MaterialTheme.typography.headlineMedium)
            Text(
                "Un servidor es una computadora en internet que trabaja por ti aunque tu teléfono esté apagado. Render lo presta gratis y no pide tarjeta. Son 4 pasos y tarda unos 5 minutos.",
                style = MaterialTheme.typography.bodyLarge,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            PasoGuia(1, "Crear tu cuenta en Render", "Toca «Abrir Render». Se abre una página web. Entra con tu cuenta de Google o de GitHub (es lo más rápido) o con tu correo. Ya te copié tu contraseña de Wichi: la vas a necesitar en el paso 2.") {
                Button(onClick = { copiar(ctx, clave); abierto = true; uri.openUri(PLANTILLA_RENDER) }) { Text("Abrir Render") }
            }
            PasoGuia(2, "Poner tu contraseña", "Render te muestra una página con un casillero que pide una contraseña. Toca ese casillero, mantén pulsado y elige «Pegar». La contraseña que pegas es la de tu cuenta de Wichi, no tienes que inventar otra. ¿No aparece nada pegado? Toca «Copiar otra vez» y vuelve a pegar.") {
                if (vm.usuario == null) Text("Tu contraseña: $clave", style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurface)
                TextButton(onClick = { copiar(ctx, clave) }) { Text("Copiar otra vez") }
            }
            PasoGuia(3, "Crear el servidor", "Baja hasta el final de la página y toca el botón grande que dice «Deploy Blueprint». Render empieza a armar tu servidor. Espera unos minutos hasta que veas la palabra «Live» en verde: significa que ya está listo. No cierres la página mientras tanto.") { }
            PasoGuia(4, "Traer la dirección a Wichi", "Arriba, bajo el nombre de tu servidor, hay una dirección que termina en .onrender.com. Tócala o toca el ícono de copiar. Vuelve a Wichi: la dirección se pega sola y solo tienes que tocar «Conectar».") {
                OutlinedTextField(
                    value = direccion,
                    onValueChange = { direccion = it.trim(); aviso = null },
                    placeholder = { Text("https://…onrender.com") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    TextButton(onClick = {
                        val m = DireccionRender.find(leerPortapapeles(ctx))?.value
                        if (m != null) direccion = m else aviso = "No veo ninguna dirección copiada todavía."
                    }) { Text("Pegar") }
                    Button(
                        enabled = direccion.isNotBlank(),
                        onClick = {
                            val d = DireccionRender.find(direccion)?.value
                            if (d == null) aviso = "La dirección debe verse como https://algo.onrender.com"
                            else { aviso = null; vm.finishSetup("cowork", d, clave, "Mi servidor") }
                        },
                    ) { Text("Conectar") }
                }
                aviso?.let { Text(it, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error) }
            }
            Text("Si algo no sale", style = MaterialTheme.typography.titleMedium)
            AyudaRender("«Se queda en proceso»", "Es normal: la primera vez tarda hasta 10 minutos. Espera y no lo repitas.")
            AyudaRender("«Me pide una tarjeta»", "No debería. Si pasa, cierra la página y avísame, para revisarlo.")
            AyudaRender("«Me equivoqué o salí de la página»", "Puedes empezar otra vez desde el paso 1; no se crea nada doble.")
            AyudaRender("«Mi servidor tarda en responder»", "El servidor gratis se duerme si no lo usas 15 minutos y tarda cerca de 1 minuto en despertar. No es un error.")
            TextButton(onClick = { vm.screen = Screen.Hosting }) { Text("← Volver") }
            TextButton(onClick = { vm.screen = Screen.Connect }) { Text("Ya tengo un servidor Wichinion") }
        }
    }
}

@Composable
private fun AyudaRender(titulo: String, texto: String) {
    Column(verticalArrangement = Arrangement.spacedBy(2.dp)) {
        Text(titulo, style = MaterialTheme.typography.titleSmall)
        Text(texto, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
    }
}
