import java.util.Properties

plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
}

/** La firma de la app está fuera del repositorio, que es público. Sin ella se compila igual, pero la versión final sale sin firmar. */
val firma = Properties().apply { providers.environmentVariable("FACTUDESK_FIRMA").orNull?.let { file(it).inputStream().use(::load) } }

android {
    namespace = "app.factudesk.movil"
    compileSdk { version = release(37) { minorApiLevel = 2 } }

    defaultConfig {
        applicationId = "app.factudesk.movil"
        minSdk = 28 // Android 9: cubre los Samsung desde el Galaxy S8
        targetSdk = 37
        versionCode = 2
        versionName = "0.9.1"
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
        // La app solo está en español
        androidResources { localeFilters += "es" }
    }

    signingConfigs {
        if (!firma.isEmpty) create("propia") {
            storeFile = file(firma.getProperty("almacen"))
            storePassword = firma.getProperty("clave")
            keyAlias = firma.getProperty("alias")
            keyPassword = firma.getProperty("clave")
            enableV3Signing = true // Permite cambiar de clave más adelante sin tener que desinstalar la app
        }
    }

    buildTypes {
        debug { applicationIdSuffix = ".pruebas" }
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
            signingConfig = signingConfigs.findByName("propia")
        }
    }

    // La versión final solo habla con HTTPS y con internet. «-Pensayo» le presta los permisos de la de desarrollo, para probarla con un servidor en el mismo ordenador
    if (providers.gradleProperty("ensayo").isPresent) sourceSets.getByName("release") {
        res.directories += "src/debug/res"
        manifest.srcFile("src/debug/AndroidManifest.xml")
    }

    bundle { language { enableSplit = false } }

    buildFeatures {
        compose = true
        buildConfig = true
    }

    packaging { resources { excludes += setOf("META-INF/{AL2.0,LGPL2.1}", "META-INF/*.version", "kotlin/**", "DebugProbesKt.bin") } }

    lint {
        warningsAsErrors = true
        checkDependencies = true
        abortOnError = true
    }

    testOptions {
        unitTests {
            isIncludeAndroidResources = true
        }
        animationsDisabled = true
    }
}

kotlin {
    jvmToolchain(21)
    compilerOptions { allWarningsAsErrors = true }
}

dependencies {
    implementation(project(":datos"))
    implementation(platform(libs.compose.bom))
    implementation(libs.compose.ui)
    implementation(libs.compose.material3)
    implementation(libs.activity.compose)
    implementation(libs.navigation.compose)
    implementation(libs.lifecycle.compose)
    implementation(libs.lifecycle.process)
    implementation(libs.work)
    implementation(libs.biometric)
    implementation(libs.camera.camera2)
    implementation(libs.camera.lifecycle)
    implementation(libs.camera.compose)
    implementation(libs.core.ktx)
    implementation(libs.core.splashscreen)
    implementation(libs.coroutines.android)
    implementation(libs.serialization.json)
    implementation(libs.zxing)

    testImplementation(testFixtures(project(":datos")))
    testImplementation(platform(libs.compose.bom))
    testImplementation(libs.junit)
    testImplementation(libs.robolectric)
    testImplementation(libs.compose.test.junit4)
    testImplementation(libs.coroutines.test)
    testImplementation(libs.androidx.junit)
    testImplementation(libs.espresso.core)

    androidTestImplementation(libs.androidx.junit)
    androidTestImplementation(libs.androidx.runner)

    debugImplementation(libs.compose.test.manifest)
}

tasks.withType<Test>().configureEach {
    // En algunas redes Maven Central limita las descargas; ESPEJO_MAVEN permite usar otro
    providers.environmentVariable("ESPEJO_MAVEN").orNull?.let { systemProperty("robolectric.dependency.repo.url", it) }
    systemProperty("capturas", layout.buildDirectory.dir("capturas").get().asFile.path)
    systemProperty("movil", rootProject.file("..").path)
    inputs.dir(rootProject.file("../servidor/src")).withPropertyName("servidor").withPathSensitivity(PathSensitivity.RELATIVE)
    maxHeapSize = "2g"
    maxParallelForks = 2
}
