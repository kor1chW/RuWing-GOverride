# Building and testing RuWing-GOverride

[English](#english) · [Русский](#русский)

## English

### Build on Windows

Use a local installation of Nuclear Option with BepInEx 5, Windows PowerShell, the .NET Framework 4 C# compiler and the .NET 8 runtime for tests. The build references assemblies in your game directory. The install ZIP includes only the mod and its instructions.

Run these commands from the repository root. Add `-Game 'D:\SteamLibrary\steamapps\common\Nuclear Option'` to the first command if your game is in a different location.

```powershell
.\build.ps1 -Test
.\package.ps1
```

The build writes `dist/GOverride.dll`. Packaging creates the install ZIP, standalone DLL, SHA-256 checksums and a local NOMNOM manifest in `release/`. The scripts do not install or publish the mod. Checksums identify the distributed files. The compiler generates a new module ID and timestamp on rebuild.

### What was checked

- **1.0.0** passed 6,138 checks of the override state, pitch response, loads and alerts. Simulations covered 61 input checks and 23 host and client state checks. Network tests also covered permission parsing and Mirage serialization for late joins, updates and removal.
- **Earlier flight tests** used Nuclear Option 0.35.3, Steam build 27560655, with BepInEx 5.4.23.4. The 75 recorded scenarios included 57 flights on 0.2.0, nine on an intermediate build, seven on 0.1.0 and two with no plugin. Inputs were scripted. The game computed motion and damage. The public build keeps the 0.2.0 flight logic and updates plugin identity and version information.
- **Outside the automated tests** are physical input devices, long flights with wing fatigue, and live multiplayer sessions with a separate client or dedicated server. Aircraft and third-party mod coverage is partial.

### Reporting a problem

Include the game and mod versions, aircraft, input device, control mode and HUD label. For a turn, include entry speed, minimum speed, altitude change, turn time and throttle setting (MIL or afterburner). For multiplayer, include the host permissions. Remove personal information from any logs you share.

---

## Русский

### Сборка в Windows

Понадобятся установленная Nuclear Option с BepInEx 5, Windows PowerShell, компилятор C# из .NET Framework 4 и среда .NET 8 для тестов. Сборка использует библиотеки из вашей папки игры. В установочный архив входят только мод и инструкция.

Выполните команды из корня репозитория. Если игра установлена в другом месте, добавьте к первой команде параметр `-Game 'D:\SteamLibrary\steamapps\common\Nuclear Option'` со своим путём.

```powershell
.\build.ps1 -Test
.\package.ps1
```

После сборки появится `dist/GOverride.dll`. В папке `release/` будут установочный ZIP, отдельная DLL, контрольные суммы SHA-256 и локальный манифест NOMNOM. Скрипты не устанавливают и не публикуют мод. Контрольные суммы относятся к файлам релиза. При повторной сборке компилятор создаёт новую временную метку и идентификатор модуля.

### Что проверено

- **Версия 1.0.0** прошла 6 138 проверок состояния режима, отклика по тангажу, нагрузки и предупреждений. В симуляциях прошли 61 проверка ввода и 23 проверки состояния хоста и клиента. Отдельно проверялись разбор разрешений и передача данных через Mirage при позднем входе, изменении и удалении разрешений.
- **Предыдущие полётные испытания** проходили в Nuclear Option 0.35.3, сборка Steam 27560655, с BepInEx 5.4.23.4. Из 75 записей 57 относятся к версии 0.2.0, девять к промежуточной сборке, семь к 0.1.0 и две к игре без плагина. Программа задавала команды пилота. Движение и повреждения рассчитывала игра. В публичной версии сохранена логика полёта 0.2.0 и обновлены имя, идентификатор и версия плагина.
- **За рамками автоматических проверок** остались реальные устройства ввода, длительные полёты с усталостью крыла и сетевая игра с отдельным клиентом или выделенным сервером. Испытания охватывают лишь часть самолётов и сочетаний сторонних модов.

### Как сообщить о проблеме

Укажите версии игры и мода, самолёт, устройство управления, режим и надпись на HUD. Для разворота пригодятся скорость на входе и в самой медленной точке, изменение высоты, время манёвра и режим тяги (MIL или форсаж). Для сетевой игры укажите разрешения хоста. Перед публикацией логов удалите личные данные.
