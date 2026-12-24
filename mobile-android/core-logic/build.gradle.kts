// Módulo Kotlin puro — sem dependência do Android SDK. Concentra a lógica
// que dá para (e vale a pena) testar fora de um emulador: fila de
// sincronização offline, resolução de conflito e o contrato JSON com o
// backend (docs/adendo-mobile.md#fluxo-offline-first-e-sincronização).
plugins {
    alias(libs.plugins.kotlin.jvm)
    alias(libs.plugins.kotlin.serialization)
}

kotlin {
    jvmToolchain(17)
}

dependencies {
    api(libs.kotlinx.serialization.json)
    api(libs.kotlinx.coroutines.core)

    testImplementation(kotlin("test"))
    testImplementation(libs.kotlinx.coroutines.core)
}

tasks.test {
    useJUnitPlatform()
}
