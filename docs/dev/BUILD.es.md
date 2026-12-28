# Compilar GlucoWin desde el código

[English](BUILD.md) · **Español** · [← README](../../README.es.md)

Puedes compilar `GlucoWin.exe` tú mismo a partir de este código, por ejemplo si prefieres no ejecutar un `.exe` descargado.

**Qué necesitas:** Windows 10 u 11. Nada más: Windows ya incluye .NET Framework 4.8 y su compilador de C#. Sin Visual Studio, sin otras descargas y sin permisos de administrador.

> Ejecuta todos los comandos de esta página desde la **raíz del repositorio**: la carpeta que contiene `build.bat` (`GlucoWin-main` si descargaste el ZIP).

## Paso a paso

1. **Descarga el código.** En la página de GitHub de este proyecto, pulsa el botón verde **Code** y luego **Download ZIP**.
   (Si usas Git, puedes ejecutar `git clone https://github.com/marhgilbm/GlucoWin.git` y saltarte el paso 2.)
2. **Descomprime el ZIP.** Clic derecho en el `GlucoWin-main.zip` descargado → **Extraer todo…** → **Extraer**.
3. **Abre la carpeta descomprimida** en el Explorador de archivos: la carpeta `GlucoWin-main` que contiene `build.bat`.
4. **Abre un Símbolo del sistema en esa carpeta.** Haz clic en la barra de direcciones del Explorador (donde se ve la ruta de la carpeta), escribe `cmd` y pulsa **Intro**. Se abre una ventana negra del Símbolo del sistema, ya situada en esa carpeta.
5. **Compílalo.** En el Símbolo del sistema, escribe `build.bat` y pulsa **Intro**.
6. **Espera unos segundos** hasta que aparezca `GlucoWin.exe creado correctamente.`
7. **Listo.** `GlucoWin.exe` ya está en la misma carpeta. Ábrelo y funciona igual que una copia descargada: te ofrece instalarse (consulta [Instalar](../INSTALLATION.es.md#instalar)). Como lo has compilado en tu propio PC, normalmente Windows no muestra los avisos de "archivo desconocido" descritos en [Instalar GlucoWin](../INSTALLATION.es.md#si-windows-o-tu-antivirus-avisan).

> Hacer doble clic en `build.bat` también lo compila, pero su ventana se cierra en cuanto termina y no puedes ver si ha funcionado. Ejecutarlo desde el Símbolo del sistema (pasos 4 y 5) deja el resultado en pantalla.

## Si no funciona

- **`ERROR al compilar`**: las líneas de encima indican qué archivo y qué línea tienen el problema. Con el código sin cambios no debería pasar; vuelve a descargar el ZIP por si algún archivo se dañó.
- **`El sistema no puede encontrar la ruta especificada`** o no se encuentra `csc.exe`: falta .NET Framework 4.8, algo que puede pasar en instalaciones antiguas de Windows 10. Instálalo desde [la página de .NET Framework 4.8 de Microsoft](https://dotnet.microsoft.com/download/dotnet-framework/net48) y vuelve a intentarlo.
- **`"build.bat" no se reconoce como un comando interno o externo`**: el Símbolo del sistema no está en la carpeta correcta. Vuelve al paso 3 y asegúrate de que la carpeta que abres contiene `build.bat`.

## Conviene saber

- **Actualizaciones:** una copia compilada por ti y abierta desde su carpeta de compilación no busca actualizaciones. Si la instalas (se ofrece a instalarse), la copia instalada consulta una vez al día las versiones publicadas de este proyecto y te ofrece las versiones oficiales más nuevas; desactívalo en **General → Actualizaciones** si quieres seguir usando tu propia compilación.
- **Dónde está cada cosa:** `src/` contiene el código (C# / WinForms), `lang/` las traducciones y `tools/make_icon.ps1` genera el logo y el icono.
- **Para añadir un idioma:** copia `lang/en.txt` a `lang/xx.txt` (`xx` = el código del idioma), traduce el texto que va después del `|` en cada línea (sin cambiar los números), añade el idioma a la lista `Languages` de `src/I18n.cs` y vuelve a compilar.

Las versiones oficiales las compila GitHub Actions a partir del código de este repositorio ([`.github/workflows/release.yml`](../../.github/workflows/release.yml)), no un ordenador personal.

## Notas para desarrolladores

- **Comprobaciones automáticas:** desde la raíz del repositorio, ejecuta `tests\run-tests.bat`. Compila el programa de pruebas de GlucoWin a partir de `src\` y `tests\` y lo ejecuta con datos ficticios y sin red.
- **Solo algunas pruebas:** define antes `GLUCOWIN_TEST_ONLY` con el principio de sus nombres, por ejemplo `set GLUCOWIN_TEST_ONLY=Test_H5_`. Una ejecución filtrada es solo para ir rápido: nunca muestra "ALL PASSED" ni termina con 0, así que no puede pasar por una ejecución completa.
- **Versiones:** cómo se compilan, firman y publican las versiones oficiales está en [RELEASING.md](../../RELEASING.md) (en inglés).
- **Informes de auditoría:** los informes de las auditorías de seguridad y de los cálculos están en esta carpeta, por ejemplo [Precisión de los cálculos](CALCULATION_ACCURACY.md) (en inglés).

---

[← Volver al README](../../README.es.md) · [Todas las guías](../../README.es.md#-documentación-y-ayuda)
