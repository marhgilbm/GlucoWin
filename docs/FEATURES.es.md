# Funciones de GlucoWin

[English](FEATURES.md) · **Español** · [← README](../README.es.md)

La referencia completa de lo que hace GlucoWin. Para un resumen, mira el [README](../README.es.md). Las capturas usan datos de demostración o ficticios.

**En esta página:** [Novedades de este fork](#novedades-de-este-fork) · [Overlay](#overlay) · [Alarmas](#alarmas) · [Panel y estadísticas](#panel-y-estadísticas) · [Datos y personas](#datos-y-personas) · [Aspecto, idiomas y uso diario](#aspecto-idiomas-y-uso-diario) · [Preparar una consulta médica](#-preparar-una-consulta-médica) · [Privacidad y tus datos](#-privacidad-y-tus-datos) · [Capturas](#-capturas)

Guías relacionadas: [Configurar las fuentes](SOURCES.md) (en inglés) · [PhoneBox](PHONEBOX.es.md) · [Precisión de los cálculos](dev/CALCULATION_ACCURACY.md) (en inglés) · [Límites conocidos](KNOWN_LIMITATIONS.es.md)

## Novedades de este fork

**Informes** (una tarjeta con una lista desplegable de informes, con sus propias fechas, aparte de las de la tarjeta Estadísticas, una explicación ⓘ, cifras al pasar el ratón, ⤢ ampliar, ↓ exportar a CSV y guardar como PDF)

| | |
|---|---|
| 📅 **Lecturas por día / por intervalo de fechas** | Todas las lecturas de un día o entre dos fechas cualesquiera, sin promedios, elegidas en un calendario con los colores del tema. |
| 📈 **GMI por día** | Cómo cambia tu GMI de 14 días de un día a otro ("Datos insuficientes" si no hay lecturas suficientes). |
| 🩺 **Perfil de glucosa (AGP)** | Tu día típico: la mediana y la dispersión de tus lecturas a cada hora, el informe que usan las consultas de diabetes. |
| 📉 **Bajas y altas por día** | Cuántas veces al día la glucosa estuvo baja o alta durante al menos 15 minutos, y cuánto tiempo. |
| 🕒 **En rango por hora del día** | Barras apiladas de bajo / en rango / alto para cada hora: a qué horas suelen ocurrir las bajadas y las subidas. |
| 📆 **En rango por día de la semana** | Las mismas barras apiladas para cada día de la semana, con la media y el número de lecturas. |
| ⏰ **Media por hora del día** | La media de la glucosa de cada hora en cualquier intervalo de fechas. |
| 📶 **Rango diario** | Una barra por día de la lectura más baja a la más alta, en los colores del rango, con una marca en la media. |
| 📊 **Distribución** | Un histograma de tus lecturas por valor, con tu rango objetivo sombreado. |

**Informe para la consulta médica e impresión** (nuevo en 2.10.10, mejorado en 2.10.11 y 2.10.12)

| | |
|---|---|
| 🩺 **Informe para la consulta médica** | El botón **Informe para la consulta médica**, arriba en el Panel, prepara un informe para tu cita, con una vista previa de cada página antes de imprimirlo o guardarlo. |
| 📅 **Periodo del informe** | Los últimos 7, 14, 30 o 90 días, o fechas personalizadas. |
| ↔️ **Comparar con el periodo anterior** | Media, tiempo en rango, por debajo y por encima del rango y cobertura de datos, junto a los mismos días justo antes. |
| 🧩 **Elige las secciones** | Resumen de estadísticas (con Comparar con el periodo anterior), Gráfico del historial y Patrones diarios (AGP) vienen marcados; desmarca los que no necesites. |
| 📊 **Siete gráficos más** (nuevo en 2.10.12) | Añade cualquier gráfico de la tarjeta Informes: **GMI por día**, **Bajas y altas por día**, **En rango por hora del día**, **En rango por día de la semana**, **Media por hora del día**, **Rango diario** y **Distribución**. Vienen sin marcar. |
| 🔢 **Incluir los datos** (nuevo en 2.10.12) | Debajo de cada uno de esos gráficos, **Incluir los datos** añade las cifras del gráfico en una tabla en la página siguiente, por ejemplo una fila por día o una por hora. Las 24 filas de las tablas por hora caben en una página. |
| 🕳️ **Los huecos se ven como huecos** (nuevo en 2.10.12) | En la tabla de bajas y altas, un día sin ninguna lectura muestra guiones y **Sin datos**, para no confundirlo con un día sin bajas ni altas. Un gráfico sin lecturas en el periodo lo dice en su página. Todas las secciones de un informe usan la misma copia de tus lecturas, hasta el mismo momento, así que sus cifras coinciden. |
| 📋 **Páginas opcionales** | Tus lecturas registradas en columnas compactas, y un glosario de los términos usados, en orden alfabético. |
| ☑️ **Opciones fáciles de leer** (nuevo en 2.10.12) | Las opciones que aún no se pueden cambiar, como **Incluir los datos** con su gráfico sin marcar, se leen bien en los temas oscuros. |
| 👤 **Nombre en el informe** | Con una persona, escribe un nombre solo para este informe, o déjalo vacío. Con varias personas, el informe lleva automáticamente el nombre de la persona elegida en el Panel; marca **Ocultar el nombre de la persona** para quitarlo de las páginas y del nombre del archivo. |
| 🖨️ **Imprimir o guardar** | **Imprimir…** abre la ventana Imprimir de GlucoWin: elige la impresora, todas las páginas, la página actual o un intervalo, y el número de copias. Los informes se imprimen siempre en horizontal, en Carta o A4, y GlucoWin comprueba antes que la impresora tiene ese papel. Los nombres largos de impresora se acortan por el medio, para distinguir bien impresoras con nombres parecidos. O pulsa **Guardar PDF…**. |
| 📄 **PDF desde Historial y Estadísticas** | El botón PDF de las tarjetas Historial y Estadísticas abre la misma vista previa para el rango de esa tarjeta, y el de la tarjeta Informes hace lo mismo con el informe que se ve. |
| 📅 **Elige el periodo en la vista previa** | La vista previa de cada tarjeta empieza con lo que muestra la tarjeta, y puedes cambiarlo ahí: Historial y Estadísticas ofrecen los rangos de la tarjeta o **Fechas personalizadas**, e Informes ofrece 7, 14, 30 o 90 días o **Fechas personalizadas**, también periodos de más de un año. Cambiarlo en la vista previa nunca cambia la tarjeta. |
| 🗓️ **Calendario** | Las fechas abren un calendario con los colores de tu tema; los días con lecturas tienen un punto. Con el teclado: las flechas mueven un día o una semana, Re Pág y Av Pág un mes, Inicio y Fin el primer o el último día del mes, e Intro elige el día. |
| ⚠️ **Avisos del historial** | Si una parte del historial estaba dañada o no se pudo leer, o GlucoWin no puede comprobarlo, el informe lo dice en su primera página. |
| 🔗 **El mismo pie en cada página** | Cuándo se hizo el informe, un recordatorio de que es solo informativo, y la web de GlucoWin como enlace y código QR. |

**Panel**

| | |
|---|---|
| 🧭 **Diseño renovado** | Una columna de Estadísticas junto al Historial, con Estadísticas e Informes de tamaño parecido, y todo cabe en la ventana sin desplazarse. |
| 🍩 **Estadísticas** | Un anillo de tiempo en rango, media, GMI (% y mmol/mol), variabilidad y desviación estándar, cada una con su explicación ⓘ, con su propio periodo de 3 horas a todo. |
| 📉 **Gráfico del historial más largo** | Periodos de hasta 1 año o todo, con los periodos largos promediados de forma que las bajadas y subidas sigan viéndose. |
| 🖱️ **Cifras al pasar el ratón** | Señala cualquier gráfico para ver el valor exacto, la hora o el número de lecturas. |
| 📄 **Exportar a CSV** | Guarda las lecturas del gráfico del historial, o las cifras de cualquier informe, para Excel o tu médico. |
| 🖨️ **Imprimir o guardar en PDF** | Las tarjetas Historial, Estadísticas e Informes abren cada una una vista previa de impresión, lista para imprimir o guardar en PDF para una consulta. |
| ☰ **Menú lateral plegable** | Pliega el menú a solo iconos para tener más espacio. |
| 🖱️ **Doble clic en el overlay** | Abre el Panel directamente. |

**Datos, instalación y actualizaciones**

| | |
|---|---|
| 🗂️ **Historial durante el tiempo que quieras** | Días, meses, años o ilimitado, en lugar de 8 días fijos, en un archivo de historial más rápido. |
| 🏷️ **Nombre y logo nuevos** | GlucoPC ahora se llama GlucoWin y tiene su propio logo, para que no se confunda con el original. Un GlucoPC instalado se traslada solo, con toda su configuración y su historial ([Si vienes de GlucoPC](UPDATING.es.md#si-vienes-de-glucopc)). |
| 📦 **Instalador integrado** | Se instala en tu carpeta de usuario y aparece en las aplicaciones instaladas de Windows; sin scripts que los antivirus marquen. |
| 🔄 **Actualizaciones automáticas** | Una comprobación diaria que pregunta primero, y luego descarga, verifica e instala la versión nueva por sí sola, y vuelve a abrirse en el Panel. |
| 🔒 **Seguridad** | Actualizaciones automáticas firmadas, historial de glucosa cifrado con copia de seguridad y restauración, usuarios y tokens cifrados, comprobaciones más seguras de Nightscout y de los servidores, un historial aparte cuando cambias de cuenta, un borrado del historial que dice exactamente qué hizo, y ningún valor de glucosa, contraseña ni nombre en los registros. |
| 📖 **[Guía de configuración de fuentes](SOURCES.md)** | Configuración paso a paso de cada servicio compatible, incluido Ottai mediante Nightscout (en inglés). |

**Idiomas**

| | |
|---|---|
| 🇵🇭 **Traducción al filipino** | 13 idiomas en total, con todas las pantallas e informes nuevos traducidos. |
| 🌐 **Mejoras de idioma** | Lista de idiomas en orden alfabético, "Automático" muestra el idioma real de Windows, GlucoWin se vuelve a abrir en el idioma nuevo, y se tradujeron los textos que seguían en español. |

## Overlay

- **Flotando encima de todo**: juegos en modo ventana sin bordes, vídeos, trabajo.
- **Fácil de manejar**: se mueve arrastrando, **doble clic para abrir el Panel**, se bloquea o deja pasar los clics.
- **Muestra lo que elijas**: flecha de tendencia, delta, tiempo, IOB/COB, la otra unidad, un mini gráfico y un **reloj de 12/24 h**.
- **A tu gusto**: transparencia general y del fondo, tamaño, esquinas, colores, contorno, **tipos de letra distintos** para los números, los textos y el reloj, y tu propia **imagen de fondo**.
- **Animaciones por nivel**: cuando la glucosa baja o sube de los niveles que elijas, el overlay late, tiembla, rebota, brilla o parpadea. **Combina dos animaciones**, con color, intensidad y velocidad, y anima **solo el número** o todo el overlay.

## Alarmas

- **Muy baja, baja, alta, muy alta, sin datos, subida rápida y bajada rápida.**
- **Sonido propio** (wav/mp3), repetición, periodo inactivo y posponer.
- **Tipo de aviso por alarma**: *Sonido y animación*, *Solo sonido* o *Solo animación (sin sonido)*. La animación dura mientras siga la alarma.
- **Modo notificación (sin sonido)**: un solo ajuste cambia **todas** las alarmas a solo animación, desde *Alarmas* o el icono de la bandeja.
- **9 animaciones de alarma**: parpadeo, sirena, franjas de peligro, escáner, latido rojo, terremoto, arcoíris, borde de neón e interferencia.
- **Las alarmas de solo animación se ven aunque el overlay esté apagado**, o si lo apagas durante una alarma: se abre en su lugar una ventana de alarma sin sonido, que se cierra cuando termina la alarma.
- **Solo avisan las lecturas actuales**: una lectura con hora en el futuro (por ejemplo, por un reloj del PC mal puesto), una lectura antigua descargada más tarde o una de una conexión que acabas de cambiar nunca hace sonar una alarma ni llega al móvil. Un problema con el reloj se muestra como aviso.
- La alarma **sin datos** cuenta desde la primera lectura: no suena para una conexión que todavía no ha recibido ninguna.

## Panel y estadísticas

- **Valor actual grande** con tendencia, delta, fuente y estado de la conexión.
- **Gráfico del historial** de 3 horas a 1 año, o todo; pasa el ratón para ver el valor y la hora de cada lectura.
- **Estadísticas** con su propio periodo a elegir:
  - un **anillo de tiempo en rango** (muy alta, alta, en rango, baja, muy baja), como partes del tiempo que cubren tus lecturas; pasa el ratón para ver cuánto del periodo no tuvo datos;
  - **media, GMI** (en % y mmol/mol), **variabilidad (CV)**, **desviación estándar** y número de lecturas (también cuánto del periodo tiene datos: "80 de 90 días", o "3 de 24 h" en periodos más cortos), cada una con su explicación ⓘ. El GMI solo aparece si el periodo abarca al menos 14 días naturales y las lecturas cubren al menos el 70 % de su tiempo; si no, dice "Datos insuficientes".
- **Lecturas por día o por intervalo de fechas**: todas las lecturas entre las fechas que elijas, con un calendario en los colores del tema.
- **GMI por día**: un gráfico de líneas con el GMI de cada día de un intervalo de fechas, calculado con los 14 días naturales hasta ese día incluido, con la misma regla del 70 % ("Datos insuficientes" si no); el día de hoy se marca como parcial.
- **Media por hora del día**: una barra por cada hora del día con la media de la glucosa de esa hora en un intervalo de fechas, en los colores de los valores sobre tu rango objetivo; pasa el ratón por una barra para ver su media y el número de lecturas.
- **Perfil de glucosa (AGP)**: todas las lecturas de un intervalo de fechas puestas sobre un solo día de 24 horas: la línea de la mediana con bandas para el 50 % y el 90 % centrales de las lecturas, la misma vista que usan las consultas de diabetes; pasa el ratón para ver las cifras de cada media hora, de cuántos días y lecturas sale, y un aviso cuando es limitado (datos de menos de 2 días).
- **Bajas y altas por día**: para cada día de un intervalo de fechas, cuántas veces la glucosa estuvo por debajo o por encima de tu rango objetivo durante al menos 15 minutos; un hueco en los datos termina un episodio; pasa el ratón por un día para ver los episodios y su duración total.
- **En rango por hora del día**: una barra apilada por cada hora del día en un intervalo de fechas, como partes del tiempo, que muestra a qué horas suelen ocurrir las bajadas y las subidas.
- **En rango por día de la semana**: una barra apilada por cada día de la semana en un intervalo de fechas, como partes del tiempo, con la media y el número de lecturas al pasar el ratón.
- **Rango diario**: una barra por cada día de un intervalo de fechas desde su lectura más baja hasta la más alta, en los colores de por debajo, dentro y por encima de tu rango objetivo, con una marca en la media.
- **Distribución**: un histograma de las lecturas de un intervalo de fechas por valor (franjas de 10 mg/dL o 0,5 mmol/L, cada una con su límite inferior incluido y el superior no), en los colores de los valores, con tu rango objetivo sombreado.
- **Ampliar**: el botón ⤢ arriba a la derecha de la tarjeta **Informes** la abre en una ventana grande en el centro de la pantalla, con las mismas vistas, fechas y valores al pasar el ratón. Ciérrala, pulsa Esc o haz clic en su hueco del panel para devolverla.
- **Exportar a CSV**: el periodo del gráfico del historial, y las cifras de cada informe con el botón de descarga junto a ⤢ en la tarjeta **Informes** (las lecturas, o la tabla del gráfico, para las fechas elegidas).
- **Vista previa, PDF e impresión**: el botón PDF de las tarjetas **Historial**, **Estadísticas** e **Informes** (también en la ventana ampliada de Informes) abre una vista previa de impresión de esa tarjeta. Empieza con el rango o el informe que muestra la tarjeta; cámbialo en **Periodo del informe** (un rango, de 7 a 90 días, o **Fechas personalizadas** con una fecha de inicio y una de fin) sin cambiar la tarjeta. Elige papel Carta o A4 y, si quieres, las lecturas registradas y un glosario, y luego **Imprimir…** (la ventana Imprimir de GlucoWin: impresora, páginas y copias; siempre en horizontal) o **Guardar PDF…**. Las páginas son blancas, con colores de impresión, sea cual sea tu tema, y todas llevan el mismo pie: cuándo se hizo, un recordatorio de que es solo informativo, y la web de GlucoWin como enlace y código QR. Igual que una exportación CSV, un PDF guardado **no está cifrado**.
- **Informe para la consulta médica**: el botón de arriba del Panel. Mira [Preparar una consulta médica](#-preparar-una-consulta-médica).
- **Cabe en la ventana**: sin desplazarse en tamaños normales.

**Cómo se calculan las cifras**

- Cada lectura representa el tiempo hasta la siguiente, si esta llega en menos del doble del intervalo habitual de tus lecturas; si no, un intervalo habitual. Los huecos más largos cuentan como "sin datos", nunca como bajo, en rango o alto.
- Las partes en rango (el anillo, *En rango por hora del día* y *En rango por día de la semana*) son partes de ese tiempo cubierto, así que un sensor que envía una lectura por minuto no pesa más que uno que la envía cada 5 o 15 minutos. La media, el GMI, la variabilidad, la desviación estándar, el perfil de glucosa y el número de lecturas siguen usando cada lectura una vez.
- Ese intervalo habitual se estima a partir de tus lecturas guardadas, porque ninguna fuente de datos indica cada cuánto se registró su historial. Por eso las cifras de cobertura (la regla del 70 % del GMI, los textos al pasar el ratón y las exportaciones) se marcan como *estimadas*: los huecos regulares pueden hacer que parezca mayor de lo que fue.
- Las medias en mmol/L se convierten antes de redondear, también los puntos promediados de un gráfico de Historial largo, y las exportaciones usan la coma o el punto decimal de tu región.
- Una lectura justo al final de un periodo cuenta en el siguiente, igual en Estadísticas, GMI por día y todos los informes.
- En el perfil de glucosa, los días que se muestran son las fechas reales de las lecturas. Una media hora se marca como limitada si sus lecturas vienen de menos de 2 días, o de una sola noche cerca de medianoche.
- Todas las páginas de un informe en PDF salen de los datos de un mismo momento. Si la persona, las fechas o el historial cambian mientras se guarda, no se escribe nada y GlucoWin te pide que lo exportes de nuevo.
- Los días y las horas siguen la hora local de tu PC, con los cambios de hora: el día del cambio tiene 23 o 25 horas.
- En un informe de días completos (fechas personalizadas, o el informe para la consulta médica), "datos en 2 de 3 días" cuenta fechas del calendario: el día del cambio de hora es un día, y hoy cuenta aunque acabe de empezar.
- Un valor justo en un límite pertenece a una sola franja: tu rango objetivo incluye sus dos extremos, muy baja es por debajo de 54 mg/dL (3,0 mmol/L) y muy alta por encima de 250 mg/dL (13,9 mmol/L).
- Las versiones anteriores contaban lecturas en lugar de tiempo y usaban límites algo distintos, así que las cifras de las mismas fechas pueden diferir un poco de lo que mostraba una versión anterior.
- Estas cifras son solo informativas. No están validadas clínicamente; tu app del MCG, receptor o glucómetro sigue siendo la referencia.

## Datos y personas

- **Fuentes de datos**: LibreLinkUp, Dexcom Share, Medtrum EasyFollow, Nightscout (también el servidor web de Juggluco / xDrip+) y modo demostración. **[Guía de configuración paso a paso](SOURCES.md)** (en inglés; incluye Ottai).
- **Historial durante el tiempo que quieras**: ilimitado por defecto, o los días (mínimo 8), meses o años que elijas (*General → Datos*).
- **Varias personas a la vez** (opcional): familia, hijos, pareja… cada una con su propia cuenta o servidor, su historial y sus alarmas. El overlay las muestra a todas a la vez (una línea por persona); con el mini gráfico activado, haz clic en un nombre para ver el gráfico de esa persona (su nombre aparece subrayado). El icono de la bandeja las enumera a todas. En el Panel, **Persona:** elige de quién ves la lectura actual, el gráfico de Historial, las Estadísticas y los Informes, también sus exportaciones a PDF y CSV, y la ventana ampliada de Informes indica de quién es el informe (por ejemplo *Informes - Anna*). La lista solo aparece si hay alguien más configurado además de ti.
- **Cada lectura y cada alarma dicen de quién son**: las ventanas de alarma, las notificaciones, el icono de la bandeja y la barra lateral (plegada o abierta) indican de quién es la lectura. Las personas con nombres iguales o muy parecidos reciben etiquetas cortas que siguen distinguiéndolas.
- **Copiar la cuenta de la persona principal** (*Usar la cuenta de la persona principal* en **Personas**): la persona copiada no muestra lecturas ni da alarmas hasta que pulsas **Buscar**, eliges su paciente y pulsas **Guardar y conectar**, así nunca muestra las lecturas de la persona principal. No se pueden guardar dos personas con el mismo paciente o la misma conexión.
- **Cambiar una conexión nunca mezcla las lecturas de dos personas**:
  - Los cambios en **Fuente de datos** y **Personas** solo se aplican al pulsar **Guardar y conectar**. Si cierras la ventana o sales de la página, GlucoWin pregunta antes, y la conexión actual sigue funcionando (y avisando) mientras editas.
  - Si cambias el servicio, la cuenta, el servidor, el paciente, o la dirección, el API secret o el token de Nightscout, GlucoWin pregunta qué hacer con el historial actual: **empezar un historial nuevo** (recomendado; el anterior se queda en tu PC, sin usar), **seguir usándolo** solo si confirmas que es la misma persona, o **empezar uno nuevo y borrar el anterior** (se confirma aparte).
  - Una contraseña nueva para la misma cuenta mantiene el historial, sin preguntar.
  - **La unidad de Medtrum**: Medtrum no indica si envía mmol/L o mg/dL. Al configurar una conexión de Medtrum, GlucoWin muestra el valor que está enviando Medtrum y cómo lo leería, y pregunta si coincide con tu app de Medtrum. Puedes volver a comprobarlo o cambiarlo cuando quieras (*Unidad de los valores de Medtrum* y *Comprobar con mi app...* en **Fuente de datos**, y para cada persona en **Personas**). Hasta que la unidad esté confirmada o elegida, una conexión nueva, o una cambiada a otra cuenta o paciente, no muestra lecturas. Las conexiones creadas antes de la versión 2.10.7 siguen leyendo mmol/L y se pregunta una vez. Una unidad equivocada nunca muestra un valor falso: no muestra ninguno, y GlucoWin ofrece comprobar la unidad.
  - **LibreLinkUp y Medtrum** recuerdan a qué persona sigue la cuenta. Si la única persona de esa cuenta pasa a ser otra, GlucoWin deja de guardar lecturas y te pide elegir el paciente de nuevo; nunca las añade al historial de la primera persona. La elección se guarda antes de tomar ninguna lectura, así que guardar **Personas** en ese mismo momento o un reinicio no pueden perderla; si no se puede guardar (por ejemplo, con el disco lleno), GlucoWin lo indica y no toma lecturas de esa persona hasta que pueda. Si una conexión ya tiene lecturas pero GlucoWin no tiene guardado de qué paciente son (por ejemplo, un historial de antes de la 2.10.4), no elige por su cuenta el paciente de la cuenta: no toma nada de esa persona hasta que pulsas **Buscar**, eliges el paciente y pulsas **Guardar y conectar**, y entonces pregunta qué hacer con el historial existente (un historial nuevo y aparte es la opción por defecto). Una persona nueva, o una con el historial vacío, sigue recibiendo automáticamente el único paciente de la cuenta.
- **Borrar historial** (*General → Datos*) borra las lecturas de todas las personas de este PC, también los historiales que ya no usa ninguna conexión, y te dice exactamente qué se borró. Si un archivo está en uso, lo dice y termina más tarde, incluso después de reiniciar. Hasta que el borrado termina del todo, ese historial no guarda lecturas nuevas ni admite restauraciones, así que no se pierde nada nuevo cuando GlucoWin lo completa. Las lecturas borradas no se vuelven a descargar.
- **Copia de la configuración** (*General → Datos*): el archivo exportado no contiene contraseñas, tokens ni datos de inicio de sesión. Al importarlo, GlucoWin muestra qué va a cambiar antes de guardar nada, Una conexión importada solo usa un historial existente si se puede comprobar que es la misma cuenta y el mismo servidor; como un archivo exportado no lleva nombres de usuario, secrets ni tokens, al importarlo se empieza un historial nuevo para cada conexión, y el anterior se queda en este PC, sin usar.
- **Ver la glucosa en un móvil Android** (opcional): envía la glucosa y las alarmas a un móvil viejo convertido en pantalla con [PhoneBox](https://github.com/ersinkoc/phonebox). [Cómo se hace →](PHONEBOX.es.md)

## Aspecto, idiomas y uso diario

- **15 temas** (oscuros y claros, entre ellos cuatro temas claros aptos para daltonismo: Cielo, Niebla, Lavanda y Papel), colores, tipo de letra y **fondos personalizables**, animaciones en toda la app.
- **Tema Neón Mecha**: estilo de panel de control futurista (morado y verde neón, esquinas cortadas, hexágonos, franjas de peligro, pantalla de arranque animada y transiciones de escáner). También cambia el overlay.
- **13 idiomas**, con el idioma de Windows detectado automáticamente: español, English, português, français, Deutsch, italiano, Nederlands, polski, Türkçe, русский, 中文, 日本語, Filipino.
- **Icono en la bandeja** con el valor: clic para el *modo ajuste* rápido, clic derecho para el menú. Un valor más antiguo que *Valor antiguo tras* sale gris en el icono y en el panel rápido, y con ⌛ en la descripción emergente.
- **Arranca con Windows**, se actualiza sola y no necesita instalar nada más.

## 🩺 Preparar una consulta médica

El **Informe para la consulta médica** reúne en pocas páginas impresas las cifras que suele pedir tu equipo médico.

1. **Elige la persona** (solo si sigues a varias personas): elígela en **Persona:**, arriba en el Panel. El informe es solo de esa persona y lleva su nombre.
2. **Abre el informe**: pulsa **Informe para la consulta médica**, arriba a la derecha del Panel. Se abre una vista previa de la primera página.
3. **Elige el periodo** en **Periodo del informe**: 7, 14, 30 o 90 días, o **Fechas personalizadas**, y pulsa **Fecha de inicio** y **Fecha de fin** para elegirlas en el calendario (o usa las flechas, Re Pág y Av Pág, e Intro). Si el periodo termina hoy, hoy cuenta como un día parcial.
4. **Elige las secciones**: **Resumen de estadísticas** (con **Comparar con el periodo anterior**), **Gráfico del historial** y **Patrones diarios (AGP)** vienen marcados. Para un **informe corto**, déjalo así: unas 3 páginas. Para un **informe más completo**, marca alguno de los siete gráficos extra (**GMI por día**, **Bajas y altas por día**, **En rango por hora del día**, **En rango por día de la semana**, **Media por hora del día**, **Rango diario**, **Distribución**), y marca **Incluir los datos** debajo de un gráfico para añadir sus cifras en una tabla. **Incluir los datos** solo se puede marcar con su gráfico marcado.
5. **Páginas opcionales**: **Lecturas registradas** lista cada lectura en columnas compactas, y **Glosario de términos** explica cada cifra. **Incluir los datos** es distinto: muestra solo las cifras de un gráfico, por ejemplo una fila por día, mientras que **Lecturas registradas** lista cada lectura. Las lecturas pueden añadir muchas páginas: 14 días de un sensor que mide cada 5 minutos son unas 4000 lecturas, unas 25 páginas más. Cada gráfico extra añade una página, y sus datos al menos otra. La vista previa muestra el número de páginas antes de imprimir.
6. **Nombre y papel**: con una persona, escribe un nombre en **Nombre en el informe (opcional)** o déjalo vacío; con varias personas, marca **Ocultar el nombre de la persona** si no debe aparecer en las páginas ni en el nombre del archivo. Elige **Carta** o **A4**.
7. **Revisa la vista previa** página a página con ‹ ›, y pulsa **Guardar PDF…**, o **Imprimir…** para abrir la ventana Imprimir de GlucoWin: elige la impresora, las páginas (todas, la actual o un intervalo) y el número de copias, y pulsa **Imprimir**. Los informes se imprimen siempre en horizontal. Si la impresora no tiene el papel elegido, GlucoWin te lo dice antes de imprimir: elige otra impresora, cambia el papel en la vista previa o guarda un PDF.

**Mantén tus informes en privado**

- Un informe contiene información de salud, y un nombre si lo tiene. Un PDF guardado **no está cifrado**: guárdalo donde solo tú puedas abrirlo, y compártelo solo con quien elijas, como tu equipo médico.
- Cualquiera puede leer las páginas impresas: recógelas enseguida de una impresora compartida.
- Con varias personas, comprueba el nombre o la persona de la vista previa antes de imprimir o guardar.
- GlucoWin nunca envía un informe a ningún sitio: solo se imprime, o se guarda donde tú elijas.

El informe es un resumen para ayudar en la conversación con tu equipo médico. Sus cifras son estimaciones y no están validadas clínicamente: la app de tu MCG, tu receptor o tu glucómetro siguen siendo la referencia, y no sustituye el consejo médico.

## 🔒 Privacidad y tus datos

Este programa no transfiere información a otros sistemas en red salvo que lo pida expresamente el usuario o quien lo instala o maneja. GlucoWin solo se conecta con:

- el servicio de datos de glucosa que el usuario elige y en el que inicia sesión (LibreLinkUp, Dexcom Share, Medtrum EasyFollow o Nightscout), para leer sus propios datos de glucosa;
- PhoneBox en el mismo PC (`127.0.0.1`), solo si el usuario activa *Enviar al móvil (PhoneBox)*;
- GitHub (`api.github.com`, `github.com` y los servidores de descarga de GitHub), una vez al día cuando se abre una copia instalada, para ver si hay una versión nueva de GlucoWin, y para descargarla solo si el usuario acepta. Se puede desactivar en *General → Actualizaciones*; una copia que se usa sin instalar nunca consulta. La consulta solo lleva el número de versión de GlucoWin, sin datos personales ni de glucosa; como cualquier web, GitHub ve la dirección IP del PC.

No envía analíticas ni datos de uso. La configuración, las credenciales cifradas y el historial de glucosa se quedan en el PC del usuario, en `%APPDATA%\GlucoWin`. El historial de glucosa se cifra con la cuenta de Windows del usuario (se puede desactivar en *General → Datos*), así que solo puede leerse en ese PC y con esa cuenta. Si el cifrado no se puede usar (por ejemplo, después de que un administrador restablezca la contraseña de Windows), GlucoWin nunca pasa a texto sin cifrar sin avisar: *General → Datos → Estado del historial* y el icono de la bandeja muestran un aviso, las lecturas nuevas esperan en memoria y GlucoWin pregunta una vez si quieres guardarlas sin cifrar hasta que el cifrado vuelva a funcionar. Las alarmas siguen funcionando en cualquier caso.

**Qué significa «tus datos se quedan en tu PC»:** GlucoWin descarga tus lecturas del servicio que elegiste (que ya las tiene) y las guarda solo en tu ordenador. Nunca sube, envía ni comparte esas lecturas con nadie más: ni con los desarrolladores de GlucoWin, ni con GitHub, ni con ninguna otra empresa. Las lecturas solo salen de GlucoWin cuando tú lo eliges:

- una **exportación CSV o PDF** o una **copia del historial** (*General → Datos → Guardar copia…*) guarda un archivo donde tú elijas. Esos archivos **no están cifrados**, así que guárdalos en un lugar seguro;
- **Enviar al móvil** las pasa a PhoneBox, que se ejecuta en tu propio PC.

**Restaurar una copia** (*General → Datos → Restaurar…*) muestra primero cada persona del archivo, cuántas lecturas tiene y a dónde irán. No cambia nada hasta que confirmas, las coincidencias dudosas hay que elegirlas u omitirlas, y solo se añaden las lecturas que falten.

**Borrar el historial** (*General → Datos → Borrar historial*) quita las lecturas de este PC. Por cada historial borrado, GlucoWin guarda un archivo pequeño (`.deleted.json`) con la hora hasta la que se borraron las lecturas, para que el servicio no las vuelva a enviar; no contiene lecturas. Cuando cambias de cuenta y empiezas un historial nuevo, el anterior se queda en el PC, sin usar, hasta que lo borres: *Borrar historial* y las copias del historial lo incluyen.

**Compartir pantalla:** de forma predeterminada, GlucoWin pide a Windows que deje sus ventanas fuera de las pantallas compartidas, grabaciones y capturas (Teams, Zoom, Discord y similares; Windows 10 versión 2004 o posterior). Es un esfuerzo razonable, no una garantía: depende de Windows y de cómo capture la pantalla el otro programa, así que no siempre ocultará GlucoWin. Se desactiva en *General → Datos → Ocultar al compartir pantalla*.

El archivo de registro (`log.txt`, en la misma carpeta) ayuda a resolver problemas. Está pensado para no contener nunca valores de glucosa, contraseñas ni tokens, y se quitan de él los nombres y direcciones de correo (los registros de versiones anteriores pueden contener nombres o mensajes del servidor); puedes borrarlo en *General → Datos*. El botón *Donar con PayPal* solo abre la página de PayPal en tu navegador; GlucoWin no envía nada a PayPal.

El texto oficial es la [Política de privacidad](https://glucowin.macuha.com/privacy/) (en inglés).

## 📸 Capturas

*(Las capturas usan datos de demostración y la interfaz en inglés. Más en la [web](https://glucowin.macuha.com/#screenshots).)*

| Panel | Overlay animado |
|---|---|
| ![El Panel: lectura actual, estadísticas, historial, informes y el botón del informe para la consulta médica](readme/shot-dashboard.png) | <img src="demo.gif" alt="El overlay de GlucoWin: el número de glucosa se anima cuando la glucosa está alta"> |

| Varias personas | Ajustes del overlay |
|---|---|
| ![Seguir a varias personas: elige la persona en el Panel y todo lo que muestra la sigue](readme/shot-family.png) | ![Ajustes del overlay: tamaño, posición, colores, fuentes y el minigráfico](readme/shot-overlay-settings.png) |

*Elige la persona en el Panel: todo lo que muestra sigue a esa persona.*

| Tema Neón Mecha | Apariencia |
|---|---|
| ![GlucoWin con el tema Neón Mecha](readme/shot-theme.png) | ![Apariencia: colores, fuentes y fondos](readme/shot-appearance.png) |

**Informe para la consulta médica** (datos de ejemplo ficticios, en inglés; [PDF de ejemplo completo](sample-visit-report.pdf), 8 páginas: las secciones de siempre más dos gráficos con sus datos y el glosario)

| La ventana del informe | Página 1, guardada en PDF |
|---|---|
| ![Informe para la consulta médica: las secciones a la izquierda, con dos de los siete gráficos opcionales y sus casillas Incluir los datos marcados, y una vista previa de la tabla de datos En rango por hora del día a la derecha, con los botones Imprimir y Guardar PDF](readme/shot-visit-report.png) | ![Página 1 de un informe para la consulta médica: estadísticas de 7 días, tiempo en los rangos y comparación con los 7 días anteriores, con el pie y el código QR](readme/visit-page.png) |

**Imprimir o guardar cualquier tarjeta** (datos de ejemplo ficticios; interfaz en inglés)

| Elegir el periodo del informe de una tarjeta | La ventana Imprimir de GlucoWin |
|---|---|
| ![La vista previa de la tarjeta Historial con Fechas personalizadas elegidas y el calendario abierto para la fecha de inicio](readme/shot-print-preview.png) | ![La ventana Imprimir: la impresora, todas las páginas, la página actual o un intervalo, las copias, y el papel indicado como Carta, horizontal](readme/shot-print-window.png) |

**Informes** (datos de demostración; *Lecturas por intervalo de fechas* se ve como *Lecturas por día* a lo largo de varios días)

| **Perfil de glucosa (AGP)** | **GMI por día** | **Bajas y altas por día** |
|---|---|---|
| ![Perfil de glucosa (AGP)](reports/report-agp.png) | ![GMI por día](reports/report-gmi.png) | ![Bajas y altas por día](reports/report-lows-highs.png) |
| **En rango por hora del día** | **En rango por día de la semana** | **Media por hora del día** |
| ![En rango por hora del día](reports/report-range-by-hour.png) | ![En rango por día de la semana](reports/report-weekday.png) | ![Media por hora del día](reports/report-hour-average.png) |
| **Rango diario** | **Distribución** | **Lecturas por día** |
| ![Rango diario](reports/report-daily-range.png) | ![Distribución](reports/report-distribution.png) | ![Lecturas por día](reports/report-readings-day.png) |

---

[← Volver al README](../README.es.md) · [Todas las guías](../README.es.md#-documentación-y-ayuda)
