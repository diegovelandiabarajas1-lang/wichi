package com.diegovelandia.opencodemovil

import android.app.SearchManager
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.provider.AlarmClock
import android.provider.MediaStore
import kotlinx.coroutines.delay
import java.text.Normalizer

/**
 * Acciones del teléfono que Wichi puede hacer por voz («Ponme Spotify», «Abre WhatsApp», «Alarma a las 7»…).
 * El servidor (Render / VPS) no puede abrir apps de tu teléfono, así que estas órdenes se entienden y se ejecutan aquí.
 * Todo lo que no encaje en una acción se le manda al agente como una pregunta normal.
 */
class Accion(
    /** Lo que Wichi dice y muestra antes de hacerlo, para que lo autorices. */
    val pregunta: String,
    /** Lo que dice al terminar. */
    val listo: String,
    /** false: es algo inofensivo (pausa, siguiente, volumen…) y se hace sin preguntar. */
    val confirmar: Boolean = true,
    /** true: no hay nada que ejecutar, solo se dice `pregunta` (por ejemplo un aviso). */
    val soloDecir: Boolean = false,
    val ejecutar: suspend (Context) -> Boolean,
) {
    /** Lo que se dice al terminar, si la acción lo calcula (por ejemplo «Poniendo X de Y»). */
    var dicho: String? = null
}

object Acciones {
    private fun sinTildes(s: String) = Normalizer.normalize(s, Normalizer.Form.NFD).replace(Regex("\\p{Mn}+"), "")

    /** Quita «oye wichi», «hey wichi», «wichi» del principio y signos de puntuación. */
    fun limpiar(dicho: String): String {
        var t = dicho.trim().trim('.', ',', '!', '¡', '?', '¿', ' ')
        t = t.replace(Regex("^(oye|hey|ey|ok|okay|hola)[ ,]+wichi[ ,]*", RegexOption.IGNORE_CASE), "")
        t = t.replace(Regex("^wichi[ ,]+", RegexOption.IGNORE_CASE), "")
        return t.trim().trim('.', ',', '!', '¡', '?', '¿', ' ')
    }

    /** Apps con ícono de lanzador: etiqueta → paquete. */
    private fun apps(ctx: Context): List<Pair<String, String>> {
        val i = Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER)
        return ctx.packageManager.queryIntentActivities(i, 0)
            .map { it.loadLabel(ctx.packageManager).toString() to it.activityInfo.packageName }
            .filter { it.second != ctx.packageName }
    }

    /** La app instalada que mejor coincide con lo que dijiste («whatsapp», «la cámara»…). */
    fun buscarApp(ctx: Context, nombre: String): Pair<String, String>? {
        val q = sinTildes(nombre.lowercase()).replace(Regex("^(la |el |los |las )"), "").trim()
        if (q.isEmpty()) return null
        val todas = apps(ctx).map { Triple(it.first, it.second, sinTildes(it.first.lowercase())) }
        return todas.firstOrNull { it.third == q }?.let { it.first to it.second }
            ?: todas.firstOrNull { it.third.startsWith(q) }?.let { it.first to it.second }
            ?: todas.firstOrNull { it.third.contains(q) || q.contains(it.third) }?.let { it.first to it.second }
    }

    private fun lanzar(ctx: Context, paquete: String): Boolean {
        val i = ctx.packageManager.getLaunchIntentForPackage(paquete) ?: return false
        ctx.startActivity(i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        return true
    }

    private fun instalada(ctx: Context, paquete: String) = ctx.packageManager.getLaunchIntentForPackage(paquete) != null

    /**
     * Pide a la app de música que reproduzca algo. Sin cuenta Premium, Spotify solo empieza solo si la orden llega bien armada
     * (artista o canción por separado, como la manda el Asistente de Google), así que se prueban varias formas hasta que algo suene.
     * Con el permiso de música puedo comprobar si sonó; sin él, solo se hace el primer intento. Devuelve true si se pudo abrir la app.
     */
    suspend fun musica(ctx: Context, consulta: String, paquete: String?): Boolean {
        fun base(): Intent = Intent(MediaStore.INTENT_ACTION_MEDIA_PLAY_FROM_SEARCH)
            .putExtra(SearchManager.QUERY, consulta)
            .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
            .also { if (paquete != null && instalada(ctx, paquete)) it.setPackage(paquete) }
        val partes = Regex("^(.+?)\\s+de\\s+(.+)$").find(consulta)
        val intentos = ArrayList<Intent>()
        if (partes != null) {
            intentos += base().putExtra(MediaStore.EXTRA_MEDIA_FOCUS, MediaStore.Audio.Media.ENTRY_CONTENT_TYPE)
                .putExtra(MediaStore.EXTRA_MEDIA_TITLE, partes.groupValues[1]).putExtra(MediaStore.EXTRA_MEDIA_ARTIST, partes.groupValues[2])
        } else {
            intentos += base().putExtra(MediaStore.EXTRA_MEDIA_FOCUS, MediaStore.Audio.Artists.ENTRY_CONTENT_TYPE).putExtra(MediaStore.EXTRA_MEDIA_ARTIST, consulta)
            intentos += base().putExtra(MediaStore.EXTRA_MEDIA_FOCUS, MediaStore.Audio.Media.ENTRY_CONTENT_TYPE).putExtra(MediaStore.EXTRA_MEDIA_TITLE, consulta)
        }
        intentos += base().putExtra(MediaStore.EXTRA_MEDIA_FOCUS, "vnd.android.cursor.item/*")
        var lanzado = false
        for (intento in intentos) {
            try { ctx.startActivity(intento); lanzado = true } catch (_: Exception) { continue }
            if (!Musica.permitido(ctx)) break
            delay(3500)
            if (Musica.algoSuena(ctx)) return true
        }
        if (lanzado) return true
        if (paquete != null && instalada(ctx, paquete)) {
            // Sin búsqueda directa: abre la búsqueda de la app.
            return try {
                ctx.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("spotify:search:" + Uri.encode(consulta))).setPackage(paquete).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); true
            } catch (_: Exception) { lanzar(ctx, paquete) }
        }
        return false
    }

    /** Lo que Wichi dice después de [musica]: lo que de verdad pasó, sin prometer de más. */
    fun resultadoMusica(ctx: Context, q: String, app: String): String =
        if (!Musica.permitido(ctx)) "Listo, $q en $app."
        else if (Musica.algoSuena(ctx)) "Poniendo $q."
        else "Abrí $app con $q, pero la cuenta gratis de Spotify no siempre deja empezar sola. Toca reproducir."

    private const val SPOTIFY = "com.spotify.music"

    /** Entiende la frase. Devuelve null si no es una acción del teléfono (entonces va al agente). */
    fun interpretar(ctx: Context, dicho: String): Accion? {
        if (dicho.startsWith(MARCA)) return generica(ctx, dicho.substring(1))
        val t = limpiar(dicho)
        val n = sinTildes(t.lowercase())
        if (n.isEmpty()) return null

        // Controles de música sin preguntar (inofensivos): con Premium van por la API oficial; si no, por las teclas multimedia.
        run {
            fun directa(f: suspend (Context) -> String): Accion {
                lateinit var a: Accion
                a = Accion("", "", confirmar = false) { c -> a.dicho = f(c); true }
                return a
            }
            if (Regex("^(?:pausa|pausar|pausa la (?:musica|cancion)|deten|detener|deten la musica|para|parar|para la musica|pausa spotify)$").matches(n)) return directa { Spotify.pausar(it) }
            if (Regex("^(?:continua|continuar|reanuda|reanudar|sigue|seguir|play|continua la musica|reanuda la musica|sigue la musica)$").matches(n)) return directa { Spotify.reanudar(it) }
            if (Regex("^(?:siguiente|la siguiente|proxima|pasa|pasala|salta|saltala|cambia|cambiala|otra|cambia la cancion|pasa la cancion|salta la cancion|otra cancion|siguiente cancion|cambia de cancion)$").matches(n)) return directa { Spotify.siguiente(it) }
            if (Regex("^(?:anterior|la anterior|cancion anterior|atras|vuelve atras|regresa|vuelve a la anterior|pon la anterior)$").matches(n)) return directa { Spotify.anterior(it) }
            Regex("volumen.*?(\\d{1,3})").find(n)?.let { m -> val v = m.groupValues[1].toInt(); return directa { Spotify.volumen(it, v) } }
            if (Regex("^(?:sube|subir|aumenta|aumentar|mas)(?: el)? volumen|^(?:mas fuerte|subele)").containsMatchIn(n)) return directa { Spotify.volumen(it, null, 20) }
            if (Regex("^(?:baja|bajar|disminuye|reduce|menos)(?: el)? volumen|^(?:mas bajo|bajale)").containsMatchIn(n)) return directa { Spotify.volumen(it, null, -20) }
            if (Regex("que (?:cancion )?(?:suena|esta sonando|es esta)|como se llama esta cancion|que estoy escuchando").containsMatchIn(n)) {
                if (Musica.permitido(ctx)) return directa { Musica.queSuena(it) }
                if (Spotify.conectado) return directa { Spotify.queSuena(it) }
                return Accion("Necesito un permiso para ver qué suena. ¿Te abro la pantalla para activarlo?", "Enciende el interruptor de Wichi y vuelve a preguntarme.") { c -> Musica.abrirPermiso(c); true }
            }
        }

        // Alarma: «alarma a las 7», «pon una alarma a las 6:30 de la mañana»
        Regex("alarma.*?(?:a las?|para las?)\\s+(\\d{1,2})(?:(?::|\\s+y\\s+|\\s+)(\\d{2}))?\\s*(am|pm|a\\.m\\.|p\\.m\\.|de la manana|de la tarde|de la noche)?").find(n)?.let { m ->
            var h = m.groupValues[1].toInt()
            val min = m.groupValues[2].ifEmpty { "0" }.toInt()
            val s = m.groupValues[3]
            if ((s.startsWith("p") || s.contains("tarde") || s.contains("noche")) && h in 1..11) h += 12
            if (s.contains("manana") && h == 12) h = 0
            if (h in 0..23 && min in 0..59) {
                val txt = "%d:%02d".format(h, min)
                return Accion("¿Pongo una alarma a las $txt?", "Listo, alarma a las $txt.") { c ->
                    try {
                        c.startActivity(Intent(AlarmClock.ACTION_SET_ALARM).putExtra(AlarmClock.EXTRA_HOUR, h).putExtra(AlarmClock.EXTRA_MINUTES, min).putExtra(AlarmClock.EXTRA_SKIP_UI, true).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); true
                    } catch (_: Exception) { false }
                }
            }
        }
        // Temporizador: «temporizador de 10 minutos»
        Regex("(?:temporizador|timer|cuenta regresiva).*?(\\d+)\\s*(segundo|minuto|hora)").find(n)?.let { m ->
            val v = m.groupValues[1].toInt()
            val unidad = m.groupValues[2]
            val seg = when (unidad) { "hora" -> v * 3600; "minuto" -> v * 60; else -> v }
            val txt = "$v ${unidad}${if (v == 1) "" else "s"}"
            return Accion("¿Pongo un temporizador de $txt?", "Listo, temporizador de $txt.") { c ->
                try {
                    c.startActivity(Intent(AlarmClock.ACTION_SET_TIMER).putExtra(AlarmClock.EXTRA_LENGTH, seg).putExtra(AlarmClock.EXTRA_SKIP_UI, true).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); true
                } catch (_: Exception) { false }
            }
        }
        // Navegar: «llévame a la terminal», «cómo llego a …»
        Regex("^(?:llevame|navega|ruta|como llego|indicame como llegar)\\s+(?:a|al|hasta|hacia)\\s+(.+)$").find(n)?.let { m ->
            val lugar = m.groupValues[1]
            return Accion("¿Abro el mapa hacia $lugar?", "Listo, abriendo el mapa.") { c ->
                try {
                    c.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("google.navigation:q=" + Uri.encode(lugar))).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); true
                } catch (_: Exception) {
                    try { c.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("geo:0,0?q=" + Uri.encode(lugar))).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); true } catch (_: Exception) { false }
                }
            }
        }
        // Música: «ponme Spotify», «ponme música de Bad Bunny en Spotify», «reproduce …»
        Regex("^(?:ponme|pon|ponga|reproduce|reproduceme|escuchar|quiero escuchar|toca|tocame)\\s+(.+)$").find(n)?.let { m ->
            val resto = m.groupValues[1]
            val quitaSpotify = Regex("\\s*(?:en|con|por|de)\\s+spotify\\s*$")
            val esSpotify = resto.contains("spotify")
            val consulta = resto.replace(quitaSpotify, "").replace(Regex("^spotify$"), "").replace(Regex("^(?:algo de |musica de |musica |la cancion |la musica de |el album |algo de musica de )"), "").trim()
            if (esSpotify && consulta.isEmpty()) {
                return Accion("¿Abro Spotify?", "Listo, abriendo Spotify.") { c -> lanzar(c, SPOTIFY) }
            }
            val esMusica = esSpotify || resto.startsWith("musica") || resto.startsWith("la cancion") || resto.startsWith("el album") || resto.startsWith("algo de")
            if (Spotify.conectado && (esMusica || buscarApp(ctx, resto) == null)) {
                // API oficial: busca en Spotify y reproduce directamente.
                val q = if (consulta.isEmpty()) "música" else consulta
                lateinit var a: Accion
                a = Accion("¿Pongo $q en Spotify?", "") { c -> a.dicho = Spotify.reproducir(c, q); true }
                return a
            }
            if (esMusica) {
                val q = (if (consulta.isEmpty()) "música" else consulta)
                val app = if (esSpotify) "Spotify" else "tu app de música"
                lateinit var a: Accion
                a = Accion("¿Pongo $q en $app?", "Listo, $q en $app.") { c ->
                    val ok = musica(c, q, if (esSpotify || instalada(c, SPOTIFY)) SPOTIFY else null)
                    if (ok) a.dicho = resultadoMusica(c, q, app)
                    ok
                }
                return a
            }
            // «pon WhatsApp», «pon la cámara» → abrir app si existe
            buscarApp(ctx, resto)?.let { (nombre, pkg) ->
                return Accion("¿Abro $nombre?", "Listo, abriendo $nombre.") { c -> lanzar(c, pkg) }
            }
        }
        // Abrir app: «abre WhatsApp», «abrir la cámara»
        Regex("^(?:abre|abreme|abrir|abrime|lanza|inicia|ejecuta|entra a|entra en)\\s+(?:la\\s+aplicacion\\s+(?:de\\s+)?|la\\s+app\\s+(?:de\\s+)?|el\\s+|la\\s+)?(.+)$").find(n)?.let { m ->
            val q = m.groupValues[1]
            buscarApp(ctx, q)?.let { (nombre, pkg) ->
                return Accion("¿Abro $nombre?", "Listo, abriendo $nombre.") { c -> lanzar(c, pkg) }
            }
            return Accion("No encuentro una app llamada «$q» en este teléfono.", "", soloDecir = true) { false }
        }
        // Buscar dentro de Spotify: «busca Shakira en Spotify»
        Regex("^(?:busca|buscame)\\s+(.+?)\\s+(?:en|con|por)\\s+spotify$").find(n)?.let { m ->
            val q = m.groupValues[1]
            return Accion("¿Busco «$q» en Spotify?", "Listo, buscando en Spotify.") { c ->
                try { c.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse("spotify:search:" + Uri.encode(q))).setPackage(SPOTIFY).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); true } catch (_: Exception) { false }
            }
        }
        // Buscar en el mapa: «busca la UIS en Google Maps», «busca una farmacia en el mapa»
        Regex("^(?:busca|buscame|encuentra|localiza|muestrame)\\s+(.+?)\\s+en\\s+(?:mi\\s+|el\\s+|tu\\s+)?(?:google\\s+)?(?:maps|mapas|mapa)$").find(n)?.let { m ->
            val q = m.groupValues[1]
            return Accion("¿Busco «$q» en Google Maps?", "Listo, abriendo el mapa.") { c ->
                val i = Intent(Intent.ACTION_VIEW, Uri.parse("geo:0,0?q=" + Uri.encode(q))).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                if (instalada(c, "com.google.android.apps.maps")) i.setPackage("com.google.android.apps.maps")
                try { c.startActivity(i); true } catch (_: Exception) { false }
            }
        }
        // Buscar en internet
        Regex("^(?:busca|buscame|googlea|investiga)\\s+(?:en\\s+(?:internet|google|la web)\\s+)?(.+)$").find(n)?.let { m ->
            val q = m.groupValues[1]
            // «busca X en <una app instalada>»: no es una búsqueda web. Se la dejamos al modelo, que arma el enlace de esa app.
            val destino = Regex("\\s+en\\s+(?:mi\\s+|el\\s+|la\\s+|tu\\s+)?([a-z0-9 ]+)$").find(q)?.groupValues?.get(1)?.trim()
            if (destino != null && destino !in setOf("internet", "google", "la web", "web") && buscarApp(ctx, destino) != null) return null
            return Accion("¿Busco «$q» en internet?", "Listo, buscando.") { c ->
                try { c.startActivity(Intent(Intent.ACTION_WEB_SEARCH).putExtra(SearchManager.QUERY, q).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); true } catch (_: Exception) { false }
            }
        }
        return null
    }

    // ───────── Modo inteligente: el modelo de IA responde y pide acciones del teléfono ─────────
    private const val ABRE = "[[wichi-voz]]"
    private const val CIERRA = "[[/wichi-voz]]"

    /** Instrucciones que viajan (ocultas en el chat) con cada mensaje de voz, para que el agente pueda pedir acciones del teléfono. */
    val PROTOCOLO: String get() = ABRE +
        "Hablas por voz con el usuario desde su teléfono. Responde en español, breve y natural, sin markdown ni listas. " +
        ACCIONES_TXT + CIERRA

    /** Lo mismo para el chat escrito: la respuesta puede ser normal, y si hace falta una acción del teléfono va en líneas «ACCION:». */
    val PROTOCOLO_CHAT: String get() = ABRE +
        "Escribes en el chat de la app Wichi, en el teléfono del usuario. " +
        ACCIONES_TXT + CIERRA

    fun tieneProtocolo(s: String) = s.contains(ABRE)

    /** «gracias», «adiós», «eso es todo»…: termina la conversación de voz. */
    fun esDespedida(dicho: String): Boolean =
        Regex("^(?:muchas )?(?:gracias|adios|chao|chau|hasta luego|eso es todo|nada mas|ya esta|cierra|salir|terminar|listo gracias)(?:\\s+\\w+){0,2}$")
            .containsMatchIn(sinTildes(dicho.lowercase()).trim().trim('.', ',', '!'))

    private const val ACCIONES_TXT =
        "Si el usuario quiere que el teléfono haga algo, resuélvelo tú (por ejemplo averigua el título y el artista reales de una canción) " +
        "y al final de tu respuesta pon una línea por acción con este formato exacto: " +
        "ACCION: musica | Título de Artista (o solo Artista) · ACCION: pausa · ACCION: continuar · ACCION: siguiente · ACCION: anterior · " +
        "ACCION: volumen | 0-100 · ACCION: abrir | app · ACCION: alarma | HH:MM · ACCION: temporizador | segundos · " +
        "ACCION: navegar | lugar · ACCION: buscar | texto · ACCION: spotify | texto · " +
        "ACCION: ver | enlace (cualquier enlace o enlace profundo de una app: https://…, https://wa.me/número?text=…, https://www.youtube.com/results?search_query=…, spotify:search:…, geo:0,0?q=…, tg://…) · " +
        "ACCION: llamar | número · ACCION: sms | número | texto · ACCION: whatsapp | número con código de país | texto · " +
        "ACCION: correo | dirección | asunto | cuerpo · ACCION: compartir | texto | app (opcional) · ACCION: mapa | lugar. " +
        "Con ver, llamar, sms, whatsapp y correo la app solo deja todo listo: el usuario pulsa enviar o llamar él mismo. " +
        "Para cualquier app que no esté en la lista, usa ver con el enlace profundo que conozcas. " +
        "Si no hace falta ninguna acción, no pongas ninguna línea. Nunca digas que no puedes abrir apps o poner música: la app del teléfono lo hace con esas líneas."

    /** Quita las instrucciones ocultas de un mensaje del usuario antes de mostrarlo en el chat. */
    fun quitarProtocolo(s: String): String =
        if (!s.contains(ABRE)) s else s.replace(Regex(Regex.escape(ABRE) + "[\\s\\S]*?" + Regex.escape(CIERRA) + "\\s*"), "").trim()

    private fun fraseDe(nombre: String, arg: String): String? {
        val num = arg.filter { it.isDigit() }
        return when (sinTildes(nombre.lowercase())) {
            "musica" -> if (arg.isNotBlank()) "ponme musica de $arg" else null
            "pausa", "pausar" -> "pausa"
            "continuar", "reanudar", "seguir" -> "continua"
            "siguiente" -> "siguiente"
            "anterior" -> "anterior"
            "volumen" -> if (num.isNotEmpty()) "volumen $num" else null
            "abrir" -> if (arg.isNotBlank()) "abre $arg" else null
            "alarma" -> if (arg.isNotBlank()) "alarma a las $arg" else null
            "temporizador" -> if (num.isNotEmpty()) "temporizador de $num segundos" else null
            "navegar" -> if (arg.isNotBlank()) "llevame a $arg" else null
            "buscar" -> if (arg.isNotBlank()) "busca $arg" else null
            "spotify" -> if (arg.isNotBlank()) "busca $arg en spotify" else null
            // Acciones genéricas: no hace falta un conector por app, el modelo arma el enlace o la orden estándar de Android.
            "ver", "url", "enlace", "llamar", "sms", "whatsapp", "correo", "compartir", "mapa" ->
                if (arg.isBlank()) null else MARCA + sinTildes(nombre.lowercase()).let { if (it == "url" || it == "enlace") "ver" else it } +
                    MARCA + arg.split("|").joinToString(MARCA) { it.trim() }
            else -> null
        }
    }

    /** Marca interna (carácter de control) que distingue las acciones genéricas de las frases normales. */
    private const val MARCA = "\u0001"

    /** Solo estos tipos de enlace se abren desde una orden del modelo: nada de archivos, contenidos ni intents arbitrarios. */
    private val ESQUEMAS = setOf("http", "https", "tel", "sms", "smsto", "mailto", "geo", "google.navigation", "spotify", "whatsapp", "tg", "vnd.youtube", "youtube", "waze")

    /** Convierte una acción genérica pedida por el modelo en una [Accion]. Siempre pide permiso y solo deja la app lista: tú pulsas enviar o llamar. */
    private fun generica(ctx: Context, spec: String): Accion? {
        val p = spec.split(MARCA)
        fun a(i: Int) = p.getOrNull(i).orEmpty().trim()
        fun abrir(i: Intent): Boolean = try { ctx.startActivity(i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); true } catch (_: Exception) { false }
        val tel = a(1).filter { it.isDigit() || it == '+' }
        return when (p.getOrNull(0)) {
            "ver" -> {
                val uri = Uri.parse(a(1))
                val esq = uri.scheme?.lowercase()
                if (esq == null || esq !in ESQUEMAS) null
                else {
                    val q = if (esq == "http" || esq == "https") "¿Abro la página ${uri.host ?: a(1)}?" else "¿Abro este enlace de $esq?"
                    Accion(q, "Listo.") { abrir(Intent(Intent.ACTION_VIEW, uri)) }
                }
            }
            "llamar" -> if (tel.isEmpty()) null else
                Accion("¿Marco el número $tel?", "Listo, el número está marcado. Pulsa llamar.") { abrir(Intent(Intent.ACTION_DIAL, Uri.parse("tel:" + Uri.encode(tel)))) }
            "sms" -> if (tel.isEmpty()) null else
                Accion("¿Preparo un mensaje de texto para el $tel?", "Listo, el mensaje está escrito. Pulsa enviar.") {
                    abrir(Intent(Intent.ACTION_SENDTO, Uri.parse("smsto:" + Uri.encode(tel))).putExtra("sms_body", a(2)))
                }
            "whatsapp" -> {
                val n = tel.removePrefix("+")
                if (n.isEmpty()) null else Accion("¿Preparo un WhatsApp para el $n?", "Listo, el mensaje está escrito. Pulsa enviar.") {
                    val i = Intent(Intent.ACTION_VIEW, Uri.parse("https://wa.me/$n?text=" + Uri.encode(a(2))))
                    if (instalada(ctx, "com.whatsapp")) i.setPackage("com.whatsapp")
                    abrir(i)
                }
            }
            "correo" -> if (!a(1).contains("@")) null else
                Accion("¿Preparo un correo para ${a(1)}?", "Listo, el correo está escrito. Pulsa enviar.") {
                    abrir(Intent(Intent.ACTION_SENDTO, Uri.parse("mailto:" + Uri.encode(a(1)))).putExtra(Intent.EXTRA_SUBJECT, a(2)).putExtra(Intent.EXTRA_TEXT, a(3)))
                }
            "compartir" -> if (a(1).isEmpty()) null else {
                val destino = a(2).takeIf { it.isNotEmpty() }?.let { buscarApp(ctx, it) }
                Accion("¿Comparto ese texto" + (destino?.let { " en ${it.first}" } ?: "") + "?", "Listo.") {
                    val i = Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_TEXT, a(1))
                    if (destino != null) abrir(i.setPackage(destino.second)) else abrir(Intent.createChooser(i, null))
                }
            }
            "mapa" -> if (a(1).isEmpty()) null else
                Accion("¿Busco ${a(1)} en el mapa?", "Listo, abriendo el mapa.") { abrir(Intent(Intent.ACTION_VIEW, Uri.parse("geo:0,0?q=" + Uri.encode(a(1))))) }
            else -> null
        }
    }

    /** Separa la respuesta del agente en el texto que se lee y las acciones pedidas (ya convertidas en frases que entiende [interpretar]). */
    fun separarAcciones(crudo: String): Pair<String, List<String>> {
        val frases = ArrayList<String>()
        val linea = Regex("^\\s*[-*•]?\\s*ACCION\\s*:\\s*([A-Za-zÁÉÍÓÚáéíóú_]+)\\s*(?:\\|\\s*(.*))?$", RegexOption.IGNORE_CASE)
        val texto = crudo.lines().filter { l ->
            val m = linea.find(l.trim())
            if (m == null) true else { fraseDe(m.groupValues[1], m.groupValues[2].trim())?.let { frases += it }; false }
        }.joinToString("\n").trim()
        return texto to frases
    }

    /** «sí» / «no» dicho en voz alta. null si no se entiende. */
    fun siNo(dicho: String): Boolean? {
        val n = sinTildes(dicho.lowercase())
        val no = Regex("\\b(no|nope|cancela|cancelar|rechaza|rechazar|nada|para|detente|deja)\\b")
        val si = Regex("\\b(si|sip|claro|dale|ok|okay|vale|listo|adelante|hazlo|abrelo|ponlo|permito|permitelo|acepto|de acuerdo|confirmo|por supuesto)\\b")
        if (no.containsMatchIn(n)) return false
        if (si.containsMatchIn(n)) return true
        return null
    }
}
