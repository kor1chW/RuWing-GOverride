# RuWing-GOverride

**One key for G and angle-of-attack limits in Nuclear Option**<br/>
By [kor1chW](https://github.com/kor1chW) · BepInEx 5 · Nuclear Option 0.35.3

[Download 1.0.0](https://github.com/kor1chW/RuWing-GOverride/releases/download/v1.0.0/RuWing-GOverride-1.0.0.zip) · [Release notes](https://github.com/kor1chW/RuWing-GOverride/releases/tag/v1.0.0) · [Русская инструкция](#русский)

Each flight starts with the aircraft's normal protections. Press **Backslash** (`\`) to override both the G and angle-of-attack (AoA) limits. Press it again to restore them. The mod leaves your stability assist setting alone.

Look for **G + AOA OFF** next to the maximum G reading. If you see only one limit listed, the other protection is still in effect.

## Install

1. Close Nuclear Option. Install BepInEx 5 if needed. Disable **The Cobra Button (NOCobra)** because both plugins change the same flight control calculation.
2. Download **RuWing-GOverride-1.0.0.zip** from [Releases](https://github.com/kor1chW/RuWing-GOverride/releases/latest). Merge the `BepInEx` folder into the folder containing `NuclearOption.exe`.
3. Check that there is exactly one copy of `BepInEx/plugins/GOverride/GOverride.dll`. The standalone `GOverride.dll` in the release is the same plugin. Use either installation method.
4. Launch the game and open **Settings → G-OVERRIDE**. The language button switches between English and Russian.

**Upgrading from 0.1.0 or 0.2.0**<br/>
Back up the old DLL and configuration outside the game folder. Replace the old DLL. To keep your bindings and preferences, copy your previous `*.goverride.cfg` in `BepInEx/config` to `com.ruwing.goverride.cfg` before the first launch. If the new file already exists, back it up before merging settings. Check the host permissions after upgrading.

**Uninstall**<br/>
Close the game and remove `GOverride.dll`. You can keep the configuration for later.

## Flying with the override

- **G + AoA** is the default. Choose **G** or **AoA** to override just one protection.
- **Toggle** switches the override on and off. By default, pausing or leaving the game window restores the limits. You can change this in settings.
- **Hold** keeps the override active while a bound button is down. After a pause or focus change, release and press again.
- **Bindings** lets you assign a button per device. Select a device and press a button within 12 seconds. Esc cancels. An asterisk marks a binding already used by the game.
- Switching aircraft or losing manual control resets the override. Helicopters and aircraft without a compatible fly-by-wire controller are excluded.

With the G override active, the first 30% of pitch input keeps the normal response. Beyond that point, the extra command builds progressively. Full stick requests the aircraft's own maximum pitch rate. Pulling harder can raise the nose while the flight path is still descending. Watch your speed, altitude and load.

## HUD

| Indication | Meaning |
| --- | --- |
| `G + AOA OFF` | Both limits are overridden. |
| `G LIM OFF` / `AOA LIM OFF` | Only the indicated limit is overridden. |
| `PILOT G` | Acceleration at the pilot reached 16 G. The cockpit G reading can differ. |
| `WING LOAD` | Force or torque reached 80% of a monitored wing joint's current limit. |
| `PILOT G / WING` | Both warnings are active. |
| `HOST RESTRICTED` | The host has not granted the requested override. |
| `UNAVAILABLE` | The aircraft or controller does not support the requested override. |

Warnings run while an override or wing fatigue is active. They cover only recognized wing joints with measurable limits. A sudden load can cause damage before you have time to react.

## Optional wing fatigue

**Single-player only, off by default.** Each monitored joint accumulates wear above 70% of its limit, even with normal protections active. When the load falls to 55% or less, the joint's strength can decrease by up to 12% of its original value over the flight. The game handles breakage. Turning fatigue off or changing aircraft resets the accumulated wear. Detached parts stay detached.

## Multiplayer

The host and each pilot who wants to use the override need the mod. **Both permissions start off.** The host can allow G and AoA separately under **Settings → G-OVERRIDE**. The same rules apply to the host. A revoked permission restores the corresponding limit. A new permission requires a fresh activation.

Dedicated server operators can set `AllowG` and `AllowAoA` under `[Host]` in `BepInEx/config/com.ruwing.goverride.cfg` before starting the server. Wing fatigue is always disabled in multiplayer.

[Build instructions and test coverage](https://github.com/kor1chW/RuWing-GOverride/blob/v1.0.0/TESTING.md) · [Report an issue](https://github.com/kor1chW/RuWing-GOverride/issues)

---

## Русский

**Одна кнопка для снятия ограничений по перегрузке и углу атаки в Nuclear Option**<br/>
Автор [kor1chW](https://github.com/kor1chW) · BepInEx 5 · Nuclear Option 0.35.3

[Скачать 1.0.0](https://github.com/kor1chW/RuWing-GOverride/releases/download/v1.0.0/RuWing-GOverride-1.0.0.zip) · [Описание выпуска](https://github.com/kor1chW/RuWing-GOverride/releases/tag/v1.0.0)

В начале вылета действуют штатные защиты. Нажмите **обратную косую черту** (`\`), чтобы снять ограничения по перегрузке (G) и углу атаки (AoA). Нажмите ещё раз, чтобы вернуть их. Выбранный в игре режим стабилизации сохраняется.

Рядом с максимальной перегрузкой появится **G + AOA OFF**. Если указан только один ограничитель, вторая защита остаётся включённой.

### Установка

1. Закройте Nuclear Option. Установите BepInEx 5, если его ещё нет. Отключите **The Cobra Button (NOCobra)**. Оба мода меняют один и тот же расчёт управления.
2. Скачайте **RuWing-GOverride-1.0.0.zip** со [страницы релиза](https://github.com/kor1chW/RuWing-GOverride/releases/latest). Скопируйте папку `BepInEx` из архива в папку с `NuclearOption.exe`, сохранив остальные моды.
3. Проверьте, что установлена одна копия `BepInEx/plugins/GOverride/GOverride.dll`. Отдельная DLL на странице релиза содержит тот же мод. Достаточно одного способа установки.
4. Запустите игру и откройте **Настройки → G-OVERRIDE**. Кнопка RU/EN меняет язык меню мода.

**Обновление с 0.1.0 или 0.2.0**<br/>
Сохраните копии старой DLL и настроек за пределами папки игры. Замените DLL. Чтобы перенести назначения кнопок и настройки, перед первым запуском скопируйте прежний файл `*.goverride.cfg` в той же папке `BepInEx/config` под именем `com.ruwing.goverride.cfg`. Если новый файл уже существует, сохраните его копию перед переносом. Проверьте разрешения хоста после обновления.

**Удаление**<br/>
Закройте игру и удалите `GOverride.dll`. Файл настроек можно оставить.

### Управление в полёте

- **G + AoA** выбрано по умолчанию. Можно снимать только ограничение по перегрузке или только защиту по углу атаки.
- **Переключение** включает и выключает режим по нажатию. По умолчанию пауза и смена окна возвращают штатные защиты. Этот сброс можно отключить в настройках.
- **Удержание** действует, пока нажата хотя бы одна назначенная кнопка. После паузы или смены окна отпустите кнопку и нажмите снова.
- В разделе **Назначение кнопок** выберите устройство и нажмите нужную кнопку в течение 12 секунд. Esc отменяет назначение. Звёздочка означает, что игра уже использует эту кнопку.
- При смене самолёта или потере ручного управления режим сбрасывается. Вертолёты и самолёты без совместимой электронной системы управления исключены.

При снятии ограничения G первые 30% хода ручки сохраняют штатный отклик по тангажу. Дальше дополнительная команда нарастает плавно. При полном отклонении мод запрашивает максимальную угловую скорость тангажа для этого самолёта. Нос может уже подняться, пока самолёт продолжает снижаться. Следите за скоростью, высотой и перегрузкой.

### Индикация

| Надпись | Значение |
| --- | --- |
| `G + AOA OFF` | Сняты оба ограничения. |
| `G LIM OFF` / `AOA LIM OFF` | Снято только указанное ограничение. |
| `PILOT G` | Ускорение в точке пилота достигло 16 G. Показания прибора могут отличаться. |
| `WING LOAD` | Сила или момент достигли 80% текущего предела одного из отслеживаемых креплений крыла. |
| `PILOT G / WING` | Обе угрозы одновременно. |
| `HOST RESTRICTED` | Хост не разрешил выбранный режим. |
| `UNAVAILABLE` | Самолёт или его система управления не поддерживают выбранный режим. |

Предупреждения работают при снятых ограничениях или включённой усталости крыла. Мод отслеживает только распознанные крепления с известными пределами. При резком скачке нагрузки времени на реакцию может не хватить.

### Усталость крыла

**Только для одиночной игры. По умолчанию выключена.** Каждое отслеживаемое крепление накапливает износ при нагрузках выше 70% своего предела, даже со штатными защитами. Когда нагрузка снижается до 55% или меньше, применяется накопленный износ. За вылет прочность крепления может снизиться максимум на 12% от исходной. Разрушение рассчитывает игра. Отключение функции или смена самолёта сбрасывает накопленный износ. Оторванные детали не восстанавливаются.

### Сетевая игра

Мод нужен хосту и каждому пилоту, который хочет снимать ограничения. **Изначально оба разрешения выключены.** Хост отдельно разрешает G и AoA в разделе **Настройки → G-OVERRIDE**. Правила действуют и на самого хоста. При отзыве разрешения соответствующая защита возвращается. После выдачи нового разрешения режим нужно активировать заново.

На выделенном сервере задайте `AllowG` и `AllowAoA` в разделе `[Host]` файла `BepInEx/config/com.ruwing.goverride.cfg` перед запуском. В сетевой игре усталость крыла всегда выключена.

[Сборка и результаты проверок](https://github.com/kor1chW/RuWing-GOverride/blob/v1.0.0/TESTING.md#русский) · [Сообщить об ошибке](https://github.com/kor1chW/RuWing-GOverride/issues)

---

Developed by [kor1chW](https://github.com/kor1chW) with AI assistance.<br/>
Автор [kor1chW](https://github.com/kor1chW). При разработке использовался ИИ.
