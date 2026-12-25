@echo off
rem Builds the interactive Windows harness (tests\interactive\*.cs) into tests\bin\interactive\GlucoWinUi.exe.
rem It does not include GlucoWin's sources: it loads the built GlucoWin.exe given on its command line.
cd /d "%~dp0..\.."
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist tests\bin\interactive mkdir tests\bin\interactive
"%CSC%" /nologo /codepage:65001 /target:winexe /nowarn:618,420 /main:GlucoPC.Tests.Ui /out:tests\bin\interactive\GlucoWinUi.exe ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  tests\interactive\*.cs
exit /b %errorlevel%
