@echo off
rem Kolvolt.exe dosyasini Windows'un kendi derleyicisiyle uretir. Ek kurulum gerekmez.
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%FW%\csc.exe" -nologo -utf8output -codepage:65001 -optimize+ -platform:x64 -target:winexe -out:Kolvolt.exe ^
  -win32icon:src\kolvolt.ico -win32manifest:src\kolvolt.manifest ^
  -resource:src\MainWindow.xaml,MainWindow.xaml -resource:src\Theme.xaml,Theme.xaml -resource:src\kolvolt.ico,kolvolt.ico ^
  -lib:"%FW%\WPF" -r:PresentationFramework.dll -r:PresentationCore.dll -r:WindowsBase.dll -r:System.Xaml.dll ^
  -r:System.dll -r:System.Core.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll ^
  src\App.cs src\MainView.cs src\MapView.cs src\PadPicture.cs src\Native.cs src\Ds4Protocol.cs src\Vigem.cs src\Pads.cs src\Settings.cs src\Lang.cs src\Profile.cs src\Touch.cs src\HidHide.cs src\Update.cs
if errorlevel 1 (echo Derleme basarisiz. & exit /b 1)
echo Hazir: %~dp0Kolvolt.exe
