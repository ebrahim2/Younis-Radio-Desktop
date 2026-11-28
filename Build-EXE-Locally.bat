@echo off
chcp 65001 >nul
echo جاري بناء برنامج يونس راديو لسطح المكتب (EXE)...
dotnet publish YounisRadioDesktop.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o ./Release-EXE
echo.
echo انتهى البناء! ستجد ملف YounisRadioDesktop.exe داخل مجلد Release-EXE
pause
