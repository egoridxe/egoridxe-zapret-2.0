# egoridxe Zapret 2.0

Объединённая сборка обхода DPI на базе нового ядра **Zapret 2.0 (`winws2.exe` + Lua)** с удобными утилитами управления от **egoridxe**.

## Скачать готовую сборку

Скачайте последний архив **`egoridxe-zapret-2.0.zip`** из раздела [Releases](https://github.com/egoridxe/egoridxe-zapret-2.0/releases/latest) и полностью распакуйте в папку без кириллицы (например, `C:\zapret`).

## Возможности сборки

- **Новое ядро Zapret 2.0 (`winws2.exe` + Lua)** — все 24 актуальные стратегии в папке `pre-configs/` (`general`, `ALT`–`ALT14`, `EXP`, `FAKE TLS AUTO*`, `SIMPLE FAKE*`), без устаревших конфигов v1.
- **`АВТО-ПОИСК пре-конфига.exe`** — автоматический перебор всех 24 стратегий 2.0 по выбранному сервису (`Discord`, `YouTube`, комплексный тест `Discord + YouTube`, `Spotify`, `Speedtest` или свой домен), сортировка по стабильности и задержке, сохранение отчёта и установка лучшего конфига в автозапуск в один клик.
- **`Установить как службу в АВТОЗАПУСК.exe`** — интерактивное меню со стрелками для установки любого пре-конфига как нативной службы Windows (`egoridxe zapret` на базе `winws2.exe`), удаления службы/WinDivert и запуска Blockcheck.
- **`НАСТРОИТЬ список доменов.exe`** — интерактивный выбор из 29 категорий доменов (включая базу Zapret 2.0, Discord, YouTube, Cloudflare, Telegram, Steam, Twitch, NVIDIA, Spotify и др.) с очисткой под `winws2.exe` и автоматической синхронизацией `lists/list-exclude.txt`.
- **`service.bat`** — полный сервисный менеджер Zapret 2.0: установка/удаление/статус службы, **Game Filter**, **IPSet Filter**, **YouTube WS**, **Replace Active Fakes**, обновление IPSet/hosts, диагностика конфликтов, PowerShell-тесты (`utils/test zapret.ps1`) и быстрый запуск всех утилит `egoridxe`.
- **`switch_game_mode.cmd`** — удобное переключение игрового режима (`TCP+UDP`, `TCP`, `UDP`, диапазоны портов), полностью синхронизированное с `service.bat`.
- **`blockcheck.cmd`** — самодостаточный Blockcheck + Cygwin для подбора уникальных параметров под конкретного провайдера (лог сохраняется в `blockcheck.log` в корне сборки).

## Быстрый старт

1. Распакуйте архив `egoridxe-zapret-2.0.zip` (например, в `C:\zapret`).
2. Отключите сторонние VPN / GoodbyeDPI и включите защищённый DNS (`1.1.1.1` / `8.8.8.8`).
3. Запустите **`АВТО-ПОИСК пре-конфига.exe`** и выберите пункт **3 (`Discord + YouTube`)**.
4. После подбора установите лучший найденный пре-конфиг в **автозапуск (как службу Windows)** прямо из меню авто-поиска или через **`Установить как службу в АВТОЗАПУСК.exe`**.

## Исходный код утилит

Исходный код всех трёх нативных утилит `egoridxe` открыт и находится в [`utils/src/`](utils/src/):
- `Zapret2ServiceLib.cs` — парсер стратегий Zapret 2.0 и управление нативной службой `winws2.exe`
- `AutoSearch.cs` — авто-поиск рабочего пре-конфига
- `ServiceInstaller.cs` — интерактивный установщик службы автозапуска
- `DomainSelector.cs` — редактор списков доменов

## Благодарности

- [bol-van/zapret2](https://github.com/bol-van/zapret2) — ядро `winws2` и Lua-движок
- [Flowseal/zapret-discord-youtube](https://github.com/Flowseal/zapret-discord-youtube) — стратегии 2.0 и база `service.bat`
- [basil00/WinDivert](https://github.com/basil00/WinDivert) — драйвер WinDivert
- Сборка и интеграция: **egoridxe**
