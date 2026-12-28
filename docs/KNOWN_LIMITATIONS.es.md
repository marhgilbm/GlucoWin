# Beta pública: límites conocidos

[English](KNOWN_LIMITATIONS.md) · **Español** · [← README](../README.es.md)

GlucoWin es una beta pública gratuita. Esta página explica lo que puede y lo que no puede prometer, para que decidas cómo usarlo con seguridad.

> [!WARNING]
> **GlucoWin está en beta pública.** Las lecturas pueden llegar tarde o faltar, y las alertas pueden fallar. Sigue usando la app oficial de tu MCG o tu receptor. No dependas de GlucoWin para decisiones de tratamiento ni para alertas de emergencia.

GlucoWin aún está en desarrollo y se mantiene en el tiempo libre del mantenedor.

- **Las lecturas pueden llegar tarde o faltar.** Dependen de tu conexión, de tu PC y de los servicios de glucosa, que pueden cambiar o bloquear su conexión sin aviso.
- **Las alertas pueden fallar.** Dependen del sonido, las notificaciones, la suspensión y la energía de Windows. Mantén activadas las alarmas de tu app oficial o tu receptor, sobre todo de noche.
- **Los informes son estimaciones,** no resultados de laboratorio.
- **La impresión** se ha comprobado con la impresora integrada de Windows *Microsoft Print to PDF*, no con todas las impresoras. Revisa la vista previa y la primera página impresa.
- **La ayuda se da en la medida de lo posible,** sin plazos de respuesta ni servicio de emergencias. En una emergencia, llama a los servicios de emergencia de tu zona.
- **Antes de usarlo,** GlucoWin te pide leer y aceptar sus [Términos y condiciones](https://glucowin.macuha.com/terms/) (en inglés; ver también la [Política de privacidad](https://glucowin.macuha.com/privacy/)). No se inicia nada hasta que aceptas.

## La app oficial de tu MCG sigue siendo la referencia

**GlucoWin es una pantalla informativa complementaria e independiente.** No está diseñada ni pensada para diagnosticar, tomar decisiones de tratamiento, ser la monitorización principal de la glucosa ni dar alertas de emergencia. Sigue usando la app oficial de tu MCG, tu receptor o tu medidor. LibreLinkUp, Dexcom y Medtrum no ofrecen una conexión oficial para PC, así que GlucoWin entra como lo hacen sus propias apps. Los fabricantes pueden cambiarlo o bloquearlo en cualquier momento, lo que detendría lecturas y alarmas sin aviso, y puede ir en contra de sus condiciones de uso. No uses GlucoWin como tu única alarma, sobre todo de noche.

Cómo se calculan las cifras se explica en [Panel y estadísticas](FEATURES.es.md#panel-y-estadísticas) y en [Precisión de los cálculos](dev/CALCULATION_ACCURACY.md) (en inglés).

El informe es un resumen para ayudar en la conversación con tu equipo médico. Sus cifras son estimaciones y no están validadas clínicamente: la app de tu MCG, tu receptor o tu glucómetro siguen siendo la referencia, y no sustituye el consejo médico.

## Informar de problemas con seguridad

Informa de problemas e ideas en [Issues](https://github.com/marhgilbm/GlucoWin/issues). No incluyas contraseñas, datos personales, lecturas de glucosa ni capturas con información de salud. Para problemas de seguridad, usa el [aviso privado](../SECURITY.md).

- 💬 **Ideas, dudas o simplemente contarnos qué tal**: abre un [Issue](https://github.com/marhgilbm/GlucoWin/issues/new/choose). Elige **Idea o mejora** para ideas, o un *issue* en blanco para dudas.
- 🐞 **Si algo falla**: abre un [Issue](https://github.com/marhgilbm/GlucoWin/issues/new/choose) diciendo tu versión de Windows, tu fuente de datos (LibreLinkUp, Dexcom, Nightscout…) y qué ha pasado. **Nunca pongas tu contraseña ni datos personales.**
- 🌍 **Traducciones**: si ves un texto raro en tu idioma, dínoslo o mejóralo tú.

Por favor, no abras una incidencia pública para un problema de seguridad. Infórmalo en privado en GitHub: pestaña **Security** → **Report a vulnerability**. Mira [SECURITY.md](../SECURITY.md).

## Cómo se revisa el código, y qué no significa

Esta aplicación se creó conversando con **Claude** (Anthropic), sin escribir el código a mano. Es una aplicación **terminada y funcional**, pero **se puede mejorar**: cualquiera puede descargarla, estudiarla, modificarla y crear su propia versión. Las mejoras, traducciones y correcciones son bienvenidas (*issues* y *pull requests*).

El código de GlucoWin lo revisa **otra IA**: **ChatGPT** (OpenAI) audita el código fuente que escribe Claude. Hasta ahora, eso son varias rondas de auditorías de seguridad y privacidad y tres rondas de auditorías de los cálculos.

**Por qué importa auditar.** GlucoWin maneja cosas delicadas: tus lecturas de glucosa, las contraseñas de tus cuentas de glucosa y cifras como el GMI y el tiempo en rango que puedes mirar para entender tu diabetes. Un fallo ahí no es solo una molestia: podría exponer tus datos o mostrar un número equivocado. Un código que funciona cuando lo pruebas puede fallar en situaciones que nadie probó, así que alguien más tiene que buscarlas a propósito.

**Por qué otra IA.** Quien escribe el código, sea una persona o una IA, suele pasar por alto las mismas cosas al revisarlo, porque lo revisa con las mismas suposiciones con las que lo escribió. Una IA entrenada de otra forma, por otra empresa, tiene otros puntos ciegos y se hace otras preguntas. Funciona como una segunda opinión de otro médico: es más útil cuando no viene del que dio la primera.

**Cómo funciona:**
1. ChatGPT revisa el código fuente y anota cada problema que encuentra.
2. Claude reproduce cada hallazgo antes de corregirlo, para no "arreglar" nada que no estuviera roto de verdad. Luego añade una prueba automática que fallaría si el problema volviera. GlucoWin tiene ya más de 20.000 de estas comprobaciones, que se ejecutan con cada cambio.
3. Las correcciones vuelven a ChatGPT en la siguiente ronda de auditoría.

Los informes son públicos en [docs/dev](dev): qué se encontró, cómo se corrigió y cómo se probó.

**Lo que esto no significa.** Estas auditorías las hace una IA, no una empresa profesional de seguridad. No son una certificación, no pueden garantizar que la app no tenga fallos y no son una validación clínica de sus cifras. GlucoWin sigue siendo una **beta pública** y una pantalla complementaria: tu app del MCG, tu receptor o tu glucómetro siguen siendo la referencia.

---

[← Volver al README](../README.es.md) · [Todas las guías](../README.es.md#-documentación-y-ayuda)
