package com.diegovelandia.opencodemovil

import android.graphics.Bitmap
import android.graphics.Color as AColor
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.unit.dp
import com.google.zxing.BarcodeFormat
import com.google.zxing.EncodeHintType
import com.google.zxing.qrcode.QRCodeWriter
import com.google.zxing.qrcode.decoder.ErrorCorrectionLevel

/** Dibuja un código QR (negro sobre blanco, con margen) para el texto dado. */
fun qrBitmap(texto: String, lado: Int = 720): Bitmap {
    val hints = mapOf(EncodeHintType.MARGIN to 2, EncodeHintType.ERROR_CORRECTION to ErrorCorrectionLevel.M, EncodeHintType.CHARACTER_SET to "UTF-8")
    val m = QRCodeWriter().encode(texto, BarcodeFormat.QR_CODE, lado, lado, hints)
    val px = IntArray(lado * lado)
    for (y in 0 until lado) for (x in 0 until lado) px[y * lado + x] = if (m[x, y]) AColor.BLACK else AColor.WHITE
    return Bitmap.createBitmap(px, lado, lado, Bitmap.Config.ARGB_8888)
}

/** Muestra el QR de un servidor para que otro teléfono lo escanee desde «Escanear QR de conexión». */
@Composable
fun CompartirQrDialog(s: Server, onClose: () -> Unit) {
    val bmp = remember(s) { qrBitmap(Servers.link(s)).asImageBitmap() }
    AlertDialog(
        onDismissRequest = onClose,
        title = { Text("Conectar otro teléfono") },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(10.dp), horizontalAlignment = Alignment.CenterHorizontally) {
                Image(
                    bitmap = bmp,
                    contentDescription = "Código QR de ${s.name}",
                    modifier = Modifier.size(260.dp).clip(RoundedCornerShape(12.dp)).background(Color.White),
                )
                Text(
                    "En el otro teléfono: abre la app, «Escanear QR de conexión» y apunta a este código.",
                    style = MaterialTheme.typography.bodyMedium,
                )
                Text(
                    "Este código incluye la contraseña de «${s.name}»: enséñalo solo a quien deba conectarse y no lo captures.",
                    style = MaterialTheme.typography.bodySmall,
                    color = MaterialTheme.colorScheme.onSurfaceVariant,
                    modifier = Modifier.padding(top = 2.dp),
                )
            }
        },
        confirmButton = { TextButton(onClick = onClose) { Text("Listo") } },
    )
}
