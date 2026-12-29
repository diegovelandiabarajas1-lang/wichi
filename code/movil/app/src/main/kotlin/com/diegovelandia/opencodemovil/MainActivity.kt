package com.diegovelandia.opencodemovil

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.dynamicDarkColorScheme
import androidx.compose.material3.dynamicLightColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.lifecycle.viewmodel.compose.viewModel

class MainActivity : ComponentActivity() {
    private val model: AppViewModel by viewModels()

    override fun onStart() {
        super.onStart()
        Avisos.appVisible = true
        model.onForeground()
        model.hey.alIniciarApp()
    }

    override fun onStop() {
        Avisos.appVisible = false
        model.voz.alPausar()
        model.hey.alDetenerApp()
        model.onBackground()
        LocalMotorService.revisar()
        super.onStop()
    }

    /** «Hablar con Wichi»: gesto de asistente del sistema o acceso directo del ícono. */
    private fun esVoz(i: android.content.Intent?) = i?.action in setOf(
        android.content.Intent.ACTION_ASSIST,
        android.content.Intent.ACTION_VOICE_COMMAND,
        "com.diegovelandia.opencodemovil.HABLAR",
    )

    override fun onNewIntent(intent: android.content.Intent) {
        super.onNewIntent(intent)
        intent.dataString?.let { model.handleLink(it) }
        if (esVoz(intent)) model.voz.abrir()
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        Spotify.iniciar(this)
        intent?.dataString?.let { model.handleLink(it) }
        if (savedInstanceState == null && esVoz(intent)) model.voz.abrir()
        Avisos.crearCanales(this)
        if (Avisos.habilitado(this)) Avisos.iniciar(this)
        enableEdgeToEdge(
            statusBarStyle = androidx.activity.SystemBarStyle.dark(android.graphics.Color.TRANSPARENT),
            navigationBarStyle = androidx.activity.SystemBarStyle.dark(android.graphics.Color.TRANSPARENT),
        )
        setContent {
            val scheme = NegroGris
            MaterialTheme(colorScheme = scheme) {
                Surface(Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
                    App(model)
                    PantallaPerfiles(model)
                    IdentidadDialogos(model)
                }
            }
        }
    }
}

/** Tema fijo negro grisáceo (sin color dinámico del sistema). */
val NegroGris = darkColorScheme(
    primary = Color(0xFFC9D1DC),
    onPrimary = Color(0xFF14171C),
    primaryContainer = Color(0xFF2B3036),
    onPrimaryContainer = Color(0xFFE6EAF0),
    secondary = Color(0xFFA9B1BC),
    onSecondary = Color(0xFF14171C),
    secondaryContainer = Color(0xFF26292E),
    onSecondaryContainer = Color(0xFFDDE2E9),
    tertiary = Color(0xFF9DB7D5),
    background = Color(0xFF0D0E10),
    onBackground = Color(0xFFE6E7EA),
    surface = Color(0xFF131416),
    onSurface = Color(0xFFE6E7EA),
    surfaceVariant = Color(0xFF1E2023),
    onSurfaceVariant = Color(0xFFA3A7AE),
    surfaceContainerLowest = Color(0xFF0A0B0C),
    surfaceContainerLow = Color(0xFF17181A),
    surfaceContainer = Color(0xFF1B1C1F),
    surfaceContainerHigh = Color(0xFF222428),
    surfaceContainerHighest = Color(0xFF2A2C31),
    outline = Color(0xFF5C6068),
    outlineVariant = Color(0xFF34373C),
    error = Color(0xFFF2998F),
    errorContainer = Color(0xFF4A2522),
    onErrorContainer = Color(0xFFFFDAD5),
)
