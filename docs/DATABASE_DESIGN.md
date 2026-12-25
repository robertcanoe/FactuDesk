# Diseño de la base de datos

Base de datos local **SQLite**, un único archivo cifrado por contribuyente. El porqué de SQLite y del cifrado está en
[ARCHITECTURE.md](ARCHITECTURE.md#4-stack-tecnológico).

El SQL de las secciones 4 a 7 **es la migración inicial** (`001_inicial.sql`). Se ha extraído de aquí y ejecutado con SQLite 3.55.0,
junto con las pruebas de [§9](#9-comprobaciones-realizadas). El programa usa una copia exacta, y una prueba comprueba que coinciden. El de [§10](#10-ampliación-prevista-para-el-móvil) es de una
etapa futura: **no se crea en la versión 1**.

## 1. Principios

1. **La base de datos se defiende sola.** Las reglas que no pueden romperse (no borrar, no modificar lo emitido, numeración
   correlativa, cadena de registros) están en restricciones y disparadores, no solo en el programa. Un error de programación no debe
   poder corromper la facturación.
2. **Lo emitido se congela.** La factura guarda su propia copia de los datos del cliente y apunta a una versión fija
   de los datos del emisor. Cambiar la ficha del cliente o tu dirección no altera facturas antiguas.
3. **El dinero son números enteros.** SQLite no tiene decimales exactos y los de coma flotante pierden céntimos.
4. **Nada se destruye.** Las facturas y los registros no tienen borrado. Un borrador se descarta; un cobro se anula.
5. **Los estados derivados no se guardan.** «Vencida» o «parcialmente cobrada» se calculan. Si se guardaran, acabarían mintiendo.
6. **Un archivo, un contribuyente.** Si en el futuro se gestionan varios, cada uno tendrá su archivo. Coincide con la norma, que exige
   tratarlos como sistemas independientes, y evita filtrar cada consulta.

## 2. Convenciones

| Aspecto | Regla | Ejemplo |
|---|---|---|
| Importes | Céntimos, sufijo `_c` | `12100` = 121,00 € |
| Precio unitario y cantidad | Diezmilésimas, sufijo `_e4` | `125000` = 12,5 |
| Porcentajes | Puntos básicos, sufijo `_bp` | `2100` = 21 %, `520` = 5,2 % |
| Fecha | Texto `AAAA-MM-DD` | `2027-01-15` |
| Fecha y hora | ISO 8601 con huso | `2027-01-15T10:20:30+01:00` |
| Sí / no | Entero 0 o 1 | |
| Nombres | Español, singular, sin tildes ni ñ | `factura_linea` |
| Identificador `uid` | UUID que crea quien da de alta la ficha, la factura, el presupuesto o el cobro. No cambia nunca | `0198c3a2-…` |
| Tablas | `STRICT`, para que SQLite rechace tipos incorrectos | |

Ajustes al abrir cada conexión:

```text
PRAGMA foreign_keys = ON;        -- SQLite los trae desactivados
PRAGMA journal_mode = WAL;       -- lecturas y escrituras simultáneas; resiste cierres bruscos
PRAGMA synchronous = FULL;       -- cada factura llega al disco antes de confirmarse
PRAGMA busy_timeout = 5000;
PRAGMA trusted_schema = OFF;
```

## 3. Modelo

```mermaid
erDiagram
    emisor_version ||--o{ factura : "datos congelados"
    cliente ||--o{ factura : "recibe"
    cliente ||--o{ presupuesto : "recibe"
    serie ||--o{ factura : "numera"
    factura ||--|{ factura_linea : "contiene"
    factura ||--|{ factura_impuesto : "desglosa"
    factura ||--o{ factura_relacion : "corrige o sustituye"
    factura ||--o{ cobro : "se cobra con"
    factura ||--o{ registro_facturacion : "genera"
    presupuesto ||--o{ factura : "se convierte en"
    presupuesto ||--|{ presupuesto_linea : "contiene"
    articulo ||--o{ factura_linea : "rellena"
    tratamiento_fiscal ||--o{ factura_linea : "aplica"
    instalacion_sif ||--o{ registro_facturacion : "encadena"
    registro_facturacion ||--o{ envio_aeat_registro : "se envia en"
    envio_aeat ||--|{ envio_aeat_registro : "agrupa"
    factura ||--o{ documento : "PDF original"
    documento ||--o{ correo_envio : "se adjunta"
```

| Grupo | Tablas |
|---|---|
| Configuración | `migracion`, `ajuste`, `emisor_version`, `serie`, `forma_pago`, `unidad`, `tratamiento_fiscal`, `correo_cuenta` |
| Fichas | `cliente`, `articulo` |
| Facturación | `factura`, `factura_linea`, `factura_impuesto`, `factura_relacion`, `cobro` |
| Presupuestos | `presupuesto`, `presupuesto_linea` |
| VERI\*FACTU | `instalacion_sif`, `registro_facturacion`, `envio_aeat`, `envio_aeat_registro` |
| Archivo y trazas | `documento`, `correo_envio`, `auditoria`, `destino_copia`, `copia_seguridad` |

## 4. Tablas

### 4.1 Configuración

```sql
CREATE TABLE migracion (
  version      INTEGER PRIMARY KEY,
  nombre       TEXT NOT NULL,
  sha256       TEXT NOT NULL,
  aplicada_en  TEXT NOT NULL
) STRICT;

-- Preferencias sueltas: régimen fiscal, año de inicio, si hay local abierto al público, tiempo de bloqueo, carpeta de PDF, frecuencia de copias...
CREATE TABLE ajuste (
  clave          TEXT PRIMARY KEY,
  valor          TEXT NOT NULL,
  actualizado_en TEXT NOT NULL
) STRICT;

-- Cada cambio en los datos del autónomo crea una fila nueva. La vigente es la de id más alto.
CREATE TABLE emisor_version (
  id               INTEGER PRIMARY KEY,
  nombre_fiscal    TEXT NOT NULL CHECK (length(nombre_fiscal) BETWEEN 1 AND 120),
  nombre_comercial TEXT,
  nif              TEXT NOT NULL CHECK (length(nif) = 9),
  direccion        TEXT NOT NULL,
  codigo_postal    TEXT NOT NULL,
  localidad        TEXT NOT NULL,
  provincia        TEXT NOT NULL,
  pais             TEXT NOT NULL DEFAULT 'ES' CHECK (length(pais) = 2),
  telefono         TEXT,
  email            TEXT,
  web              TEXT,
  iban             TEXT,
  texto_pie        TEXT,                   -- hojas de reclamaciones, protección de datos, número de colegiado…
  logo             BLOB,
  logo_mime        TEXT,
  creado_en        TEXT NOT NULL
) STRICT;

CREATE TABLE unidad (
  codigo      TEXT PRIMARY KEY,   -- UN/ECE Rec. 20, exigido por la factura electrónica
  nombre      TEXT NOT NULL,
  abreviatura TEXT NOT NULL,
  orden       INTEGER NOT NULL DEFAULT 0
) STRICT;

-- Traduce «IVA 21 %» o «Cliente de otro país de la UE» a las claves de la AEAT.
CREATE TABLE tratamiento_fiscal (
  id                INTEGER PRIMARY KEY,
  codigo            TEXT NOT NULL,
  nombre            TEXT NOT NULL,
  impuesto          TEXT NOT NULL DEFAULT '01' CHECK (impuesto IN ('01','02','03','05')),
  clave_regimen     TEXT NOT NULL,
  calificacion      TEXT CHECK (calificacion IN ('S1','S2','N1','N2')),
  exencion          TEXT CHECK (exencion IN ('E1','E2','E3','E4','E5','E6','E7','E8')),
  tipo_bp           INTEGER CHECK (tipo_bp BETWEEN 0 AND 10000),
  recargo_bp        INTEGER CHECK (recargo_bp BETWEEN 0 AND 10000),
  mencion           TEXT,
  categoria_en16931 TEXT CHECK (categoria_en16931 IN ('S','Z','E','AE','K','G','O','L','M','N','D','F')),
  motivo_vatex      TEXT,
  vigente_desde     TEXT NOT NULL,
  vigente_hasta     TEXT,
  visible           INTEGER NOT NULL DEFAULT 1 CHECK (visible IN (0,1)),
  orden             INTEGER NOT NULL DEFAULT 0,
  UNIQUE (codigo, vigente_desde),
  CHECK ((calificacion IS NULL) <> (exencion IS NULL)),
  CHECK (calificacion IS NOT 'S1' OR tipo_bp IS NOT NULL),
  CHECK (calificacion IS NOT 'S2' OR tipo_bp = 0),
  CHECK (calificacion IS 'S1' OR recargo_bp IS NULL),
  CHECK (coalesce(calificacion, 'E') IN ('S1','S2') OR tipo_bp IS NULL)
) STRICT;

CREATE TABLE forma_pago (
  id               INTEGER PRIMARY KEY,
  nombre           TEXT NOT NULL UNIQUE,
  codigo_en16931   TEXT,                    -- UNTDID 4461
  texto_factura    TEXT NOT NULL,
  muestra_iban     INTEGER NOT NULL DEFAULT 0 CHECK (muestra_iban IN (0,1)),
  es_efectivo      INTEGER NOT NULL DEFAULT 0 CHECK (es_efectivo IN (0,1)),
  dias_vencimiento INTEGER NOT NULL DEFAULT 0 CHECK (dias_vencimiento BETWEEN 0 AND 365),
  activa           INTEGER NOT NULL DEFAULT 1 CHECK (activa IN (0,1)),
  orden            INTEGER NOT NULL DEFAULT 0
) STRICT;

-- Una fila por serie y año. El código lleva el año: así cada año es una serie distinta y no se repite ningún número.
CREATE TABLE serie (
  id               INTEGER PRIMARY KEY,
  uso              TEXT NOT NULL CHECK (uso IN ('FACTURA','RECTIFICATIVA','SIMPLIFICADA','PRESUPUESTO')),
  prefijo          TEXT NOT NULL,
  ejercicio        INTEGER NOT NULL CHECK (ejercicio BETWEEN 2024 AND 2100),
  codigo           TEXT NOT NULL UNIQUE CHECK (length(codigo) BETWEEN 1 AND 30 AND codigo NOT GLOB '*[^A-Z0-9/-]*'),
  digitos          INTEGER NOT NULL DEFAULT 4 CHECK (digitos BETWEEN 1 AND 9),
  primer_numero    INTEGER NOT NULL DEFAULT 1 CHECK (primer_numero >= 1),
  siguiente_numero INTEGER NOT NULL DEFAULT 1 CHECK (siguiente_numero >= 1),
  predeterminada   INTEGER NOT NULL DEFAULT 0 CHECK (predeterminada IN (0,1)),   -- la que se propone al facturar
  activa           INTEGER NOT NULL DEFAULT 1 CHECK (activa IN (0,1)),           -- 0 = ya no se ofrece
  creada_en        TEXT NOT NULL
) STRICT;
CREATE UNIQUE INDEX ux_serie_predeterminada ON serie (uso, ejercicio) WHERE predeterminada = 1;

CREATE TABLE correo_cuenta (
  id               INTEGER PRIMARY KEY CHECK (id = 1),
  servidor         TEXT NOT NULL,
  puerto           INTEGER NOT NULL CHECK (puerto BETWEEN 1 AND 65535),
  seguridad        TEXT NOT NULL CHECK (seguridad IN ('TLS','STARTTLS')),
  usuario          TEXT NOT NULL,
  autenticacion    TEXT NOT NULL CHECK (autenticacion IN ('CONTRASENA','OAUTH2')),
  remitente_nombre TEXT NOT NULL,
  remitente_email  TEXT NOT NULL,
  secreto_ref      TEXT NOT NULL           -- nombre del secreto protegido por Windows; nunca la contraseña
) STRICT;
```

### 4.2 Fichas

```sql
CREATE TABLE cliente (
  id                INTEGER PRIMARY KEY,
  uid               TEXT NOT NULL UNIQUE,
  tipo              TEXT NOT NULL CHECK (tipo IN ('EMPRESA','PARTICULAR','ENTIDAD','ADMINISTRACION')),
  nombre            TEXT NOT NULL CHECK (length(nombre) BETWEEN 1 AND 120),
  nombre_busqueda   TEXT NOT NULL,         -- en minúsculas y sin tildes
  id_tipo           TEXT NOT NULL DEFAULT 'NIF' CHECK (id_tipo IN ('NIF','02','03','04','05','06','07')),
  id_numero         TEXT CHECK (length(id_numero) BETWEEN 1 AND 20),
  id_pais           TEXT NOT NULL DEFAULT 'ES' CHECK (length(id_pais) = 2),
  direccion         TEXT,
  codigo_postal     TEXT,
  localidad         TEXT,
  provincia         TEXT,
  pais              TEXT NOT NULL DEFAULT 'ES' CHECK (length(pais) = 2),
  email             TEXT,
  email_aceptado_en TEXT,                  -- cuándo aceptó recibir facturas por correo; NULL = no consta. A un particular hay que pedírselo expresamente
  telefono          TEXT,
  observaciones     TEXT,
  lleva_retencion   INTEGER NOT NULL DEFAULT 0 CHECK (lleva_retencion IN (0,1)),
  tratamiento_id    INTEGER REFERENCES tratamiento_fiscal(id),
  forma_pago_id     INTEGER REFERENCES forma_pago(id),
  dias_vencimiento  INTEGER CHECK (dias_vencimiento BETWEEN 0 AND 365),
  estado            TEXT NOT NULL DEFAULT 'ACTIVO' CHECK (estado IN ('ACTIVO','ARCHIVADO','BLOQUEADO')),
  nif_comprobado_en TEXT,
  creado_en         TEXT NOT NULL,
  actualizado_en    TEXT NOT NULL
) STRICT;
CREATE INDEX ix_cliente_nombre ON cliente (nombre_busqueda);
CREATE INDEX ix_cliente_numero ON cliente (id_numero);

CREATE TABLE articulo (
  id              INTEGER PRIMARY KEY,
  uid             TEXT NOT NULL UNIQUE,
  nombre          TEXT NOT NULL,
  nombre_busqueda TEXT NOT NULL,
  descripcion     TEXT NOT NULL,
  precio_e4       INTEGER NOT NULL DEFAULT 0,
  unidad_codigo   TEXT NOT NULL REFERENCES unidad(codigo),
  tratamiento_id  INTEGER NOT NULL REFERENCES tratamiento_fiscal(id),
  lleva_retencion INTEGER NOT NULL DEFAULT 1 CHECK (lleva_retencion IN (0,1)),
  usos            INTEGER NOT NULL DEFAULT 0,
  archivado       INTEGER NOT NULL DEFAULT 0 CHECK (archivado IN (0,1)),
  creado_en       TEXT NOT NULL,
  actualizado_en  TEXT NOT NULL
) STRICT;
CREATE INDEX ix_articulo_nombre ON articulo (nombre_busqueda);
```

`tipo` decide tres cosas: si retiene IRPF, el plazo para emitir y si le afectará la factura electrónica. `ENTIDAD` es una comunidad de propietarios, una asociación o
similar: no es una empresa, pero sí retiene.

`id_tipo` usa los códigos de la lista L7 de la AEAT (`02` NIF-IVA, `03` pasaporte…), más `NIF` para el español. No hay
unicidad por NIF: una empresa puede tener varias direcciones. El programa avisa si ya existe.

### 4.3 Presupuestos

```sql
CREATE TABLE presupuesto (
  id                INTEGER PRIMARY KEY,
  uid               TEXT NOT NULL UNIQUE,
  estado            TEXT NOT NULL DEFAULT 'BORRADOR'
                    CHECK (estado IN ('BORRADOR','ENTREGADO','ACEPTADO','RECHAZADO','FACTURADO','DESCARTADO')),
  serie_id          INTEGER REFERENCES serie(id),
  numero            INTEGER,
  num_serie         TEXT UNIQUE,
  revision_doc      INTEGER NOT NULL DEFAULT 0,   -- sube con cada PDF entregado; los anteriores se conservan
  fecha             TEXT NOT NULL,
  valido_hasta      TEXT,
  emisor_version_id INTEGER REFERENCES emisor_version(id),
  cliente_id        INTEGER REFERENCES cliente(id),
  titulo            TEXT,
  observaciones     TEXT,
  nota_interna      TEXT,
  retencion_bp      INTEGER NOT NULL DEFAULT 0 CHECK (retencion_bp BETWEEN 0 AND 10000),
  base_total_c      INTEGER NOT NULL DEFAULT 0,
  cuota_total_c     INTEGER NOT NULL DEFAULT 0,
  recargo_total_c   INTEGER NOT NULL DEFAULT 0,
  total_c           INTEGER NOT NULL DEFAULT 0,
  retencion_c       INTEGER NOT NULL DEFAULT 0,
  suplidos_c        INTEGER NOT NULL DEFAULT 0,
  total_pagar_c     INTEGER NOT NULL DEFAULT 0,
  decidido_en       TEXT,
  creado_en         TEXT NOT NULL,
  actualizado_en    TEXT NOT NULL,
  revision          INTEGER NOT NULL DEFAULT 1,
  CHECK (total_c = base_total_c + cuota_total_c + recargo_total_c),
  CHECK (total_pagar_c = total_c - retencion_c + suplidos_c),
  CHECK (estado IN ('BORRADOR','DESCARTADO') OR num_serie IS NOT NULL)
) STRICT;
CREATE INDEX ix_presupuesto_cliente ON presupuesto (cliente_id);

CREATE TABLE presupuesto_linea (
  id              INTEGER PRIMARY KEY,
  presupuesto_id  INTEGER NOT NULL REFERENCES presupuesto(id),
  orden           INTEGER NOT NULL,
  clase           TEXT NOT NULL DEFAULT 'CONCEPTO' CHECK (clase IN ('CONCEPTO','TEXTO','SUPLIDO')),
  articulo_id     INTEGER REFERENCES articulo(id),
  descripcion     TEXT NOT NULL,
  cantidad_e4     INTEGER,
  unidad_codigo   TEXT REFERENCES unidad(codigo),
  precio_e4       INTEGER,
  descuento_bp    INTEGER NOT NULL DEFAULT 0 CHECK (descuento_bp BETWEEN 0 AND 10000),
  importe_c       INTEGER NOT NULL DEFAULT 0,
  tratamiento_id  INTEGER REFERENCES tratamiento_fiscal(id),
  lleva_retencion INTEGER NOT NULL DEFAULT 1 CHECK (lleva_retencion IN (0,1)),
  UNIQUE (presupuesto_id, orden)
) STRICT;
```

### 4.4 Facturas

```sql
CREATE TABLE factura (
  id                    INTEGER PRIMARY KEY,
  uid                   TEXT NOT NULL UNIQUE,
  estado                TEXT NOT NULL DEFAULT 'BORRADOR'
                        CHECK (estado IN ('BORRADOR','DESCARTADA','EMITIDA','ANULADA')),
  -- PROPIA: emitida aquí. RECUPERADA: reconstruida desde la AEAT tras restaurar. IMPORTADA: de otro programa.
  procedencia           TEXT NOT NULL DEFAULT 'PROPIA' CHECK (procedencia IN ('PROPIA','RECUPERADA','IMPORTADA')),
  tipo                  TEXT NOT NULL DEFAULT 'F1' CHECK (tipo IN ('F1','F2','F3','R1','R2','R3','R4','R5')),
  serie_id              INTEGER REFERENCES serie(id),
  numero                INTEGER,
  num_serie             TEXT CHECK (length(num_serie) BETWEEN 1 AND 60),
  fecha_expedicion      TEXT,
  fecha_operacion       TEXT,
  fecha_vencimiento     TEXT,
  dias_vencimiento      INTEGER CHECK (dias_vencimiento BETWEEN 0 AND 365),   -- en el borrador; la fecha se fija al emitir
  emisor_version_id     INTEGER REFERENCES emisor_version(id),

  cliente_id            INTEGER REFERENCES cliente(id),
  cliente_tipo          TEXT CHECK (cliente_tipo IN ('EMPRESA','PARTICULAR','ENTIDAD','ADMINISTRACION')),
  cliente_nombre        TEXT,
  cliente_id_tipo       TEXT,
  cliente_id_numero     TEXT,
  cliente_id_pais       TEXT,
  cliente_direccion     TEXT,
  cliente_codigo_postal TEXT,
  cliente_localidad     TEXT,
  cliente_provincia     TEXT,
  cliente_pais          TEXT,

  descripcion_operacion TEXT CHECK (length(descripcion_operacion) <= 500),
  observaciones         TEXT,               -- se imprime
  forma_pago_id         INTEGER REFERENCES forma_pago(id),
  forma_pago_texto      TEXT,
  iban_texto            TEXT,

  tipo_rectificativa    TEXT CHECK (tipo_rectificativa IN ('S','I')),
  motivo_rectificacion  TEXT,
  base_rectificada_c    INTEGER,
  cuota_rectificada_c   INTEGER,
  recargo_rectificado_c INTEGER,

  retencion_bp          INTEGER NOT NULL DEFAULT 0 CHECK (retencion_bp BETWEEN 0 AND 10000),
  base_total_c          INTEGER NOT NULL DEFAULT 0,
  cuota_total_c         INTEGER NOT NULL DEFAULT 0,
  recargo_total_c       INTEGER NOT NULL DEFAULT 0,
  total_factura_c       INTEGER NOT NULL DEFAULT 0,   -- lo que ve la AEAT
  base_retencion_c      INTEGER NOT NULL DEFAULT 0,
  retencion_c           INTEGER NOT NULL DEFAULT 0,
  suplidos_c            INTEGER NOT NULL DEFAULT 0,
  total_pagar_c         INTEGER NOT NULL DEFAULT 0,   -- lo que paga el cliente

  presupuesto_id        INTEGER REFERENCES presupuesto(id),
  copiada_de_id         INTEGER REFERENCES factura(id),
  plantilla             TEXT,
  huella_contenido      TEXT,               -- SHA-256 de cabecera, líneas y desglose
  texto_busqueda        TEXT NOT NULL DEFAULT '',   -- número, cliente, NIF y conceptos, en minúsculas y sin tildes
  emitida_en            TEXT,

  -- Lo único que se puede cambiar después de emitir
  nota_interna          TEXT,               -- no se imprime
  anulada_en            TEXT,
  motivo_anulacion      TEXT,
  creada_en             TEXT NOT NULL,
  actualizada_en        TEXT NOT NULL,
  revision              INTEGER NOT NULL DEFAULT 1,

  CHECK (total_factura_c = base_total_c + cuota_total_c + recargo_total_c),
  CHECK (total_pagar_c = total_factura_c - retencion_c + suplidos_c),
  CHECK ((tipo IN ('R1','R2','R3','R4','R5')) = (tipo_rectificativa IS NOT NULL)),
  CHECK (tipo_rectificativa IS NOT 'S' OR (base_rectificada_c IS NOT NULL AND cuota_rectificada_c IS NOT NULL)),
  -- Un borrador no tiene número. Una emitida tiene todo lo obligatorio.
  CHECK (estado NOT IN ('BORRADOR','DESCARTADA') OR (num_serie IS NULL AND numero IS NULL AND emitida_en IS NULL)),
  CHECK (estado IN ('BORRADOR','DESCARTADA') OR (num_serie IS NOT NULL AND fecha_expedicion IS NOT NULL AND emitida_en IS NOT NULL)),
  CHECK (procedencia <> 'PROPIA' OR estado IN ('BORRADOR','DESCARTADA') OR
         (serie_id IS NOT NULL AND numero IS NOT NULL AND emisor_version_id IS NOT NULL
          AND cliente_nombre IS NOT NULL AND descripcion_operacion IS NOT NULL AND huella_contenido IS NOT NULL
          AND (tipo IN ('F2','R5') OR (cliente_id_numero IS NOT NULL AND cliente_direccion IS NOT NULL)))),
  CHECK (estado <> 'ANULADA' OR anulada_en IS NOT NULL)
) STRICT;
CREATE UNIQUE INDEX ux_factura_num    ON factura (num_serie, substr(fecha_expedicion, 1, 4)) WHERE num_serie IS NOT NULL;
CREATE UNIQUE INDEX ux_factura_serie  ON factura (serie_id, numero) WHERE numero IS NOT NULL;
CREATE UNIQUE INDEX ux_factura_ppto   ON factura (presupuesto_id)
  WHERE presupuesto_id IS NOT NULL AND tipo = 'F1' AND estado IN ('BORRADOR','EMITIDA');
CREATE INDEX ix_factura_fecha   ON factura (fecha_expedicion);
CREATE INDEX ix_factura_cliente ON factura (cliente_id, fecha_expedicion);

CREATE TABLE factura_linea (
  id              INTEGER PRIMARY KEY,
  factura_id      INTEGER NOT NULL REFERENCES factura(id),
  orden           INTEGER NOT NULL,
  clase           TEXT NOT NULL DEFAULT 'CONCEPTO' CHECK (clase IN ('CONCEPTO','TEXTO','SUPLIDO')),
  articulo_id     INTEGER REFERENCES articulo(id),
  descripcion     TEXT NOT NULL,
  cantidad_e4     INTEGER,
  unidad_codigo   TEXT REFERENCES unidad(codigo),
  precio_e4       INTEGER,
  descuento_bp    INTEGER NOT NULL DEFAULT 0 CHECK (descuento_bp BETWEEN 0 AND 10000),
  importe_c       INTEGER NOT NULL DEFAULT 0,
  tratamiento_id  INTEGER REFERENCES tratamiento_fiscal(id),
  lleva_retencion INTEGER NOT NULL DEFAULT 1 CHECK (lleva_retencion IN (0,1)),
  UNIQUE (factura_id, orden)   -- un borrador puede estar a medias: que no falte nada se comprueba al emitir
) STRICT;

-- Una fila por cada combinación de régimen, calificación y tipo. La AEAT admite 12 como máximo.
CREATE TABLE factura_impuesto (
  factura_id        INTEGER NOT NULL REFERENCES factura(id),
  orden             INTEGER NOT NULL CHECK (orden BETWEEN 1 AND 12),
  impuesto          TEXT NOT NULL,
  clave_regimen     TEXT NOT NULL,
  calificacion      TEXT,
  exencion          TEXT,
  tipo_bp           INTEGER,
  recargo_bp        INTEGER,
  base_c            INTEGER NOT NULL,
  cuota_c           INTEGER NOT NULL DEFAULT 0,
  recargo_c         INTEGER NOT NULL DEFAULT 0,
  mencion           TEXT,
  categoria_en16931 TEXT,
  motivo_vatex      TEXT,
  PRIMARY KEY (factura_id, orden),
  CHECK ((calificacion IS NULL) <> (exencion IS NULL))
) STRICT, WITHOUT ROWID;

-- La factura corregida debe estar en la base de datos. Si es de un programa anterior, primero se importa (§8.3).
CREATE TABLE factura_relacion (
  id               INTEGER PRIMARY KEY,
  factura_id       INTEGER NOT NULL REFERENCES factura(id),
  clase            TEXT NOT NULL CHECK (clase IN ('RECTIFICA','SUSTITUYE')),
  relacionada_id   INTEGER NOT NULL REFERENCES factura(id),
  num_serie        TEXT NOT NULL,
  fecha_expedicion TEXT NOT NULL,
  UNIQUE (factura_id, num_serie, fecha_expedicion)
) STRICT;
CREATE INDEX ix_relacion_relacionada ON factura_relacion (relacionada_id);

CREATE TABLE cobro (
  id               INTEGER PRIMARY KEY,
  uid              TEXT NOT NULL UNIQUE,    -- se crea al abrir la ventana de cobro: pulsar dos veces no cobra dos veces
  factura_id       INTEGER NOT NULL REFERENCES factura(id),
  clase            TEXT NOT NULL DEFAULT 'COBRO' CHECK (clase IN ('COBRO','DEVOLUCION','COMPENSACION')),
  fecha            TEXT NOT NULL,
  importe_c        INTEGER NOT NULL CHECK (importe_c <> 0),
  forma_pago_id    INTEGER REFERENCES forma_pago(id),
  referencia       TEXT,
  nota             TEXT,
  factura_origen_id INTEGER REFERENCES factura(id),   -- en las compensaciones, la otra factura
  anulado_en       TEXT,
  motivo_anulacion TEXT,
  creado_en        TEXT NOT NULL,
  CHECK (clase <> 'COBRO' OR importe_c > 0),
  CHECK (clase <> 'DEVOLUCION' OR importe_c < 0),
  CHECK ((clase = 'COMPENSACION') = (factura_origen_id IS NOT NULL))
) STRICT;
CREATE INDEX ix_cobro_factura ON cobro (factura_id);
CREATE INDEX ix_cobro_fecha   ON cobro (fecha);
```

### 4.5 VERI\*FACTU

```sql
CREATE TABLE instalacion_sif (
  id                 INTEGER PRIMARY KEY,
  numero_instalacion TEXT NOT NULL UNIQUE CHECK (length(numero_instalacion) BETWEEN 1 AND 100),
  motivo             TEXT NOT NULL CHECK (motivo IN ('INSTALACION','REINSTALACION','RESTAURACION')),
  marca              TEXT NOT NULL,         -- identificador guardado también junto al programa; desaparece al desinstalar
  activa             INTEGER NOT NULL DEFAULT 1 CHECK (activa IN (0,1)),
  creada_en          TEXT NOT NULL,
  cerrada_en         TEXT
) STRICT;
CREATE UNIQUE INDEX ux_instalacion_activa ON instalacion_sif (activa) WHERE activa = 1;

-- Solo se añade. Guarda el XML exacto que se generó, byte a byte.
CREATE TABLE registro_facturacion (
  id                 INTEGER PRIMARY KEY,
  instalacion_id     INTEGER NOT NULL REFERENCES instalacion_sif(id),
  secuencia          INTEGER NOT NULL CHECK (secuencia >= 1),
  factura_id         INTEGER NOT NULL REFERENCES factura(id),
  clase              TEXT NOT NULL CHECK (clase IN ('ALTA','ANULACION')),
  subsanacion        INTEGER NOT NULL DEFAULT 0 CHECK (subsanacion IN (0,1)),
  rechazo_previo     TEXT NOT NULL DEFAULT 'N' CHECK (rechazo_previo IN ('N','S','X')),
  sin_registro_previo INTEGER NOT NULL DEFAULT 0 CHECK (sin_registro_previo IN (0,1)),
  fecha_hora_huso    TEXT NOT NULL,
  huella_anterior    TEXT CHECK (huella_anterior IS NULL OR length(huella_anterior) = 64),
  huella             TEXT NOT NULL UNIQUE CHECK (length(huella) = 64 AND huella NOT GLOB '*[^0-9A-F]*'),
  xml                BLOB NOT NULL,
  url_qr             TEXT,
  version_programa   TEXT NOT NULL,
  UNIQUE (instalacion_id, secuencia),
  CHECK (clase = 'ALTA' OR subsanacion = 0),
  CHECK (clase = 'ANULACION' OR sin_registro_previo = 0),
  CHECK (rechazo_previo <> 'X' OR subsanacion = 1)
) STRICT;
CREATE INDEX ix_registro_factura ON registro_facturacion (factura_id);

CREATE TABLE envio_aeat (
  id                INTEGER PRIMARY KEY,
  entorno           TEXT NOT NULL CHECK (entorno IN ('PRODUCCION','PRUEBAS')),
  estado            TEXT NOT NULL CHECK (estado IN ('EN_CURSO','RESPONDIDO','SIN_RESPUESTA','RECHAZADO')),
  con_incidencia    INTEGER NOT NULL DEFAULT 0 CHECK (con_incidencia IN (0,1)),
  iniciado_en       TEXT NOT NULL,
  terminado_en      TEXT,
  csv               TEXT,                   -- código seguro de verificación que devuelve la AEAT
  espera_segundos   INTEGER,
  respuesta_xml     BLOB,
  error             TEXT
) STRICT;

CREATE TABLE envio_aeat_registro (
  envio_id          INTEGER NOT NULL REFERENCES envio_aeat(id),
  registro_id       INTEGER NOT NULL REFERENCES registro_facturacion(id),
  resultado         TEXT CHECK (resultado IN ('Correcto','AceptadoConErrores','Incorrecto')),
  codigo_error      INTEGER,
  descripcion_error TEXT,
  PRIMARY KEY (envio_id, registro_id)
) STRICT, WITHOUT ROWID;
CREATE INDEX ix_envio_registro ON envio_aeat_registro (registro_id);
```

### 4.6 Archivo, correo, auditoría y copias

```sql
-- Los PDF viven dentro de la base de datos: una sola copia los protege a todos y no hay archivos sueltos que perder.
CREATE TABLE documento (
  id             INTEGER PRIMARY KEY,
  clase          TEXT NOT NULL CHECK (clase IN ('FACTURA','DUPLICADO','PRESUPUESTO','FACTURA_ELECTRONICA')),
  factura_id     INTEGER REFERENCES factura(id),
  presupuesto_id INTEGER REFERENCES presupuesto(id),
  revision_doc   INTEGER NOT NULL DEFAULT 1,
  nombre_archivo TEXT NOT NULL,
  mime           TEXT NOT NULL,
  contenido      BLOB NOT NULL,
  sha256         TEXT NOT NULL CHECK (length(sha256) = 64),
  creado_en      TEXT NOT NULL,
  CHECK ((factura_id IS NULL) <> (presupuesto_id IS NULL))
) STRICT;
CREATE UNIQUE INDEX ux_documento_original ON documento (factura_id) WHERE clase = 'FACTURA';
CREATE UNIQUE INDEX ux_documento_ppto ON documento (presupuesto_id, revision_doc) WHERE clase = 'PRESUPUESTO';

CREATE TABLE correo_envio (
  id            INTEGER PRIMARY KEY,
  documento_id  INTEGER NOT NULL REFERENCES documento(id),
  destinatario  TEXT NOT NULL,
  copia         TEXT,
  asunto        TEXT NOT NULL,
  mensaje       TEXT NOT NULL,
  via           TEXT NOT NULL CHECK (via IN ('SMTP','PROGRAMA_EXTERNO')),
  -- DUDOSO: se cortó tras mandarlo, no se reintenta solo. ABIERTO: se preparó en otro programa y no se sabe si salió.
  estado        TEXT NOT NULL CHECK (estado IN ('PENDIENTE','ENVIADO','DUDOSO','ERROR','CANCELADO','ABIERTO')),
  intentos      INTEGER NOT NULL DEFAULT 0,
  error         TEXT,
  creado_en     TEXT NOT NULL,
  enviado_en    TEXT,
  CHECK ((via = 'PROGRAMA_EXTERNO') = (estado = 'ABIERTO'))
) STRICT;
CREATE INDEX ix_correo_documento ON correo_envio (documento_id);

-- Registro voluntario, encadenado para detectar manipulaciones. No es el «registro de eventos» del RD 1007/2023.
CREATE TABLE auditoria (
  id              INTEGER PRIMARY KEY,
  ocurrido_en     TEXT NOT NULL,
  usuario         TEXT NOT NULL DEFAULT 'local',
  tipo            TEXT NOT NULL,
  entidad         TEXT,
  entidad_id      INTEGER,
  detalle         TEXT NOT NULL DEFAULT '{}' CHECK (json_valid(detalle)),
  huella_anterior TEXT NOT NULL,
  huella          TEXT NOT NULL UNIQUE
) STRICT;
CREATE INDEX ix_auditoria_entidad ON auditoria (entidad, entidad_id);

CREATE TABLE destino_copia (
  id       INTEGER PRIMARY KEY,
  nombre   TEXT NOT NULL,
  ruta     TEXT NOT NULL,                                         -- dos USB que se turnan pueden tener la misma: los distingue una marca
  tipo     TEXT NOT NULL CHECK (tipo IN ('LOCAL','USB','RED')),   -- nunca una carpeta sincronizada con una nube
  activo   INTEGER NOT NULL DEFAULT 1 CHECK (activo IN (0,1))
) STRICT;

CREATE TABLE copia_seguridad (
  id            INTEGER PRIMARY KEY,
  origen        TEXT NOT NULL CHECK (origen IN ('AUTOMATICA','MANUAL','ANTES_DE_ACTUALIZAR','ANTES_DE_RESTAURAR')),
  destino_id    INTEGER REFERENCES destino_copia(id),
  ruta          TEXT NOT NULL,
  tamano        INTEGER,
  sha256        TEXT,
  verificada    INTEGER NOT NULL DEFAULT 0 CHECK (verificada IN (0,1)),
  resultado     TEXT NOT NULL CHECK (resultado IN ('CORRECTA','FALLIDA')),
  error         TEXT,
  iniciada_en   TEXT NOT NULL,
  terminada_en  TEXT
) STRICT;
```

## 5. Disparadores

Los textos de error son internos. El programa evita llegar a ellos y, si ocurre, muestra un mensaje comprensible.

```sql
-- ── Facturas ────────────────────────────────────────────────────────────────
CREATE TRIGGER factura_no_se_borra BEFORE DELETE ON factura
BEGIN SELECT RAISE(ABORT, 'FACTURA_NO_SE_BORRA'); END;

CREATE TRIGGER factura_transicion BEFORE UPDATE OF estado ON factura
WHEN NOT (
     (OLD.estado = 'BORRADOR'   AND NEW.estado IN ('BORRADOR','EMITIDA','DESCARTADA'))
  OR (OLD.estado = 'DESCARTADA' AND NEW.estado IN ('DESCARTADA','BORRADOR'))
  OR (OLD.estado = 'EMITIDA'    AND NEW.estado IN ('EMITIDA','ANULADA'))
  OR (OLD.estado = 'ANULADA'    AND NEW.estado = 'ANULADA'))
BEGIN SELECT RAISE(ABORT, 'FACTURA_TRANSICION_NO_VALIDA'); END;

-- Salta si una sentencia intenta escribir en una columna protegida, aunque el valor sea el mismo.
CREATE TRIGGER factura_emitida_inmutable BEFORE UPDATE OF
  uid, procedencia, tipo, serie_id, numero, num_serie, fecha_expedicion, fecha_operacion, fecha_vencimiento, dias_vencimiento,
  emisor_version_id, cliente_id, cliente_tipo, cliente_nombre, cliente_id_tipo, cliente_id_numero, cliente_id_pais,
  cliente_direccion, cliente_codigo_postal, cliente_localidad, cliente_provincia, cliente_pais,
  descripcion_operacion, observaciones, forma_pago_id, forma_pago_texto, iban_texto, tipo_rectificativa,
  motivo_rectificacion, base_rectificada_c, cuota_rectificada_c, recargo_rectificado_c, retencion_bp, base_total_c,
  cuota_total_c, recargo_total_c, total_factura_c, base_retencion_c, retencion_c, suplidos_c, total_pagar_c,
  presupuesto_id, copiada_de_id, plantilla, huella_contenido, emitida_en, creada_en
ON factura WHEN OLD.estado IN ('EMITIDA','ANULADA')
BEGIN SELECT RAISE(ABORT, 'FACTURA_EMITIDA_INMUTABLE'); END;

-- El número debe ser exactamente el siguiente, y la fecha no puede ir hacia atrás dentro de la serie.
CREATE TRIGGER factura_emitir_comprueba BEFORE UPDATE OF estado ON factura
WHEN OLD.estado = 'BORRADOR' AND NEW.estado = 'EMITIDA' AND NEW.procedencia = 'PROPIA'
BEGIN
  SELECT RAISE(ABORT, 'NUMERO_NO_CORRELATIVO')
   WHERE NEW.numero IS NOT (SELECT siguiente_numero FROM serie WHERE id = NEW.serie_id);
  SELECT RAISE(ABORT, 'FECHA_ANTERIOR_A_LA_ULTIMA')
   WHERE NEW.fecha_expedicion < (SELECT max(fecha_expedicion) FROM factura
                                  WHERE serie_id = NEW.serie_id AND estado IN ('EMITIDA','ANULADA'));
  SELECT RAISE(ABORT, 'SERIE_DE_OTRO_USO')
   WHERE (SELECT uso FROM serie WHERE id = NEW.serie_id) IS NOT
         CASE WHEN NEW.tipo IN ('R1','R2','R3','R4','R5') THEN 'RECTIFICATIVA'
              WHEN NEW.tipo = 'F2' THEN 'SIMPLIFICADA' ELSE 'FACTURA' END;
  SELECT RAISE(ABORT, 'SERIE_DE_OTRO_EJERCICIO')
   WHERE (SELECT ejercicio FROM serie WHERE id = NEW.serie_id) <> CAST(substr(NEW.fecha_expedicion, 1, 4) AS INTEGER);
  SELECT RAISE(ABORT, 'FACTURA_EN_NEGATIVO')
   WHERE NEW.tipo_rectificativa IS NULL AND EXISTS (SELECT 1 FROM factura_impuesto WHERE factura_id = NEW.id AND base_c < 0);
  SELECT RAISE(ABORT, 'RECTIFICATIVA_SIN_ORIGINAL')
   WHERE NEW.tipo_rectificativa IS NOT NULL
     AND NOT EXISTS (SELECT 1 FROM factura_relacion WHERE factura_id = NEW.id AND clase = 'RECTIFICA');
  -- En una sustitución, lo rectificado es exactamente la suma de las facturas que sustituye.
  SELECT RAISE(ABORT, 'RECTIFICADO_NO_CUADRA')
   WHERE NEW.tipo_rectificativa = 'S'
     AND EXISTS (SELECT 1 FROM (SELECT sum(o.base_total_c) AS b, sum(o.cuota_total_c) AS q, sum(o.recargo_total_c) AS g
                                  FROM factura_relacion r JOIN factura o ON o.id = r.relacionada_id
                                 WHERE r.factura_id = NEW.id AND r.clase = 'RECTIFICA')
                  WHERE b <> NEW.base_rectificada_c OR q <> NEW.cuota_rectificada_c OR g <> coalesce(NEW.recargo_rectificado_c, 0));
  SELECT RAISE(ABORT, 'LINEA_INCOMPLETA')
   WHERE EXISTS (SELECT 1 FROM factura_linea WHERE factura_id = NEW.id AND clase = 'CONCEPTO'
                    AND (cantidad_e4 IS NULL OR precio_e4 IS NULL OR tratamiento_id IS NULL));
  SELECT RAISE(ABORT, 'FACTURA_SIN_DESGLOSE')
   WHERE NOT EXISTS (SELECT 1 FROM factura_impuesto WHERE factura_id = NEW.id);
  SELECT RAISE(ABORT, 'DESGLOSE_NO_CUADRA')
   WHERE (SELECT sum(base_c) FROM factura_impuesto WHERE factura_id = NEW.id) <> NEW.base_total_c
      OR (SELECT sum(cuota_c) FROM factura_impuesto WHERE factura_id = NEW.id) <> NEW.cuota_total_c
      OR (SELECT sum(recargo_c) FROM factura_impuesto WHERE factura_id = NEW.id) <> NEW.recargo_total_c;
END;

-- Importar y recuperar no pueden servir para facturar sin comunicarlo.
CREATE TRIGGER factura_externa_comprueba BEFORE UPDATE OF estado ON factura
WHEN OLD.estado = 'BORRADOR' AND NEW.estado = 'EMITIDA' AND NEW.procedencia <> 'PROPIA'
BEGIN
  SELECT RAISE(ABORT, 'IMPORTADA_POSTERIOR_AL_INICIO')
   WHERE NEW.procedencia = 'IMPORTADA'
     AND EXISTS (SELECT 1 FROM registro_facturacion WHERE substr(fecha_hora_huso, 1, 10) < NEW.fecha_expedicion);
  SELECT RAISE(ABORT, 'RECUPERADA_SIN_RESTAURACION')
   WHERE NEW.procedencia = 'RECUPERADA'
     AND NOT EXISTS (SELECT 1 FROM instalacion_sif WHERE activa = 1 AND motivo = 'RESTAURACION');
END;

-- Si se ha cobrado, la operación existió: hay que rectificar, no anular.
CREATE TRIGGER factura_cobrada_no_se_anula BEFORE UPDATE OF estado ON factura
WHEN OLD.estado = 'EMITIDA' AND NEW.estado = 'ANULADA'
 AND EXISTS (SELECT 1 FROM cobro WHERE factura_id = OLD.id AND anulado_en IS NULL)
BEGIN SELECT RAISE(ABORT, 'FACTURA_CON_COBROS_NO_SE_ANULA'); END;

CREATE TRIGGER factura_emitir_avanza AFTER UPDATE OF estado ON factura
WHEN OLD.estado = 'BORRADOR' AND NEW.estado = 'EMITIDA' AND NEW.procedencia = 'PROPIA'
BEGIN UPDATE serie SET siguiente_numero = NEW.numero + 1 WHERE id = NEW.serie_id; END;

-- ── Contenido de la factura: solo se toca mientras es borrador ──────────────
CREATE TRIGGER linea_alta BEFORE INSERT ON factura_linea
WHEN (SELECT estado FROM factura WHERE id = NEW.factura_id) <> 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'FACTURA_EMITIDA_INMUTABLE'); END;
CREATE TRIGGER linea_cambio BEFORE UPDATE ON factura_linea
WHEN (SELECT estado FROM factura WHERE id = OLD.factura_id) <> 'BORRADOR'
  OR (SELECT estado FROM factura WHERE id = NEW.factura_id) <> 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'FACTURA_EMITIDA_INMUTABLE'); END;
CREATE TRIGGER linea_baja BEFORE DELETE ON factura_linea
WHEN (SELECT estado FROM factura WHERE id = OLD.factura_id) <> 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'FACTURA_EMITIDA_INMUTABLE'); END;

CREATE TRIGGER impuesto_alta BEFORE INSERT ON factura_impuesto
WHEN (SELECT estado FROM factura WHERE id = NEW.factura_id) <> 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'FACTURA_EMITIDA_INMUTABLE'); END;
CREATE TRIGGER impuesto_cambio BEFORE UPDATE ON factura_impuesto
WHEN (SELECT estado FROM factura WHERE id = OLD.factura_id) <> 'BORRADOR'
  OR (SELECT estado FROM factura WHERE id = NEW.factura_id) <> 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'FACTURA_EMITIDA_INMUTABLE'); END;
CREATE TRIGGER impuesto_baja BEFORE DELETE ON factura_impuesto
WHEN (SELECT estado FROM factura WHERE id = OLD.factura_id) <> 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'FACTURA_EMITIDA_INMUTABLE'); END;

CREATE TRIGGER relacion_alta BEFORE INSERT ON factura_relacion
WHEN (SELECT estado FROM factura WHERE id = NEW.factura_id) <> 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'FACTURA_EMITIDA_INMUTABLE'); END;
CREATE TRIGGER relacion_cambio BEFORE UPDATE ON factura_relacion
WHEN (SELECT estado FROM factura WHERE id = OLD.factura_id) <> 'BORRADOR'
  OR (SELECT estado FROM factura WHERE id = NEW.factura_id) <> 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'FACTURA_EMITIDA_INMUTABLE'); END;
CREATE TRIGGER relacion_baja BEFORE DELETE ON factura_relacion
WHEN (SELECT estado FROM factura WHERE id = OLD.factura_id) <> 'BORRADOR'
BEGIN SELECT RAISE(ABORT, 'FACTURA_EMITIDA_INMUTABLE'); END;

-- ── Series ──────────────────────────────────────────────────────────────────
CREATE TRIGGER serie_usada_fija BEFORE UPDATE OF uso, prefijo, ejercicio, codigo, digitos, primer_numero ON serie
WHEN EXISTS (SELECT 1 FROM factura WHERE serie_id = OLD.id AND numero IS NOT NULL)
  OR EXISTS (SELECT 1 FROM presupuesto WHERE serie_id = OLD.id AND numero IS NOT NULL)
BEGIN SELECT RAISE(ABORT, 'SERIE_USADA_NO_SE_CAMBIA'); END;

-- En una serie usada, el contador solo puede valer «último número + 1».
CREATE TRIGGER serie_contador BEFORE UPDATE OF siguiente_numero ON serie
WHEN OLD.uso <> 'PRESUPUESTO'
 AND EXISTS (SELECT 1 FROM factura WHERE serie_id = OLD.id AND numero IS NOT NULL)
 AND NEW.siguiente_numero <> (SELECT max(numero) + 1 FROM factura WHERE serie_id = OLD.id)
BEGIN SELECT RAISE(ABORT, 'CONTADOR_DE_SERIE_NO_VALIDO'); END;

-- ── Cadena VERI*FACTU ───────────────────────────────────────────────────────
CREATE TRIGGER registro_encadena BEFORE INSERT ON registro_facturacion
BEGIN
  SELECT RAISE(ABORT, 'INSTALACION_NO_ACTIVA')
   WHERE (SELECT activa FROM instalacion_sif WHERE id = NEW.instalacion_id) IS NOT 1;
  SELECT RAISE(ABORT, 'SECUENCIA_NO_CORRELATIVA')
   WHERE NEW.secuencia <> 1 + coalesce((SELECT max(secuencia) FROM registro_facturacion
                                         WHERE instalacion_id = NEW.instalacion_id), 0);
  SELECT RAISE(ABORT, 'CADENA_ROTA')
   WHERE NEW.huella_anterior IS NOT (SELECT huella FROM registro_facturacion
                                      WHERE instalacion_id = NEW.instalacion_id ORDER BY secuencia DESC LIMIT 1);
END;
CREATE TRIGGER registro_no_cambia BEFORE UPDATE ON registro_facturacion
BEGIN SELECT RAISE(ABORT, 'REGISTRO_INALTERABLE'); END;
CREATE TRIGGER registro_no_se_borra BEFORE DELETE ON registro_facturacion
BEGIN SELECT RAISE(ABORT, 'REGISTRO_INALTERABLE'); END;

CREATE TRIGGER instalacion_no_se_borra BEFORE DELETE ON instalacion_sif
BEGIN SELECT RAISE(ABORT, 'INSTALACION_INALTERABLE'); END;
CREATE TRIGGER instalacion_solo_se_cierra BEFORE UPDATE ON instalacion_sif
WHEN NOT (OLD.activa = 1 AND NEW.activa = 0 AND NEW.cerrada_en IS NOT NULL
          AND NEW.numero_instalacion = OLD.numero_instalacion AND NEW.creada_en = OLD.creada_en
          AND NEW.motivo = OLD.motivo AND NEW.marca = OLD.marca)
BEGIN SELECT RAISE(ABORT, 'INSTALACION_INALTERABLE'); END;

-- ── Solo se añade ───────────────────────────────────────────────────────────
CREATE TRIGGER documento_no_cambia    BEFORE UPDATE ON documento      BEGIN SELECT RAISE(ABORT, 'DOCUMENTO_INALTERABLE'); END;
CREATE TRIGGER documento_no_se_borra  BEFORE DELETE ON documento      BEGIN SELECT RAISE(ABORT, 'DOCUMENTO_INALTERABLE'); END;
CREATE TRIGGER emisor_no_cambia       BEFORE UPDATE ON emisor_version BEGIN SELECT RAISE(ABORT, 'EMISOR_INALTERABLE'); END;
CREATE TRIGGER emisor_no_se_borra     BEFORE DELETE ON emisor_version BEGIN SELECT RAISE(ABORT, 'EMISOR_INALTERABLE'); END;
CREATE TRIGGER auditoria_no_cambia    BEFORE UPDATE ON auditoria      BEGIN SELECT RAISE(ABORT, 'AUDITORIA_INALTERABLE'); END;
CREATE TRIGGER auditoria_no_se_borra  BEFORE DELETE ON auditoria      BEGIN SELECT RAISE(ABORT, 'AUDITORIA_INALTERABLE'); END;

-- ── Cobros: se anulan, no se borran ni se reescriben ────────────────────────
CREATE TRIGGER cobro_alta BEFORE INSERT ON cobro
WHEN (SELECT estado FROM factura WHERE id = NEW.factura_id) <> 'EMITIDA'
BEGIN SELECT RAISE(ABORT, 'COBRO_SOBRE_FACTURA_NO_EMITIDA'); END;
CREATE TRIGGER cobro_no_se_borra BEFORE DELETE ON cobro
BEGIN SELECT RAISE(ABORT, 'COBRO_NO_SE_BORRA'); END;
CREATE TRIGGER cobro_solo_se_anula BEFORE UPDATE OF
  uid, factura_id, clase, fecha, importe_c, forma_pago_id, referencia, factura_origen_id, creado_en ON cobro
BEGIN SELECT RAISE(ABORT, 'COBRO_INALTERABLE'); END;
CREATE TRIGGER cobro_anulado_queda BEFORE UPDATE OF anulado_en ON cobro
WHEN OLD.anulado_en IS NOT NULL
BEGIN SELECT RAISE(ABORT, 'COBRO_YA_ANULADO'); END;

-- ── Presupuestos ────────────────────────────────────────────────────────────
CREATE TRIGGER presupuesto_no_se_borra BEFORE DELETE ON presupuesto
BEGIN SELECT RAISE(ABORT, 'PRESUPUESTO_NO_SE_BORRA'); END;
CREATE TRIGGER presupuesto_linea_alta BEFORE INSERT ON presupuesto_linea
WHEN (SELECT estado FROM presupuesto WHERE id = NEW.presupuesto_id) NOT IN ('BORRADOR','ENTREGADO')
BEGIN SELECT RAISE(ABORT, 'PRESUPUESTO_CERRADO'); END;
CREATE TRIGGER presupuesto_linea_cambio BEFORE UPDATE ON presupuesto_linea
WHEN (SELECT estado FROM presupuesto WHERE id = OLD.presupuesto_id) NOT IN ('BORRADOR','ENTREGADO')
BEGIN SELECT RAISE(ABORT, 'PRESUPUESTO_CERRADO'); END;
CREATE TRIGGER presupuesto_linea_baja BEFORE DELETE ON presupuesto_linea
WHEN (SELECT estado FROM presupuesto WHERE id = OLD.presupuesto_id) NOT IN ('BORRADOR','ENTREGADO')
BEGIN SELECT RAISE(ABORT, 'PRESUPUESTO_CERRADO'); END;
```

## 6. Vistas

```sql
-- Situación de cobro. Es la única fuente de «pendiente», «parcial» y «cobrada».
-- «Vencida» depende del día: pendiente_c > 0 AND fecha_vencimiento < :hoy, con la fecha que da el programa (así se puede probar).
CREATE VIEW v_factura_cobro AS
SELECT f.id AS factura_id, f.num_serie, f.cliente_id, f.cliente_nombre, f.fecha_expedicion, f.fecha_vencimiento,
       f.total_pagar_c,
       coalesce(c.cobrado_c, 0)                   AS cobrado_c,
       f.total_pagar_c - coalesce(c.cobrado_c, 0) AS pendiente_c,
       CASE WHEN f.total_pagar_c - coalesce(c.cobrado_c, 0) = 0 THEN 'COBRADA'
            WHEN f.total_pagar_c - coalesce(c.cobrado_c, 0) < 0 THEN 'A_DEVOLVER'
            WHEN coalesce(c.cobrado_c, 0) <> 0                  THEN 'PARCIAL'
            ELSE 'PENDIENTE' END                  AS situacion
  FROM factura f
  LEFT JOIN (SELECT factura_id, sum(importe_c) AS cobrado_c FROM cobro WHERE anulado_en IS NULL GROUP BY factura_id) c
         ON c.factura_id = f.id
 WHERE f.estado = 'EMITIDA';

-- Importes que cuentan como ventas. Descuenta lo sustituido y excluye los canjes de tiques (F3), que ya se contaron.
-- fecha_iva: periodo en que se declara. En las rectificativas es la de expedición, aunque la operación sea anterior.
CREATE VIEW v_venta AS
SELECT f.id AS factura_id, f.fecha_expedicion,
       CASE WHEN f.tipo_rectificativa IS NULL THEN coalesce(f.fecha_operacion, f.fecha_expedicion) ELSE f.fecha_expedicion END AS fecha_iva,
       f.cliente_id, f.cliente_nombre, f.cliente_id_numero,
       f.base_total_c    - coalesce(o.base_c, 0)      AS base_c,
       f.cuota_total_c   - coalesce(o.cuota_c, 0)     AS cuota_c,
       f.recargo_total_c - coalesce(o.recargo_c, 0)   AS recargo_c,
       f.base_retencion_c - coalesce(o.base_retencion_c, 0) AS base_retencion_c,
       f.retencion_c     - coalesce(o.retencion_c, 0) AS retencion_c
  FROM factura f
  LEFT JOIN (SELECT r.factura_id, sum(x.base_total_c) AS base_c, sum(x.cuota_total_c) AS cuota_c,
                    sum(x.recargo_total_c) AS recargo_c, sum(x.base_retencion_c) AS base_retencion_c, sum(x.retencion_c) AS retencion_c
               FROM factura_relacion r JOIN factura x ON x.id = r.relacionada_id
              WHERE r.clase = 'RECTIFICA' GROUP BY r.factura_id) o
         ON o.factura_id = f.id AND f.tipo_rectificativa = 'S'
 WHERE f.estado = 'EMITIDA' AND f.tipo <> 'F3';

-- Lo mismo, por tipo de IVA. Una sustitución resta el desglose de la factura sustituida.
CREATE VIEW v_venta_impuesto AS
SELECT v.factura_id, v.fecha_expedicion, v.fecha_iva, i.impuesto, i.clave_regimen, i.calificacion, i.exencion, i.tipo_bp, i.recargo_bp,
       i.base_c, i.cuota_c, i.recargo_c
  FROM v_venta v JOIN factura_impuesto i ON i.factura_id = v.factura_id
UNION ALL
SELECT v.factura_id, v.fecha_expedicion, v.fecha_iva, i.impuesto, i.clave_regimen, i.calificacion, i.exencion, i.tipo_bp, i.recargo_bp,
       -i.base_c, -i.cuota_c, -i.recargo_c
  FROM v_venta v
  JOIN factura f          ON f.id = v.factura_id AND f.tipo_rectificativa = 'S'
  JOIN factura_relacion r ON r.factura_id = f.id AND r.clase = 'RECTIFICA'
  JOIN factura_impuesto i ON i.factura_id = r.relacionada_id;

-- Último resultado conocido de cada registro. Sin resultado = pendiente de comunicar.
CREATE VIEW v_registro_situacion AS
SELECT r.id AS registro_id, r.factura_id, r.instalacion_id, r.secuencia, r.clase,
       coalesce((SELECT er.resultado FROM envio_aeat_registro er
                  WHERE er.registro_id = r.id AND er.resultado IS NOT NULL
                  ORDER BY er.envio_id DESC LIMIT 1), 'Pendiente') AS situacion
  FROM registro_facturacion r;
```

La siguiente vista debe estar **siempre vacía**. El programa la consulta al arrancar, antes de cada copia y tras restaurar; si devuelve algo, avisa y lo
deja en la auditoría.

```sql
CREATE VIEW v_incoherencia AS
SELECT f.id AS factura_id, f.num_serie, 'SIN_REGISTRO_DE_ALTA' AS problema FROM factura f
 WHERE f.procedencia = 'PROPIA' AND f.estado IN ('EMITIDA','ANULADA')
   AND NOT EXISTS (SELECT 1 FROM registro_facturacion r WHERE r.factura_id = f.id AND r.clase = 'ALTA')
UNION ALL
SELECT f.id, f.num_serie, 'SIN_PDF_ORIGINAL' FROM factura f
 WHERE f.procedencia = 'PROPIA' AND f.estado IN ('EMITIDA','ANULADA')
   AND NOT EXISTS (SELECT 1 FROM documento d WHERE d.factura_id = f.id AND d.clase = 'FACTURA')
UNION ALL
SELECT f.id, f.num_serie, 'ANULADA_SIN_REGISTRO' FROM factura f
 WHERE f.procedencia = 'PROPIA' AND f.estado = 'ANULADA'
   AND NOT EXISTS (SELECT 1 FROM registro_facturacion r WHERE r.factura_id = f.id AND r.clase = 'ANULACION');
```

La fecha que cuenta en cada informe se define en [ARCHITECTURE.md §8](ARCHITECTURE.md#8-reglas-de-cálculo).

## 7. Datos iniciales

```sql
INSERT INTO unidad (codigo, nombre, abreviatura, orden) VALUES
 ('C62','Unidad','ud.',1), ('HUR','Hora','h',2), ('DAY','Día','día',3), ('MON','Mes','mes',4),
 ('MTR','Metro','m',5), ('MTK','Metro cuadrado','m²',6), ('MTQ','Metro cúbico','m³',7),
 ('KGM','Kilogramo','kg',8), ('LTR','Litro','l',9), ('KMT','Kilómetro','km',10);

INSERT INTO forma_pago (id, nombre, codigo_en16931, texto_factura, muestra_iban, es_efectivo, dias_vencimiento, orden) VALUES
 (1,'Transferencia','30','Transferencia bancaria',1,0,30,1), (2,'Efectivo','10','Efectivo',0,1,0,2),
 (3,'Tarjeta','48','Tarjeta',0,0,0,3), (4,'Domiciliación','49','Recibo domiciliado',0,0,30,4),
 (5,'Otra','1','Según lo acordado',0,0,30,5);

INSERT INTO tratamiento_fiscal
 (codigo, nombre, clave_regimen, calificacion, exencion, tipo_bp, recargo_bp, mencion, categoria_en16931, vigente_desde, visible, orden) VALUES
 ('IVA_21','IVA 21 %','01','S1',NULL,2100,NULL,NULL,'S','2012-09-01',1,1),
 ('IVA_10','IVA 10 %','01','S1',NULL,1000,NULL,NULL,'S','2012-09-01',1,2),
 ('IVA_4','IVA 4 %','01','S1',NULL,400,NULL,NULL,'S','1995-01-01',1,3),
 ('EXENTO','Exento de IVA (formación, sanidad…)','01',NULL,'E1',NULL,NULL,
    'Operación exenta de IVA según el artículo 20 de la Ley 37/1992','E','1993-01-01',1,4),
 ('ISP','El IVA lo declara el cliente (inversión del sujeto pasivo)','01','S2',NULL,0,NULL,'Inversión del sujeto pasivo','AE','1993-01-01',0,5),
 ('IVA_21_RE','IVA 21 % + recargo 5,2 %','01','S1',NULL,2100,520,NULL,'N','2012-09-01',0,6),
 ('IVA_10_RE','IVA 10 % + recargo 1,4 %','01','S1',NULL,1000,140,NULL,'N','2012-09-01',0,7),
 ('IVA_4_RE','IVA 4 % + recargo 0,5 %','01','S1',NULL,400,50,NULL,'N','1997-01-01',0,8),
 ('UE_SERVICIO','Servicio a empresa de otro país de la UE','01','N2',NULL,NULL,NULL,'Inversión del sujeto pasivo',NULL,'1993-01-01',0,9),
 ('UE_BIENES','Venta de bienes a empresa de otro país de la UE','01',NULL,'E5',NULL,NULL,
    'Entrega intracomunitaria exenta según el artículo 25 de la Ley 37/1992','K','1993-01-01',0,10),
 ('EXPORTACION','Exportación fuera de la UE','02',NULL,'E2',NULL,NULL,
    'Exportación exenta según el artículo 21 de la Ley 37/1992','G','1993-01-01',0,11),
 ('FUERA_UE_SERVICIO','Servicio a empresa de fuera de la UE','01','N2',NULL,NULL,NULL,
    'Operación no sujeta a IVA por reglas de localización',NULL,'1993-01-01',0,12),
 ('CANARIAS_SERVICIO','Servicio localizado en Canarias, Ceuta o Melilla','08','N2',NULL,NULL,NULL,
    'Operación no sujeta a IVA por reglas de localización',NULL,'1993-01-01',0,13);
```

- Los tratamientos con `visible = 0` se ofrecen solo si el tipo de cliente lo pide. Las fechas de vigencia son orientativas para lo anterior a
  2024: el programa no emite con fechas pasadas.
- **«IVA configurable»** significa elegir qué tipos se usan y cuál es el habitual. No se pueden inventar: la AEAT rechaza los que no existen. Un cambio legal
  llega en una migración que cierra la vigencia del tipo anterior y añade el nuevo.
- **Régimen del autónomo.** La tabla vale para el régimen general. Si está en módulos o en criterio de caja, al emitir se sustituye `01` por `20` o `07` en las
  líneas `S1` ([claves](LEGAL_REQUIREMENTS.md#61-campos-del-registro-de-alta)). El régimen se guarda en `ajuste`; la clave usada queda fija en `factura_impuesto`.
- ⚠ Las ventas con recargo llevan clave `01`. La AEAT lo indica así para la factura electrónica; falta confirmarlo en el entorno de pruebas de VERI\*FACTU.
- Las categorías de la factura electrónica que faltan se completan en la fase 15.

## 8. Operaciones delicadas

### 8.1 Emitir

Todo dentro de **una sola transacción** `BEGIN IMMEDIATE`. Si algo falla, no queda ni factura, ni número gastado, ni registro.

1. Leer el borrador y comprobar que `revision` no ha cambiado.
2. Calcular importes ([reglas](ARCHITECTURE.md#8-reglas-de-cálculo)) y rellenar `factura_impuesto`.
3. Leer `serie.siguiente_numero` y componer `num_serie` (`F-2027` + `-` + `0001`).
4. Generar el XML del registro, su huella y la URL del QR.
5. Generar el PDF definitivo.
6. `UPDATE factura SET estado='EMITIDA', …` con todos los datos congelados. Los disparadores comprueban número, fecha, serie y desglose, y avanzan
   el contador.
7. Insertar `registro_facturacion`, `documento` y `auditoria`.
8. `COMMIT`.

El envío a la AEAT, la copia del PDF en la carpeta del usuario y el correo ocurren **después** y pueden fallar sin afectar a la factura.

### 8.2 Cobros cuando hay rectificativas

Las compensaciones mueven saldo entre dos facturas. No son dinero recibido y **no cuentan en los informes de cobros**.

| Caso | Asientos automáticos |
|---|---|
| Abono de −24,20 € sobre una factura de 121 € sin cobrar | En el abono: compensación −24,20 → queda a 0. En la original: +24,20 → quedan 96,80 por cobrar |
| El mismo abono, con la original ya cobrada | Ninguno: el abono queda en «a devolver» −24,20. Al devolver el dinero se registra una devolución de −24,20 |
| Rectificativa **por sustitución** de una factura de 121 € con 50 € cobrados | En la original: +71 → queda a 0. En la nueva: +50 → hereda lo ya cobrado |
| Sustitución a la baja (302,50 → 275 €) de una factura **ya cobrada** | En la original, nada. En la nueva: +302,50 → queda «a devolver» 27,50 |

Regla para programarlo, siendo `p` lo pendiente de la original y `c` lo cobrado:

- **Por diferencias**, con un abono de importe `a` (negativo): `x = min(−a, p)`. Si `x > 0`, compensación `−x` en el abono y `+x` en la original.
- **Por sustitución:** compensación `+p` en la original y `+c` en la nueva. Las que den 0 no se crean.

### 8.3 Importar el histórico

Las facturas de un programa anterior entran como borrador con `procedencia = 'IMPORTADA'`, se completa su desglose y se pasan a `EMITIDA` con su
número original. No generan registro VERI\*FACTU ni consumen números de las series nuevas. Se muestran siempre con la etiqueta «importada». Solo se
admiten hasta el día del primer registro generado por este programa: importar no puede servir para facturar sin comunicarlo.

**Para corregir una factura del programa anterior hay que importarla antes**, al menos con su cabecera y su desglose. Sin ellos, los informes no sabrían qué restar. En la versión 1.0 se traen de una en una, cuando hace falta corregirlas: importar el histórico entero no está hecho.

### 8.4 Restaurar una copia

El porqué y el flujo completo están en [ARCHITECTURE.md §12.4](ARCHITECTURE.md#124-restaurar). En la base de datos, por este orden:

1. Cerrar la `instalacion_sif` activa y crear otra con `motivo = 'RESTAURACION'`. La cadena nueva empieza en la secuencia 1.
2. Crear las series de cada año entre la copia y hoy, si faltan: pudieron usarse.
3. Facturas que ya estaban: si la AEAT las tiene de otra manera, se anota como un envío más, con el resultado que consta allí. Las que tiene anuladas se anulan aquí, con su registro.
4. Por cada factura que falte: crear el borrador con `procedencia = 'RECUPERADA'`, añadir su desglose y pasarla a `EMITIDA` con su serie, su número y su fecha
   originales. Lo que no se sabe queda vacío y se muestra como incompleto. Una rectificativa entra después de la que corrige, y ajusta los saldos como en el [§8.2](#82-cobros-cuando-hay-rectificativas).
5. Solo si la factura **no** consta en la AEAT: generar ahora su registro de alta en la cadena nueva.
6. `UPDATE serie SET siguiente_numero = …` con el último número más uno. El disparador `serie_contador` rechaza cualquier otro valor.

Reinstalar el programa sobre los datos que ya había solo necesita el paso 1, con `motivo = 'REINSTALACION'` ([cómo se detecta](ARCHITECTURE.md#14-instalación-firma-y-actualizaciones)).

### 8.5 Migraciones

- Archivos `NNN_nombre.sql` incrustados en el programa, aplicados en orden, cada uno en una transacción.
- `migracion.sha256` detecta si alguien modificó una migración ya publicada: el programa se niega a continuar.
- **Antes de migrar, siempre una copia verificada** (`ANTES_DE_ACTUALIZAR`).
- Una base de datos más nueva que el programa no se abre: se pide actualizar.
- Las migraciones nunca eliminan columnas ni tablas con datos fiscales.

### 8.6 Tamaño

Un PDF ocupa unos 40–100 KB si el logotipo se reduce al importarlo (máximo 600 px de ancho). Con 500 facturas al año son unos
50 MB anuales. Si algún día superara 1 GB, los documentos se separarían en un segundo archivo; hoy sería complejidad sin beneficio.

## 9. Comprobaciones realizadas

El SQL de las secciones 4 a 7 se ha extraído de este documento y ejecutado. Resultados reales, con SQLite 3.55.0:

**26 tablas, 37 disparadores y 5 vistas creados sin errores. 84 comprobaciones correctas, 0 fallidas.** Son estas:

| Área | Comprobaciones |
|---|---|
| Esquema (2) | esquema íntegro · todas las tablas son STRICT |
| Numeración (13) | emitir avanza el contador · no deja saltar un número · no deja repetir un número · no deja fechar hacia atrás · una factura normal no entra en la serie de rectificativas · no se factura en la serie de otro año · la segunda sí se emite · una serie usada no cambia de código · no se puede mover el contador de una serie usada · sí se puede fijar el número inicial de una serie sin usar · rechaza caracteres que la AEAT no admite en el número · puede haber varias series del mismo tipo en un año · solo una es la predeterminada |
| Inmutabilidad (16) | no se borra una factura emitida · no se cambia un importe emitido · no se cambia el cliente de una emitida · no se toca: línea · no se toca: línea (borrado) · no se toca: desglose · no se añade una línea a una emitida · la nota interna sí se puede editar · una emitida no vuelve a borrador · un borrador se descarta y se recupera · un borrador no puede tener número · no emite si el desglose no cuadra · no emite una factura completa sin el NIF del cliente · no emite una factura completa sin la dirección del cliente · mudarse no altera la factura antigua · los datos históricos del emisor no se tocan |
| Cadena VERI\*FACTU (6) | no deja romper la cadena · no deja saltar la secuencia · un registro no se modifica · un registro no se borra · sin respuesta = pendiente · cuenta el último resultado |
| Cobros (14) | recién emitida: pendiente · vence el 14/02: el 14 no está vencida y el 15 sí · cobro parcial · un cobro no se borra · un cobro no se reescribe · pulsar dos veces «Registrar» no cobra dos veces · anular un cobro devuelve el pendiente · una factura normal no puede ir en negativo · una rectificativa identifica la factura original · sustitución: la original queda a 0 y la nueva hereda lo cobrado · abono sin compensar: a devolver · abono compensado: 96,80 € por cobrar · ventas: 100 + 100 + (100-100) - 20 = 180 € · no se cobra un borrador |
| Anulación y restauración (16) | una factura con cobros no se anula · detecta una emitida sin registro ni PDF · con registro y PDF ya no hay incoherencia · solo hay un PDF original por factura · el PDF original no se modifica · detecta una anulación sin registro · anulación completa · la anulada deja de contar como venta · el número de la anulada no se reutiliza · no se «recupera» una factura sin haber restaurado · no hay dos instalaciones activas a la vez · la instalación anterior queda cerrada · tras restaurar: factura recuperada, numeración continúa y cadena nueva · una factura que no llegó a la AEAT se recupera y se registra en la cadena nueva · importa el histórico, con numeración que se repite cada año y hasta el día del cambio · no se importa una factura posterior al primer registro |
| Fichas, presupuesto y correo (6) | admite comunidades de propietarios y rechaza tipos inexistentes · un presupuesto se convierte en factura · no se factura dos veces el mismo presupuesto · una operación exenta no puede llevar tipo · lo abierto en otro programa nunca consta como enviado · base de datos íntegra al final |
| Informes con rectificativas (5) | una sustitución descuenta exactamente la factura original · ventas y retenciones no se duplican · corregir un 10 % que era 21 % deja el 10 % a cero · la corrección se declara en el trimestre en que se expide · sustituir una sustitución también cuadra |
| Ampliación para el móvil (§10), sobre una base con datos (5) | solo añade tablas: lo anterior queda idéntico · la misma operación no entra dos veces · lo que queda por revisar dice siempre por qué · un solo servicio, y con una clave de 256 bits · no admite una clave corta |
| Atomicidad (cierre brusco a mitad de emisión) (1) | tras el corte no queda nada a medias |

Esas pruebas se hicieron al diseñar. Desde la versión 1.0 están en el proyecto (`EsquemaPruebas`), sobre la base **cifrada** y con la SQLite que lleva el programa, y se repiten en cada cambio. Las cinco de la ampliación para el móvil, no: es de otra etapa.

## 10. Ampliación prevista para el móvil

**Etapa 3. No forma parte de la versión 1.** Está aquí por un motivo: demostrar que se podrá añadir sin rehacer nada. Es una migración que solo crea tablas; no cambia ninguna de las
anteriores. Se ha ejecutado sobre la base de la versión 1 con datos dentro, y los datos quedan iguales. El diseño que la usa está en
[ARCHITECTURE.md §16](ARCHITECTURE.md#16-preparado-para-el-futuro).

```sql
-- NNN_movil.sql · etapa 3
-- Una sola fila. La clave viaja en las copias, que van cifradas: sin ella, al restaurar no se podrían leer los cobros que esperan en la API.
CREATE TABLE movil_servicio (
  id          INTEGER PRIMARY KEY CHECK (id = 1),
  direccion   TEXT NOT NULL,
  credencial  TEXT NOT NULL,
  clave       BLOB NOT NULL CHECK (length(clave) = 32),
  activado_en TEXT NOT NULL
) STRICT;

CREATE TABLE movil_dispositivo (
  uid           TEXT PRIMARY KEY,
  nombre        TEXT NOT NULL,              -- «Samsung de Ana»
  emparejado_en TEXT NOT NULL,
  revocado_en   TEXT
) STRICT, WITHOUT ROWID;

-- Todo lo que llega del móvil, también lo que no se aplica. El uid lo crea el móvil y pasa a ser el del cobro.
CREATE TABLE movil_operacion (
  uid             TEXT PRIMARY KEY,
  dispositivo_uid TEXT NOT NULL REFERENCES movil_dispositivo(uid),
  tipo            TEXT NOT NULL CHECK (tipo IN ('COBRO','ANULAR_COBRO')),
  datos           TEXT NOT NULL CHECK (json_valid(datos)),   -- tal como llegó: factura, importe, fecha, forma de pago y nota
  recibida_en     TEXT NOT NULL,
  estado          TEXT NOT NULL CHECK (estado IN ('APLICADA','POR_REVISAR','DESCARTADA')),
  motivo          TEXT CHECK (motivo IN ('SUPERA_LO_PENDIENTE','POSIBLE_REPETIDO','FACTURA_NO_COBRABLE','FECHA_FUTURA')),
  resuelta_en     TEXT,
  CHECK (estado <> 'POR_REVISAR' OR motivo IS NOT NULL)
) STRICT, WITHOUT ROWID;

-- Qué se ha publicado, para subir solo lo que cambia.
CREATE TABLE movil_publicacion (
  clave        TEXT PRIMARY KEY,            -- resumen, clientes, facturas-2027, presupuestos-2027, pdf-<uid de la factura>
  version      INTEGER NOT NULL CHECK (version >= 1),
  sha256       TEXT NOT NULL CHECK (length(sha256) = 64),
  publicada_en TEXT NOT NULL
) STRICT, WITHOUT ROWID;
```

- **Repetir no duplica.** `movil_operacion.uid` y `cobro.uid` son únicos: si la misma operación llega diez veces, cuenta una.
- **Nada se aplica por la fuerza.** Un cobro del móvil pasa por el mismo caso de uso, `RegistrarCobro`, y por los mismos disparadores que uno hecho en el ordenador. Si no encaja, queda en
  `POR_REVISAR` con su motivo. Resultados exactos en [TEST_CASES.md §5](TEST_CASES.md#5-cobros-desde-el-móvil).
- **Al restaurar en otro equipo** se recogen los cobros que falten, y después se cambian la clave y la credencial y se empareja el móvil de nuevo: el ordenador anterior puede estar en otras manos.
