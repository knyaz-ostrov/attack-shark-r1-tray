# Attack Shark R1 Tray

[English](#english) · [Русский](#russian)

![Icon states](docs/states.png)

---

<a id="english"></a>
# English

A tiny Windows tray app that shows the battery level of the **Attack Shark R1** wireless mouse as a stepped battery gauge on the Attack Shark fin, with a charging indicator.

> Unofficial project. Not affiliated with or endorsed by Attack Shark.

**Version 1.2** — fixed gauge steps: 100% full, 70–90% 3/4, 40–60% 1/2, 20–30% red 1/2, 10% full red.

## Features

- **Battery gauge instead of digits** — a horizontal battery at the bottom of the icon with fixed charge steps:
  - 100% — full, white;
  - 70–90% — 3/4, white;
  - 40–60% — 1/2, white;
  - 20–30% — 1/2, red;
  - 10% — full, red;
  - 0% — empty.
- **No data → full gray gauge** — the dongle is unplugged, the mouse has been asleep for 10 minutes, or no packets have arrived yet.
- **Charging → horizontal lightning bolt** over the fin. The R1 does not transmit the level while charging.
- Exact percentage in the tooltip, the menu header and the double-click balloon.
- **Passive**: only reads the vendor HID report. It never writes to the mouse, never changes DPI or buttons, and works alongside the official Attack Shark driver.
- One small exe (~28 KB), no installer, no administrator rights, no drivers, no Python/Node.
- Optional autostart (HKCU) and a low-battery balloon (≤20%, once per discharge).
- Event-driven: waits in `ReadFile`, about 0% CPU while idle.

## Supported hardware

**Attack Shark R1 only.**

| Parameter | Value |
|---|---|
| Vendor ID | `1D57` |
| Product ID | `FA60` (2.4 GHz dongle), `FA61` (wired) |
| Interface | `MI_02` |
| Collection | `COL03` |

Other Attack Shark models are **not supported**: the app filters by VID/PID and expects the R1 telemetry format. Another model will usually leave the gauge gray; it may only produce readings if it happens to share the same IDs and report layout, and such readings may be wrong.

## Requirements

- Windows 10 or 11 (x64 or x86);
- .NET Framework 4.8 (already present in Windows 10 22H2 and Windows 11);
- no administrator rights.

Tested on Windows 10 22H2 with an Attack Shark R1.

## Quick start

1. Download the repository (Code → Download ZIP) or clone it.
2. Run `dist\AttackSharkTray.exe`.
3. The icon appears in the notification area; if it is hidden, click `^`.

The `dist` folder contains a prebuilt copy of the current source for convenience. You can rebuild it with one command (see below).

## Build from source

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The script uses the C# compiler that ships with .NET Framework 4.8:

```
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
```

Output: `dist\AttackSharkTray.exe`. No Visual Studio, SDK or NuGet is required.

## Usage

- **Hover** — exact charge and state.
- **Double-click** — a balloon with details, including the last update time.
- **Right-click** — menu:
  - `Обновить` — reopen the device;
  - `Запускать с Windows` — autostart via `HKCU\...\Run` (the current exe path is stored, so re-enable it after moving the exe);
  - `Предупреждать о низком заряде (20%)` — low-battery balloon;
  - `Открыть папку программы` — open the program folder;
  - `Выход` — exit.

The interface is in Russian.

## Icon states

| State | Gauge |
|---|---|
| 100% | full, white |
| 70–90% | 3/4, white |
| 40–60% | 1/2, white |
| 20–30% | 1/2, red |
| 10% | full, red |
| 0% | empty |
| no link / no data | full gray |
| charging | horizontal lightning bolt (no battery) |

## How it works

The R1 dongle sends a vendor HID telemetry report roughly every 2 seconds while the mouse is awake:

```
03 10 40 SS BB
│  │  │  │  └─ charge
│  │  │  └──── status
│  │  └─────── telemetry packet
│  └────────── device id
└───────────── report id
```

- `SS`: `01` discharging, `02` charging (cable), `03` charging, `80` charging in the dock.
- `BB`: `0..10` tenths of the level (`8` → 80%) or `0..100`.
- While charging the mouse sends a constant `0x0A` instead of the real level (verified: 4 minutes on cable, 121 packets, the byte never changed). The app therefore shows the charging bolt instead of a level.
- The app checks device presence every 5 seconds; a read error marks the link as lost immediately; 10 minutes without packets (mouse asleep) also turns the gauge gray. Reconnection is automatic.
- Log file: `%LOCALAPPDATA%\AttackSharkTray\log.txt` — events and errors only, capped at 512 KB.

## Limitations

- Only the Attack Shark R1 is supported.
- The charging level is not available from the device.
- The device reports the level in 10% steps; the gauge uses fixed steps (100% full, 70–90% 3/4, 40–60% 1/2, 20–30% 1/2, 10% full, 0% empty). At 30% and below the gauge is red.
- If another application opens the vendor collection exclusively, the app cannot read it.
- The fin image is taken from the official driver and remains the property of its owner.

## Repository layout

```
attack-shark-r1-tray/
├─ assets/fin.png           # Attack Shark fin, embedded into the exe
├─ docs/                    # screenshots for the README
├─ src/Program.cs           # complete application source
├─ build.ps1                # one-command build with csc.exe
├─ dist/AttackSharkTray.exe # prebuilt binary
├─ README.md                # this file (English + Russian)
├─ LICENSE                  # MIT
└─ .github/workflows/       # CI: builds the exe and uploads an artifact
```

## Troubleshooting

- **No icon** — open the hidden-icons area (`^`) and look for the orange fin.
- **Gray gauge** — the dongle is unplugged, the mouse is asleep, or no packets have arrived yet. Reconnect the dongle; the app reconnects automatically.
- **“Attack Shark Tray уже запущен…”** — a second instance was started; use the existing tray icon.
- **No readings, but the device is present** — another program may hold the device exclusively; close the official driver or other monitoring tools.
- **Log** — `%LOCALAPPDATA%\AttackSharkTray\log.txt`.

## Uninstall

1. Right-click the tray icon → `Выход`.
2. Disable `Запускать с Windows` beforehand, or delete the `AttackSharkTray` value from `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
3. Delete the folder with the exe.
4. Delete `%LOCALAPPDATA%\AttackSharkTray`.

## Privacy

The app does not use the network, does not collect telemetry, and does not write to the mouse. All data stays on the local machine.

## Changelog

- **1.2** — new gauge steps: 100% full, 70–90% 3/4, 40–60% 1/2, 20–30% red 1/2, 10% full red; continuous bar without segment dividers.
- **1.1** — the gauge is split into 10 segments (1/10 per step); the scale is red at 30% and below.
- **1.0** — first public release.

## Authors

- **Author:** DeepSeek V4.1 Flash 1017 (AI assistant) — original code and documentation.
- **Co-author & maintainer:** ChernoKnyaz — requirements, hardware testing and project maintenance.

## License

MIT — see [LICENSE](LICENSE).

Attack Shark is a trademark of its respective owner. This project is unofficial and is not affiliated with or endorsed by Attack Shark.

---

<a id="russian"></a>
# Русский

Маленькая программа для системного трея Windows: показывает заряд беспроводной мыши **Attack Shark R1** ступенчатой шкалой-батарейкой на плавнике Attack Shark и индикатором зарядки.

> Неофициальный проект. Не связан с Attack Shark и не одобрен правообладателем.

**Версия 1.2** — фиксированные ступени: 100 % полная, 70–90 % 3/4, 40–60 % 1/2, 20–30 % красная 1/2, 10 % полная красная.

## Возможности

- **Батарейка вместо цифр** — горизонтальная шкала внизу иконки с фиксированными ступенями:
  - 100 % — полная, белая;
  - 70–90 % — 3/4, белая;
  - 40–60 % — 1/2, белая;
  - 20–30 % — 1/2, красная;
  - 10 % — полная, красная;
  - 0 % — пустая.
- **Нет данных → полная серая шкала** — донгл выдернут, мышь спит 10 минут или данные ещё не приходили.
- **Зарядка → горизонтальная молния** поверх плавника. Во время зарядки R1 не передаёт уровень.
- Точный процент — в подсказке, заголовке меню и во всплывающем сообщении по двойному щелчку.
- **Только чтение**: программа читает HID-отчёт производителя и ничего не пишет в мышь, не меняет DPI и кнопки, не мешает официальному драйверу.
- Один небольшой exe (~28 КБ), без установщика, без прав администратора, без драйверов и без Python/Node.
- Автозапуск (HKCU) и предупреждение о низком заряде (≤20%, один раз за разряд).
- Событийное чтение: программа ждёт в `ReadFile`, в покое почти 0% CPU.

## Поддерживаемое устройство

**Только Attack Shark R1.**

| Параметр | Значение |
|---|---|
| Vendor ID | `1D57` |
| Product ID | `FA60` (донгл 2.4 ГГц), `FA61` (провод) |
| Интерфейс | `MI_02` |
| Коллекция | `COL03` |

Другие модели Attack Shark **не поддерживаются**: программа фильтрует устройства по VID/PID и ожидает формат телеметрии R1. Обычно другая модель оставляет шкалу серой; показания возможны только при совпадении идентификаторов и формата отчёта, и даже тогда они могут быть неверными.

## Требования

- Windows 10 или 11 (x64 или x86);
- .NET Framework 4.8 (уже есть в Windows 10 22H2 и Windows 11);
- права администратора не нужны.

Проверено на Windows 10 22H2 с Attack Shark R1.

## Быстрый запуск

1. Скачайте репозиторий (Code → Download ZIP) или клонируйте его.
2. Запустите `dist\AttackSharkTray.exe`.
3. Значок появится в области уведомлений; если он скрыт — нажмите `^`.

В папке `dist` лежит готовая сборка текущего исходника для удобства. Её можно пересобрать одной командой (см. ниже).

## Сборка из исходника

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Скрипт использует компилятор C#, входящий в .NET Framework 4.8:

```
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
```

Результат: `dist\AttackSharkTray.exe`. Visual Studio, SDK и NuGet не нужны.

## Использование

- **Наведение** — точный заряд и состояние.
- **Двойной щелчок** — всплывающее сообщение с подробностями, включая время последнего обновления.
- **Правый щелчок** — меню:
  - `Обновить` — переоткрыть устройство;
  - `Запускать с Windows` — автозапуск через `HKCU\...\Run` (запоминается текущий путь к exe, поэтому после переноса exe включите автозапуск заново);
  - `Предупреждать о низком заряде (20%)` — предупреждение о низком заряде;
  - `Открыть папку программы`;
  - `Выход`.

Интерфейс программы — на русском.

## Состояния значка

| Состояние | Шкала |
|---|---|
| 100 % | полная, белая |
| 70–90 % | 3/4, белая |
| 40–60 % | 1/2, белая |
| 20–30 % | 1/2, красная |
| 10 % | полная, красная |
| 0 % | пустая |
| нет связи / нет данных | полная серая |
| зарядка | горизонтальная молния (батарейки нет) |

## Как это работает

Донгл R1 присылает HID-отчёт телеметрии примерно каждые 2 секунды, пока мышь не спит:

```
03 10 40 SS BB
│  │  │  │  └─ заряд
│  │  │  └──── статус
│  │  └─────── пакет телеметрии
│  └────────── ID устройства
└───────────── Report ID
```

- `SS`: `01` разряд, `02` зарядка по кабелю, `03` зарядка, `80` зарядка в доке.
- `BB`: `0..10` — десятые доли заряда (`8` → 80%) либо `0..100` — готовые проценты.
- Во время зарядки мышь присылает постоянное `0x0A` вместо реального уровня (проверено: 4 минуты на кабеле, 121 пакет, байт не изменился). Поэтому при зарядке показывается молния, а не уровень.
- Наличие устройства проверяется раз в 5 секунд; ошибка чтения сразу помечает связь как потерянную; 10 минут без пакетов (мышь спит) также сереют шкалу. Переподключение автоматическое.
- Журнал: `%LOCALAPPDATA%\AttackSharkTray\log.txt` — только события и ошибки, не больше 512 КБ.

## Ограничения

- Поддерживается только Attack Shark R1.
- Уровень при зарядке устройство не передаёт.
- Уровень приходит с шагом 10 %; шкала использует фиксированные ступени (100 % полная, 70–90 % 3/4, 40–60 % 1/2, 20–30 % 1/2, 10 % полная, 0 % пустая). При 30 % и ниже шкала красная.
- Если другая программа откроет vendor-коллекцию монопольно, прочитать её не получится.
- Плавник взят из официального драйвера и остаётся собственностью правообладателя.

## Структура репозитория

```
attack-shark-r1-tray/
├─ assets/fin.png           # плавник Attack Shark, встраивается в exe
├─ docs/                    # скриншоты для README
├─ src/Program.cs           # полный исходник программы
├─ build.ps1                # сборка одной командой через csc.exe
├─ dist/AttackSharkTray.exe # готовая сборка
├─ README.md                # этот файл (English + Russian)
├─ LICENSE                  # MIT
└─ .github/workflows/       # CI: собирает exe и выкладывает артефакт
```

## Если что-то не работает

- **Нет значка** — откройте область скрытых значков (`^`) и найдите оранжевый плавник.
- **Серая шкала** — донгл выдернут, мышь спит или данные ещё не пришли. Вставьте донгл обратно; программа переподключится сама.
- **«Attack Shark Tray уже запущен…»** — запущен второй экземпляр; пользуйтесь уже работающим значком.
- **Устройство есть, но данных нет** — возможно, его монопольно держит другая программа; закройте официальный драйвер или другие мониторинговые утилиты.
- **Журнал** — `%LOCALAPPDATA%\AttackSharkTray\log.txt`.

## Удаление

1. Правый щелчок по значку → `Выход`.
2. Заранее выключите `Запускать с Windows` либо удалите значение `AttackSharkTray` из `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
3. Удалите папку с exe.
4. Удалите `%LOCALAPPDATA%\AttackSharkTray`.

## Конфиденциальность

Программа не использует сеть, не собирает телеметрию и не пишет в мышь. Все данные остаются на локальном компьютере.

## Журнал изменений

- **1.2** — новые ступени шкалы: 100 % полная, 70–90 % 3/4, 40–60 % 1/2, 20–30 % красная 1/2, 10 % полная красная; сплошная шкала без разделителей.
- **1.1** — шкала разделена на 10 сегментов (шаг 1/10); при 30 % и ниже шкала красная.
- **1.0** — первый публичный выпуск.

## Авторы

- **Автор:** DeepSeek V4.1 Flash 1017 (AI-ассистент) — исходный код и документация.
- **Соавтор и сопровождающий:** ChernoKnyaz — требования, тестирование на железе и поддержка проекта.

## Лицензия

MIT — см. [LICENSE](LICENSE).

Attack Shark — товарный знак соответствующего правообладателя. Проект неофициальный и не связан с Attack Shark.
