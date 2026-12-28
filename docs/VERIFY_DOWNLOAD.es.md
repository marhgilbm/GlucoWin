# Comprobar una descarga de GlucoWin

[English](VERIFY_DOWNLOAD.md) · **Español** · [← README](../README.es.md)

La única fuente oficial de `GlucoWin.exe` es la [página de versiones](https://github.com/marhgilbm/GlucoWin/releases) de este repositorio. El botón de descarga de la web lleva al mismo archivo. Estas comprobaciones muestran si el archivo que tienes es el que se publicó allí.

## Comprueba una descarga antes de abrirla

1. Descárgalo solo desde la [página de versiones](https://github.com/marhgilbm/GlucoWin/releases/latest) de este repositorio, nunca desde otras webs.
2. Compara su suma SHA-256 con la que indica la versión. En PowerShell:

   ```powershell
   Get-FileHash "$env:USERPROFILE\Downloads\GlucoWin.exe"
   ```

   El código largo debe coincidir con el de la versión (da igual mayúsculas o minúsculas). Si no coincide, borra el archivo.
3. Para una comprobación más fuerte, confirma que GitHub lo compiló a partir del código de este repositorio, con la [CLI de GitHub](https://cli.github.com):

   ```powershell
   gh attestation verify "$env:USERPROFILE\Downloads\GlucoWin.exe" --repo marhgilbm/GlucoWin --signer-workflow marhgilbm/GlucoWin/.github/workflows/release.yml
   ```

   Debe indicar una atestación verificada hecha por `.github/workflows/release.yml`.
4. O sáltate la descarga y [compílalo tú mismo](dev/BUILD.es.md).

## Qué demuestra cada comprobación, y qué no

| Comprobación | Demuestra | No demuestra |
|---|---|---|
| **Suma SHA-256** (en cada versión) | Que el archivo es exactamente el publicado en esa versión: no se dañó ni se cambió por el camino. | Quién lo hizo, ni que sea seguro. La suma se publica en la misma página, y con la misma cuenta, que el archivo. |
| **Atestación de compilación** (GitHub) | Que el archivo se compiló en los servidores de GitHub con el flujo de publicación de este repositorio, a partir de un commit concreto. | Que el código de ese commit sea inofensivo. Depende de GitHub y de la cuenta de GitHub. |
| **Manifiesto de actualización firmado** (actualizaciones automáticas) | Que una actualización se aprobó con la clave de publicación del responsable, que se guarda fuera de GitHub. GlucoWin la comprueba con la clave pública que lleva la copia que ya tienes. | Nada sobre tu **primera** descarga: esa copia trae la clave consigo, así que compruébala como arriba. Tampoco te protege si alguna vez roban la propia clave de publicación. |
| **Certificado de firma de código** (Authenticode) | Haría que Windows mostrara un editor verificado. **GlucoWin no lo tiene**: el `.exe` no está firmado con Authenticode. | Aun así, un certificado de editor no demuestra que el programa sea inofensivo. |

Ninguna de ellas demuestra por sí sola que un archivo no tenga malware.

## Actualizaciones firmadas

Las actualizaciones automáticas las comprueba la copia que ya tienes, antes de instalar nada:

- **GlucoWin 2.9.0 y posteriores** solo instalan una actualización que lleva una firma válida hecha con la clave de publicación del responsable, y cuyo tamaño y suma SHA-256 coinciden. Una versión sin firma solo se anuncia, con un enlace para descargarla a mano; una cuya firma, tamaño o suma no coincide se rechaza y no se instala.
- **Las versiones anteriores** aún no tienen la clave de publicación, así que se actualizan como siempre: comparando la suma SHA-256 publicada con la versión. Eso detecta una descarga dañada, pero no una versión cambiada por alguien que se hiciera con la cuenta de GitHub. A partir de 2.9.0, la firma protege cada actualización siguiente. Con una versión anterior puedes actualizar a mano, con una descarga que hayas [comprobado](#comprueba-una-descarga-antes-de-abrirla).

Los detalles de las actualizaciones automáticas y a mano están en [Actualizar](UPDATING.es.md).

## Si una comprobación falla

- **La suma no coincide:** borra el archivo sin abrirlo y vuelve a descargarlo de la página de versiones. Si sigue sin coincidir, infórmalo en una [incidencia de GitHub](https://github.com/marhgilbm/GlucoWin/issues) solo con la versión de GlucoWin y las dos sumas.
- **La atestación no se puede verificar:** no abras el archivo. Comprueba que escribiste el comando exactamente y luego infórmalo igual.
- **Tu antivirus detecta el archivo:** no lo ejecutes, restaures ni permitas, digan lo que digan las comprobaciones. Mira [Si Windows o tu antivirus avisan](INSTALLATION.es.md#si-windows-o-tu-antivirus-avisan).
- **Prefieres no fiarte de ninguna descarga:** [compila GlucoWin tú mismo](dev/BUILD.es.md).

## Análisis de URL en VirusTotal

🛡 **Análisis de URL en VirusTotal:** [resultados del enlace de descarga](https://www.virustotal.com/gui/url/982c63a9b2019b0c5ac760a0152c655925a63990c08851aa5cc486e4e2fd50a6/detection). Es un análisis del **enlace** (URL), tal como estaba en la fecha del análisis, no de un archivo concreto, y cada versión nueva es un archivo nuevo. Para comprobar el archivo que tienes, busca su SHA-256 o súbelo en [virustotal.com](https://www.virustotal.com).

---

[← Volver al README](../README.es.md) · [Todas las guías](../README.es.md#-documentación-y-ayuda)
