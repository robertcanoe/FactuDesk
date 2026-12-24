package app.factudesk.movil.ui.tema

import androidx.activity.compose.LocalActivity
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.Immutable
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalView
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.view.WindowCompat
import app.factudesk.movil.sesion.Aspecto

@Immutable
data class Par(val texto: Color, val fondo: Color)

/** Los colores del escritorio, y los mismos papeles para el tema oscuro. Todos los textos pasan de 4,5:1 sobre su fondo. */
@Immutable
data class Paleta(
    val fondo: Color,
    val papel: Color,
    val linea: Color,
    val tinta: Color,
    val suave: Color,
    val acento: Color,
    val sobreAcento: Color,
    val bien: Par,
    val ojo: Par,
    val mal: Par,
    val neutro: Par,
    val dato: Par,

    /** Las barras de los gráficos: este año y, detrás, el anterior. */
    val barra: Color,
    val barraAnterior: Color,
)

private val CLARA = Paleta(
    fondo = Color(0xFFF5F7F9), papel = Color(0xFFFFFFFF), linea = Color(0xFFE1E6EB), tinta = Color(0xFF1B2430), suave = Color(0xFF55606E), acento = Color(0xFF1F5FA6), sobreAcento = Color(0xFFFFFFFF),
    bien = Par(Color(0xFF1C6E40), Color(0xFFE6F4EC)), ojo = Par(Color(0xFF7A4F00), Color(0xFFFFF3D6)), mal = Par(Color(0xFFA4231B), Color(0xFFFCEBE9)), neutro = Par(Color(0xFF4B5563), Color(0xFFECEFF3)),
    dato = Par(Color(0xFF184B84), Color(0xFFE7F0FA)), barra = Color(0xFF1F5FA6), barraAnterior = Color(0xFF87919D),
)

private val OSCURA = Paleta(
    fondo = Color(0xFF11161C), papel = Color(0xFF1A2129), linea = Color(0xFF2C3641), tinta = Color(0xFFE6EBF0), suave = Color(0xFFA3AFBC), acento = Color(0xFF8FBDEE), sobreAcento = Color(0xFF0B2A4A),
    bien = Par(Color(0xFF86D6A9), Color(0xFF16321F)), ojo = Par(Color(0xFFF2C66D), Color(0xFF3A2C0A)), mal = Par(Color(0xFFF7ADA5), Color(0xFF45191A)), neutro = Par(Color(0xFFB5C0CC), Color(0xFF28313B)),
    dato = Par(Color(0xFFB4D3F5), Color(0xFF1B3450)), barra = Color(0xFF4F93D8), barraAnterior = Color(0xFF6B7785),
)

private val LocalPaleta = staticCompositionLocalOf { CLARA }

object Tema {
    val colores: Paleta
        @Composable get() = LocalPaleta.current

    /** Las cifras, todas del mismo ancho: así se comparan de un vistazo en una lista. */
    val cifra = TextStyle(fontFeatureSettings = "tnum")
}

private val LETRAS = Typography().run {
    copy(
        displaySmall = displaySmall.copy(fontSize = 34.sp, lineHeight = 40.sp, fontWeight = FontWeight.SemiBold, fontFeatureSettings = "tnum"),
        headlineSmall = headlineSmall.copy(fontSize = 22.sp, lineHeight = 28.sp, fontWeight = FontWeight.SemiBold, fontFeatureSettings = "tnum"),
        titleLarge = titleLarge.copy(fontSize = 20.sp, fontWeight = FontWeight.SemiBold),
        titleMedium = titleMedium.copy(fontWeight = FontWeight.SemiBold),
        titleSmall = titleSmall.copy(fontWeight = FontWeight.SemiBold),
        bodyLarge = bodyLarge.copy(letterSpacing = 0.sp),
        bodyMedium = bodyMedium.copy(letterSpacing = 0.sp),
        labelLarge = labelLarge.copy(fontSize = 15.sp, fontWeight = FontWeight.SemiBold),
    )
}

@Composable
fun TemaFactuDesk(aspecto: Aspecto = Aspecto.TELEFONO, contenido: @Composable () -> Unit) {
    val oscuro = when (aspecto) {
        Aspecto.TELEFONO -> isSystemInDarkTheme()
        Aspecto.CLARO -> false
        Aspecto.OSCURO -> true
    }
    val p = if (oscuro) OSCURA else CLARA
    val ventana = LocalActivity.current?.window
    val vista = LocalView.current
    // La hora y la batería tienen que leerse también si aquí se ha elegido otro aspecto que en el teléfono
    if (ventana != null) SideEffect {
        WindowCompat.getInsetsController(ventana, vista).run {
            isAppearanceLightStatusBars = !oscuro
            isAppearanceLightNavigationBars = !oscuro
        }
    }
    val base = if (oscuro) darkColorScheme() else lightColorScheme()
    val esquema = base.copy(
        primary = p.acento, onPrimary = p.sobreAcento, primaryContainer = p.dato.fondo, onPrimaryContainer = p.dato.texto, secondary = p.acento, onSecondary = p.sobreAcento, secondaryContainer = p.dato.fondo,
        onSecondaryContainer = p.dato.texto, tertiary = p.acento, onTertiary = p.sobreAcento, tertiaryContainer = p.dato.fondo, onTertiaryContainer = p.dato.texto, background = p.fondo, onBackground = p.tinta,
        surface = p.papel, onSurface = p.tinta, surfaceVariant = p.neutro.fondo, onSurfaceVariant = p.suave, surfaceContainerLowest = p.papel, surfaceContainerLow = p.papel, surfaceContainer = p.papel,
        surfaceContainerHigh = p.papel, surfaceContainerHighest = p.neutro.fondo, surfaceBright = p.papel, surfaceDim = p.fondo, surfaceTint = p.papel, outline = p.suave, outlineVariant = p.linea,
        error = p.mal.texto, onError = p.papel, errorContainer = p.mal.fondo, onErrorContainer = p.mal.texto, inverseSurface = p.tinta, inverseOnSurface = p.papel, inversePrimary = if (oscuro) CLARA.acento else OSCURA.acento,
    )
    CompositionLocalProvider(LocalPaleta provides p) {
        MaterialTheme(colorScheme = esquema, typography = LETRAS, shapes = Shapes(small = RoundedCornerShape(8.dp), medium = RoundedCornerShape(12.dp), large = RoundedCornerShape(16.dp)), content = contenido)
    }
}
