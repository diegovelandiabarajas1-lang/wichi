import java.util.Properties
import org.jetbrains.kotlin.gradle.tasks.KotlinCompile

plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.plugin.compose")
}

// Wichi 0.5.80 - Modo Local con Wichinion embebido (sin Cowork/Render)
// La app trae el motor Wichinion corriendo localmente en el celular.
// No necesita servidor externo ni PC prendido.
android {
    namespace = "com.diegovelandia.opencodemovil"
    compileSdk = 37

    defaultConfig {
        applicationId = "com.diegovelandia.opencodemovil"
        minSdk = 26
        targetSdk = 36
        versionCode = 83
        versionName = "0.5.83"
        // La librería de voz trae código nativo: sin x86 de 32 bits, que ningún teléfono con Android 8+ usa en la práctica.
        ndk { abiFilters += listOf("arm64-v8a", "armeabi-v7a", "x86_64") }
    }

    buildTypes {
        release {
            isMinifyEnabled = false
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    buildFeatures {
        compose = true
        buildConfig = true
    }
}

dependencies {
    implementation(platform("androidx.compose:compose-bom:2026.09.00"))
    implementation("androidx.compose.ui:ui")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.ui:ui-tooling-preview")
    implementation("androidx.core:core-ktx:1.19.1")
    implementation("androidx.activity:activity-compose:1.13.0")
    implementation("androidx.lifecycle:lifecycle-viewmodel-compose:2.11.0")
    implementation("androidx.lifecycle:lifecycle-runtime-compose:2.11.0")
    implementation("org.jetbrains.kotlinx:kotlinx-coroutines-android:1.11.0")
    implementation("com.google.android.gms:play-services-code-scanner:16.1.0")
    implementation("com.google.zxing:core:3.5.3")
    // Voz en el propio celular (huella y transcripción). Archivo oficial de k2-fsa/sherpa-onnx.
    implementation(files("libs/sherpa-onnx-static-link-onnxruntime-2.0.4.aar"))
    implementation("androidx.security:security-crypto:1.1.0")
}

