@echo off
rem Compiles AuxShift with the C# compiler that ships with Windows. Usage: build.cmd [output.exe]
cd /d "%~dp0"
set OUT=%~1
if "%OUT%"=="" set OUT=..\AuxShift.exe
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize "/out:%OUT%" AuxShift.cs Phone.cs Window.cs Mixer.cs
