# Instalar GlucoWin

[English](INSTALLATION.md) · **Español** · [← README](../README.es.md)

Cómo descargar, instalar, usar y desinstalar GlucoWin. Antes de abrir un archivo descargado, puedes [comprobarlo](VERIFY_DOWNLOAD.es.md).

**Requisitos:** Windows 10 u 11. No hay que instalar nada más: GlucoWin usa .NET Framework 4.8, que ya viene con Windows. No necesita permisos de administrador.

## Descargar

Descarga **`GlucoWin.exe`** de la [página de versiones](https://github.com/marhgilbm/GlucoWin/releases) ([última versión](https://github.com/marhgilbm/GlucoWin/releases/latest)).

> ⚠ **GlucoWin no tiene firma de código.** Windows SmartScreen o tu antivirus pueden avisarte al descargarlo o abrirlo. Consulta [Si Windows o tu antivirus avisan](#si-windows-o-tu-antivirus-avisan) antes de permitirlo.

### Si tu navegador bloquea la descarga

Chrome, Edge y otros navegadores basados en Chromium pueden detener la descarga porque GlucoWin «no se descarga con frecuencia». Las capturas están en inglés; en un navegador en español, los botones se llaman **Conservar** y **Conservar de todos modos**, y el texto puede variar un poco según el navegador.

1. La lista de descargas muestra un aviso de que el archivo no se descarga con frecuencia:

   <img src="browser-warning.png" width="456" alt="Aviso del navegador: GlucoWin.exe no se descarga con frecuencia">

2. Pulsa **⋯** (más opciones) junto al aviso y luego **Keep** (Conservar). Si quieres, pulsa antes **Report this file as safe** (Notificar que este archivo es seguro): cada informe ayuda a que Microsoft sepa que GlucoWin es seguro, y el aviso aparecerá menos para todos.

   <img src="browser-keep.png" width="257" alt="Menú de la descarga con Delete, Keep, Report this file as safe, Learn more y Copy download link">

3. Un cuadro te pide que te asegures de que confías en el archivo. Pulsa la flecha junto a **Delete** (Eliminar) y luego **Keep anyway** (Conservar de todos modos). «Publisher: Unknown» (editor desconocido) es normal, porque GlucoWin no está firmado. Aquí también puedes pulsar **Report this app as safe**.

   <img src="browser-keep-anyway.png" width="400" alt="Cuadro para confirmar que confías en GlucoWin.exe, con el menú de Delete abierto mostrando Keep anyway">

El archivo se guarda entonces en tu carpeta Descargas.

## Instalar

1. Descarga **`GlucoWin.exe`** de la [última versión](https://github.com/marhgilbm/GlucoWin/releases/latest). Descárgalo siempre de esta página, no de otras webs.
2. Abre `GlucoWin.exe`.
3. GlucoWin muestra primero sus **Términos y condiciones** y la Política de privacidad. Léelos, marca las dos casillas y pulsa **Aceptar y continuar**. No se inicia nada hasta que lo hagas.
4. Después, GlucoWin pregunta **«¿Instalar GlucoWin en este PC?»**. Pulsa **Sí**. GlucoWin entonces:
   - se copia en `%LOCALAPPDATA%\Programs\GlucoWin`;
   - crea accesos directos en el menú Inicio y en el escritorio;
   - arranca con Windows (aparece en *Administrador de tareas → Aplicaciones de arranque*);
   - aparece en *Configuración de Windows → Aplicaciones → Aplicaciones instaladas*.

   La copia instalada se abre sola. Puedes borrar el `GlucoWin.exe` que descargaste.
5. En **Fuente de datos**, elige tu servicio, escribe tu usuario y contraseña y pulsa **Guardar y conectar**.

> ¿Pulsaste **No**? GlucoWin funciona desde donde está y no vuelve a preguntar. Para instalarlo más tarde: **General → Inicio → Instalar en este PC → Instalar**.

## Si Windows o tu antivirus avisan

Hay dos tipos de aviso muy distintos. Trátalos de forma distinta.

**1. Avisos de «editor desconocido»: hablan de reputación, no de una detección.** Tu navegador dice que el archivo «no se descarga con frecuencia», o Windows SmartScreen dice «Windows protegió su PC». Aparecen porque `GlucoWin.exe` no está firmado con un certificado de firma de código y lo descarga relativamente poca gente. No significan que se haya encontrado nada en el archivo. Si lo descargaste de la [página de versiones](https://github.com/marhgilbm/GlucoWin/releases/latest) de este repositorio y [lo comprobaste](VERIFY_DOWNLOAD.es.md#comprueba-una-descarga-antes-de-abrirla):

- **Navegador** (Chrome, Edge y similares): pulsa **Conservar** y luego **Conservar de todos modos**. Mira [Si tu navegador bloquea la descarga](#si-tu-navegador-bloquea-la-descarga), con capturas.
- **Windows SmartScreen**: pulsa **Más información → Ejecutar de todas formas**.

**2. Una detección de Microsoft Defender u otro antivirus** (por ejemplo `Trojan:Win32/Wacatac.H!ml`). Aquí el antivirus cree que el archivo puede ser dañino. Los nombres que acaban en `!ml` vienen del aprendizaje automático, que a menudo marca por error programas nuevos y sin firma, pero eso no se puede dar por hecho con ningún archivo concreto. Así que:

1. **No ejecutes el archivo**, ni lo restaures, permitas o le añadas una excepción, aunque su suma de comprobación coincida. Que la suma coincida solo demuestra que es el archivo publicado aquí, no que sea seguro.
2. **Notifícalo** con la suma SHA-256 del archivo (la muestran los detalles del antivirus, o `Get-FileHash`, ver [Comprobar una descarga](VERIFY_DOWNLOAD.es.md)) y el nombre de la detección:
   - al fabricante del antivirus para que lo analice (Microsoft: [enviar un archivo](https://www.microsoft.com/wdsi/filesubmission); la mayoría tiene un formulario para «enviar una muestra»);
   - y aquí, en una [incidencia de GitHub](https://github.com/marhgilbm/GlucoWin/issues), solo con la suma, el nombre de la detección y la versión de GlucoWin; sin datos personales.
3. **Úsalo solo cuando ese archivo exacto quede aclarado**: el análisis del fabricante del antivirus dice que está limpio y la detección se retira. Mientras tanto, puedes [compilar GlucoWin tú mismo](dev/BUILD.es.md) desde el código.

Nunca desactives el antivirus, ni añadas una excepción para toda una carpeta, por GlucoWin.

Los comandos para comprobar un archivo, y qué demuestra cada comprobación, están en [Comprobar una descarga](VERIFY_DOWNLOAD.es.md).

## Usarlo sin instalar

También puedes usar GlucoWin directamente desde el archivo descargado, sin instalarlo (una copia "portable"):

1. La primera vez que abras `GlucoWin.exe`, acepta los Términos (marca las dos casillas y pulsa **Aceptar y continuar**). Cuando después pregunte **"¿Instalar GlucoWin en este PC?"**, pulsa **No**.
2. Guarda `GlucoWin.exe` en la carpeta que quieras, por ejemplo *Documentos* o un USB, y ábrelo desde ahí cada vez que quieras usarlo.

Conviene saber:

- **La configuración y el historial se guardan en este PC, no junto a `GlucoWin.exe`.** Van en la carpeta `%APPDATA%\GlucoWin`, la misma que usa una copia instalada. Así que si llevas GlucoWin en un USB a otro PC, tendrás que configurarlo de nuevo allí.
- **No arranca con Windows salvo que lo configures.** Abre GlucoWin y ve a **General → Inicio → Iniciar al encender el PC**. En una copia portátil nueva ese interruptor puede aparecer ya activado sin que haya nada registrado: desactívalo y vuelve a activarlo para que Windows registre esta copia. Después, deja `GlucoWin.exe` donde está: si lo mueves, lo borras o desconectas el USB, Windows no podrá iniciarlo.
- **No se actualiza sola.** Solo una copia instalada busca versiones nuevas; descarga un `GlucoWin.exe` nuevo a mano.
- **Puedes instalarlo más tarde:** **General → Inicio → Instalar en este PC → Instalar**.

## Desinstalar

*Configuración de Windows → Aplicaciones → Aplicaciones instaladas → GlucoWin → Desinstalar.* GlucoWin se cierra solo y quita el programa, los accesos directos, el arranque con Windows y su entrada en Aplicaciones instaladas.

Después pregunta si también quieres borrar de este PC tu configuración, las contraseñas guardadas y el historial de glucosa. Responde **No** (la opción por defecto) para conservarlos en `%APPDATA%\GlucoWin` por si lo vuelves a instalar, o **Sí** para borrarlos; lo borrado no se puede recuperar.

---

[← Volver al README](../README.es.md) · [Todas las guías](../README.es.md#-documentación-y-ayuda)
