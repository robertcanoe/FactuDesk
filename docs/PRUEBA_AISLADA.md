# Probar FactuDesk en un entorno aislado

Una prueba personal de la **edición de pruebas**, con datos inventados y **sin certificado electrónico**. Al terminar se borra todo.

**Mientras dure la prueba:**

- **No elijas ningún certificado**, ni metas el DNI electrónico en el lector. Sin certificado, el programa no se conecta con Hacienda: no puede comunicar facturas ni preguntar por un NIF.
- **No conectes tu correo** ni escribas datos tuyos o de clientes de verdad. Usa los de esta guía.
- **Nada de lo que salga vale.** No entregues a nadie una factura de aquí, aunque lleve código QR.

## 1. Comprueba el instalador

En tu Windows de siempre, **sin abrirlo todavía**:

1. Crea la carpeta `C:\FactuDeskPrueba` y pon en ella los archivos de la entrega: `FactuDeskPruebas-win-Setup.exe`, `LEEME.txt`, [`prueba-aislada.wsb`](../herramientas/prueba-aislada.wsb) y esta guía en PDF, para tenerla a mano sin internet. Si al descargarlo el navegador avisa de que no lo conoce, elige conservarlo: abrirlo es otra cosa, y viene después de comprobar la suma.
2. En el menú Inicio abre **Terminal** (o PowerShell) y escribe:

<!-- suma -->
```powershell
cd C:\FactuDeskPrueba
Get-FileHash .\FactuDeskPruebas-win-Setup.exe | Format-List
Get-AuthenticodeSignature .\FactuDeskPruebas-win-Setup.exe | Format-List Status
```

- La **suma** (`Hash`) tiene que ser la que te dieron con la entrega, que es la de `LEEME.txt`. Las mayúsculas dan igual. **Si no coincide, no lo abras.**
- La **firma** dirá `NotSigned`: el instalador no lleva una firma digital comprada. Es lo esperado, y por eso avisará Windows.

Si quieres, clic derecho en el instalador → «Examinar con Microsoft Defender».

## 2. Prepara el entorno

Mira tu edición de Windows en *Configuración → Sistema → Información*.

| Tu Windows 11 | Dónde probar | Qué separa |
|---|---|---|
| **Pro**, Enterprise o Education | [Espacio aislado de Windows](#espacio-aislado-de-windows) | Todo. Es un Windows recién puesto, sin red, que se borra entero al cerrarlo |
| **Home** | [Una cuenta de Windows aparte](#una-cuenta-de-windows-aparte) | Los archivos y los certificados: desde ella no se ven los de tu cuenta. La red la quitas tú |
| Cualquiera, si ya usas máquinas virtuales | Una nueva, con Windows 11 y sin tarjeta de red | Todo, igual que el primero |

### Espacio aislado de Windows

1. En el menú Inicio busca «Activar o desactivar las características de Windows», marca **Espacio aislado de Windows**, acepta y reinicia. Si no sale o está en gris, el equipo no llega o tiene la virtualización apagada en la BIOS: usa una cuenta aparte.
2. Doble clic en `C:\FactuDeskPrueba\prueba-aislada.wsb`. Se abre otro Windows dentro de una ventana, con la carpeta `FactuDeskPrueba` en su escritorio, de solo lectura.

**No cierres esa ventana hasta acabar:** se pierde todo lo que haya dentro. No tiene internet, ni portapapeles compartido, ni impresora, y tu certificado no está.

### Una cuenta de Windows aparte

1. *Configuración → Cuentas → Otros usuarios → Agregar cuenta → No tengo la información de inicio de sesión de esta persona → Agregar un usuario sin cuenta Microsoft.* Llámala `prueba`. Déjala como usuario estándar: FactuDesk no necesita permisos de administrador.
2. Cierra tu sesión, entra en `prueba` y **quita la red**: modo avión, o el cable.
3. El instalador está en `C:\FactuDeskPrueba`, que se ve desde las dos cuentas.

## 3. Instálalo

Dentro del entorno, doble clic en el instalador. Es normal que Windows avise de que no lo conoce: «Más información» → «Ejecutar de todas formas». Sin red puede decir, en vez de eso, que SmartScreen no está disponible: «Ejecutar». Si no deja de ninguna manera, apúntalo:
es justo lo que hay que saber antes de usarlo de verdad ([por qué](INSTALACION.md#instalar)). No tiene que pedirte la contraseña de un administrador.

Al abrirse, arriba tiene que poner **«Edición de pruebas: nada de lo que hagas aquí tiene validez»**. Si no lo pone, cierra el programa: no es la edición de pruebas.

## 4. El asistente

Pulsa «Empezar de cero» y rellena con esto. En toda la guía, `AAAA` es el año en que estés.

| Pantalla | Qué poner | Qué tiene que salir |
|---|---|---|
| Tus datos | Nombre y apellidos `Ana Ejemplo Ficticio` · NIF `89890001K` · Dirección `Calle Inventada, 1` · Código postal `14001` · Localidad `Córdoba` · Correo `ana@ejemplo.example` · IBAN `ES91 2100 0418 4502 0005 1332` | A la derecha, tu factura con esos datos |
| Cómo tributas | ¿A qué te dedicas? `programador`, y elígelo de la lista · «Sí: soy profesional (diseño, asesoría, formación, arte…)» · ¿En qué año empezaste? `2015` | «15 %» |
| Numeración | «No, esta será la primera» | «Tu próxima factura será la F-AAAA-0001» |
| Hacienda | **Nada:** «Siguiente» | «No hay ningún certificado digital» |
| Copias de seguridad | «Elegir el USB o la carpeta»: crea la carpeta `copias` en el escritorio y elígela. Después «No tengo impresora», guarda el PDF en el escritorio, ábrelo y escribe los dos grupos de letras que te pide el programa. «Comprobar» | «Hoja guardada y comprobada» |

**Apunta la clave de esa hoja en un papel:** la necesitas en el paso 6. Al acabar, «Crear mi primera factura».

## 5. Úsalo

Marca lo que vaya bien. Lo que no, apúntalo: qué esperabas y qué ha salido.

- [ ] **Factura a una empresa.** «Cliente nuevo» → «Empresa o autónomo»: `Estudio Norte SL`, NIF `B12345674`, `C/ Ficticia, 2`, `14001`, `Córdoba`, y marca «Este cliente me retiene IRPF». Concepto `Diseño web`, cantidad `2`, precio `100`. Tiene que salir: base **200,00 €**, IVA **42,00 €**, retención **−30,00 €**, a pagar **212,00 €**
- [ ] «Vista previa y emitir» → «Emitir factura». Recibe el número **F-AAAA-0001**, y el PDF lleva cruzado «DOCUMENTO DE PRUEBA SIN VALIDEZ». El código QR lleva a la web de pruebas de Hacienda; como no se ha enviado nada, allí no constará
- [ ] Abajo a la izquierda pone **«1 por comunicar»**. Es correcto: sin certificado no se envía
- [ ] El PDF está en la carpeta `Facturas de prueba` de tu usuario. Para llegar, escribe `%USERPROFILE%` en la barra de direcciones del Explorador de archivos
- [ ] **Factura a un particular.** Inicio → «Nueva factura» → «Cliente nuevo» → «Particular»: `Marta Gil Pérez`, NIF `12345678Z`, `C/ Ficticia, 3`, `14001`, `Córdoba`. Concepto `Silla`; en los tres puntos de la línea, «Escribir el precio con IVA…», `121`. Tiene que salir: base **100,00 €**, IVA **21,00 €**, total **121,00 €**, sin retención. Emítela: **F-AAAA-0002**
- [ ] **Cobro a medias.** Facturas → abre la F-AAAA-0001 → «Registrar cobro» → `100`. Quedan pendientes **112,00 €**
- [ ] **Corregir.** Abre la F-AAAA-0002 → tres puntos → «Corregir…» → «El cliente devuelve algo, le hago un descuento o se cancela». Explica por qué, continúa y emítela: es la **R-AAAA-0001**, de **−121,00 €**, y ya no se debe nada de la F-AAAA-0002
- [ ] **Una factura emitida no se puede cambiar ni borrar.** Búscalo: no hay manera
- [ ] **Presupuesto.** Presupuestos → «Hacer el primero», para Estudio Norte SL: concepto `Rediseño`, precio `300`. «Vista previa y entregar» → «Entregar presupuesto» → «Aceptado» → «Hacer factura»: está todo copiado. Emítela: **F-AAAA-0003**, a pagar **318,00 €**
- [ ] **Equivócate a propósito.** Inicio → «Nueva factura» → «Cliente nuevo», con el NIF `12345678A`: lo señala al escribirlo. Cancela y elige a Estudio Norte SL. Pon un concepto sin precio y, en «Otro día», `31/2`. «Vista previa y emitir» no te deja, y dice por qué con palabras normales. Arregla el día: ahora señala que falta el precio, y tampoco deja emitir
- [ ] **Informes → IVA.** Base **500,00 €** e IVA **105,00 €**: las tres facturas menos la corregida. «Exportar a Excel» guarda el archivo
- [ ] **Cierra el programa y ábrelo.** Todo sigue ahí, y en la carpeta `copias` hay un archivo `.copia`

## 6. Las copias

- [ ] **¿Se abre?** Configuración → Copias de seguridad → «Comprobar una copia…». Elige una y escribe la clave del papel: «Esta copia está entera y se abre con tu hoja»
- [ ] **El desastre.** Cierra el programa. En el Explorador de archivos ve a `%LOCALAPPDATA%` y borra la carpeta `FactuDeskPruebasDatos`. Abre el programa: es como un ordenador nuevo. «Recuperar mis datos de una copia» → «Buscar en un USB o carpeta» → tu carpeta `copias` → la clave → «Recuperar mis datos». **Vuelve todo**

Después de recuperar, el programa **no deja emitir** hasta preguntar a Hacienda qué facturas faltan, y para eso hace falta el certificado. Es a propósito, para no repetir ningún número. Aquí acaba la prueba sin certificado.

## 7. Quítalo y bórralo todo

**En el Espacio aislado**, cierra su ventana y acepta: no queda nada. Borra `C:\FactuDeskPrueba`, y ya está. Si además quieres ver cómo se desinstala, haz antes estos pasos.

**En una cuenta aparte**, son tres pasos:

1. *Configuración → Aplicaciones → Aplicaciones instaladas → FactuDesk (pruebas) → Desinstalar.* Quita el programa y sus accesos directos. **Los datos se quedan, a propósito:** con facturas de verdad, desinstalar no puede borrarlas.
2. Borra los datos. En Terminal o PowerShell:

<!-- borrar -->
```powershell
foreach ($carpeta in "$env:LOCALAPPDATA\FactuDeskPruebasDatos",
                     "$env:LOCALAPPDATA\FactuDeskPruebas",
                     "$env:LOCALAPPDATA\velopack",
                     "$env:USERPROFILE\Facturas de prueba") {
    if (Test-Path $carpeta) { Remove-Item -Recurse -Force $carpeta }
}
```

3. Borra lo que guardaste tú: la carpeta `copias`, el PDF de las hojas y lo que exportaras. Vacía la papelera.

Para comprobarlo, esto no tiene que devolver nada. Si sale algo de la carpeta `Recent`, es la lista de archivos recientes de Windows, no del programa: bórralo también.

<!-- comprobar -->
```powershell
Get-ChildItem $env:USERPROFILE -Recurse -Force -ErrorAction SilentlyContinue |
    Where-Object FullName -match 'FactuDesk|Facturas de prueba'
```

Por último, sal de la cuenta y quítala desde la tuya: *Configuración → Cuentas → Otros usuarios → prueba → Quitar → Eliminar cuenta y datos.* Borra también `C:\FactuDeskPrueba`.

| Qué | Dónde | Quién lo quita |
|---|---|---|
| El programa | `%LOCALAPPDATA%\FactuDeskPruebas` | El desinstalador |
| Accesos directos, y su entrada en Aplicaciones instaladas | Escritorio, menú Inicio y tu parte del registro de Windows | El desinstalador |
| Base de datos cifrada, su clave, copias locales y registro de errores | `%LOCALAPPDATA%\FactuDeskPruebasDatos` | Tú, en el paso 2 |
| Los PDF | `%USERPROFILE%\Facturas de prueba` | Tú, en el paso 2 |
| El registro técnico del instalador, sin datos de facturación | `%LOCALAPPDATA%\velopack` | Tú, en el paso 2 |
| Copias, hojas y archivos exportados | Donde los guardaras. En un USB, los `.copia` y `factudesk-destino.txt` | Tú, en el paso 3 |

El programa no escribe nada más. Windows y .NET sí apuntan por su cuenta, como con cualquier programa, cuáles se abren y qué bibliotecas usan. Ahí no hay datos tuyos ni de tus facturas.

## 8. Apunta el resultado

- Edición y versión de Windows, y si dejó instalar.
- Qué pasos no salieron, con el texto del mensaje.
- Qué no se entendía a la primera, aunque funcionara.
- Si algo falló de verdad: Configuración → Ayuda y versión → «Guardar un informe de errores…». No lleva nombres, NIF, importes ni facturas.

## Qué no se prueba aquí

La comunicación con la Agencia Tributaria, el certificado, tu impresora, el tamaño del QR en papel y tu cuenta de correo. Van después, y en orden: [lo que falta antes de una factura real](INSTALACION.md#antes-de-la-primera-factura-real).
