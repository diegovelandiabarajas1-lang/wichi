package com.diegovelandia.opencodemovil

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/** Pantalla de Integraciones: conecta Wichi con apps y servicios externos. */
@Composable
fun IntegracionesSection(vm: AppViewModel) {
    val ctx = LocalContext.current
    val whatsTel by remember { mutableStateOf("") }
    val kaggleUser by remember { mutableStateOf("") }
    val kaggleKey by remember { mutableStateOf("") }
    val slackToken by remember { mutableStateOf("") }
    val slackCanal by remember { mutableStateOf("") }
    val mapsKey by remember { mutableStateOf("") }
    val copilotToken by remember { mutableStateOf("") }
    val discordTok by remember { mutableStateOf("") }
    val discordCanal by remember { mutableStateOf("") }

    Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
        Column(Modifier.padding(16.dp)) {
            Text("Integraciones", style = MaterialTheme.typography.titleMedium)
            Text(
                "Conecta Wichi con otras apps y servicios. Activa solo las que conozcas y confíes.",
                style = MaterialTheme.typography.bodySmall,
                color = MaterialTheme.colorScheme.onSurfaceVariant,
            )

            if (vm.integracionesConfiguradas.isNotEmpty()) {
                Text("Configuradas: " + vm.integracionesConfiguradas.joinToString(", "),
                    style = MaterialTheme.typography.labelSmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant)
            }

            integracionFila("WhatsApp", "Chatea con Wichi por WhatsApp.", Color(0xFF25D366)) {
                Column(Modifier.padding(8.dp)) {
                    Text("Número de teléfono", style = MaterialTheme.typography.labelSmall)
                    OutlinedTextField(
                        value = whatsTel,
                        onValueChange = { _ -> },
                        label = { Text("+57 300 000 0000") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                    )
                    Button(
                        onClick = {
                            val n = whatsTel.trim()
                            if (n.isNotBlank()) {
                                val enlace = "https://wa.me/${n.trimStart('+').trimStart(' ')}?text=Hola%20Wichi"
                                val i = android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse(enlace))
                                try { ctx.startActivity(i) } catch (_: Exception) {}
                            }
                        },
                        enabled = whatsTel.isNotBlank(),
                        modifier = Modifier.fillMaxWidth()
                    ) { Text("Abrir WhatsApp") }
                }
            }

            integracionFila("Kaggle", "Ejecuta notebooks y consulta datasets de Kaggle.", Color(0xFF20BE53)) {
                Column(Modifier.padding(8.dp)) {
                    Text("Usuario", style = MaterialTheme.typography.labelSmall)
                    OutlinedTextField(
                        value = kaggleUser,
                        onValueChange = { _ -> },
                        label = { Text("tu_usuario") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                    )
                    Text("Clave de API", style = MaterialTheme.typography.labelSmall)
                    OutlinedTextField(
                        value = kaggleKey,
                        onValueChange = { _ -> },
                        label = { Text("tu_clave") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                    )
                    Button(
                        onClick = {
                            if (kaggleUser.isNotBlank() && kaggleKey.isNotBlank()) {
                                vm.guardarIntegracion("kaggle", mapOf("usuario" to kaggleUser, "clave" to kaggleKey))
                            }
                        },
                        enabled = kaggleUser.isNotBlank() && kaggleKey.isNotBlank(),
                        modifier = Modifier.fillMaxWidth()
                    ) { Text("Guardar Kaggle") }
                    TextButton(onClick = {
                        ctx.startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse("https://www.kaggle.com/settings")))
                    }) { Text("Conseguir clave en Kaggle") }
                }
            }

            integracionFila("Slack", "Lleva respuestas de Wichi a un canal de Slack.", Color(0xFF4A154B)) {
                Column(Modifier.padding(8.dp)) {
                    Text("Token del bot (xoxb-…)", style = MaterialTheme.typography.labelSmall)
                    OutlinedTextField(
                        value = slackToken,
                        onValueChange = { _ -> },
                        label = { Text("xoxb-…") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                    )
                    Text("Canal o usuario", style = MaterialTheme.typography.labelSmall)
                    OutlinedTextField(
                        value = slackCanal,
                        onValueChange = { _ -> },
                        label = { Text("#general") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                    )
                    Button(
                        onClick = {
                            if (slackToken.isNotBlank() && slackCanal.isNotBlank()) {
                                vm.guardarIntegracion("slack", mapOf("token" to slackToken, "canal" to slackCanal))
                            }
                        },
                        enabled = slackToken.isNotBlank() && slackCanal.isNotBlank(),
                        modifier = Modifier.fillMaxWidth()
                    ) { Text("Guardar Slack") }
                    TextButton(onClick = {
                        ctx.startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse("https://api.slack.com/apps")))
                    }) { Text("Crear bot en Slack") }
                }
            }

            integracionFila("Google Maps", "Consulta ubicaciones, traza rutas y obtiene información de lugares.", Color(0xFF4285F4)) {
                Column(Modifier.padding(8.dp)) {
                    Text("API Key de Google Maps", style = MaterialTheme.typography.labelSmall)
                    OutlinedTextField(
                        value = mapsKey,
                        onValueChange = { _ -> },
                        label = { Text("AIza…") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                    )
                    Button(
                        onClick = {
                            if (mapsKey.isNotBlank()) {
                                vm.guardarIntegracion("googlemaps", mapOf("apiKey" to mapsKey))
                            }
                        },
                        enabled = mapsKey.isNotBlank(),
                        modifier = Modifier.fillMaxWidth()
                    ) { Text("Guardar Google Maps") }
                    TextButton(onClick = {
                        ctx.startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse("https://console.cloud.google.com/apis/credentials")))
                    }) { Text("Conseguir API Key") }
                }
            }

            integracionFila("Discord", "Envía respuestas de Wichi a un servidor o canal de Discord.", Color(0xFF5865F2)) {
                Column(Modifier.padding(8.dp)) {
                    Text("Token del bot o webhook", style = MaterialTheme.typography.labelSmall)
                    OutlinedTextField(
                        value = discordTok,
                        onValueChange = { _ -> },
                        label = { Text("Bot xxxx… o webhook URL") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                    )
                    Text("Canal o ID", style = MaterialTheme.typography.labelSmall)
                    OutlinedTextField(
                        value = discordCanal,
                        onValueChange = { _ -> },
                        label = { Text("#general o ID") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                    )
                    Button(
                        onClick = {
                            if (discordTok.isNotBlank()) {
                                vm.guardarIntegracion("discord", mapOf("token" to discordTok, "canal" to discordCanal))
                            }
                        },
                        enabled = discordTok.isNotBlank(),
                        modifier = Modifier.fillMaxWidth()
                    ) { Text("Guardar Discord") }
                    TextButton(onClick = {
                        ctx.startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse("https://discord.com/developers/applications")))
                    }) { Text("Crear bot en Discord") }
                }
            }

            integracionFila("GitHub Copilot", "Usa Wichi como asistente en Copilot.", Color(0xFF24292E)) {
                Column(Modifier.padding(8.dp)) {
                    Text("Token de GitHub (ghp_…)", style = MaterialTheme.typography.labelSmall)
                    OutlinedTextField(
                        value = copilotToken,
                        onValueChange = { _ -> },
                        label = { Text("ghp_…") },
                        singleLine = true,
                        modifier = Modifier.fillMaxWidth(),
                    )
                    Button(
                        onClick = {
                            if (copilotToken.isNotBlank()) {
                                vm.guardarIntegracion("copilot", mapOf("token" to copilotToken))
                            }
                        },
                        enabled = copilotToken.isNotBlank(),
                        modifier = Modifier.fillMaxWidth()
                    ) { Text("Guardar Copilot") }
                    TextButton(onClick = {
                        ctx.startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse("https://github.com/settings/tokens")))
                    }) { Text("Crear token en GitHub") }
                }
            }

            integracionFila("Puente de Chrome", "Controla Chrome desde el agente.", Color(0xFF4285F4)) {
                Column(Modifier.padding(8.dp)) {
                    Text("Ya disponible como conector MCP del servidor.",
                        style = MaterialTheme.typography.labelSmall,
                        color = MaterialTheme.colorScheme.onSurfaceVariant)
                    TextButton(onClick = {
                        ctx.startActivity(android.content.Intent(android.content.Intent.ACTION_VIEW, android.net.Uri.parse("https://github.com/diegovelandiabarajas1-lang/wichi")))
                    }) { Text("Más información") }
                }
            }
        }
    }
}

/** Fila reutilizable para cada integración. */
@Composable
private fun integracionFila(
    nombre: String,
    desc: String,
    color: Color,
    cuerpo: @Composable () -> Unit
) {
    Surface(
        color = MaterialTheme.colorScheme.surfaceContainerHigh,
        shape = RoundedCornerShape(12.dp),
        modifier = Modifier.fillMaxWidth()
    ) {
        Column(Modifier.padding(12.dp)) {
            Row(verticalAlignment = Alignment.CenterVertically, modifier = Modifier.fillMaxWidth()) {
                Text(nombre, style = MaterialTheme.typography.titleMedium, color = color)
                Spacer(Modifier.weight(1f))
                Text("Disponible",
                    style = MaterialTheme.typography.labelSmall.copy(color = color, fontSize = 10.sp))
            }
            Text(desc, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
            cuerpo()
        }
    }
}
