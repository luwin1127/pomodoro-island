@echo off
setlocal
set RA=C:\\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8
"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /platform:anycpu /out:PomodoroIsland.exe /win32icon:app.ico "/reference:%RA%\PresentationFramework.dll" "/reference:%RA%\PresentationCore.dll" "/reference:%RA%\WindowsBase.dll" "/reference:%RA%\System.Xaml.dll" PomodoroIsland.cs
echo done
