package com.diegovelandia.opencodemovil

/** Proveedores que el motor del celular sabe usar (API compatible con /chat/completions), con la guía para conseguir la clave. */
data class ProveedorClave(
    val id: String,
    val nombre: String,
    val prefijo: String,
    val url: String,
    val api: String,
    val pasos: List<String>,
    val modelos: List<Pair<String, String>>,
) {
    /** null si la clave tiene la forma esperada; si no, qué revisar. No comprueba que el proveedor la acepte. */
    fun validar(clave: String): String? {
        val k = clave.trim()
        if (k.length < 12 || k.any { it.isWhitespace() }) return "Esa clave parece incompleta. Cópiala entera, sin espacios."
        return if (k.startsWith(prefijo)) null else "Las claves de $nombre empiezan por «$prefijo»."
    }

    companion object {
        val TODOS = listOf(
            ProveedorClave(
                "nvidia", "NVIDIA", "nvapi-", "https://build.nvidia.com/settings/api-keys", "https://integrate.api.nvidia.com/v1/chat/completions",
                listOf("Entra o crea tu cuenta (es gratis).", "Pulsa «Generate API Key».", "Copia la clave que empieza por «nvapi-» y pégala aquí."),
                listOf(
                    "nvidia/nemotron-3.5-lightning-30b-a3b" to "Nemotron 3.5 Lightning 30B",
                    "nvidia/nemotron-3-ultra-550b-a55b" to "Nemotron 3 Ultra 550B",
                    "z-ai/glm-5.3-flash" to "GLM 5.3 Flash",
                    "qwen/qwen4-35b-a3b" to "Qwen4 35B",
                ),
            ),
            ProveedorClave(
                "openai", "OpenAI", "sk-", "https://platform.openai.com/api-keys", "https://api.openai.com/v1/chat/completions",
                listOf("Entra en tu cuenta de OpenAI.", "Pulsa «Create new secret key». El uso se cobra aparte de ChatGPT.", "Copia la clave que empieza por «sk-» y pégala aquí."),
                listOf("gpt-4o-mini" to "GPT-4o Mini", "gpt-4o" to "GPT-4o"),
            ),
            ProveedorClave(
                "anthropic", "Anthropic (Claude)", "sk-ant-", "https://console.anthropic.com/settings/keys", "https://api.anthropic.com/v1/chat/completions",
                listOf("Entra en la consola de Anthropic.", "Pulsa «Create Key». El uso se cobra por separado.", "Copia la clave que empieza por «sk-ant-» y pégala aquí."),
                listOf("claude-sonnet-5-6" to "Claude Sonnet 5.6", "claude-haiku-5-5" to "Claude Haiku 5.5"),
            ),
        )
        fun por(id: String?) = TODOS.firstOrNull { it.id == id } ?: TODOS[0]
    }
}