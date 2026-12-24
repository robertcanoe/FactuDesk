pluginManagement {
    repositories {
        google()
        mavenCentral()
        gradlePluginPortal()
    }
}
dependencyResolutionManagement {
    repositoriesMode = RepositoriesMode.FAIL_ON_PROJECT_REPOS
    repositories {
        google()
        mavenCentral()
    }
}

rootProject.name = "FactuDeskMovil"

// El orden es la regla: el dominio no conoce a nadie, los datos conocen el dominio y la app conoce a los dos
include(":dominio", ":datos", ":app")
