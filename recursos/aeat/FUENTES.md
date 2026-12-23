# Esquemas y servicios de la AEAT

Copias exactas de los archivos oficiales, descargadas el **23 de diciembre de 2026**. No se editan. El programa los lleva dentro y valida con ellos cada registro antes de guardarlo.

Una prueba automática comprueba las sumas. Si la AEAT publica una versión nueva, se descarga, se actualiza esta tabla y se revisa el módulo fiscal.

| Archivo | Para qué | SHA-256 |
|---|---|---|
| [`SuministroInformacion.xsd`](https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tike/cont/ws/SuministroInformacion.xsd) | Tipos comunes y registros de alta y anulación | `ee4c1655175644de44c4c25055ffeb8e5f4bb4bc3834ce8254d4222ef18c8aa1` |
| [`SuministroLR.xsd`](https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tike/cont/ws/SuministroLR.xsd) | Mensaje de envío | `cbdac8d427cc5ab5d77ca48974cab0f35d6bb819c4c66db361681e3710aeba36` |
| [`RespuestaSuministro.xsd`](https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tike/cont/ws/RespuestaSuministro.xsd) | Respuesta a un envío | `82acf80f785643caac13087aae66808ed721a13f08ca5218cf8ae81b695549ef` |
| [`ConsultaLR.xsd`](https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tike/cont/ws/ConsultaLR.xsd) | Mensaje de consulta | `bf2cdb8fc4b95b291757a72b76d8fffca06a6d30d9329122ca2fd6b2d5f8f1b1` |
| [`RespuestaConsultaLR.xsd`](https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tike/cont/ws/RespuestaConsultaLR.xsd) | Respuesta a una consulta | `de35063acb8d9ba0d6ae51acc6b595de9c2b12333250e95e13108ef5f2670d45` |
| [`SistemaFacturacion.wsdl`](https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tike/cont/ws/SistemaFacturacion.wsdl) | Direcciones y operaciones del servicio (`tikeV1.0`) | `05919120708ff7650612fa6683c9336eaf919335d9a4db10e86759190af48602` |
| [`VNifV2Ent.xsd`](https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/burt/jdit/ws/VNifV2Ent.xsd) | Comprobar el NIF de un cliente: petición | `b37fa768b5b610d9490e78ede4122d5d4a0145db0085cf91542fbe9dc8a3c661` |
| [`VNifV2Sal.xsd`](https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/burt/jdit/ws/VNifV2Sal.xsd) | Comprobar el NIF de un cliente: respuesta | `98f483eee177f2a5ed60beb28ace387c0668b65c64f82842d930b27f0b17df90` |
| [`VNifV2.wsdl`](https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/burt/jdit/ws/VNifV2.wsdl) | Dirección del servicio de comprobación de NIF | `af08b2a7d5e60877a0552e30860b4b3255d13eb476102f83f85e528b98195262` |

`xmldsig-minimo.xsd` **no es de la AEAT**: declara el único elemento del esquema de firma del W3C al que se refiere `SuministroInformacion.xsd`, para no tener que descargarlo de internet. VERI\*FACTU no exige firmar los registros.

Los documentos que explican cómo usarlos, con la versión que se ha leído de cada uno, están en [LEGAL_REQUIREMENTS.md §6](../../docs/LEGAL_REQUIREMENTS.md#6-especificación-verifactu-para-implementar).
