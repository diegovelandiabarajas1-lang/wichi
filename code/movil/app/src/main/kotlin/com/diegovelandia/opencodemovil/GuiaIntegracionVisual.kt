package com.diegovelandia.opencodemovil

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/** Pantalla de Integraciones Visuales y Desplegables para el móvil. */
@Composable
fun PantallaIntegracionesVisuales(vm: AppViewModel) {
    val ctx = LocalContext.current

    // Estados de expansión por integración
    var whatsappAbierto by remember { mutableStateOf(false) }
    var kaggleAbierto by remember { mutableStateOf(false) }
    var slackAbierto by remember { mutableStateOf(false) }
    var mapsAbierto by remember { mutableStateOf(false) }
    var discordAbierto by remember { mutableStateOf(false) }
    var copilotAbierto by remember { mutableStateOf(false) }
    var chromeAbierto by remember { mutableStateOf(false) }

    Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
            Text("Integraciones con Apps y Servicios", style = MaterialTheme.typography.titleLarge)
            Text(
                "Cada integración se conecta a una app externa. Activa solo las que conozcas y confíes.",
                style = MaterialTheme.typography.bodyMedium,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )

            // WhatsApp
            GuiaIntegracionTarjeta(
                nombre = "WhatsApp",
                icono = "💬",
                color = Color(0xFF25D366),
                descripcion = "Chatea con Wichi desde tu teléfono por WhatsApp.",
                estaAbierto = whatsappAbierto,
                onToggle = { whatsappAbierto = it },
                pasos = listOf(
                    "Escribe tu número con código de país (ej. +57 300 000 0000).",
                    "Pulsa «Abrir WhatsApp» para iniciar el chat.",
                    "Envía «Hola Wichi» para comenzar a conversar.",
                ),
                botonTexto = "Abrir WhatsApp",
                urlBoton = "https://wa.me/",
                onConfigurar = {
                    vm.guardarIntegracion("whatsapp", mapOf("numero" to ""))
                },
            )

            // Kaggle
            GuiaIntegracionTarjeta(
                nombre = "Kaggle",
                icono = "📊",
                color = Color(0xFF20BE53),
                descripcion = "Ejecuta notebooks y consulta datasets de Kaggle.",
                estaAbierto = kaggleAbierto,
                onToggle = { kaggleAbierto = it },
                pasos = listOf(
                    "Ve a kaggle.com/settings y crea un «API Token».",
                    "Copia tu nombre de usuario y tu clave de API.",
                    "En Wichi pega ambos datos y pulsa Guardar.",
                ),
                botonTexto = "Guardar Kaggle",
                urlBoton = "https://www.kaggle.com/settings",
                onConfigurar = {
                    vm.guardarIntegracion("kaggle", mapOf("usuario" to "", "clave" to ""))
                },
            )

            // Slack
            GuiaIntegracionTarjeta(
                nombre = "Slack",
                icono = "💼",
                color = Color(0xFF4A154B),
                descripcion = "Lleva respuestas de Wichi a un canal o mensaje directo de Slack.",
                estaAbierto = slackAbierto,
                onToggle = { slackAbierto = it },
                pasos = listOf(
                    "Crea un bot en api.slack.com/apps.",
                    "Copia el token del bot (xoxb-…).",
                    "Escribe el token y el canal (ej. #general) en Wichi.",
                ),
                botonTexto = "Guardar Slack",
                urlBoton = "https://api.slack.com/apps",
                onConfigurar = {
                    vm.guardarIntegracion("slack", mapOf("token" to "", "canal" to ""))
                },
            )

            // Google Maps
            GuiaIntegracionTarjeta(
                nombre = "Google Maps",
                icono = "🗺️",
                color = Color(0xFF4285F4),
                descripcion = "Consulta ubicaciones, traza rutas y obtiene información de lugares.",
                estaAbierto = mapsAbierto,
                onToggle = { mapsAbierto = it },
                pasos = listOf(
                    "Ve a Google Cloud Console y crea una API Key.",
                    "Activa las APIs de Maps y Places.",
                    "Pega la clave en Wichi y pulsa Guardar.",
                ),
                botonTexto = "Guardar Google Maps",
                urlBoton = "https://console.cloud.google.com/apis/credentials",
                onConfigurar = {
                    vm.guardarIntegracion("googlemaps", mapOf("apiKey" to ""))
                },
            )

            // Discord
            GuiaIntegracionTarjeta(
                nombre = "Discord",
                icono = "🎮",
                color = Color(0xFF5865F2),
                descripcion = "Envía respuestas de Wichi a un servidor o canal de Discord.",
                estaAbierto = discordAbierto,
                onToggle = { discordAbierto = it },
                pasos = listOf(
                    "Crea un bot en discord.com/developers/applications.",
                    "Copia el token del bot o una URL de webhook.",
                    "Escribe el token y el canal o ID en Wichi.",
                ),
                botonTexto = "Guardar Discord",
                urlBoton = "https://discord.com/developers/applications",
                onConfigurar = {
                    vm.guardarIntegracion("discord", mapOf("token" to "", "canal" to ""))
                },
            )

            // GitHub Copilot
            GuiaIntegracionTarjeta(
                nombre = "GitHub Copilot",
                icono = "🐙",
                color = Color(0xFF24292E),
                descripcion = "Usa Wichi como asistente dentro de Copilot en VS Code o GitHub.com.",
                estaAbierto = copilotAbierto,
                onToggle = { copilotAbierto = it },
                pasos = listOf(
                    "Crea un token de acceso personal en github.com/settings/tokens.",
                    "Copia el token (ghp_…).",
                    "Pega el token en Wichi y pulsa Guardar.",
                ),
                botonTexto = "Guardar Copilot",
                urlBoton = "https://github.com/settings/tokens",
                onConfigurar = {
                    vm.guardarIntegracion("copilot", mapOf("token" to ""))
                },
            )

            // Puente de Chrome
            GuiaIntegracionTarjeta(
                nombre = "Puente de Chrome",
                icono = "🌐",
                color = Color(0xFF4285F4),
                descripcion = "Controla el navegador Chrome desde el agente (abrir pestañas, clic, capturas).",
                estaAbierto = chromeAbierto,
                onToggle = { chromeAbierto = it },
                pasos = listOf(
                    "Abre «Mi PC» en Wichi para PC.",
                    "Activa el puente de Chrome desde el panel de control local.",
                    "El agente ya puede controlar el navegador.",
                ),
                botonTexto = "Ir a Mi PC",
                urlBoton = "",
                onConfigurar = {
                    // Abrir pantalla de Mi PC
                },
            )
        }
    }
}

/** Tarjeta desplegable (acordeón) para cada integración con pasos visuales. */
@Composable
private fun GuiaIntegracionTarjeta(
    nombre: String,
    icono: String,
    color: Color,
    descripcion: String,
    estaAbierto: Boolean,
    onToggle: (Boolean) -> Unit,
    pasos: List<String>,
    botonTexto: String,
    urlBoton: String,
    onConfigurar: () -> Unit,
) {
    val ctx = LocalContext.current

    Card(
        shape = RoundedCornerShape(12.dp),
        modifier = Modifier.fillMaxWidth(),
        colors = CardDefaults.cardColors(
            containerColor = MaterialTheme.colorScheme.surfaceContainerHigh,
        ),
    ) {
        Column(Modifier.padding(16.dp)) {
            // Encabezado clickeable para expandir/contraer
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .clickable { onToggle(!estaAbierto) },
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Text(
                    text = icono,
                    style = MaterialTheme.typography.displaySmall,
                )
                Spacer(modifier = Modifier.size(8.dp))
                Column {
                    Text(
                        text = nombre,
                        style = MaterialTheme.typography.titleMedium,
                        color = MaterialTheme.colorScheme.primary,
                    )
                    Text(
                        text = descripcion,
                        style = MaterialTheme.typography.bodySmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                }
                Spacer(modifier = Modifier.weight(1f))
                Text(
                    text = if (estaAbierto) "▼" else "▶",
                    style = MaterialTheme.typography.labelSmall,
                    color = MaterialTheme.colorScheme.primary,
                )
            }

            // Contenido desplegable
            if (estaAbierto) {
                Column(Modifier.padding(top = 12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text(
                        text = "Pasos para configurar:",
                        style = MaterialTheme.typography.labelMedium,
                        color = MaterialTheme.colorScheme.primary,
                    )
                    pasos.forEachIndexed { index, paso ->
                        PasoVisual(
                            numero = index + 1,
                            texto = paso,
                            color = color,
                        )
                    }
                    Spacer(modifier = Modifier.size(8.dp))
                    Button(
                        onClick = {
                            if (urlBoton.isNotEmpty()) {
                                val i = android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse(urlBoton))
                                try { ctx.startActivity(i) } catch (_: Exception) {}
                            }
                            onConfigurar()
                        },
                        modifier = Modifier.fillMaxWidth(),
                        colors = androidx.compose.material3.ButtonDefaults.buttonColors(containerColor = color),
                    ) {
                        Text(text = botonTexto, color = Color.White)
                    }
                }
            }
        }
    }
}

/** Paso individual con círculo numerado y texto. */
@Composable
private fun PasoVisual(numero: Int, texto: String, color: Color) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        verticalAlignment = Alignment.Top,
    ) {
        // Círculo con número
        Box(
            modifier = Modifier
                .size(24.dp)
                .background(color, RoundedCornerShape(12.dp)),
            contentAlignment = Alignment.Center,
        ) {
            Text(
                text = numero.toString(),
                style = MaterialTheme.typography.labelSmall.copy(
                    color = Color.White,
                    fontWeight = androidx.compose.ui.text.font.FontWeight.Bold,
                ),
            )
        }
        Spacer(modifier = Modifier.width(12.dp))
        Text(
            text = texto,
            style = MaterialTheme.typography.bodyMedium,
        )
    }
}
