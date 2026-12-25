# Recuperar los datos

Qué hacer cuando se rompe el ordenador, y cómo están hechas las copias. La primera parte es para quien usa el programa. La segunda, para quien algún día tenga que abrir una copia sin él.

## Lo que hay que tener

| Qué | Dónde | Sin ello |
|---|---|---|
| **Una copia de seguridad** (`FactuDesk 2027-03-01 1000.copia`) | En un USB o disco **fuera** del ordenador. Mejor dos USB que se turnan, con uno siempre en otro sitio | Se pierde todo lo que hubiera en el ordenador |
| **La hoja de recuperación** | En papel. Una en casa y otra en otro lugar | La copia existe, pero **no la puede abrir nadie**. Ni quien hizo el programa, ni Hacienda, ni Microsoft |
| **El instalador de tu edición real** | En el mismo USB que las copias. No está en internet ni lo tiene nadie más | Hay que [crearlo otra vez](INSTALACION.md#tus-datos-de-productor), con tus datos de productor, antes de poder recuperar nada en el ordenador nuevo |

El programa insiste en las dos primeras: el asistente inicial hace la primera copia y comprueba que la hoja existe pidiendo dos de sus grupos. Si falta alguna, Inicio lo dice en rojo hasta que se resuelve.

> **No guardes la hoja junto al USB.** Quien encuentre las dos cosas tiene tus facturas y los datos de tus clientes. Tampoco le hagas una foto con el móvil si tus fotos se suben a internet.

## Qué hacer en cada caso

### Se ha roto el ordenador, o te lo han robado

1. Instala FactuDesk en el ordenador nuevo y ábrelo.
2. En la bienvenida, pulsa **«Recuperar mis datos de una copia»**.
3. Conecta el USB y pulsa **«Buscar en un USB o carpeta»**. Aparecen las copias, la más reciente la primera, con la fecha y el número de la última factura.
4. Escribe la clave de la hoja. Da igual con guiones o sin ellos, en mayúsculas o en minúsculas. El programa avisa si hay una letra mal.
5. Instala en Windows tu certificado digital, si no lo has hecho ya, y elígelo.
6. **Comprueba qué facturas hiciste después de la copia.** El programa no deja emitir hasta que se haga: repetir un número de factura es un problema serio con Hacienda.
   - Primero pregunta a la Agencia Tributaria qué facturas tuyas tiene, y trae las que falten con sus importes. Si su PDF sigue en la carpeta Facturas, también lo recupera. Y si después de la copia se envió, se arregló o se anuló alguna de las que ya estaban, la deja igual que allí.
   - Hacienda no guarda los conceptos línea a línea, los suplidos ni la retención. Lo último te lo pregunta.
   - Después dice si falta algún número. Hacienda no guarda las facturas que rechaza, por ejemplo por un NIF equivocado, así que esa solo la tiene tu cliente. Lo mismo pasa con las hechas sin internet justo antes del desastre: te enseña la última de cada numeración y pregunta si hiciste alguna más.
     Pídele una foto a tu cliente y escríbela con el número y la fecha que pone. Si es una rectificativa, te pregunta qué factura corrige.
   - Si una que falta no aparece, puedes seguir sin ella. No estará en tus libros ni en Hacienda: habla con tu asesor.

Lo que no se recupera de ninguna parte son los **cobros, presupuestos, borradores y notas** posteriores a la copia. Hay que volver a apuntarlos. Por eso conviene la copia al cerrar.

> **Mira los borradores y los presupuestos aceptados que venían en la copia.** Puede que ya los convirtieras en factura después. Antes de emitirlos, busca si esa factura está entre las recuperadas, para no hacerla dos veces.

### «Windows no puede abrir tus datos»

Los datos siguen en el ordenador, pero Windows ya no puede abrir la clave. Pasa al reinstalar Windows, al copiar la carpeta a otro ordenador o si un administrador cambia tu contraseña. Escribe la clave de la hoja y todo vuelve a estar
como estaba, sin pasos posteriores.

### «Hay un problema con tus datos»

El archivo está dañado: un disco que falla, casi siempre. El programa **no lo toca**. Recupera la última copia con el botón que aparece; lo que hay se aparta en `copias\Datos anteriores…`, dentro de la carpeta de datos, no se borra. Si el disco está fallando, cámbialo antes.

### Has perdido la hoja, y el programa aún se abre

Configuración → Copias de seguridad → «He perdido una hoja, o la ha visto alguien: hacer una nueva». Se crea otra clave y se hace una copia nueva. **Las copias antiguas se siguen abriendo solo con la hoja antigua.** Si la has perdido del todo,
esas copias ya no sirven: por eso el programa hace una nueva en el momento.

### Has perdido la hoja y el ordenador

No hay salida para la copia. Se puede reconstruir una parte:

- Las facturas comunicadas, desde la sede de la Agencia Tributaria, con su desglose de IVA. En una instalación nueva no se incorporan solas: pregunta a tu asesor cómo dejar constancia.
- Los PDF, si los enviaste por correo, en tu buzón de enviados. O pídeselos a tus clientes.

La obligación de conservar las facturas sigue siendo tuya.

## Ensáyalo

Una copia que nunca se ha abierto es una esperanza, no una copia. En Configuración → Copias de seguridad, **«Comprobar una copia…»** la abre de verdad con tu hoja y dice si está bien, sin cambiar nada. Hazlo al empezar a usar el programa y una vez al año.

## Qué se ha probado

| Comprobación | Cómo | Resultado |
|---|---|---|
| Restaurar en **otro ordenador y con otro usuario**, traer de Hacienda lo posterior, escribir una factura en papel y seguir con el número siguiente | Prueba automática que pulsa y escribe en la ventana, con Hacienda imitada | ✓ |
| Romper el ordenador **en cualquier momento**, varias veces seguidas, y recuperar una copia de antes | Prueba automática que trabaja al azar, con rechazos y cortes de Hacienda imitada. Al terminar están todas las facturas que había, con su número, su fecha, su importe y lo que corrigen, y Hacienda tiene lo mismo | ✓ |
| Hacer, comprobar y restaurar una copia con el programa **instalado en Windows** y el cifrado de Windows real | Integración continua, en Windows de 64 bits y en ARM | ✓ |
| Corte de luz a mitad de la restauración, antes y después de cambiar la clave | Pruebas automáticas que interrumpen y vuelven a abrir | ✓ Queda lo de antes o lo de después, nunca una mezcla |
| Copia cortada, cambiada, de otra versión, de la edición de pruebas o con otra hoja | Pruebas automáticas | ✓ Se rechaza y se explica |
| Datos dañados | Prueba automática que estropea el archivo | ✓ No se cambia ni un byte |
| **Abrir una copia sin FactuDesk** | Un programa independiente en Python, con otras bibliotecas ([abajo](#abrir-una-copia-sin-el-programa)) | ✓ En cada cambio, en la integración continua |
| Consultar las facturas en la Agencia Tributaria **de verdad** | — | ✗ **Pendiente.** Hace falta un certificado real ([experimento E1](EXPERIMENTS.md)) |

---

## Cómo está hecha una copia

Un archivo `.copia` es un ZIP con cuatro entradas:

| Archivo | Contenido | ¿Cifrado? |
|---|---|---|
| `facturacion.db` | La base de datos completa: facturas, PDF, registros de la AEAT, clientes… | Sí |
| `clave.json` | La clave de la base de datos, cifrada con la de la hoja | Sí |
| `manifiesto.json` | Fecha, versión, número de facturas, últimos números y suma SHA-256 de la base | No. No lleva nombres ni NIF |
| `LEEME.txt` | Qué es esto y cómo se usa | No |

### La base de datos

SQLite cifrado con [SQLite3 Multiple Ciphers](https://utelle.github.io/SQLite3MultipleCiphers/), con su cifrado de fábrica: **ChaCha20-Poly1305** (`chacha20`), página a página y con autenticación. La clave son 256 bits al azar, que se dan
directamente, sin derivar:

```sql
PRAGMA key = 'raw:<64 cifras hexadecimales>';
```

La copia se hace con la API de copia de SQLite mientras el programa trabaja, se abre otra vez, se le pasa `integrity_check` y se cuenta lo que hay. Se escribe en el destino con otro nombre, se vuelca al disco, **se vuelve a leer desde
allí**, se compara la suma y solo entonces recibe su nombre definitivo.

### La clave

`clave.json` (los campos binarios, en base 64):

| Campo | Valor |
|---|---|
| `version` | `1` |
| `cifrado` | `AES-256-GCM` |
| `derivacion` | `PBKDF2-HMAC-SHA256` |
| `iteraciones` | `600000` |
| `sal` | 16 bytes |
| `nonce` | 12 bytes |
| `etiqueta` | 16 bytes |
| `clave_cifrada` | 32 bytes |

1. **Contraseña:** los 25 caracteres de la hoja, en mayúsculas y sin guiones ni espacios, en ASCII.
2. **Clave maestra:** `PBKDF2(HMAC-SHA256, contraseña, sal, iteraciones, 32 bytes)`.
3. **Clave de la base de datos:** `AES-256-GCM-descifrar(clave maestra, nonce, clave_cifrada, etiqueta)`, con los datos autenticados adicionales `FactuDesk clave v1` (ASCII).

La clave de la hoja son cinco grupos de cinco, con las letras de la A a la Z menos la I y la O, y las cifras del 2 al 9. El último carácter es de comprobación. Son unos 120 bits al azar: probarlas todas no es viable, ni aun con el USB en la mano.

En el ordenador hay otra copia de la misma clave, `clave.dat`, protegida por Windows (DPAPI) para el usuario que ha iniciado sesión. Por eso no hay que escribir la hoja cada día. **Ese archivo no va en las copias**, porque en otro ordenador no serviría.

### Cuántas se guardan

En cada destino, las siete últimas diarias, las cuatro semanales, las doce mensuales y **todas las anuales**. Las que haces a mano siguen la misma regla. La ley obliga a conservar las facturas durante años.

## Abrir una copia sin el programa

Por si algún día FactuDesk no funciona. Hace falta Python 3; no hace falta internet después de instalar las dos bibliotecas:

```text
python3 -m pip install apsw-sqlite3mc cryptography
python3 herramientas/abrir_copia.py "FactuDesk 2027-03-01 1000.copia" salida
```

Pide la clave de la hoja y deja en `salida` los PDF, los registros de la AEAT en XML y la base de datos **sin cifrar**, que se abre con cualquier visor de SQLite. Las tablas están explicadas en [DATABASE_DESIGN.md](DATABASE_DESIGN.md). Al terminar, borra la carpeta: no va cifrada.

Conviene guardar junto a la hoja una copia de `herramientas/abrir_copia.py`, o la dirección de este repositorio.
