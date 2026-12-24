package app.factudesk.movil

import android.content.Context
import android.content.res.Configuration
import android.os.Build
import android.os.Bundle
import android.view.WindowManager
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.core.splashscreen.SplashScreen.Companion.installSplashScreen
import androidx.fragment.app.FragmentActivity
import app.factudesk.movil.ui.Raiz
import java.util.Locale

class MainActivity : FragmentActivity() {
    /** Toda la app en español, también lo que pone Android: el calendario, por ejemplo. */
    override fun attachBaseContext(nuevo: Context) = super.attachBaseContext(nuevo.createConfigurationContext(Configuration(nuevo.resources.configuration).apply { setLocale(Locale.forLanguageTag("es-ES")) }))

    override fun onCreate(savedInstanceState: Bundle?) {
        installSplashScreen()
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        // Que las cifras no se queden a la vista en la lista de apps recientes
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) setRecentsScreenshotEnabled(false) else window.setFlags(WindowManager.LayoutParams.FLAG_SECURE, WindowManager.LayoutParams.FLAG_SECURE)
        setContent { Raiz((application as FactuDeskApp).contenedor) }
    }
}
