plugins {
    alias(libs.plugins.kotlin.jvm)
    alias(libs.plugins.android.lint) // Avisa si se usa algo de Java que no existe en Android 9
}

// Sin ninguna dependencia: son las reglas, y no saben que existe Android, ni la red, ni los archivos
kotlin {
    jvmToolchain(21)
    compilerOptions { allWarningsAsErrors = true }
}

dependencies {
    testImplementation(libs.junit)
}
