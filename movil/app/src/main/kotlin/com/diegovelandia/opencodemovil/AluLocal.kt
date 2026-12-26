package com.diegovelandia.opencodemovil

import java.math.BigDecimal
import java.math.MathContext
import java.math.RoundingMode

/**
 * ALU Local (Aritmética Lógica Unitaria): aritmética exacta para el modelo de IA.
 * Se ejecuta directamente en el celular, sin servidor externo.
 * Las operaciones disponibles son las que el modelo puede pedir a través de MCP.
 *
 * Formato de entrada (texto libre, el modelo escribe algo como):
 *   suma: 5 + 3
 *   resta: 10 - 4
 *   multiplicacion: 6 * 7
 *   division: 100 / 3
 *   potencia: 2 ^ 10
 *   raiz: raiz(16)
 *   modulo: 17 % 5
 *   logaritmo: log(100)
 *   ln: ln(10)
 *   sen: sen(90)
 *   cos: cos(0)
 *   tan: tan(45)
 *   redondear: redondear(3.14159, 2)
 *
 * Devuelve texto plano con el resultado exacto.
 */
object AluLocal {

    private val ctx = MathContext(50, RoundingMode.HALF_UP) // 50 dígitos de precisión

    /** Ejecuta una operación aritmética y devuelve el resultado como texto. */
    fun ejecutar(texto: String): String {
        val t = java.text.Normalizer.normalize(texto.trim().lowercase(), java.text.Normalizer.Form.NFD).replace(Regex("\\p{Mn}+"), "")
        return try {
            when {
                t.startsWith("suma") -> operarBinaria(t, "suma") { a, b -> a.add(b, ctx) }
                t.startsWith("resta") -> operarBinaria(t, "resta") { a, b -> a.subtract(b, ctx) }
                t.startsWith("multiplic") -> operarBinaria(t, "multiplicacion") { a, b -> a.multiply(b, ctx) }
                t.startsWith("division") -> operarBinaria(t, "division") { a, b ->
                    if (b.signum() == 0) throw ArithmeticException("división por cero")
                    a.divide(b, ctx)
                }
                t.startsWith("potencia") -> operarBinaria(t, "potencia") { a, b ->
                    if (b.scale() > 0 || b.compareTo(BigDecimal.valueOf(100)) > 0) throw ArithmeticException("exponente fuera de rango")
                    a.pow(b.toInt(), ctx)
                }
                t.startsWith("modulo") -> operarBinaria(t, "modulo") { a, b ->
                    if (b.signum() == 0) throw ArithmeticException("módulo por cero")
                    a.remainder(b, ctx)
                }
                t.startsWith("raiz") -> {
                    val n = extraerNumero(t.substringAfter("raiz(", ")"))
                    if (n.signum() < 0) throw ArithmeticException("raíz de número negativo")
                    raizCuadrada(n)
                }
                t.startsWith("log") -> {
                    val n = extraerNumero(t.substringAfter("log(", ")"))
                    if (n.signum() <= 0) throw ArithmeticException("logaritmo de número no positivo")
                    return log10(n)
                }
                t.startsWith("ln") -> {
                    val n = extraerNumero(t.substringAfter("ln(", ")"))
                    if (n.signum() <= 0) throw ArithmeticException("ln de número no positivo")
                    return ln(n)
                }
                t.startsWith("sen") -> {
                    val n = extraerNumero(t.substringAfter("sen(", ")"))
                    BigDecimal.valueOf(Math.sin(Math.toRadians(n.toDouble()))).stripTrailingZeros().toPlainString()
                }
                t.startsWith("cos") -> {
                    val n = extraerNumero(t.substringAfter("cos(", ")"))
                    BigDecimal.valueOf(Math.cos(Math.toRadians(n.toDouble()))).stripTrailingZeros().toPlainString()
                }
                t.startsWith("tan") -> {
                    val n = extraerNumero(t.substringAfter("tan(", ")"))
                    BigDecimal.valueOf(Math.tan(Math.toRadians(n.toDouble()))).stripTrailingZeros().toPlainString()
                }
                t.startsWith("redondear") -> {
                    val partes = t.substringAfter("redondear(", ")").split(",")
                    if (partes.size != 2) throw IllegalArgumentException("formato: redondear(numero, decimales)")
                    val n = extraerNumero(partes[0])
                    val d = partes[1].trim().removeSuffix(")").trim().toInt()
                    n.setScale(d, RoundingMode.HALF_UP).toPlainString()
                }
                else -> "Operación no reconocida. Usa: suma, resta, multiplicacion, division, potencia, modulo, raiz, log, ln, sen, cos, tan, redondear."
            }
        } catch (e: Exception) {
            "Error ALU: ${e.message}"
        }
    }

    private fun operarBinaria(texto: String, etiqueta: String, op: (BigDecimal, BigDecimal) -> BigDecimal): String {
        val cuerpo = texto.substringAfter(etiqueta).trim()
        val partes = Regex("(?<![\\d.])-?\\d+(\\.\\d+)?").findAll(cuerpo).map { it.value }.toList()
        if (partes.size < 2) throw IllegalArgumentException("se necesitan dos números para $etiqueta")
        val a = extraerNumero(partes[0])
        val b = extraerNumero(partes[1])
        return op(a, b).stripTrailingZeros().toPlainString()
    }

    private fun extraerNumero(s: String): BigDecimal {
        val limpio = s.trim().removePrefix("(").removeSuffix(")").trim()
        return BigDecimal(limpio)
    }

    private fun raizCuadrada(n: BigDecimal): String {
        // Newton-Raphson para raíz cuadrada con precisión BigDecimal
        if (n.signum() == 0) return "0"
        var x = n
        var y = (n.add(BigDecimal.ONE, ctx)).divide(BigDecimal.valueOf(2), ctx)
        for (i in 1..200) {
            x = y
            y = (x.add(n.divide(x, ctx), ctx)).divide(BigDecimal.valueOf(2), ctx)
            if (x.subtract(y).abs().compareTo(BigDecimal.valueOf(1).movePointLeft(45)) < 0) break
        }
        return y.stripTrailingZeros().toPlainString()
    }

    private fun log10(n: BigDecimal): String {
        return BigDecimal.valueOf(Math.log10(n.toDouble())).stripTrailingZeros().toPlainString()
    }

    private fun ln(n: BigDecimal): String {
        return BigDecimal.valueOf(Math.log(n.toDouble())).stripTrailingZeros().toPlainString()
    }

    /** Parsea un número que puede venir con paréntesis, espacios, etc. */
    private fun extraerNumeroSimple(s: String): BigDecimal {
        return BigDecimal(s.trim().removePrefix("(").removeSuffix(")").trim())
    }

    /** Permite al agente consultar qué operaciones soporta la ALU. */
    val operacionesDisponibles: List<String> = listOf(
        "suma <a> <b>",
        "resta <a> <b>",
        "multiplicacion <a> <b>",
        "division <a> <b>",
        "potencia <a> <b>",
        "modulo <a> <b>",
        "raiz(<a>)",
        "log(<a>)",
        "ln(<a>)",
        "sen(<grados>)",
        "cos(<grados>)",
        "tan(<grados>)",
        "redondear(<numero>, <decimales>)"
    )
}
