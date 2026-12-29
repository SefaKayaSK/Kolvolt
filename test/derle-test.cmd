@echo off
rem Testleri derler: test\Test.exe (cekirdek), Zincir.exe (Kolvolt acikken uctan uca), Zorla.exe (zorlama), Gorsel.exe (kol cizimi)
cd /d "%~dp0.."
set CSC="%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo -utf8output -codepage:65001 -platform:x64 -r:System.dll -r:System.Core.dll
set SRC=src\Native.cs src\Ds4Protocol.cs src\Vigem.cs src\Pads.cs src\Settings.cs src\Lang.cs src\Profile.cs src\Touch.cs src\HidHide.cs src\Update.cs
set BOZUK=0
%CSC% -out:test\Test.exe test\Test.cs test\Yeni.cs test\Guncelle.cs %SRC% || (echo DERLENMEDI Test & set BOZUK=1)
for %%T in (Zincir Zorla) do %CSC% -out:test\%%T.exe test\%%T.cs %SRC% || (echo DERLENMEDI %%T & set BOZUK=1)
%CSC% -out:test\Gorsel.exe -lib:"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF" -r:PresentationFramework.dll -r:PresentationCore.dll -r:WindowsBase.dll -r:System.Xaml.dll test\Gorsel.cs src\PadPicture.cs src\MapView.cs %SRC% || (echo DERLENMEDI Gorsel & set BOZUK=1)
exit /b %BOZUK%
