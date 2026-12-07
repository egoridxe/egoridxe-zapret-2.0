@echo off
chcp 65001 >nul
:: 65001 - UTF-8
setlocal EnableDelayedExpansion

cd /d "%~dp0"
title egoridxe Zapret 2.0 - Игровой режим (Game Filter)

set "UTILS_DIR=%~dp0utils"
if not exist "%UTILS_DIR%" mkdir "%UTILS_DIR%"
set "GAME_FLAG_FILE=%UTILS_DIR%\game_filter.enabled"

:menu
cls
call :load_status

echo.
echo   ======================================================
echo     egoridxe Zapret 2.0 - ИГРОВОЙ РЕЖИМ (Game Filter)
echo   ======================================================
echo.
if /i "!GameFilterMode!"=="disabled" (
    echo   Текущий статус: [ВЫКЛЮЧЕН]
) else if /i "!GameFilterMode!"=="all" (
    echo   Текущий статус: [ВКЛЮЧЕН - TCP и UDP]
) else if /i "!GameFilterMode!"=="tcp" (
    echo   Текущий статус: [ВКЛЮЧЕН - только TCP]
) else if /i "!GameFilterMode!"=="udp" (
    echo   Текущий статус: [ВКЛЮЧЕН - только UDP]
)
echo   Порты TCP: !GameFilterTCPRange!
echo   Порты UDP: !GameFilterUDPRange!
echo.
echo   Игровой режим включает обход DPI на игровых портах
echo   (1024-65535), помогая онлайн-играм работать вместе с Zapret.
echo   ------------------------------------------------------
echo.
if /i "!GameFilterMode!"=="all" (
    echo     1. * Включить (TCP и UDP)  [Рекомендуется]
) else (
    echo     1.   Включить (TCP и UDP)  [Рекомендуется]
)
if /i "!GameFilterMode!"=="tcp" (
    echo     2. * Включить только TCP
) else (
    echo     2.   Включить только TCP
)
if /i "!GameFilterMode!"=="udp" (
    echo     3. * Включить только UDP
) else (
    echo     3.   Включить только UDP
)
if /i "!GameFilterMode!"=="disabled" (
    echo     4. * Выключить игровой режим
) else (
    echo     4.   Выключить игровой режим
)
echo.
echo     5.   Изменить диапазон TCP портов
echo     6.   Изменить диапазон UDP портов
echo     7.   Сбросить порты по умолчанию (1024-65535)
echo.
echo     0.   Выход
echo.

set "choice="
set /p "choice=   Выберите пункт (0-7): "

if "!choice!"=="0" exit /b 0
if "!choice!"=="" exit /b 0
if "!choice!"=="1" (
    set "GameFilterMode=all"
    call :save_status
    call :notify_applied "ВКЛЮЧЕН (TCP и UDP)"
    goto menu
)
if "!choice!"=="2" (
    set "GameFilterMode=tcp"
    call :save_status
    call :notify_applied "ВКЛЮЧЕН (только TCP)"
    goto menu
)
if "!choice!"=="3" (
    set "GameFilterMode=udp"
    call :save_status
    call :notify_applied "ВКЛЮЧЕН (только UDP)"
    goto menu
)
if "!choice!"=="4" (
    set "GameFilterMode=disabled"
    call :save_status
    call :notify_applied "ВЫКЛЮЧЕН"
    goto menu
)
if "!choice!"=="5" (
    call :edit_range tcp
    goto menu
)
if "!choice!"=="6" (
    call :edit_range udp
    goto menu
)
if "!choice!"=="7" (
    set "GameFilterTCPRange=1024-65535"
    set "GameFilterUDPRange=1024-65535"
    call :save_status
    call :notify_applied "Порты сброшены на 1024-65535"
    goto menu
)
goto menu

:load_status
set "GameFilterMode=disabled"
set "GameFilterTCPRange=1024-65535"
set "GameFilterUDPRange=1024-65535"

if not exist "%GAME_FLAG_FILE%" exit /b 0

for /f "usebackq tokens=1,* delims==" %%A in ("%GAME_FLAG_FILE%") do (
    if /i "%%A"=="mode" set "GameFilterMode=%%B"
    if /i "%%A"=="all" set "GameFilterMode=all"
    if /i "%%A"=="tcp" (
        if "%%B"=="" (set "GameFilterMode=tcp") else set "GameFilterTCPRange=%%B"
    )
    if /i "%%A"=="udp" (
        if "%%B"=="" (set "GameFilterMode=udp") else set "GameFilterUDPRange=%%B"
    )
)
exit /b 0

:save_status
>"%GAME_FLAG_FILE%" (
    echo mode=!GameFilterMode!
    echo tcp=!GameFilterTCPRange!
    echo udp=!GameFilterUDPRange!
)
exit /b 0

:edit_range
echo.
echo   Пример: 1024-1934,1936-65535  или  1024-65535
set "newRange="
set /p "newRange=   Введите новый диапазон портов для %~1: "
set "newRange=!newRange: =!"
if "!newRange!"=="" exit /b 0

powershell -NoProfile -Command "$r='!newRange!'; $ok=$true; foreach($p in $r.Split(',')){ if($p -match '^([1-9][0-9]{0,4})(-([1-9][0-9]{0,4}))?$'){ $a=[int]$matches[1]; $b=if($matches[3]){[int]$matches[3]}else{$a}; if($a -gt 65535 -or $b -gt 65535 -or $a -gt $b){$ok=$false} } else {$ok=$false} }; if($ok){exit 0}else{exit 1}" >nul 2>&1
if errorlevel 1 (
    echo.
    echo   [ОШИБКА] Некорректный формат портов! Используйте числа от 1 до 65535.
    pause
    exit /b 1
)

if /i "%~1"=="tcp" set "GameFilterTCPRange=!newRange!"
if /i "%~1"=="udp" set "GameFilterUDPRange=!newRange!"
call :save_status
call :notify_applied "Порты %~1 обновлены: !newRange!"
exit /b 0

:notify_applied
echo.
echo   [OK] Игровой режим: %~1
echo.
sc query "zapret" >nul 2>&1
if not errorlevel 1 (
    echo   [!] У вас установлена служба автозапуска "zapret".
    echo       Чтобы новые настройки игрового режима применились в службе,
    echo       переустановите службу через "Установить как службу в АВТОЗАПУСК.exe"
    echo       или через service.bat ^(пункт 1^).
) else (
    echo   [i] Перезапустите выбранный .bat пре-конфиг, чтобы изменения вступили в силу.
)
echo.
pause
exit /b 0
