@echo off
chcp 65001 >nul
cd /d "%~dp0"
title egoridxe Zapret 2.0 - Blockcheck

echo.
echo ======================================================
echo   egoridxe Zapret 2.0 - BLOCKCHECK
echo   Подбор параметров обхода DPI под вашего провайдера
echo ======================================================
echo.

tasklist /FI "IMAGENAME eq winws2.exe" 2>nul | find /I "winws2.exe" >nul
if not errorlevel 1 (
    echo [!] Обнаружен запущенный процесс winws2.exe!
    echo     Для корректной работы Blockcheck текущий обход нужно остановить.
    echo     Остановите службу через service.bat ^(или закройте окно обхода^)
    echo     перед началом проверки.
    echo.
)

FOR /F "tokens=* USEBACKQ" %%F IN (`bin\cygwin\bin\cygpath -C OEM -a -m bin\blockcheck\zapret\blog.sh`) DO (
    SET P='%%F'
)

echo Запуск Blockcheck с правами администратора...
echo После завершения лог будет сохранен в blockcheck.log в корне сборки.
echo.

wscript bin\tools\elevator.vbs bin\cygwin\bin\bash -i "%P%"
