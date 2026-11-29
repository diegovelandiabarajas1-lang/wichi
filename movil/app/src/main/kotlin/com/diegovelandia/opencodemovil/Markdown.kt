package com.diegovelandia.opencodemovil

import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.IntrinsicSize
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.LocalTextStyle
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.text.SpanStyle
import androidx.compose.ui.text.buildAnnotatedString
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.text.withStyle
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

private val headingRe = Regex("^(#{1,6})\\s+(.*)$")
private val bulletRe = Regex("^(\\s*)[-*+]\\s+(.*)$")
private val orderedRe = Regex("^(\\s*)(\\d+)[.)]\\s+(.*)$")
private val quoteRe = Regex("^>\\s?(.*)$")
private val tableSepRe = Regex("^\\s*\\|?\\s*:?-{2,}:?\\s*(\\|\\s*:?-{2,}:?\\s*)*\\|?\\s*$")

private fun isTableRow(l: String) = l.contains('|') && l.trim().length > 1

private fun splitRow(l: String): List<String> {
    var t = l.trim()
    if (t.startsWith("|")) t = t.substring(1)
    if (t.endsWith("|")) t = t.dropLast(1)
    return t.split("|").map { it.trim() }
}

/** Markdown: código, títulos, listas (con números y sangría), citas, tablas, **negrita**, *cursiva*, `código`, ~~tachado~~, enlaces. */
@Composable
fun RichText(text: String) {
    val parts = text.split("```")
    val base = MaterialTheme.typography.bodyLarge.copy(fontSize = 16.sp, lineHeight = 26.sp)
    CompositionLocalProvider(LocalTextStyle provides base) {
    Column(verticalArrangement = Arrangement.spacedBy(10.dp)) {
        parts.forEachIndexed { i, part ->
            if (i % 2 == 1) {
                val code = part.substringAfter('\n', part).trimEnd()
                val lang = part.substringBefore('\n', "").trim().takeIf { it.isNotBlank() && it.length < 20 && !it.contains(' ') }
                Surface(color = MaterialTheme.colorScheme.surfaceContainerHigh, shape = RoundedCornerShape(16.dp), modifier = Modifier.fillMaxWidth()) {
                    Column {
                        if (lang != null) Text(lang, Modifier.padding(start = 16.dp, top = 10.dp), style = MaterialTheme.typography.labelMedium, color = MaterialTheme.colorScheme.onSurfaceVariant)
                        Text(
                            code,
                            Modifier.horizontalScroll(rememberScrollState()).padding(horizontal = 16.dp, vertical = 12.dp),
                            fontFamily = FontFamily.Monospace,
                            fontSize = 13.sp,
                            lineHeight = 20.sp,
                            softWrap = false,
                        )
                    }
                }
            } else if (part.isNotBlank()) {
                MdBlock(part.trim('\n').split("\n"))
            }
        }
    }
    }
}

@Composable
private fun MdBlock(lines: List<String>) {
    val codeBg = MaterialTheme.colorScheme.surfaceContainerHighest
    var i = 0
    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
        while (i < lines.size) {
            val line = lines[i]
            // Tabla: fila con | seguida de separador ---
            if (isTableRow(line) && i + 1 < lines.size && tableSepRe.matches(lines[i + 1]) && lines[i + 1].contains('-')) {
                val rows = ArrayList<List<String>>()
                rows.add(splitRow(line))
                var j = i + 2
                while (j < lines.size && isTableRow(lines[j])) { rows.add(splitRow(lines[j])); j++ }
                MdTable(rows, codeBg)
                i = j
                continue
            }
            val heading = headingRe.matchEntire(line)
            val bullet = bulletRe.matchEntire(line)
            val ordered = orderedRe.matchEntire(line)
            val quote = quoteRe.matchEntire(line)
            when {
                line.isBlank() -> Spacer(Modifier.height(2.dp))
                Regex("^\\s*([-*_])\\s*\\1\\s*\\1[\\s\\-*_]*$").matches(line) -> HorizontalDivider(Modifier.padding(vertical = 6.dp), color = MaterialTheme.colorScheme.outlineVariant)
                heading != null -> {
                    val n = heading.groupValues[1].length
                    Text(
                        inlineMd(heading.groupValues[2], codeBg),
                        style = when (n) { 1 -> MaterialTheme.typography.headlineSmall; 2 -> MaterialTheme.typography.titleLarge; else -> MaterialTheme.typography.titleMedium },
                        fontWeight = FontWeight.SemiBold,
                        modifier = Modifier.padding(top = 10.dp, bottom = 2.dp),
                    )
                }
                bullet != null -> Row(Modifier.padding(start = (bullet.groupValues[1].length * 6).dp)) {
                    Text(if (bullet.groupValues[1].length >= 2) "◦" else "•", Modifier.width(22.dp), color = MaterialTheme.colorScheme.onSurfaceVariant)
                    Text(inlineMd(bullet.groupValues[2], codeBg), Modifier.weight(1f))
                }
                ordered != null -> Row(Modifier.padding(start = (ordered.groupValues[1].length * 6).dp)) {
                    Text(ordered.groupValues[2] + ".", Modifier.width(30.dp), color = MaterialTheme.colorScheme.onSurfaceVariant)
                    Text(inlineMd(ordered.groupValues[3], codeBg), Modifier.weight(1f))
                }
                quote != null -> Row(Modifier.fillMaxWidth()) {
                    Box(Modifier.width(3.dp).height(26.dp).background(MaterialTheme.colorScheme.outline, RoundedCornerShape(2.dp)))
                    Text(
                        inlineMd(quote.groupValues[1], codeBg),
                        Modifier.padding(start = 10.dp),
                        color = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                }
                else -> Text(inlineMd(line, codeBg))
            }
            i++
        }
    }
}

@Composable
private fun MdTable(rows: List<List<String>>, codeBg: Color) {
    val cols = rows.maxOf { it.size }
    val widths = (0 until cols).map { c ->
        val longest = rows.maxOf { (it.getOrNull(c) ?: "").replace("**", "").replace("`", "").length }
        (longest * 7.2f + 24f).coerceIn(64f, 230f).dp
    }
    val border = MaterialTheme.colorScheme.outlineVariant
    Box(
        Modifier
            .fillMaxWidth()
            .border(1.dp, border, RoundedCornerShape(10.dp))
            .horizontalScroll(rememberScrollState()),
    ) {
        Column(Modifier.width(IntrinsicSize.Max)) {
            rows.forEachIndexed { r, row ->
                Row(
                    Modifier.background(
                        when {
                            r == 0 -> MaterialTheme.colorScheme.surfaceContainerHighest
                            r % 2 == 0 -> MaterialTheme.colorScheme.surfaceContainerLow
                            else -> Color.Transparent
                        },
                    ),
                ) {
                    for (c in 0 until cols) {
                        Text(
                            inlineMd(row.getOrNull(c) ?: "", codeBg),
                            Modifier.width(widths[c]).padding(horizontal = 10.dp, vertical = 8.dp),
                            fontWeight = if (r == 0) FontWeight.Bold else FontWeight.Normal,
                            fontSize = 13.sp,
                        )
                    }
                }
                if (r < rows.size - 1) HorizontalDivider(color = border)
            }
        }
    }
}

private val linkRe = Regex("^\\[([^\\]]+)]\\(([^)]+)\\)")

fun inlineMd(s: String, codeBg: Color): AnnotatedString = buildAnnotatedString {
    var i = 0
    while (i < s.length) {
        if (s.startsWith("**", i) || s.startsWith("__", i)) {
            val tag = s.substring(i, i + 2)
            val j = s.indexOf(tag, i + 2)
            if (j > 0) {
                withStyle(SpanStyle(fontWeight = FontWeight.Bold)) { append(inlineMd(s.substring(i + 2, j), codeBg)) }
                i = j + 2
                continue
            }
        }
        if (s.startsWith("~~", i)) {
            val j = s.indexOf("~~", i + 2)
            if (j > 0) {
                withStyle(SpanStyle(textDecoration = TextDecoration.LineThrough)) { append(s.substring(i + 2, j)) }
                i = j + 2
                continue
            }
        }
        if (s[i] == '*' && i + 1 < s.length && s[i + 1] != ' ') {
            val j = s.indexOf('*', i + 1)
            if (j > i + 1 && s[j - 1] != ' ') {
                withStyle(SpanStyle(fontStyle = FontStyle.Italic)) { append(s.substring(i + 1, j)) }
                i = j + 1
                continue
            }
        }
        if (s[i] == '`') {
            val j = s.indexOf('`', i + 1)
            if (j > 0) {
                withStyle(SpanStyle(fontFamily = FontFamily.Monospace, background = codeBg, fontSize = 13.sp)) { append(" " + s.substring(i + 1, j) + " ") }
                i = j + 1
                continue
            }
        }
        if (s[i] == '[') {
            val m = linkRe.find(s.substring(i))
            if (m != null) {
                withStyle(SpanStyle(color = Color(0xFF8AB4F8), textDecoration = TextDecoration.Underline)) { append(m.groupValues[1]) }
                i += m.value.length
                continue
            }
        }
        append(s[i])
        i++
    }
}
