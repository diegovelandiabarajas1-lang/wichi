package com.diegovelandia.opencodemovil

import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.media.session.MediaController
import android.media.session.MediaSessionManager
import android.media.session.PlaybackState
import android.provider.Settings
import android.service.notification.NotificationListenerService
import android.view.KeyEvent
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.Button
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.delay

/**
 * Servicio vacío: solo existe para que Android deje a Wichi ver qué reproductor está sonando
 * (nombre de la canción y botones de pausa/siguiente). No lee el contenido de tus notificaciones.
 */
class EscuchaMusica : NotificationListenerService()

/** Lo que Wichi sabe de la música del teléfono, sin cuenta ni Premium: sirve con Spotify, YouTube Music y cualquier reproductor. */
object Musica {
    fun permitido(ctx: Context): Boolean =
        androidx.core.app.NotificationManagerCompat.getEnabledListenerPackages(ctx).contains(ctx.packageName)

    private fun sesiones(ctx: Context): List<MediaController> = try {
        val m = ctx.getSystemService(Context.MEDIA_SESSION_SERVICE) as MediaSessionManager
        m.getActiveSessions(ComponentName(ctx, EscuchaMusica::class.java))
    } catch (_: Exception) { emptyList() }

    private fun sonando(c: MediaController) = c.playbackState?.state == PlaybackState.STATE_PLAYING

    /** La que está sonando; si ninguna suena, la primera con canción cargada. */
    private fun principal(ctx: Context): MediaController? {
        val l = sesiones(ctx)
        return l.firstOrNull { sonando(it) } ?: l.firstOrNull { it.metadata != null } ?: l.firstOrNull()
    }

    /** true si algún reproductor está sonando ahora mismo. */
    fun algoSuena(ctx: Context): Boolean = sesiones(ctx).any { sonando(it) }

    fun queSuena(ctx: Context): String {
        val c = principal(ctx) ?: return "Ahora no hay nada en reproducción."
        val md = c.metadata
        val titulo = md?.getString(android.media.MediaMetadata.METADATA_KEY_TITLE).orEmpty()
        if (titulo.isBlank()) return "Ahora no hay nada en reproducción."
        val aut = (md?.getString(android.media.MediaMetadata.METADATA_KEY_ARTIST) ?: md?.getString(android.media.MediaMetadata.METADATA_KEY_ALBUM_ARTIST)).orEmpty()
        val cancion = titulo + (if (aut.isNotBlank()) " de $aut" else "")
        return if (sonando(c)) "Suena $cancion." else "Está en pausa: $cancion."
    }

    /** Pausa, sigue, siguiente o anterior sobre el reproductor activo. Devuelve false si no se pudo (sin permiso o sin reproductor). */
    fun tecla(ctx: Context, codigo: Int): Boolean {
        val c = (if (codigo == KeyEvent.KEYCODE_MEDIA_PLAY) sesiones(ctx).firstOrNull { it.metadata != null } else principal(ctx)) ?: return false
        val t = c.transportControls
        when (codigo) {
            KeyEvent.KEYCODE_MEDIA_PLAY -> t.play()
            KeyEvent.KEYCODE_MEDIA_PAUSE -> t.pause()
            KeyEvent.KEYCODE_MEDIA_NEXT -> t.skipToNext()
            KeyEvent.KEYCODE_MEDIA_PREVIOUS -> t.skipToPrevious()
            else -> return false
        }
        return true
    }

    /** Abre directamente la pantalla de Android donde se activa el permiso de Wichi. */
    fun abrirPermiso(ctx: Context) {
        val detalle = Intent(Settings.ACTION_NOTIFICATION_LISTENER_DETAIL_SETTINGS)
            .putExtra(Settings.EXTRA_NOTIFICATION_LISTENER_COMPONENT_NAME, ComponentName(ctx, EscuchaMusica::class.java).flattenToString())
            .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        try { ctx.startActivity(detalle) } catch (_: Exception) {
            try { ctx.startActivity(Intent(Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) } catch (_: Exception) {}
        }
    }

    /** Pantalla de información de la app (aquí está «Permitir ajustes restringidos» en las apps instaladas a mano). */
    fun abrirInfoApp(ctx: Context) {
        try {
            ctx.startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, android.net.Uri.parse("package:" + ctx.packageName)).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        } catch (_: Exception) {}
    }
}

/** Sección de Ajustes: un solo interruptor para que Wichi vea qué suena y controle cualquier reproductor. La cuenta de Spotify queda como opción avanzada. */
@Composable
fun MusicaSection(vm: AppViewModel) {
    val ctx = LocalContext.current
    val listo by produceState(Musica.permitido(ctx)) { while (true) { value = Musica.permitido(ctx); delay(1000) } }
    var ayuda by remember { mutableStateOf(false) }
    var avanzado by remember { mutableStateOf(false) }
    Surface(color = MaterialTheme.colorScheme.surfaceContainer, shape = RoundedCornerShape(16.dp)) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            Text("Voz y música", style = MaterialTheme.typography.titleMedium)
            HeyWichiSwitch(vm)
            NombreVozEditor(vm)
            Text("Música por voz", style = MaterialTheme.typography.titleSmall)
            Text(
                if (listo) "Listo. Di «pausa», «siguiente», «anterior», «sube el volumen» o «qué suena». Sirve con Spotify (gratis o Premium), YouTube Music y cualquier reproductor."
                else "Activa un permiso una sola vez para que Wichi vea qué canción suena y pueda pausar o cambiar de canción. No necesitas cuenta ni Premium.",
                style = MaterialTheme.typography.bodySmall, color = MaterialTheme.colorScheme.onSurfaceVariant,
            )
            if (!listo) {
                Button(onClick = { Musica.abrirPermiso(ctx) }, modifier = Modifier.fillMaxWidth()) { Text("Activar") }
                TextButton(onClick = { ayuda = !ayuda }) { Text(if (ayuda) "Ocultar ayuda" else "No me deja activarlo") }
                if (ayuda) {
                    Text(
                        "En las apps instaladas a mano, Android bloquea este permiso al principio:\n" +
                            "1. Pulsa «Abrir información de la app».\n" +
                            "2. Toca los tres puntos (arriba a la derecha) y elige «Permitir ajustes restringidos».\n" +
                            "3. Vuelve aquí y pulsa «Activar» otra vez; ya podrás encender el interruptor de Wichi.",
                        style = MaterialTheme.typography.bodySmall,
                    )
                    TextButton(onClick = { Musica.abrirInfoApp(ctx) }) { Text("Abrir información de la app") }
                }
            }
            TextButton(onClick = { avanzado = !avanzado }) { Text(if (avanzado) "Ocultar opciones avanzadas" else "Avanzado: conectar cuenta de Spotify (Premium)") }
            if (avanzado) SpotifySection()
        }
    }
}
