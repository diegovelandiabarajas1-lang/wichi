@file:OptIn(ExperimentalMaterial3Api::class)

package com.diegovelandia.opencodemovil

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ExperimentalMaterial3Api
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
import androidx.compose.ui.unit.dp
import java.security.SecureRandom

/** Contraseña aleatoria fácil de pegar (sin símbolos ni letras que se confunden). */
fun generarClave(largo: Int = 20): String {
    val abc = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789"
    val r = SecureRandom()
    return buildString { repeat(largo) { append(abc[r.nextInt(abc.length)]) } }
}

private fun copiar(ctx: Context, texto: String) {
    (ctx.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager).setPrimaryClip(ClipData.newPlainText("Wichi", texto))
}

/** Pantalla de configuración inicial: Wichi corre localmente en este celular. */
@Composable
fun PantallaConfiguracionLocal(vm: AppViewModel) {
    val ctx = LocalContext.current
    var clave by rememberSaveable { mutableStateOf(vm.usuario?.clave ?: generarClave()) }
    var direccion by rememberSaveable { mutableStateOf("http://127.0.0.1:4097") }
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
            Text("Configurar Wichi Local", style = MaterialTheme.typography.headlineMedium)
            Text(
                "Wichi usa el motor Wichinion embebido en este celular. No necesitas Render, VPS ni PC prendida.\n\nTu contraseña de Wichi es la que usarás para acceder al motor local.",
                style = MaterialTheme.typography.bodyLarge,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )

            // Paso 1
            Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                androidx.compose.foundation.layout.Row {
                    Text("1.", style = MaterialTheme.typography.titleMedium, color = MaterialTheme.colorScheme.primary)
                    Text("Tu contraseña", style = MaterialTheme.typography.titleMedium)
                }
                Text("Escribe la contraseña que protegerá el motor Wichinion en este celular.", style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                if (vm.usuario == null) Text("Tu contraseña: $clave", style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurface)
                TextButton(onClick = { copiar(ctx, clave) }) { Text("Copiar") }
            }

            Spacer(Modifier.height(8.dp))

            // Paso 2
            Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                androidx.compose.foundation.layout.Row {
                    Text("2.", style = MaterialTheme.typography.titleMedium, color = MaterialTheme.colorScheme.primary)
                    Text("Dirección del motor local", style = MaterialTheme.typography.titleMedium)
                }
                Text("El motor escucha en tu celular en esta dirección.", style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                OutlinedTextField(
                    value = direccion,
                    onValueChange = { direccion = it.trim(); aviso = null },
                    placeholder = { Text("http://127.0.0.1:4097") },
                    singleLine = true,
                    modifier = Modifier.fillMaxWidth(),
                )
                androidx.compose.foundation.layout.Row(horizontalArrangement = androidx.compose.foundation.layout.Arrangement.spacedBy(8.dp)) {
                    Button(
                        enabled = direccion.isNotBlank(),
                        onClick = {
                            if (direccion.startsWith("http://") || direccion.startsWith("https://")) {
                                aviso = null
                                vm.finishSetup(direccion, clave, "Wichi Local")
                            } else {
                                aviso = "La dirección debe empezar por http:// o https://"
                            }
                        },
                    ) { Text("Conectar") }
                }
            }

            Spacer(Modifier.height(8.dp))

            // Paso 3
            Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
                androidx.compose.foundation.layout.Row {
                    Text("3.", style = MaterialTheme.typography.titleMedium, color = MaterialTheme.colorScheme.primary)
                    Text("Conectar y comenzar", style = MaterialTheme.typography.titleMedium)
                }
                Text("Toca «Conectar» para iniciar sesión en el motor local y empezar a usar Wichi.", style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }

            aviso?.let { Text(it, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error) }
            TextButton(onClick = { vm.screen = Screen.Connect }) { Text("Ya tengo un servidor Wichinion") }
        }
    }
}

private fun leerPortapapeles(ctx: Context): String =
    (ctx.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager).primaryClip?.getItemAt(0)?.text?.toString()?.trim() ?: ""
