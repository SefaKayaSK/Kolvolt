@echo off
rem Testleri derler: test\Test.exe (cekirdek), Zincir.exe (Kolvolt acikken uctan uca), Zorla.exe (zorlama)
cd /d "%~dp0.."
for %%T in (Test Zincir Zorla) do "%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo -utf8output -platform:x64 -out:test\%%T.exe -r:System.dll -r:System.Core.dll test\%%T.cs src\Native.cs src\Ds4Protocol.cs src\Vigem.cs src\Pads.cs src\Settings.cs || echo DERLENMEDI %%T
