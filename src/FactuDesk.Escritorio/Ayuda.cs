namespace FactuDesk.Escritorio;

/// <param name="Parrafos">Frases cortas. Lo mismo que se diría de palabra.</param>
public sealed record TemaAyuda(string Clave, string Titulo, IReadOnlyList<string> Parrafos);

/// <summary>La ayuda que se abre con F1. Es también el índice del manual (docs/MANUAL.md).</summary>
public static class Ayuda
{
    public static IReadOnlyList<TemaAyuda> Temas { get; } =
    [
        new("inicio", "Lo básico",
        [
            "Para hacer una factura: pulsa «+ Nueva factura» (o Ctrl+N desde cualquier sitio), elige el cliente, escribe qué has hecho y cuánto vale, y pulsa «Vista previa y emitir».",
            "Mientras escribes se guarda sola como borrador. Un borrador se puede cambiar o descartar. Una factura emitida, no: queda guardada para siempre.",
            "En Inicio ves cuánto has facturado (sin IVA), cuánto te deben y qué tienes pendiente de hacer.",
            "Atajos: Ctrl+N nueva factura · Ctrl+B buscar · Ctrl+Intro vista previa · Ctrl+P imprimir · Esc volver · F1 ayuda.",
        ]),
        new("facturas", "La lista de facturas",
        [
            "Busca por número, cliente, NIF, concepto o importe: escribe y la lista se va filtrando.",
            "Se ven las del año que elijas arriba a la derecha. «Pendientes» y «Vencidas» enseñan las de todos los años.",
            "Pulsa el título de una columna para ordenar. Otra vez, y se ordena al revés.",
            "En los tres puntos de cada fila están el PDF, imprimir, enviar, registrar un cobro, corregirla o hacer otra igual.",
            "La columna «Cobro» dice si te han pagado. La columna «Hacienda», si la factura ya está comunicada. Son cosas distintas.",
        ]),
        new("editor", "Escribir una factura",
        [
            "La fecha de la factura es siempre la del día en que la emites: lo exige la ley. Si el trabajo fue otro día, indícalo en «¿Cuándo se hizo el trabajo?».",
            "Escribe los precios sin IVA. Si tienes el precio final, pulsa los tres puntos de la línea y «Escribir el precio con IVA».",
            "En cantidad y precio puedes escribir cuentas: 3*14,95. Y las fechas, como quieras: 15-1-27, 15/1, 15 de enero o ayer.",
            "Con el teclado: Tab pasa a la casilla siguiente, e Intro en el precio crea otra línea.",
            "Si repites a menudo un trabajo, guárdalo desde los tres puntos de la línea: la próxima vez aparecerá al escribir las primeras letras.",
            "En «Más opciones» están la retención, los suplidos (lo que has pagado por cuenta del cliente, sin IVA) y tu nota interna, que no sale en la factura. Si no encuentras el IVA que necesitas, marca «Ver todos los casos de IVA».",
        ]),
        new("emitir", "Emitir",
        [
            "Emitir es darle número, guardarla para siempre y comunicarla a Hacienda. Desde ese momento no se puede cambiar ni borrar.",
            "Si falta algo, el programa lo dice a la derecha y no deja seguir. Lo que sale en ámbar es solo un aviso.",
            "Sin internet puedes emitir igual. La factura es válida y se comunicará sola cuando vuelva la conexión.",
        ]),
        new("detalle", "Una factura emitida",
        [
            "El PDF que ves es el que se guardó al emitirla. Imprimirlo o enviarlo otra vez da siempre el mismo.",
            "Si hay un error, pulsa «Corregir». El programa pregunta qué ha pasado y hace lo que manda la ley: una factura rectificativa o una anulación. La original se conserva.",
            "¿La hiciste con tu programa anterior? Búscala por su número. Al no encontrarla, pulsa «Es de mi programa anterior y la quiero corregir» y cópiala. No se vuelve a comunicar a Hacienda.",
            "Si te pagan una parte, registra el cobro con ese importe. El resto sigue pendiente.",
            "Si has apuntado un cobro que no era, anúlalo desde el historial. Queda tachado, con el motivo.",
            "«A devolver» quiere decir que el cliente ha pagado de más, casi siempre porque ya había pagado lo que devuelve. Cuando le des su dinero, pulsa «Registrar devolución».",
        ]),
        new("clientes", "Clientes",
        [
            "Lo primero es decir qué es tu cliente: de eso dependen el IVA, la retención y las normas de cobro.",
            "«Este cliente me retiene IRPF»: márcalo si es una empresa o un autónomo que te descuenta la retención. Un particular nunca retiene.",
            "Si un cliente lleva siempre otro IVA, elígelo en su ficha y saldrá solo en sus facturas: obras en las que lo declara él, tiendas con recargo, empresas de otros países. Antes de la primera, habla con tu asesor.",
            "A un particular no se le puede mandar la factura por correo sin que lo haya aceptado. El programa te ayuda a pedírselo.",
            "Un cliente con facturas no se borra: se archiva. Si te pide que elimines sus datos, usa «Ha pedido que borre sus datos».",
        ]),
        new("presupuestos", "Presupuestos",
        [
            "Se escriben igual que las facturas. Al entregarlo se guarda el PDF que recibe el cliente.",
            "Si te pide un cambio, edítalo y vuelve a entregarlo: será la revisión 2, y la primera se conserva.",
            "Cuando te lo acepte, pulsa «Aceptado» y después «Hacer factura». Se copia todo; tú solo revisas.",
        ]),
        new("articulos", "Productos y servicios",
        [
            "Guarda aquí lo que facturas a menudo. Al escribir una factura, con dos letras te lo propondrá con su precio y su IVA.",
            "Cambiar un precio no afecta a las facturas ni a los presupuestos que ya has hecho.",
        ]),
        new("informes", "Informes",
        [
            "Elige el periodo arriba a la derecha. Todos se pueden guardar en Excel.",
            "«IVA» y «Retenciones» sirven para las declaraciones trimestrales. Solo incluyen tus ventas: faltan tus gastos.",
            "«Libro de facturas» es el libro registro que pide Hacienda, en su formato oficial. Puedes dárselo a tu asesor.",
        ]),
        new("hacienda", "Hacienda y VERI*FACTU",
        [
            "Cada factura que emites se comunica a la Agencia Tributaria en el momento. Por eso lleva un código QR: con él, tu cliente puede comprobar que está declarada.",
            "Para comunicarlas hace falta tu certificado digital, instalado y sin caducar: sin él no se pueden emitir facturas reales. El programa solo lo usa: no lo copia ni lo guarda.",
            "Sin conexión, o si Hacienda no responde, se vuelve a intentar solo cada hora. No tienes que hacer nada y puedes seguir facturando.",
            "Si Hacienda pide revisar una factura, ábrela: te diremos qué ocurre y qué puedes hacer.",
        ]),
        new("certificado", "Cómo conseguir el certificado digital",
        [
            "Es gratis. Lo da la Fábrica Nacional de Moneda y Timbre (FNMT), en www.sede.fnmt.gob.es, «Certificado de ciudadano».",
            "1. Pídelo desde este mismo ordenador: te darán un código.",
            "2. Acredita quién eres: con el móvil y la aplicación de la FNMT, con tu DNI electrónico o en una oficina de la Seguridad Social o de Hacienda, con cita.",
            "3. Descárgalo desde el mismo ordenador. Se instala solo en Windows, y aquí aparecerá en la lista.",
            "Si ya lo tienes en un archivo, haz doble clic en él y sigue los pasos para instalarlo en Windows. Guarda ese archivo en un sitio seguro.",
            "Dura cuatro años. Un mes antes de que caduque, el programa te avisará: renuévalo antes, porque se hace por internet sin ir a ninguna oficina. Con él caducado no podrás facturar.",
        ]),
        new("impuestos", "Impuestos",
        [
            "Estas respuestas deciden la retención y el IVA que el programa pone solo. En cada factura los puedes cambiar.",
            "Si acabas de empezar y no tuviste otra actividad profesional el año anterior, la retención es del 7 % ese año y los dos siguientes. Después pasa al 15 % sola.",
            "Si dudas, marca «No lo sé»: queda apuntado para preguntárselo a tu asesor.",
        ]),
        new("numeracion", "Numeración",
        [
            "Las facturas van seguidas y sin huecos. El número lo pone el programa al emitir.",
            "Cada año empieza de nuevo en el 1, con el año dentro del número. No tienes que hacer nada el 1 de enero.",
            "Una numeración que ya se ha usado no se puede cambiar. Si necesitas otra, por ejemplo para un segundo local, crea una nueva.",
        ]),
        new("correo", "Correo",
        [
            "Conecta tu cuenta y enviarás las facturas sin salir del programa. La contraseña la guarda Windows, cifrada; en la base de datos no está.",
            "Gmail, Yahoo y Apple piden una «contraseña de aplicación», que se crea en su web. La tuya de siempre no funciona aquí.",
            "Si prefieres no conectar nada, al enviar elige «Abrir en mi programa de correo».",
        ]),
        new("copias", "Copias de seguridad",
        [
            "Tus facturas están solo en este ordenador. Si se rompe o te lo roban, lo único que te salva es una copia en otro sitio y la hoja de recuperación.",
            "Ten dos USB y ve turnándolos: guarda siempre uno fuera de casa. Guarda también fuera una de las dos hojas.",
            "Si al cerrar no está el USB, la copia se queda en este ordenador y sale sola cuando lo conectes.",
            "Las copias van cifradas. Quien encuentre el USB no puede abrirlas sin la hoja, y tú tampoco: no la pierdas.",
            "De vez en cuando pulsa «Comprobar una copia»: la abre con tu hoja y te dice si está bien, sin cambiar nada.",
            "La ley obliga a conservar las facturas. No tires las copias antiguas aunque cambies de programa.",
        ]),
        new("restaurar", "Después de recuperar una copia",
        [
            "La copia tiene lo que había ese día. Lo que hiciste después hay que recuperarlo antes de seguir, para no repetir un número de factura.",
            "Primero, el programa pregunta a Hacienda qué facturas tuyas tiene y las trae. Si alguna que ya estaba se arregló o se anuló después de la copia, la deja igual que allí.",
            "Después te dice si falta algún número, porque Hacienda no guarda las facturas que rechaza, y te pregunta si hiciste alguna más. Mira en tus correos enviados, en la carpeta Facturas o pregunta a tus últimos clientes.",
            "La que falte la escribes con el número y la fecha que tiene el papel. Si es una rectificativa, te pregunta qué factura corrige.",
            "Los cobros de después de la copia hay que volver a apuntarlos. Y mira los borradores y los presupuestos aceptados: puede que ya los hubieras convertido en factura.",
        ]),
        new("seguridad", "Seguridad",
        [
            "Los datos del programa y las copias están cifrados. Quien se lleve el USB no puede leerlos.",
            "Los PDF que se dejan en tu carpeta Facturas no van cifrados: están ahí para que los abras con cualquier programa. Lo mismo pasa con lo que exportes. Si el ordenador puede perderse, activa el cifrado de Windows (BitLocker o «Cifrado de dispositivo»).",
            "El PIN evita que alguien que se siente en tu ordenador vea tus facturas. Es opcional.",
            "Si olvidas el PIN, la hoja de recuperación lo quita.",
            "«Comprobar mis datos» repasa que nadie haya cambiado ninguna factura por fuera del programa.",
        ]),
        new("configuracion", "Configuración",
        [
            "Cada línea dice cómo está. Lo que está en ámbar necesita tu atención.",
            "Si cambias tus datos, se usan en las facturas nuevas. Las ya emitidas no cambian: siguen como eran.",
        ]),
    ];

    public static TemaAyuda De(string clave) => Temas.FirstOrDefault(t => t.Clave == clave) ?? Temas[0];
}
