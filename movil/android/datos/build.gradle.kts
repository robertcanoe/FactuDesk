plugins {
    alias(libs.plugins.kotlin.jvm)
    alias(libs.plugins.android.lint) // Avisa si se usa algo de Java que no existe en Android 9
    alias(libs.plugins.kotlin.serialization)
    `java-test-fixtures` // El servidor de verdad para las pruebas, que también usa la app
}

// Tampoco usa Android: así se prueba entero en un ordenador, y contra el servidor de verdad
kotlin {
    jvmToolchain(21)
    compilerOptions { allWarningsAsErrors = true }
}

dependencies {
    api(project(":dominio"))
    api(libs.coroutines.core)
    implementation(libs.serialization.json)
    implementation(libs.okhttp)
    testFixturesImplementation(libs.serialization.json)
    testImplementation(libs.junit)
    testImplementation(libs.coroutines.test)
}

tasks.test {
    // Lo comparten con el Enlace y con el servidor
    inputs.dir("../../contrato").withPropertyName("contrato").withPathSensitivity(PathSensitivity.RELATIVE)
    inputs.dir("../../servidor/src").withPropertyName("servidor").withPathSensitivity(PathSensitivity.RELATIVE)
    inputs.property("semillas", providers.environmentVariable("SEMILLAS").orElse("6"))
    systemProperty("movil", file("../..").path)
}
