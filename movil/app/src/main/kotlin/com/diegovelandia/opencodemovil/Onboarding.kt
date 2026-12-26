@file:OptIn(ExperimentalMaterial3Api::class)

package com.diegovelandia.opencodemovil

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.net.Uri
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Divider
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
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.PasswordVisualTransformation
import androidx.compose.ui.text.input.VisualTransformation
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.dp
import com.google.mlkit.vision.barcode.common.Barcode
import com.google.mlkit.vision.codescanner.GmsBarcodeScannerOptions
import com.google.mlkit.vision.codescanner.GmsBarcodeScanning

/** La cuenta de Wichi en este teléfono: nombre + contraseña. Son también el usuario y la contraseña de tu servidor Wichinion. */
data class Usuario(val nombre: String, val clave: String)

/** Reglas de la cuenta. Wichinion exige contraseñas de al menos 12 caracteres; el nombre se usa como usuario de HTTP Basic (sin «:» ni espacios). */
object Cuenta {
    const val MIN_CLAVE = 12
    private val NOMBRE_OK = Regex("^[\\p{L}\\p{N}._-]+$")

    /** null si todo está bien; si no, el mensaje (en español). repetir = null en «Iniciar sesión». */
    fun validar(nombre: String, clave: String, repetir: String? = null): String? {
        val n = nombre.trim()
        if (n.length < 3 || n.length > 32) return "El nombre debe tener entre 3 y 32 caracteres."
        if (!NOMBRE_OK.matches(n)) return "El nombre solo puede llevar letras, números, punto, guion y guion bajo (sin espacios)."
        if (clave.length < MIN_CLAVE) return "La contraseña debe tener al menos $MIN_CLAVE caracteres (así lo exige Wichinion)."
        if (repetir != null && clave != repetir) return "Las contraseñas no coinciden."
        return null
    }
}

/**
 * Comandos de la guía «Configurar VPS propio» (Ubuntu/Debian con systemd). Se copian al portapapeles y NUNCA se muestran en pantalla:
 * el script de instalación lleva la contraseña de la cuenta. Desde el teléfono no se puede copiar archivos, así que el código de Wichinion
 * se baja del repositorio público con git.
 */
object VpsGuia {
    const val PUERTO = 4097
    const val REPO = "https://github.com/diegovelandiabarajas1-lang/wichinion-render.git"

    private fun o(v: String?, def: String) = if (v.isNullOrBlank()) def else v.trim()

    fun ssh(usuario: String?, ip: String?) = "ssh ${o(usuario, "root")}@${o(ip, "IP_DEL_VPS")}"

    /** Node.js 22 (NodeSource; Wichinion pide Node 20 o más), git y el código de Wichinion en /opt/wichinion. */
    fun nodeYCodigo() = "curl -fsSL https://deb.nodesource.com/setup_22.x | sudo -E bash - && " +
        "sudo apt-get install -y nodejs git && sudo rm -rf /opt/wichinion && " +
        "sudo git clone --depth 1 $REPO /opt/wichinion && node --version"

    /** Instala Wichinion como servicio (systemd) que solo escucha en 127.0.0.1; usuario y contraseña de tu cuenta. El heredoc va entre comillas: la contraseña se escribe tal cual. */
    fun instalar(nombre: String, clave: String): String = listOf(
        "sudo mkdir -p /var/lib/wichinion/data /var/lib/wichinion/trabajo",
        "id wichinion >/dev/null 2>&1 || sudo useradd --system --home /var/lib/wichinion --shell /usr/sbin/nologin wichinion",
        "sudo chown -R wichinion:wichinion /var/lib/wichinion",
        "sudo tee /etc/wichinion.env >/dev/null <<'WICHI_ENV'",
        "MOTOR_USER=$nombre",
        "MOTOR_PASSWORD=$clave",
        "MOTOR_HOST=127.0.0.1",
        "MOTOR_PORT=$PUERTO",
        "MOTOR_DATA=/var/lib/wichinion/data",
        "MOTOR_WORKDIR=/var/lib/wichinion/trabajo",
        "WICHI_ENV",
        "sudo chmod 600 /etc/wichinion.env",
        "sudo tee /etc/systemd/system/wichinion.service >/dev/null <<'WICHI_UNIT'",
        "[Unit]",
        "Description=Wichinion (servidor de Wichi)",
        "After=network.target",
        "",
        "[Service]",
        "User=wichinion",
        "EnvironmentFile=/etc/wichinion.env",
        "ExecStart=/usr/bin/node /opt/wichinion/src/server.js",
        "Restart=always",
        "RestartSec=3",
        "NoNewPrivileges=true",
        "ProtectSystem=full",
        "ReadWritePaths=/var/lib/wichinion",
        "",
        "[Install]",
        "WantedBy=multi-user.target",
        "WICHI_UNIT",
        "sudo systemctl daemon-reload && sudo systemctl enable --now wichinion",
        "sleep 2 && curl -s -o /dev/null -w 'Wichinion responde: HTTP %{http_code}\\n' http://127.0.0.1:$PUERTO/api/info",
    ).joinToString("\n") + "\n"

    /** HTTPS con Caddy (certificado gratis y automático). Necesita un dominio que apunte a la IP del VPS. */
    fun https(dominio: String?): String = listOf(
        "sudo apt-get install -y caddy",
        "sudo tee /etc/caddy/Caddyfile >/dev/null <<'WICHI_CADDY'",
        o(dominio, "TU_DOMINIO") + " {",
        "    reverse_proxy 127.0.0.1:$PUERTO",
        "}",
        "WICHI_CADDY",
        "sudo systemctl reload caddy",
        "command -v ufw >/dev/null && sudo ufw allow 80,443/tcp || true",
    ).joinToString("\n") + "\n"

    private val DOMINIO = Regex("^(?=.{4,253}$)([A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?\\.)+[A-Za-z]{2,}$")
    private val TOKEN = Regex("^[A-Za-z0-9._-]+$")
    fun dominioValido(d: String?) = !d.isNullOrBlank() && DOMINIO.matches(d.trim())
    fun tokenSeguro(s: String?) = !s.isNullOrBlank() && TOKEN.matches(s.trim())
}

private fun copiarTexto(ctx: Context, texto: String) {
    (ctx.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager).setPrimaryClip(ClipData.newPlainText("Wichi", texto))
}

@Composable
private fun FondoGuia(contenido: @Composable androidx.compose.foundation.layout.ColumnScope.() -> Unit) {
    val fondo = Brush.radialGradient(
        colors = listOf(Color(0xFF1A2330), MaterialTheme.colorScheme.background),
        center = androidx.compose.ui.geometry.Offset(540f, 300f),
        radius = 1500f,
    )
    Box(Modifier.fillMaxSize().background(fondo)) {
        Column(
            Modifier.fillMaxSize().statusBarsPadding().navigationBarsPadding().imePadding().verticalScroll(rememberScrollState()).padding(20.dp),
            verticalArrangement = Arrangement.spacedBy(14.dp),
            content = contenido,
        )
    }
}

// ───────────────────────── Paso 1: «Hola, crea una cuenta» / «Iniciar sesión» ─────────────────────────
@Composable
fun CuentaScreen(vm: AppViewModel) {
    var entrar by rememberSaveable { mutableStateOf(false) }
    var nombre by rememberSaveable { mutableStateOf("") }
    var clave by rememberSaveable { mutableStateOf("") }
    var repetir by rememberSaveable { mutableStateOf("") }
    var ver by remember { mutableStateOf(false) }
    val transf = if (ver) VisualTransformation.None else PasswordVisualTransformation()

    FondoGuia {
        Spacer(Modifier.height(12.dp))
        Image(painterResource(R.drawable.wichi_w), contentDescription = null, modifier = Modifier.size(56.dp))
        Text(if (entrar) "Hola, inicia sesión" else "Hola, crea una cuenta", style = MaterialTheme.typography.headlineMedium)
        Text(
            if (entrar) "Escribe el nombre y la contraseña de tu cuenta de Wichi."
            else "Tu nombre y tu contraseña serán también el usuario y la contraseña de tu servidor Wichinion. Se guardan solo en este teléfono.",
            style = MaterialTheme.typography.bodyLarge,
            color = MaterialTheme.colorScheme.onSurfaceVariant,
        )
        OutlinedTextField(value = nombre, onValueChange = { nombre = it.trim(); vm.cuentaError = null }, label = { Text("Nombre") }, singleLine = true, modifier = Modifier.fillMaxWidth())
        OutlinedTextField(
            value = clave, onValueChange = { clave = it; vm.cuentaError = null }, label = { Text("Contraseña") }, singleLine = true,
            visualTransformation = transf, modifier = Modifier.fillMaxWidth(),
            trailingIcon = { TextButton(onClick = { ver = !ver }) { Text(if (ver) "Ocultar" else "Ver") } },
        )
        if (!entrar) {
            OutlinedTextField(
                value = repetir, onValueChange = { repetir = it; vm.cuentaError = null }, label = { Text("Repetir contraseña") }, singleLine = true,
                visualTransformation = transf, modifier = Modifier.fillMaxWidth(),
            )
            Text("La contraseña debe tener al menos ${Cuenta.MIN_CLAVE} caracteres (así lo exige Wichinion).", style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant)
        }
        vm.cuentaError?.let { Text(it, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.error) }
        Button(
            onClick = { if (entrar) vm.iniciarSesion(nombre, clave) else vm.crearCuenta(nombre, clave, repetir) },
            modifier = Modifier.fillMaxWidth(),
        ) { Text(if (entrar) "Iniciar sesión" else "Crear cuenta") }
        TextButton(onClick = { entrar = !entrar; vm.cuentaError = null }) {
            Text(if (entrar) "No tengo cuenta → Crear una" else "Ya tengo cuenta → Iniciar sesión")
        }
    }
}

// ───────────────────────── Paso 2: ¿dónde hospedamos Wichinion? Render o VPS propio ─────────────────────────
@Composable
private fun OpcionGrande(icono: Int, titulo: String, texto: String, onClick: () -> Unit) {
    Surface(shape = RoundedCornerShape(20.dp), color = MaterialTheme.colorScheme.surfaceContainer, modifier = Modifier.fillMaxWidth().clickable(onClick = onClick)) {
        Row(Modifier.padding(18.dp), horizontalArrangement = Arrangement.spacedBy(16.dp), verticalAlignment = androidx.compose.ui.Alignment.CenterVertically) {
            Image(painterResource(icono), contentDescription = null, modifier = Modifier.size(72.dp))
            Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(4.dp)) {
                Text(titulo, style = MaterialTheme.typography.titleLarge)
                Text(texto, style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
            }
        }
    }
}

@Composable
/** Pantalla de bienvenida para el modo local: Wichinion corre embebido en este celular. */
fun PantallaBienvenidaLocal(vm: AppViewModel) {
    FondoGuia {
        Spacer(Modifier.height(12.dp))
        Image(painterResource(R.drawable.wichi_w), contentDescription = null, modifier = Modifier.size(64.dp))
        vm.usuario?.let { Text("Hola, ${it.nombre}", style = MaterialTheme.typography.bodyLarge, color = MaterialTheme.colorScheme.onSurfaceVariant) }
        Text(
            "Wichi está listo para usarse en este celular.",
            style = MaterialTheme.typography.headlineSmall,
        )
        Text(
            "El motor Wichinion corre localmente dentro de tu teléfono. No necesitas Render, ni VPS, ni tener una PC prendida.",
            style = MaterialTheme.typography.bodyLarge, color = MaterialTheme.colorScheme.onSurfaceVariant,
        )
        Text("Las herramientas ALU y Búsqueda Web están integradas al motor para el modelo de IA.", style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
        Spacer(Modifier.height(16.dp))
        Button(onClick = { vm.screen = Screen.Home }) {
            Text("Comenzar a usar Wichi")
        }
        if (vm.servers.isNotEmpty()) TextButton(onClick = { vm.screen = Screen.Home }) { Text("← Volver") }
    }
}

// ───────────────────────── Conectar a mi PC (Tailscale) ─────────────────────────
@Composable
fun ConectarPcScreen(vm: AppViewModel) {
    val ctx = LocalContext.current
    var direccion by rememberSaveable { mutableStateOf("") }
    var clave by rememberSaveable { mutableStateOf(vm.usuario?.clave ?: "") }
    var aviso by remember { mutableStateOf<String?>(null) }
    var tailscaleInstalado by remember { mutableStateOf(false) }

    fun abrirTailscalePlayStore() {
        try {
            val pm = ctx.packageManager
            val intent = pm.getLaunchIntentForPackage("com.tailscale.tailscale")
            if (intent != null) {
                tailscaleInstalado = true
                ctx.startActivity(intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
            } else {
                throw Exception("no instalado")
            }
        } catch (_: Exception) {
            val store = Intent(Intent.ACTION_VIEW, Uri.parse("https://play.google.com/store/apps/details?id=com.tailscale.tailscale"))
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            try { ctx.startActivity(store) } catch (_: Exception) {
                val web = Intent(Intent.ACTION_VIEW, Uri.parse("https://tailscale.com/download"))
                    .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                ctx.startActivity(web)
            }
        }
    }

    fun escanearQr() {
        val opts = GmsBarcodeScannerOptions.Builder().setBarcodeFormats(Barcode.FORMAT_QR_CODE).build()
        GmsBarcodeScanning.getClient(ctx, opts).startScan()
            .addOnSuccessListener { b ->
                val s = Servers.parseLink(b.rawValue ?: "")
                if (s == null) aviso = "Ese QR no es de Wichi."
                else {
                    vm.finishSetup(s.url, s.password, s.name, s.user, s.kind)
                    vm.screen = Screen.Home
                }
            }
            .addOnFailureListener { e -> aviso = "No se pudo abrir el escáner: " + (e.message ?: "error") }
    }

    FondoGuia {
        Spacer(Modifier.height(12.dp))
        Image(painterResource(R.drawable.wichi_w), contentDescription = null, modifier = Modifier.size(56.dp))
        vm.usuario?.let { Text("Hola, ${it.nombre}", style = MaterialTheme.typography.bodyLarge, color = MaterialTheme.colorScheme.onSurfaceVariant) }
        Text(
            "Conectar a mi PC",
            style = MaterialTheme.typography.headlineSmall,
        )
        Text(
            "Usa Wichi de tu PC desde este celular por una red privada (Tailscale).",
            style = MaterialTheme.typography.bodyLarge, color = MaterialTheme.colorScheme.onSurfaceVariant,
        )
        Spacer(Modifier.height(12.dp))

        Column(Modifier.fillMaxWidth(), verticalArrangement = Arrangement.spacedBy(10.dp)) {
            Text(
                "Paso 1: Instala Tailscale",
                style = MaterialTheme.typography.titleMedium, color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            Text(
                "Instala Tailscale en tu PC y en este celular, y entra con la misma cuenta en ambos.",
                style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            Row(horizontalArrangement = Arrangement.Center, modifier = Modifier.fillMaxWidth()) {
                Button(
                    onClick = { abrirTailscalePlayStore() },
                    enabled = !tailscaleInstalado,
                ) {
                    Text(if (tailscaleInstalado) "Tailscale instalado ✓" else "Abrir / Instalar Tailscale")
                }
            }

            Spacer(Modifier.height(8.dp))
            Divider(color = MaterialTheme.colorScheme.outlineVariant)
            Spacer(Modifier.height(8.dp))

            Text(
                "Paso 2: Conecta tu PC",
                style = MaterialTheme.typography.titleMedium, color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            Text(
                "En tu PC, abre Wichi → Ajustes → Acceso desde fuera de casa → «QR para el celular». Escanea este código:",
                style = MaterialTheme.typography.bodyMedium, color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            Row(horizontalArrangement = Arrangement.Center, modifier = Modifier.fillMaxWidth()) {
                Button(
                    onClick = { escanearQr() },
                ) {
                    Text("Escanear QR del PC")
                }
            }
            OutlinedTextField(
                value = direccion,
                onValueChange = { direccion = it.trim(); aviso = null },
                label = { Text("O pega la dirección de Tailscale") },
                placeholder = { Text("https://abc123.tailnet.ts.net o http://100.x.y.z:4097") },
                singleLine = true,
                modifier = Modifier.fillMaxWidth(),
            )
            OutlinedTextField(
                value = clave,
                onValueChange = { clave = it.trim(); aviso = null },
                label = { Text("Contraseña de Wichi (la de tu PC)") },
                singleLine = true,
                visualTransformation = androidx.compose.ui.text.input.PasswordVisualTransformation(),
                modifier = Modifier.fillMaxWidth(),
            )
            Row(horizontalArrangement = Arrangement.Center, modifier = Modifier.fillMaxWidth()) {
                Button(
                    enabled = direccion.isNotBlank() && clave.isNotBlank(),
                    onClick = {
                        val d = direccion
                        if (!d.startsWith("http://") && !d.startsWith("https://")) {
                            aviso = "La dirección debe empezar por http:// o https://"
                        } else {
                            aviso = null
                            vm.finishSetup(d, clave, "Mi PC (Tailscale)", "opencode", "pc")
                            vm.screen = Screen.Home
                        }
                    },
                ) {
                    Text("Conectar a mi PC")
                }
            }
            aviso?.let { Text(it, style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.error) }
        }

        Spacer(Modifier.height(16.dp))
        TextButton(onClick = { vm.screen = Screen.Home }) { Text("← Volver") }
    }
}

/** Título con una parte en verde (la usa «Hola…»). */
@Composable
fun TextoConVerde(antes: String, verde: String, despues: String) {
    Text(buildAnnotatedString {
        append(antes)
        withStyle(SpanStyle(color = Color(0xFF2FBF4A), fontWeight = FontWeight.SemiBold)) { append(verde) }
        append(despues)
    }, style = MaterialTheme.typography.headlineMedium)
}
