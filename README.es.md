<p align="center"><img src="docs/logo.png" width="96" alt="Logo de GlucoWin"></p>

<h1 align="center">GlucoWin</h1>
<p align="center"><a href="README.md">English</a> · <b>Español</b></p>

<p align="center"><b>Tu glucosa, siempre a la vista.</b></p>
<p align="center">GlucoWin es un complemento para Windows para quienes usan un MCG: tu última lectura se queda en pantalla en un pequeño overlay, encima del trabajo, los vídeos y los juegos.</p>
<p align="center">Windows 10 y 11 · Gratis y de código abierto · <a href="LICENSE">Licencia MIT</a> · Beta pública</p>

## 🧪 Beta pública: límites conocidos

> [!WARNING]
> **GlucoWin está en beta pública.** Las lecturas pueden llegar tarde o faltar, y las alertas pueden fallar. Sigue usando la app oficial de tu MCG o tu receptor. No dependas de GlucoWin para decisiones de tratamiento ni para alertas de emergencia.

Los informes son estimaciones, no resultados de laboratorio, y la ayuda se da en la medida de lo posible, sin servicio de emergencias. Lee los [límites conocidos](docs/KNOWN_LIMITATIONS.es.md) antes de confiar en él.

<p align="center"><a href="https://github.com/marhgilbm/GlucoWin/releases/latest/download/GlucoWin.exe"><b>⬇ Descargar para Windows</b></a> · <a href="https://glucowin.macuha.com/">Sitio web (en inglés)</a> · <a href="https://github.com/marhgilbm/GlucoWin/releases/latest">Notas de la versión</a></p>
<p align="center"><sub>Sin firma de código de Windows, así que Windows puede avisarte: <a href="#si-windows-o-tu-antivirus-avisan">qué hacer</a> · <a href="docs/VERIFY_DOWNLOAD.es.md">comprobar una descarga</a> · 🛡 <a href="https://www.virustotal.com/gui/url/982c63a9b2019b0c5ac760a0152c655925a63990c08851aa5cc486e4e2fd50a6/detection">Análisis de URL en VirusTotal</a></sub></p>

<p align="center"><a href="https://glucowin.macuha.com/"><img src="docs/readme/hero.png" width="640" alt="El Panel de GlucoWin con el overlay mostrando 109 mg/dL, bajando, y un minigráfico"></a></p>

## 📡 Fuentes de datos compatibles

GlucoWin lee tu glucosa del servicio al que tu sensor ya envía los datos. No se conecta al sensor directamente.

| Tu sensor o app | Qué elegir en GlucoWin |
|---|---|
| FreeStyle Libre 1, 2, 3 | **LibreLinkUp**, con una cuenta de seguidor de LibreLinkUp |
| Dexcom G6, G7, ONE | **Dexcom Share**, con la cuenta de Dexcom de quien lleva el sensor |
| Medtrum | **Medtrum EasyFollow**, con una cuenta de seguidor de EasyFollow |
| Nightscout | **Nightscout / Juggluco / xDrip+**, con la dirección y el API secret de tu sitio |

Juggluco y xDrip+ en Android, y Ottai, también usan la opción de Nightscout, y el modo demostración no necesita sensor. La [guía de configuración de fuentes](docs/SOURCES.md) (en inglés) explica cada servicio paso a paso.

## ✨ ¿Por qué GlucoWin?

| Función | Qué hace |
|---|---|
| 🩸 **Overlay siempre visible** | Tu lectura, las flechas de tendencia, el cambio y el tiempo desde la última lectura, con un minigráfico opcional, encima de todo. Doble clic para abrir el Panel. |
| 🔔 **Alarmas configurables** | Muy baja, baja, alta, muy alta, subida o bajada rápida y sin datos, con sonido, animaciones en el overlay o ambas cosas, además de periodo inactivo y posponer. |
| 👨‍👩‍👧 **Varias personas** | Sigue a tu familia, cada persona con su cuenta, su historial y sus alarmas. El overlay las muestra a todas a la vez. |
| 📊 **Panel y estadísticas** | Historial de hasta un año o todo, tiempo en rango, media, GMI y variabilidad, con los valores exactos al pasar el ratón. |
| 📈 **10 informes** | Lecturas por día, Lecturas por intervalo de fechas, GMI por día, Media por hora del día, Perfil de glucosa (AGP), Bajas y altas por día, En rango por hora del día, En rango por día de la semana, Rango diario y Distribución. |
| 🩺 **Informe para la consulta médica** | Unas pocas páginas impresas para tu cita, con vista previa página a página. |
| 🖨️ **PDF, impresión y CSV** | Imprime o guarda cualquier tarjeta en PDF, siempre en horizontal, o exporta sus cifras a CSV. |
| 🎨 **15 temas, 13 idiomas** | Temas oscuros y claros, cuatro de ellos aptos para daltonismo, y el idioma de Windows detectado automáticamente. |
| 🔒 **Datos en tu PC y controles de privacidad** | Las lecturas se guardan en tu PC. Las contraseñas y, por defecto, tu historial se cifran con tu cuenta de Windows. |
| 📱 **PhoneBox** (opcional) | Envía tu glucosa y tus alarmas a un móvil Android viejo convertido en pantalla. [Configurar PhoneBox](docs/PHONEBOX.es.md) |

<p align="center"><img src="docs/readme/features.png" width="820" alt="El overlay con la lectura, las flechas de tendencia, el cambio, el tiempo desde la última lectura y un minigráfico; y dos personas seguidas a la vez, Anna y Ben"></p>

Lee sobre cada función en la [guía de funciones](docs/FEATURES.es.md), o mira la [galería de la web](https://glucowin.macuha.com/#screenshots) (en inglés).

## 🩺 Preparar una consulta médica

El **Informe para la consulta médica** reúne en pocas páginas impresas las cifras que suele pedir tu equipo médico.

1. En el Panel, elige la persona en **Persona:** si sigues a varias personas, y pulsa **Informe para la consulta médica**.
2. En **Periodo del informe**, elige 7, 14, 30 o 90 días, o **Fechas personalizadas**.
3. **Resumen de estadísticas**, **Comparar con el periodo anterior**, **Gráfico del historial** y **Patrones diarios (AGP)** vienen marcados: unas 3 páginas.
4. Para un informe más completo, marca alguno de los siete gráficos opcionales. **Incluir los datos**, debajo de un gráfico, añade sus cifras en una tabla, por ejemplo una fila por día, mientras que **Lecturas registradas** lista cada lectura. Los gráficos opcionales, sus datos, **Lecturas registradas** y el **Glosario de términos** vienen sin marcar, y cada uno añade páginas: la vista previa muestra cuántas.
5. Escribe un nombre o déjalo vacío; con varias personas, puedes ocultarlo. Elige **Carta** o **A4**, revisa la vista previa y pulsa **Imprimir…** o **Guardar PDF…**. Los informes se imprimen siempre en horizontal.

Un informe contiene información de salud, y un PDF guardado **no está cifrado**: guárdalo en un lugar privado. Sus cifras son estimaciones para ayudar en la conversación con tu equipo médico, no un consejo médico.

<p align="center"><img src="docs/readme/shot-visit-report.png" width="820" alt="Informe para la consulta médica: las secciones a la izquierda, con dos de los siete gráficos opcionales y sus casillas Incluir los datos marcados, y una vista previa de la tabla de datos En rango por hora del día a la derecha, con los botones Imprimir y Guardar PDF"></p>

Mira un [informe de ejemplo](docs/sample-visit-report.pdf) (datos ficticios, 8 páginas, en inglés) y la [guía completa](docs/FEATURES.es.md#-preparar-una-consulta-médica).

## 🚀 Primeros pasos

1. **Descarga** `GlucoWin.exe` de la [última versión](https://github.com/marhgilbm/GlucoWin/releases/latest). No lo descargues de otras webs.
2. **Ábrelo** y lee los Términos y condiciones y la Política de privacidad. Marca las dos casillas y pulsa **Aceptar y continuar**.
3. **Instálalo o no.** Pulsa **Sí** para instalarlo para tu usuario de Windows, sin permisos de administrador: arranca con Windows y se actualiza solo. O pulsa **No** para [usarlo sin instalar](#usarlo-sin-instalar).
4. **Conecta tu fuente de datos** en la página **Fuente de datos**: elige tu servicio, inicia sesión y pulsa **Guardar y conectar**.
5. **Elige tu overlay y tus alarmas** en las páginas **Overlay** y **Alarmas**.

GlucoWin solo necesita Windows 10 u 11. La [guía de instalación](docs/INSTALLATION.es.md) tiene cada paso, con capturas.

### Si Windows o tu antivirus avisan

`GlucoWin.exe` no está firmado con un certificado de firma de código de Windows, así que tu navegador o SmartScreen pueden avisar de un editor desconocido. Ese aviso habla de reputación, no de una detección: si descargaste el archivo de la versión oficial y [lo comprobaste](docs/VERIFY_DOWNLOAD.es.md), puedes conservarlo y abrirlo. Una **detección** de Microsoft Defender u otro antivirus es distinta: no ejecutes, restaures ni permitas el archivo. [Qué hacer en cada caso](docs/INSTALLATION.es.md#si-windows-o-tu-antivirus-avisan)

### Comprueba una descarga antes de abrirla

Compara la suma SHA-256 del archivo con la de la versión y, si quieres, verifica la atestación de compilación de GitHub. [Comandos paso a paso](docs/VERIFY_DOWNLOAD.es.md)

### Usarlo sin instalar

Pulsa **No** cuando GlucoWin se ofrezca a instalarse y guarda `GlucoWin.exe` en la carpeta que quieras. La configuración y el historial se siguen guardando en `%APPDATA%\GlucoWin`, y una copia sin instalar no se actualiza sola. [Más sobre las copias portátiles](docs/INSTALLATION.es.md#usarlo-sin-instalar)

Las copias instaladas buscan actualizaciones una vez al día, preguntan primero y, desde la versión 2.9.0, solo instalan actualizaciones firmadas con la clave de publicación del responsable. [Actualizar, y pasar de GlucoPC](docs/UPDATING.es.md)

## 📚 Documentación y ayuda

| Guía | Qué contiene |
|---|---|
| [Instalación](docs/INSTALLATION.es.md) | Descarga, avisos, instalación, uso portátil, desinstalación |
| [Comprobar una descarga](docs/VERIFY_DOWNLOAD.es.md) | SHA-256, atestación de compilación de GitHub, actualizaciones firmadas |
| [Actualizar](docs/UPDATING.es.md) | Actualizaciones automáticas y a mano, volver atrás, pasar de GlucoPC |
| [Funciones](docs/FEATURES.es.md) | Cada función, informe y ajuste, con capturas |
| [Límites conocidos](docs/KNOWN_LIMITATIONS.es.md) | Lo que la beta pública no puede prometer |
| [Configurar las fuentes](docs/SOURCES.md) (en inglés) | Configuración paso a paso de cada servicio |
| [PhoneBox](docs/PHONEBOX.es.md) | Tu glucosa en un móvil Android |
| [Precisión de los cálculos](docs/dev/CALCULATION_ACCURACY.md) (en inglés) | Cómo se calculan y se prueban las cifras |
| [Compilar desde el código](docs/dev/BUILD.es.md) | Compila `GlucoWin.exe` tú mismo |
| [Ayuda de la web](https://glucowin.macuha.com/#help) (en inglés) | Preguntas frecuentes |

Haz preguntas e informa de problemas en [GitHub Issues](https://github.com/marhgilbm/GlucoWin/issues). No incluyas nunca contraseñas, datos personales, lecturas de glucosa ni capturas con información de salud. Los problemas de seguridad se informan en privado, como explica [SECURITY.md](SECURITY.md) (en inglés).

## 🔒 Privacidad y seguridad

- GlucoWin lee tus lecturas del servicio en el que inicias sesión y las guarda localmente en tu PC, en `%APPDATA%\GlucoWin`. Nunca las sube a los desarrolladores de GlucoWin ni a nadie más, y no envía datos de uso. Las lecturas solo salen de GlucoWin cuando tú eliges enviarlas a PhoneBox en tu propio PC, exportar un archivo CSV o PDF, o guardar una copia del historial.
- Solo se conecta con el servicio de glucosa que elijas, con GitHub una vez al día para buscar actualizaciones (copias instaladas; se puede desactivar) y con PhoneBox en tu propio PC si lo activas.
- Las contraseñas y, por defecto, tu historial de glucosa se cifran con tu cuenta de Windows. Las exportaciones CSV y PDF y las copias del historial no están cifradas.
- Por defecto, GlucoWin pide a Windows que deje sus ventanas fuera de las pantallas compartidas. Es un esfuerzo razonable, no una garantía.

**GlucoWin es una pantalla informativa complementaria e independiente.** No está diseñada ni pensada para diagnosticar, tomar decisiones de tratamiento, ser la monitorización principal de la glucosa ni dar alertas de emergencia. Sigue usando la app oficial de tu MCG, tu receptor o tu medidor. LibreLinkUp, Dexcom y Medtrum no ofrecen una conexión oficial para PC, así que GlucoWin entra como lo hacen sus propias apps. Los fabricantes pueden cambiarlo o bloquearlo en cualquier momento, lo que detendría lecturas y alarmas sin aviso, y puede ir en contra de sus condiciones de uso. No uses GlucoWin como tu única alarma, sobre todo de noche.

Lee la [Política de privacidad](https://glucowin.macuha.com/privacy/) y los [Términos y condiciones](https://glucowin.macuha.com/terms/) (en inglés), los [límites conocidos](docs/KNOWN_LIMITATIONS.es.md) y los [detalles de privacidad](docs/FEATURES.es.md#-privacidad-y-tus-datos).

## 💙 Apoya GlucoWin

GlucoWin es gratis y se mantiene en el tiempo libre. Cuéntanos qué funciona y qué no en [Issues](https://github.com/marhgilbm/GlucoWin/issues/new/choose) (elige **Idea o mejora** para ideas), propón mejores traducciones o dale una estrella al proyecto en GitHub. Si quieres apoyar su desarrollo, puedes [donar con PayPal](https://www.paypal.com/paypalme/marhgilca).

## 🙏 Créditos y licencia

- GlucoWin es un fork de [Jaam196/GlucoPC](https://github.com/Jaam196/GlucoPC), el GlucoPC original creado por Jaam196. Todo el mérito de la aplicación original es de ese proyecto. [Historia del proyecto](docs/UPDATING.es.md#historia-del-proyecto)
- Lo mantiene Marhgil Macuha ([marhgilbm](https://github.com/marhgilbm)).
- Inspirado en [GlucoDataHandler](https://github.com/pachi81/GlucoDataHandler), la app de Android de Michael Pach ([@pachi81](https://github.com/pachi81)), el creador original de la idea y de la forma de leer los datos de LibreLinkUp, Dexcom Share, Medtrum y Nightscout. GlucoWin no es una app oficial de GlucoDataHandler; si usas Android, usa y apoya GlucoDataHandler. ¡Muchas gracias, Michael!
- Escrito con Claude (Anthropic) y revisado por ChatGPT (OpenAI) en auditorías de seguridad, privacidad y cálculos. Estas revisiones de IA no son una certificación ni una validación clínica ([informes de las auditorías](docs/dev), en inglés; [qué cubren](docs/KNOWN_LIMITATIONS.es.md#cómo-se-revisa-el-código-y-qué-no-significa)).
- © 2026 GlucoPC contributors. [Licencia MIT](LICENSE): libre para usar, copiar, modificar y compartir. Ver también [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) (GlucoDataHandler, MIT © 2023 Michael Pach).
