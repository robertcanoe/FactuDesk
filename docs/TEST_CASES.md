# Casos de referencia

Entradas y resultados exactos para probar el programa. Los importes se han calculado con aritmética decimal y se han contrastado con las vistas de
[DATABASE_DESIGN.md](DATABASE_DESIGN.md) sobre una base de datos real. **Todos los nombres, NIF e importes son ficticios.**

Si un resultado del programa no coincide, se corrige el programa. Si el equivocado es este documento, se demuestra con las [reglas de cálculo](ARCHITECTURE.md#8-reglas-de-cálculo) y se corrige aquí.

## 1. Cálculo de una factura

«Pagar» es lo que abona el cliente. «Total» es lo que se comunica a la AEAT y va en el QR.

| Caso | Qué comprueba | Líneas: cantidad × precio, descuento, IVA | Base | Cuota | Recargo | Total | Retención | Suplidos | Pagar |
|---|---|---|---|---|---|---|---|---|---|
| C-01 | Lo más sencillo | 1 × 100,00, 21 % | 100,00 | 21,00 | — | **121,00** | — | — | **121,00** |
| C-02 | El ejemplo de [ARCHITECTURE.md §8](ARCHITECTURE.md#8-reglas-de-cálculo) | 12,5 × 48,00, −10 %, 21 %<br>1 × 89,95, 21 %<br>3 × 14,95, 4 % | 674,80 | 134,08 | — | **808,88** | 15 %: 101,22 | — | **707,66** |
| C-03 | Medio céntimo | 1 × 10,50, 21 % | 10,50 | 2,21 | — | **12,71** | — | — | **12,71** |
| C-04 | La cuota se calcula por grupo | 1 × 10,07, 21 %<br>1 × 10,07, 21 %<br>1 × 10,07, 21 % | 30,21 | 6,34 | — | **36,55** | — | — | **36,55** |
| C-05 | Precio de 100,00 € con IVA incluido | 1 × 82,6446, 21 % | 82,64 | 17,35 | — | **99,99** | — | — | **99,99** |
| C-06 | Cantidad con decimales | 2,375 × 37,50, 21 % | 89,06 | 18,70 | — | **107,76** | — | — | **107,76** |
| C-07 | Descuento con decimales | 1 × 75,00, −33,33 %, 21 % | 50,00 | 10,50 | — | **60,50** | — | — | **60,50** |
| C-08 | Exento, con retención | 1 × 150,00, Exento | 150,00 | 0,00 | — | **150,00** | 15 %: 22,50 | — | **127,50** |
| C-09 | Inversión del sujeto pasivo | 1 × 1.000,00, Inversión | 1.000,00 | 0,00 | — | **1.000,00** | — | — | **1.000,00** |
| C-10 | Venta con recargo de equivalencia | 10 × 20,00, 21 % + 5,2 % | 200,00 | 42,00 | 10,40 | **252,40** | — | — | **252,40** |
| C-11 | Comunidad de propietarios, retención del 1 % | 1 × 350,00, 21 % | 350,00 | 73,50 | — | **423,50** | 1 %: 3,50 | — | **420,00** |
| C-12 | Suplido | 1 × 300,00, 21 %<br>Tasa pagada por el cliente: 45,30 (suplido) | 300,00 | 63,00 | — | **363,00** | 15 %: 45,00 | 45,30 | **363,30** |
| C-13 | Descontar un anticipo ya facturado | 1 × 1.000,00, 21 %<br>−1 × 300,00, 21 % | 700,00 | 147,00 | — | **847,00** | — | — | **847,00** |
| C-14 | Retención del 7 % | 12 × 40,00, 21 % | 480,00 | 100,80 | — | **580,80** | 7 %: 33,60 | — | **547,20** |
| C-15 | Servicio a una empresa de otro país de la UE | 1 × 500,00, UE, servicio | 500,00 | 0,00 | — | **500,00** | — | — | **500,00** |
| C-16 | Retención solo en parte de las líneas | 1 × 200,00, 21 %<br>1 × 80,00, 21 %, sin retención | 280,00 | 58,80 | — | **338,80** | 15 %: 30,00 | — | **308,80** |
| C-17 | Devolver entera la C-12 | −1 × 300,00, 21 %<br>La tasa, en negativo: −45,30 (suplido) | −300,00 | −63,00 | — | **−363,00** | 15 %: −45,00 | −45,30 | **−363,30** |

- **C-03:** 2,205 sube a 2,21. Con redondeo bancario saldría 2,20.
- **C-04:** Línea a línea saldría 6,33.
- **C-05:** El programa avisa de que el total es 99,99.
- **C-06:** 89,0625 → 89,06.
- **C-07:** 50,0025 → 50,00.
- **C-08:** El desglose no lleva tipo ni cuota.
- **C-09:** Tipo 0 y cuota 0, informados. Mención obligatoria.
- **C-11:** Solo para algunas actividades en módulos.
- **C-12:** El suplido no entra en el total de la factura ni en el QR.
- **C-13:** Línea negativa, grupo positivo.
- **C-14:** Primeros años de actividad profesional.
- **C-15:** Sin IVA. Cliente identificado con NIF-IVA.
- **C-16:** La retención se calcula sobre 200,00.
- **C-17:** En una factura normal un suplido no puede ir en negativo; en una rectificativa, sí.

## 2. Un juego de datos completo

Ana Ejemplo Ficticio, profesional, NIF `89890001K`, retención del 15 % con empresas y comunidades. Sirve para comprobar listas, cobros e informes de una vez.

### Clientes

| Cliente | Tipo | NIF | ¿Retiene? |
|---|---|---|---|
| Estudio Norte SL | Empresa | `B12345674` | Sí |
| Marta Gil Pérez | Particular | `12345678Z` | No |
| Comunidad Sol 5 | Comunidad de propietarios | `H12345674` | Sí |
| Hotel Mar SA | Empresa | `A12345674` | Sí |

### Facturas

| Número | Expedida | Trabajo hecho | Cliente | Bases | Total | Retención | Pagar | Vence |
|---|---|---|---|---|---|---|---|---|
| F-2027-0001 | 12/01/2027 | 20/12/2026 | Estudio Norte SL | 600,00 al 21 % | 726,00 | 90,00 | 636,00 | 11/02/2027 |
| F-2027-0002 | 20/01/2027 | El mismo día | Marta Gil Pérez | 250,00 al 21 % | 302,50 | — | 302,50 | 20/01/2027 |
| F-2027-0003 | 03/02/2027 | El mismo día | Comunidad Sol 5 | 480,00 al 10 % | 528,00 | 72,00 | 456,00 | 05/03/2027 |
| F-2027-0004 | 15/02/2027 | El mismo día | Hotel Mar SA | 1.000,00 al 21 % | 1.210,00 | 150,00 | 1.060,00 | 17/03/2027 |
| F-2027-0005 | 28/02/2027 | El mismo día | Marta Gil Pérez | 120,00 exento | 120,00 | — | 120,00 | 28/02/2027 |
| F-2027-0006 (**anulada**) | 05/03/2027 | El mismo día | Estudio Norte SL | 90,00 al 21 % | 108,90 | 13,50 | 95,40 | 04/04/2027 |
| F-2027-0007 | 10/03/2027 | El mismo día | Estudio Norte SL | 300,00 al 21 % + 100,00 al 4 % | 467,00 | 60,00 | 407,00 | 09/04/2027 |
| R-2027-0001 (abono de la F-2027-0004) | 12/03/2027 | 15/02/2027 | Hotel Mar SA | −200,00 al 21 % | −242,00 | −30,00 | −212,00 | 12/03/2027 |
| R-2027-0002 (sustituye a la F-2027-0002: el IVA era el 10 %) | 06/04/2027 | 20/01/2027 | Marta Gil Pérez | 250,00 al 10 % | 275,00 | — | 275,00 | 06/04/2027 |
| F-2027-0008 | 15/04/2027 | 30/03/2027 | Hotel Mar SA | 500,00 al 21 % | 605,00 | 75,00 | 530,00 | 15/05/2027 |

### Cobros

| Factura | Fecha | Importe |
|---|---|---|
| F-2027-0002 | 20/01/2027 | 302,50 |
| F-2027-0001 | 01/02/2027 | 636,00 |
| F-2027-0005 | 28/02/2027 | 120,00 |
| F-2027-0003 | 01/03/2027 | 200,00 |
| F-2027-0004 | 20/03/2027 | 848,00 |

Compensaciones que el programa crea solo: 212,00 entre la R-2027-0001 y la F-2027-0004, y 302,50 en la R-2027-0002, que hereda lo ya cobrado.

### Resultados que debe dar el programa el 30/04/2027

**Facturado en 2027**, sin IVA y por fecha de factura:

| Mes | Importe |
|---|---|
| Enero | 850,00 |
| Febrero | 1.600,00 |
| Marzo | 200,00 |
| Abril | 500,00 |
| **Total** | **3.150,00** |

**IVA repercutido**, por la fecha que manda en cada caso:

| Periodo | Tipo | Base | Cuota |
|---|---|---|---|
| 4.º trimestre de 2026 | 21 % | 600,00 | 126,00 |
| 1.er trimestre de 2027 | 21 % | 1.850,00 | 388,50 |
| 1.er trimestre de 2027 | 10 % | 480,00 | 48,00 |
| 1.er trimestre de 2027 | 4 % | 100,00 | 4,00 |
| 1.er trimestre de 2027 | Exento | 120,00 | — |
| 2.º trimestre de 2027 | 21 % | −250,00 | −52,50 |
| 2.º trimestre de 2027 | 10 % | 250,00 | 25,00 |

- La F-2027-0001 se expidió en enero, pero su IVA es del **4.º trimestre de 2026**, cuando se hizo el trabajo.
- La F-2027-0008 se expidió en abril, y su IVA es del **1.er trimestre**.
- La R-2027-0002 corrige en el **2.º trimestre**, cuando se expide, sin tocar lo ya declarado.

**Libro de facturas**, desde enero hasta el final del trimestre que se elija. Cada factura va en el trimestre en que se declara, así que cuadra con la tabla de arriba:

| Libro | Facturas |
|---|---|
| 4.º trimestre de 2026 | F-2027-0001 |
| 1.er trimestre de 2027 | F-2027-0002, 0003, 0004, 0005, 0007 (dos filas) y 0008, y R-2027-0001 |
| 2.º trimestre de 2027 | Las anteriores, y además la F-2027-0002 en negativo y la R-2027-0002, las dos con fecha 06/04/2027 |

La F-2027-0006 no sale en ninguno: está anulada.

**Retenciones**, por fecha de factura: 1.er trimestre **342,00**; 2.º trimestre **75,00**.

**Pendiente de cobro: 1.193,00** en 3 facturas, de ellas 2 vencidas (663,00):

| Factura | Pendiente | Etiqueta |
|---|---|---|
| F-2027-0003 | 256,00 | ▲ Vencida |
| F-2027-0007 | 407,00 | ▲ Vencida |
| F-2027-0008 | 530,00 | ○ Pendiente |
| R-2027-0002 | −27,50 | ↺ A devolver |

**Cobrado en 2027: 2.106,50.** Las compensaciones no cuentan.

**Por cliente**, sin IVA:

| Cliente | Facturado | Pendiente |
|---|---|---|
| Estudio Norte SL | 1.000,00 | 407,00 |
| Marta Gil Pérez | 370,00 | — |
| Comunidad Sol 5 | 480,00 | 256,00 |
| Hotel Mar SA | 1.300,00 | 530,00 |

**Numeración:** la siguiente factura es la **F-2027-0009** y la siguiente rectificativa, la **R-2027-0003**. El número de la anulada no se reutiliza.

## 3. NIF

| Entrada | ¿Correcto? | Qué es |
|---|---|---|
| `12345678Z` | Sí | DNI |
| `00000000T` | Sí | DNI con ceros |
| `89890001K` | Sí | El que usa la AEAT en sus ejemplos |
| `12345678A` | **No** | Letra equivocada |
| `1234567Z` | **No** | Falta una cifra |
| `X1234567L` | Sí | NIE |
| `Y1234567X` | Sí | NIE |
| `Z1234567R` | Sí | NIE |
| `B12345674` | Sí | Sociedad limitada |
| `B12345678` | **No** | Dígito de control equivocado |
| `H12345674` | Sí | Comunidad de propietarios |
| `Q1234567D` | Sí | Organismo público: el control es una letra |
| `Q12345674` | **No** | Organismo con control numérico |

- Se aceptan minúsculas, espacios y guiones, y se guardan limpios: `12.345.678-z` → `12345678Z`.
- El dígito de control es la comprobación habitual, no una norma publicada por la AEAT. **Avisa, pero quien decide es el [censo](LEGAL_REQUIREMENTS.md#610-comprobar-el-nif-de-un-cliente).** En las letras `C`, `D`, `F`, `G`, `J`, `U` y `V` se admite cifra o letra.
- Un NIF de otro país de la UE sigue la tabla del documento de [validaciones de la AEAT](LEGAL_REQUIREMENTS.md#13-fuentes), nota 1.

## 4. QR y registro

| Entrada | URL esperada |
|---|---|
| Ejemplo oficial de la AEAT, número `12345678&G33` | `https://prewww2.aeat.es/wlpl/TIKE-CONT/ValidarQR?nif=89890001K&numserie=12345678%26G33&fecha=01-01-2024&importe=241.4` |
| La factura de C-02, número `F-2027-0001` | `https://www2.agenciatributaria.gob.es/wlpl/TIKE-CONT/ValidarQR?nif=89890001K&numserie=F-2027-0001&fecha=15-01-2027&importe=808.88` |
| El abono R-2027-0001 | `https://www2.agenciatributaria.gob.es/wlpl/TIKE-CONT/ValidarQR?nif=89890001K&numserie=R-2027-0001&fecha=12-03-2027&importe=-242.00` |

- **Huella:** los tres vectores oficiales están en [LEGAL_REQUIREMENTS.md §6.2](LEGAL_REQUIREMENTS.md#62-huella).
- **XML:** el registro completo de C-02 está en [ARCHITECTURE.md §9](ARCHITECTURE.md#registro-de-alta-de-ejemplo), validado contra el esquema oficial.
- **Caracteres:** un cliente llamado `Muñoz & Hijos, S.L.` debe dar un XML válido, con `&amp;` y en UTF-8. No afecta a la huella, porque el nombre no forma parte de ella.

## 5. Cobros desde el móvil

Para las etapas 3 y 4. **La versión 1 no lleva nada de esto.** Parten del juego de datos de §2, el 30/04/2027, con 1.193,00 pendientes. Cada caso empieza de cero.

| Caso | Qué pasa | Qué hace el ordenador | Cómo queda la factura | Pendiente total |
|---|---|---|---|---|
| M-01 | El móvil marca como cobrada la F-2027-0007: 407,00 | Se aplica solo | F-2027-0007: 0,00, cobrada | 786,00 |
| M-02 | Lo mismo, pero se corta la red y llega tres veces | Cuenta una sola vez | F-2027-0007: 0,00, cobrada | 786,00 |
| M-03 | El móvil apunta un cobro parcial de 100,00 en la F-2027-0008 | Se aplica solo | F-2027-0008: 430,00, parcial | 1.093,00 |
| M-04 | La F-2027-0007 se apunta cobrada en los dos sitios | **Por revisar:** supera lo pendiente | F-2027-0007: 0,00, cobrada | 786,00 |
| M-05 | 100,00 de la F-2027-0008 en el ordenador, y otros 100,00 en el móvil al día siguiente | **Por revisar:** posible repetido | F-2027-0008: 430,00, parcial | 1.093,00 |
| M-06 | Igual, y el usuario responde «Es otro cobro» | Se aplica al confirmarlo | F-2027-0008: 330,00, parcial | 993,00 |
| M-07 | 100,00 en el ordenador y 130,00 en el móvil, de la F-2027-0008 | Valen los dos | F-2027-0008: 300,00, parcial | 963,00 |
| M-08 | El móvil apunta 300,00 en la F-2027-0003, que debe 256,00 | **Por revisar:** supera lo pendiente | F-2027-0003: 256,00, parcial | 1.193,00 |
| M-09 | El móvil cobra la F-2027-0006 antes de saber que se anuló | **Por revisar:** esa factura no se puede cobrar | F-2027-0006: — | 1.193,00 |
| M-10 | El móvil cobra la F-2027-0007 sin saber que se sustituyó por la R-2027-0003 | **Por revisar:** supera lo pendiente. Se propone la factura nueva | F-2027-0007: 0,00, cobrada<br>R-2027-0003: 407,00, pendiente | 1.193,00 |
| M-11 | El móvil deshace su propio cobro de 407,00 | El cobro queda anulado, no borrado | F-2027-0007: 407,00, pendiente | 1.193,00 |
| M-12 | El reloj del móvil va adelantado: cobro del 15/05/2027 | **Por revisar:** fecha futura | F-2027-0008: 530,00, pendiente | 1.193,00 |
| M-13 | Se restaura una copia hecha antes de dos cobros del móvil, de 407,00 y 100,00 | Se piden otra vez y se aplican una sola | F-2027-0007: 0,00, cobrada<br>F-2027-0008: 430,00, parcial | 686,00 |
| M-14 | Cuatro cobros del móvil llegan en cualquier orden, y algunos repetidos | Siempre el mismo resultado (probados los 24 órdenes) | F-2027-0003: 200,00, parcial<br>F-2027-0007: 0,00, cobrada<br>F-2027-0008: 300,00, parcial | 500,00 |

- La regla está en [ARCHITECTURE.md §16](ARCHITECTURE.md#165-conflictos-y-duplicados). Se ha ejecutado sobre el SQL del diseño, con su [ampliación](DATABASE_DESIGN.md#10-ampliación-prevista-para-el-móvil).
- «Posible repetido»: mismo importe, misma factura y 3 días o menos de diferencia, con un cobro apuntado en el ordenador.
- «Por revisar» **no cambia ningún importe** hasta que el usuario decide.
