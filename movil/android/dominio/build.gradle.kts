plugins {
    alias(libs.plugins.kotlin.jvm)
}

// Sin ninguna dependencia: son las reglas, y no saben que existe Android, ni la red, ni los archivos
kotlin {
    jvmToolchain(21)
    compilerOptions { allWarningsAsErrors = true }
}

dependencies {
    testImplementation(libs.junit)
}
