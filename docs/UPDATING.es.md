# Actualizar GlucoWin

[English](UPDATING.md) · **Español** · [← README](../README.es.md)

Cómo se actualiza GlucoWin solo, cómo actualizarlo a mano, qué saber antes de volver a una versión anterior y cómo se traslada una instalación de GlucoPC.

## Actualizar a una versión nueva

**Automático (copias instaladas de todas las versiones de GlucoWin, y GlucoPC 2.6.3 y posteriores):** la primera vez que GlucoWin se abre cada día, consulta las versiones publicadas de este proyecto en GitHub (si dejas GlucoWin abierto varios días, vuelve a consultar la próxima vez que se abra). Si hay una nueva, te pregunta; si dices que no, vuelve a preguntar en la consulta del día siguiente. Pulsa **Sí** y la descarga, la comprueba, la instala y vuelve a abrirse. Puedes desactivar la comprobación diaria, o comprobar al momento, en **General → Actualizaciones**. Una copia que usas sin instalar no busca actualizaciones ni tiene la sección *Actualizaciones*: descarga las versiones nuevas a mano.

- **GlucoWin 2.9.0 y posteriores** solo instalan una actualización que lleva una firma válida hecha con la clave de publicación del responsable, y cuyo tamaño y suma SHA-256 coinciden. Una versión sin firma solo se anuncia, con un enlace para descargarla a mano; una cuya firma, tamaño o suma no coincide se rechaza y no se instala.
- **Las versiones anteriores** aún no tienen la clave de publicación, así que se actualizan como siempre: comparando la suma SHA-256 publicada con la versión. Eso detecta una descarga dañada, pero no una versión cambiada por alguien que se hiciera con la cuenta de GitHub. A partir de 2.9.0, la firma protege cada actualización siguiente. Con una versión anterior puedes actualizar a mano, con una descarga que hayas [comprobado](VERIFY_DOWNLOAD.es.md#comprueba-una-descarga-antes-de-abrirla).

**A mano:**

1. Descarga el nuevo `GlucoWin.exe`, [compruébalo](VERIFY_DOWNLOAD.es.md#comprueba-una-descarga-antes-de-abrirla) y ábrelo. No hace falta cerrar GlucoWin antes.
2. GlucoWin pregunta **«Hay una versión nueva de GlucoWin… ¿Actualizar ahora?»** y muestra la versión instalada y la nueva. Pulsa **Sí**.

GlucoWin cierra la copia abierta, sustituye la versión instalada y abre la nueva. Tu configuración, tus cuentas, tu historial y tu elección de arranque con Windows se conservan. Puedes comprobar la versión en **General → Acerca de**.

> Si abres un `GlucoWin.exe` de la misma versión que la instalada (o más antigua), no pregunta nada: simplemente abre el GlucoWin instalado. GlucoWin nunca sustituye una versión más nueva por una más antigua.

> **No uses una versión antigua con los mismos datos.** Las versiones anteriores a la 2.10.4 no conocen los nuevos registros de historiales y pacientes, y podrían mostrar o añadir lecturas en el historial equivocado. Si tienes que volver atrás, haz antes una copia del historial (*General → Datos*) y usa la versión antigua con otra carpeta de datos. GlucoWin no puede impedir que un programa antiguo ignore estos registros.
>
> **Volver de la 2.10.9 a la 2.10.8:** los ajustes y los historiales siguen funcionando, pero la 2.10.8 no conoce dos ajustes nuevos. Una persona que aún espera a que elijas su paciente después de *Usar la cuenta de la persona principal* empezaría a leer enseguida con la cuenta copiada, y las claves de los widgets de PhoneBox vuelven a numerarse por posición, así que después de quitar o reordenar personas un widget podría mostrar a otra persona. Además, la 2.10.8 puede perder un paciente de LibreLinkUp o Medtrum que eligió automáticamente si se guarda **Personas** en ese mismo momento. Antes de volver atrás, elige el paciente de quien esté esperando. Después, comprueba que cada persona de LibreLinkUp o Medtrum muestra su propio paciente, y comprueba cada widget de PhoneBox.

## Si vienes de GlucoPC

Hasta la versión 2.7.0 esta aplicación se llamaba GlucoPC. Si tienes instalado GlucoPC 2.5.1 o posterior, no tienes que hacer nada especial:

- **Actualizaciones automáticas** (GlucoPC 2.6.3 y posteriores): te ofrecen GlucoWin como cualquier otra actualización. Pulsa **Sí**.
- **A mano:** descarga `GlucoWin.exe`, ábrelo y pulsa **Sí** cuando te ofrezca actualizar.

GlucoWin sustituye entonces a GlucoPC y lo traslada todo por sí mismo:

- tu configuración, tus cuentas, tus alarmas y tu historial de glucosa, de `%APPDATA%\GlucoPC` a `%APPDATA%\GlucoWin`;
- el programa, de `%LOCALAPPDATA%\Programs\GlucoPC` a `%LOCALAPPDATA%\Programs\GlucoWin`;
- los accesos directos del menú Inicio y del escritorio, el inicio con Windows (incluida una elección que hicieras en el Administrador de tareas) y la entrada en las aplicaciones instaladas de Windows.

GlucoPC desaparece de tu PC; no hay que volver a configurar nada.

### Si tenías GlucoPC 2.5 o anterior (instalado con `Instalar.bat`)

Esas versiones de GlucoPC usaban un instalador por script y no se pueden cerrar automáticamente:

1. Cierra GlucoPC: clic derecho en su icono junto al reloj de Windows → **Salir**.
2. Abre `GlucoWin.exe`. Cuando pregunte si quieres actualizar, pulsa **Sí**.

GlucoWin sustituye la instalación antigua de GlucoPC, borra los archivos del script y añade GlucoWin a las aplicaciones instaladas de Windows. Tu configuración y tu historial se trasladan, como se explica en [Si vienes de GlucoPC](#si-vienes-de-glucopc).

## Historia del proyecto

**GlucoWin es un fork de [Jaam196/GlucoPC](https://github.com/Jaam196/GlucoPC)**, el GlucoPC original creado por Jaam196. Todo el mérito de la aplicación original es de ese proyecto. Este fork también se llamaba GlucoPC hasta la versión 2.8.0, cuando pasó a llamarse GlucoWin para que no se confunda con el original (consulta [Si vienes de GlucoPC](#si-vienes-de-glucopc)).

Este fork lo mantiene por separado [marhgilbm](https://github.com/marhgilbm). Añade correcciones de seguridad, un instalador integrado con actualizaciones automáticas, un Panel rediseñado con nuevos gráficos y estadísticas, historial durante el tiempo que quieras, exportación a CSV y PDF, traducción al filipino y más: consulta **[Novedades de este fork](FEATURES.es.md#novedades-de-este-fork)**. Las correcciones de seguridad y del instalador también se han ofrecido al proyecto original en la [pull request #3](https://github.com/Jaam196/GlucoPC/pull/3).

Las descargas de este repositorio son las versiones propias de este fork. Para la versión original, consulta [las versiones del proyecto original](https://github.com/Jaam196/GlucoPC/releases).

---

[← Volver al README](../README.es.md) · [Todas las guías](../README.es.md#-documentación-y-ayuda)
