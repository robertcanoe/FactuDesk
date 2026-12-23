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

## Documentos que explican cómo usarlos

No se copian aquí: se enlazan. Con la suma se sabe si la AEAT los ha cambiado desde el **23 de diciembre de 2026**, y qué versión se siguió al programar. Lo que dicen está resumido en [LEGAL_REQUIREMENTS.md §6](../../docs/LEGAL_REQUIREMENTS.md#6-especificación-verifactu-para-implementar).

| Documento | Versión | SHA-256 |
|---|---|---|
| [Validaciones y errores](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/Validaciones_Errores_Veri-Factu.pdf) | 1.2.2 | `426eb926fc098a36a163f66ca5f40d9e0847ca23300bbe5008979832d3513440` |
| [Descripción de los servicios web](https://sede.agenciatributaria.gob.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/Veri-Factu_Descripcion_SWeb.pdf) | 1.0.3 | `b3570f6a308ce98a5f52001a0dc427310ad6cf7bccd60a9ee98720a59e553c02` |
| [Huella de los registros](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/Veri-Factu_especificaciones_huella_hash_registros.pdf) | 0.1.2 | `f4334c254bb875b417247b54315199f89d75a8c4814dfd1e86efec562653d7de` |
| [Código QR y cotejo](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/DetalleEspecificacTecnCodigoQRfactura.pdf) | 0.5.0 | `f86b3c260d8a4963dbc18c5007732b53199156c5d1db63242e68db71501b49eb` |
| [Preguntas de desarrolladores](https://sede.agenciatributaria.gob.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/FAQs-Desarrolladores.pdf) | 1.4 | `43ccc2ff0900beb92e60ee90c9aa2990fa3af1cce1c81a60930670e044eb5bba` |
| [Ejemplos de declaración responsable](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/EjemplosDeclaracionResponsable.pdf) | 16-06-2025 | `1b8ce1de0593030952b650dee241fe1f449df841d1c3cd0c627a0f188214c063` |
| [Comprobación de NIF (`VNifV2`)](https://sede.agenciatributaria.gob.es/static_files/Sede/Biblioteca/Manual/Tecnicos/WS/030_036_037/Manual_Tecnico_WS_Masivo_Calidad_Datos_Identificativos.pdf) | 1.8 | `6069b454fe0132be9431d76947ea9ce8b5e404384d2a1f6cac962ddb9ad8e08c` |
