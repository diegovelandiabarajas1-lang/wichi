import java.util.Properties
import org.jetbrains.kotlin.gradle.tasks.KotlinCompile

plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.plugin.compose")
}

// Servidor Cowork por defecto (opcional): se lee de local.properties, que no se sube a git.
//   cowork.url=https://opencode-movil.onrender.com
//   cowork.password=...   (solo si quieres un APK que conecte sin pedir nada)
val localProps = Properties().apply {
    rootProject.file("local.properties").takeIf { it.exists() }?.inputStream()?.use { load(it) }
}

android {
    namespace = "com.diegovelandia.opencodemovil"
    compileSdk = 37

    defaultConfig {
        applicationId = "com.diegovelandia.opencodemovil"
        minSdk = 26
        targetSdk = 36
        versionCode = 74
        versionName = "0.5.74"
    }

    buildTypes {
        release {
            isMinifyEnabled = false
        }
    }

    defaultConfig {
        // -Pcowork.url=... -Pcowork.password=... (lÃ­nea de comandos) manda sobre local.properties
        val coworkUrl = (project.findProperty("cowork.url") as String?) ?: localProps.getProperty("cowork.url", "")
        val coworkPassword = (project.findProperty("cowork.password") as String?) ?: localProps.getProperty("cowork.password", "")
        buildConfigField("String", "COWORK_URL", "\"$coworkUrl\"")
        buildConfigField("String", "COWORK_PASSWORD", "\"$coworkPassword\"")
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
    implementation("androidx.security:security-crypto:1.1.0")
}

