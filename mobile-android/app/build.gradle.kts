plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.android)
    alias(libs.plugins.kotlin.serialization)
    alias(libs.plugins.ksp)
}

android {
    namespace = "com.mesadaapp.mobile"
    compileSdk = 34

    defaultConfig {
        applicationId = "com.mesadaapp.mobile"
        minSdk = 26
        targetSdk = 34
        versionCode = 1
        versionName = "0.1.0"

    }

    buildTypes {
        debug {
            // Emulador → backend rodando na máquina host. Para testar contra outro endereço:
            //   gradle :app:assembleDebug -Pmesada.apiBaseUrl=https://meu-backend
            buildConfigField("String", "API_BASE_URL", urlDaApi("http://10.0.2.2:5080"))
        }
        release {
            isMinifyEnabled = false
            buildConfigField("String", "API_BASE_URL", urlDaApi("https://positive-peace-production-1c64.up.railway.app"))
        }
    }

    buildFeatures {
        compose = true
        buildConfig = true
    }

    composeOptions {
        kotlinCompilerExtensionVersion = "1.5.14"
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    kotlinOptions {
        jvmTarget = "17"
        // TopAppBar & cia. ainda são marcados como experimentais no Material3; o app usa só componentes estáveis na prática.
        freeCompilerArgs += "-opt-in=androidx.compose.material3.ExperimentalMaterial3Api"
    }

}

/** `-Pmesada.apiBaseUrl=...` ou a variável de ambiente MESADA_API_BASE_URL sobrescrevem o padrão do tipo de build. */
fun urlDaApi(padrao: String): String {
    val url = (project.findProperty("mesada.apiBaseUrl") as String?)
        ?: System.getenv("MESADA_API_BASE_URL")
        ?: padrao
    return "\"" + url.trim().trimEnd('/') + "\""
}

// Push (FCM): só liga o plugin do Google se o google-services.json do projeto Firebase estiver aqui.
// Sem ele o app compila e roda normalmente, apenas sem push (ver mobile-android/README.md).
if (file("google-services.json").exists()) {
    apply(plugin = "com.google.gms.google-services")
}

dependencies {
    implementation(project(":core-logic"))

    implementation(libs.androidx.core.ktx)
    implementation(libs.androidx.fragment.ktx)
    implementation(libs.androidx.lifecycle.runtime.ktx)
    implementation(libs.androidx.lifecycle.viewmodel.compose)
    implementation(libs.androidx.activity.compose)
    implementation(libs.androidx.navigation.compose)
    implementation(libs.androidx.biometric)
    implementation(libs.androidx.datastore.preferences)
    implementation(libs.androidx.work.runtime.ktx)

    implementation(platform(libs.firebase.bom))
    implementation(libs.firebase.messaging)

    implementation(platform(libs.compose.bom))
    implementation(libs.compose.ui)
    implementation(libs.compose.ui.graphics)
    implementation(libs.compose.ui.tooling.preview)
    implementation(libs.compose.material3)
    debugImplementation(libs.compose.ui.tooling)

    implementation(libs.retrofit.core)
    implementation(libs.retrofit.kotlinx.serialization.converter)
    implementation(libs.okhttp.core)
    implementation(libs.okhttp.logging.interceptor)
    implementation(libs.kotlinx.serialization.json)
    implementation(libs.kotlinx.coroutines.android)

    implementation(libs.room.runtime)
    implementation(libs.room.ktx)
    ksp(libs.room.compiler)

    testImplementation(libs.junit)
    androidTestImplementation(libs.androidx.test.ext.junit)
}
