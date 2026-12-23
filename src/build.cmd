@echo off
rem Compiles AuxShift with the C# compiler that ships with Windows. Usage: build.cmd [output.exe] [files.zip to carry inside]
cd /d "%~dp0"
set OUT=%~1
if "%OUT%"=="" set OUT=..\AuxShift.exe
set FILES=
if not "%~2"=="" set FILES="/resource:%~2,files.zip"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:x64 /optimize "/out:%OUT%" /r:System.IO.Compression.dll %FILES% *.cs
