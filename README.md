# MadagascarFix

**One-file launcher that fixes *Madagascar* (2005) on Windows 10/11: the startup crash, the missing in-game sound, and the resolution.**

[Русская версия ниже ↓](#русская-версия)

---

## Which game is this for?

| | |
|---|---|
| **Game** | *Madagascar* (2005) — the movie tie-in |
| **Alias** | *Madagascar (TM)*, «Мадагаскар» (RU release) |
| **Developer** | Beenox |
| **Publisher** | Activision |
| **Engine** | RenderWare (DirectX 8, DirectSound, Bink Video) |
| **Target folder** | `C:\Program Files (x86)\Activision\Мадагаскар\` (InstallShield install, product code `{0FB261F3-6F16-43FD-A404-F377C169B937}`) |
| **Executables** | `Launcher.exe`, `Game\Game.exe` (PE32, ImageBase `0x400000`, link date 2005-06-14) |
| **Disc** | CD release `MADGSCR_1` (SafeDisc markers on the disc, but the installed exe is clean) |

This tool does **not** include any game files. You need your own legal copy of the game.

## Symptoms it fixes

1. **The game does not start** — the process dies instantly with `0xC0000005` (access violation) at `Game.exe+0x0016F55C`.
   Windows Error Reporting says: `Faulting module Game.exe, exception 0xc0000005, offset 0x0016f55c`.
2. **Sound works in menus but not in the game** (or no sound at all). In-game: silence while driving the levels.
3. **Only old 4:3 resolutions** — the game is stuck at e.g. `1600x1200`, no Full HD.

## What it does

On a double click it runs a small wizard:

| Step | Action |
|---|---|
| **Sound** | Extracts the bundled 32-bit **DSOAL** (`dsound.dll`, `dsoal-aldrv.dll`, `alsoft.ini`) into the **`Game` folder — next to `Game.exe`**, which is the only place Windows loads `dsound.dll` from. DSOAL replaces the broken DirectSound with OpenAL and implements 3D sound + EAX properly. An existing `dsound.dll` is backed up as `dsound.dll.bak`. |
| **Launch fix** | Patches one function **in memory only** (`0x0056F540` → `xor eax,eax; ret`), bypassing the unchecked `QueryInterface(IID_IDirectSoundFXI3DL2Reverb)` call that crashes. Applied **only if DSOAL could not be installed** — with working DirectSound it is not needed. `Game.exe` on disk is never modified. |
| **Resolution** | Menu: `1920x1080` (default), `2560x1440`, `1600x1200`, `1280x720`, or "leave as is". Written to `HKCU\Software\Activision\Madagascar\Settings\Display\Resolution`. |
| **Run** | Starts `Game.exe` and reports the result (window title found / exit code with a human-readable explanation). |

## Usage

1. Copy `MadagascarFix.exe` into the game folder (`C:\Program Files (x86)\Activision\Мадагаскар\`, next to `Launcher.exe`).
2. Run it. Accept the UAC prompt (needed to write the DLLs into `Program Files`).
3. Press `Enter` for Full HD — the game starts by itself.

Run it again any time; it is idempotent (it will not overwrite an already-correct `dsound.dll`).

The game is located automatically: registry `HKLM\SOFTWARE\WOW6432Node\Activision\Madagascar\InstallPath` → own folder (`Game\Game.exe`, `Game.exe`, `..\Game\Game.exe`) → the standard path.
Custom install:

```bat
MadagascarFix.exe --game "D:\Games\Madagascar\Game\Game.exe"
```

## Command line

```
MadagascarFix.exe                          wizard: sound + resolution + launch
MadagascarFix.exe --run [--res 1920x1080]  launch immediately
MadagascarFix.exe --check                  diagnostics (files, DSOAL, registry, disc)
MadagascarFix.exe --fixres 1920x1080       resolution only
MadagascarFix.exe --install-dsoal <folder> install DSOAL from a folder
MadagascarFix.exe --patch                  force the memory patch even with DSOAL
MadagascarFix.exe --shortcut               create a desktop shortcut
MadagascarFix.exe --debug                  verbose log of DLL loads and exceptions
MadagascarFix.exe --help
```

Log file: `madagascar_fix.log` next to the program.

## How it works (technical)

* `Game.exe` is a 32-bit PE with `DllCharacteristics = 0` (no ASLR, no NX), so its image base is always `0x400000`,
  and inside `.text` the file offset equals the RVA (`RawPtr == VA`).
* The crashing function sits at file offset **`0x16F540`**; its signature is unique in the binary:

  ```
  83 EC 34 8B 44 24 38 8D 54 24 00 C7 44 24 00 00 00 00 00 52 8B 00 68 C8 33 5E 00 50 8B 08 FF 11
  ```

  It loads a DirectSound object, pushes `&IID_IDirectSoundFXI3DL2Reverb` (`{4B166A6A-0D66-43F3-80E3-EE6280DEE1A4}`)
  and calls the first vtable entry (`QueryInterface`) **without checking the pointer for NULL** → `0xC0000005`.
  The only call site (`0x16BF56`) ignores the return value and the function is `cdecl`, so replacing the whole
  body with `xor eax, eax; ret` is safe: the game simply runs without EAX reverb.
* The "no sound in game" cause is different: modern Windows `dsound.dll` **refuses to create 3D buffers**.
  Measured on Windows 11 24H2: `CreateSoundBuffer` with any `CTRL3D` flag returns `0x80070057 E_INVALIDARG`
  on all 6 audio devices, while plain 2D buffers succeed — menus play (2D), levels stay silent (3D).
  That is exactly what DSOAL fixes.
* DSOAL is loaded by the game because Windows resolves `dsound.dll` from the directory of the loading executable,
  i.e. **`Game\`** — not the install root. This was the reason the sound stayed broken in an earlier version.

## Requirements

* Windows 10 / 11, x86 or x64 (the game is 32-bit).
* .NET Framework 4.x (built into Windows 10/11) — the tool is a small C# .NET app, no runtime install needed.
* Administrator rights for the first run (copies DLLs into `Program Files`).

## Anti-virus / SmartScreen

* The program is unsigned (compiled locally), so SmartScreen may show *"Windows protected your PC"* →
  **More info → Run anyway**.
* Some scanners flag `dsound.dll` replacement as suspicious. That is a known false positive for DSOAL;
  add the game folder to exclusions if necessary.

## Known limitations

* Only fullscreen resolution is managed; windowed mode is not implemented.
* The memory patch only works for the original 2005 `Game.exe` (verified by signature). If your copy differs,
  the tool reports `[!] сигнатура не найдена` and relies on DSOAL alone.
* Tested on the Russian CD release `MADGSCR_1` on Windows 11 24H2 (build 26300).

## Building from source

Needs only the .NET Framework C# compiler shipped with Windows (no Visual Studio, no NuGet):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Output: `dist\MadagascarFix.exe` with DSOAL embedded as resources
(`DSOUND_DLL`, `DSOAL_ALDRV_DLL`, `ALSOFT_INI`).

## Third-party components

See [NOTICE.md](NOTICE.md). Bundled: DSOAL 0.9.9 (ThreeDeeJay/dsoal) and OpenAL Soft 1.24.3.

## License

My code — MIT, see [LICENSE](LICENSE). Bundled third-party binaries keep their own licenses.

---

# Русская версия

**Одним файлом чинит *«Мадагаскар»* (2005) на Windows 10/11: вылет при запуске, отсутствие звука в игре и разрешение экрана.**

## Для какой это игры

| | |
|---|---|
| **Игра** | *Madagascar* (2005) — игра по мультфильму |
| **Названия** | *Madagascar (TM)*, «Мадагаскар» (российское издание) |
| **Разработчик** | Beenox |
| **Издатель** | Activision |
| **Движок** | RenderWare (DirectX 8, DirectSound, Bink Video) |
| **Папка игры** | `C:\Program Files (x86)\Activision\Мадагаскар\` (установка InstallShield, код продукта `{0FB261F3-6F16-43FD-A404-F377C169B937}`) |
| **Файлы** | `Launcher.exe`, `Game\Game.exe` (PE32, база `0x400000`, дата сборки 14.06.2005) |
| **Носитель** | CD `MADGSCR_1` (на диске маркеры SafeDisc, но установленный exe чистый) |

Файлов самой игры здесь **нет** — нужна ваша лицензионная копия.

## Какие проблемы решает

1. **Игра не запускается** — падение `0xC0000005` (access violation) по адресу `Game.exe+0x0016F55C`:
   `Faulting module Game.exe, exception 0xc0000005, offset 0x0016f55c`.
2. **Звук есть в меню, но нет в игре** (или нет вообще). В уровнях — тишина.
3. **Только старые разрешения 4:3** — например застряло на `1600x1200`, Full HD нет.

## Что делает программа

Мастер при двойном щелчке:

| Шаг | Действие |
|---|---|
| **Звук** | Распаковывает встроенный 32-битный **DSOAL** (`dsound.dll`, `dsoal-aldrv.dll`, `alsoft.ini`) **в папку `Game`, рядом с `Game.exe`** — только оттуда Windows загружает `dsound.dll`. DSOAL подменяет сломанный DirectSound на OpenAL и честно реализует 3D-звук и EAX. Прежний `dsound.dll` сохраняется как `dsound.dll.bak`. |
| **Запуск** | Правит **только память** процесса (`0x0056F540` → `xor eax,eax; ret`), обходя незащищённый вызов `QueryInterface(IID_IDirectSoundFXI3DL2Reverb)`, который роняет игру. Применяется **только если DSOAL не установился** — с рабочим звуком она не нужна. Файл `Game.exe` на диске не меняется. |
| **Разрешение** | Меню: `1920x1080` (по умолчанию), `2560x1440`, `1600x1200`, `1280x720`, «не менять». Пишется в `HKCU\Software\Activision\Madagascar\Settings\Display\Resolution`. |
| **Запуск игры** | Запускает `Game.exe` и сообщает результат (найдено ли окно / код выхода с расшифровкой). |

## Как пользоваться

1. Скопируйте `MadagascarFix.exe` в папку игры `C:\Program Files (x86)\Activision\Мадагаскар\` (рядом с `Launcher.exe`).
2. Запустите, согласитесь на запрос администратора (нужен, чтобы записать DLL в `Program Files`).
3. `Enter` = Full HD — игра запустится сама.

Запускать можно сколько угодно раз — программа идемпотентна, уже правильный `dsound.dll` она не перезапишет.

Игра ищется автоматически: реестр `HKLM\SOFTWARE\WOW6432Node\Activision\Madagascar\InstallPath` → своя папка
(`Game\Game.exe`, `Game.exe`, `..\Game\Game.exe`) → стандартный путь. Нестандартная установка:

```bat
MadagascarFix.exe --game "D:\Games\Мадагаскар\Game\Game.exe"
```

## Ключи командной строки

```
MadagascarFix.exe                          мастер: звук + разрешение + запуск
MadagascarFix.exe --run [--res 1920x1080]  запустить сразу
MadagascarFix.exe --check                  диагностика (файлы, DSOAL, реестр, диск)
MadagascarFix.exe --fixres 1920x1080       только разрешение
MadagascarFix.exe --install-dsoal <папка>  поставить DSOAL из папки
MadagascarFix.exe --patch                  применять правку памяти даже с DSOAL
MadagascarFix.exe --shortcut               ярлык на рабочем столе
MadagascarFix.exe --debug                  подробный лог загрузки DLL и исключений
MadagascarFix.exe --help
```

Лог: `madagascar_fix.log` рядом с программой.

## Почему это работает (техника)

* `Game.exe` — 32-битный PE с `DllCharacteristics = 0` (без ASLR и NX): база всегда `0x400000`, а внутри `.text`
  файловое смещение совпадает с RVA.
* Функция падения лежит по смещению **`0x16F540`**, её сигнатура в файле единственная:

  ```
  83 EC 34 8B 44 24 38 8D 54 24 00 C7 44 24 00 00 00 00 00 52 8B 00 68 C8 33 5E 00 50 8B 08 FF 11
  ```

  Она берёт объект DirectSound, кладёт на стек `&IID_IDirectSoundFXI3DL2Reverb`
  (`{4B166A6A-0D66-43F3-80E3-EE6280DEE1A4}`) и вызывает первую функцию vtable (`QueryInterface`)
  **не проверив указатель на NULL** → `0xC0000005`. Единственный вызов (`0x16BF56`) результат игнорирует,
  соглашение `cdecl`, поэтому замена тела на `xor eax,eax; ret` безопасна: игра просто работает без EAX-реверберации.
* Причина «нет звука в игре» другая: современный `dsound.dll` **не создаёт 3D-буферы**. Замер на Windows 11 24H2:
  `CreateSoundBuffer` с любым флагом `CTRL3D` возвращает `0x80070057 E_INVALIDARG` на всех 6 звуковых устройствах,
  а обычные 2D-буферы создаются. Меню играет (2D), уровни молчат (3D). Именно это лечит DSOAL.
* DSOAL подхватывается потому, что Windows берёт `dsound.dll` из папки запускаемого exe, то есть из **`Game\`**,
  а не из корня установки. В прошлой версии файлы лежали в корне — поэтому звук не появился.

## Требования

* Windows 10/11, x86 или x64 (игра 32-битная).
* .NET Framework 4.x (в Windows 10/11 уже есть) — ставить ничего не нужно.
* Права администратора при первом запуске (копирование DLL в `Program Files`).

## Антивирус и SmartScreen

* Программа не подписана (собрана локально), поэтому SmartScreen может показать «Windows защитила ваш компьютер» →
  **Подробнее → Выполнить в любом случае**.
* Некоторые антивирусы ругаются на подмену `dsound.dll`. Для DSOAL это известное ложное срабатывание;
  при необходимости добавьте папку игры в исключения.

## Ограничения

* Управляется только полноэкранное разрешение, оконный режим не реализован.
* Правка памяти работает только с оригинальным `Game.exe` (проверка по сигнатуре). Если у вас другой файл,
  программа сообщит `[!] сигнатура не найдена` и ограничится DSOAL.
* Проверено на российском CD-издании `MADGSCR_1` под Windows 11 24H2 (build 26300).

## Сборка из исходников

Нужен только компилятор C# из состава .NET Framework (без Visual Studio и NuGet):

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Результат: `dist\MadagascarFix.exe` с встроенным DSOAL (ресурсы `DSOUND_DLL`, `DSOAL_ALDRV_DLL`, `ALSOFT_INI`).

## Сторонние компоненты

См. [NOTICE.md](NOTICE.md). Внутри: DSOAL 0.9.9 (ThreeDeeJay/dsoal) и OpenAL Soft 1.24.3.

## Лицензия

Мой код — MIT, см. [LICENSE](LICENSE). У встроенных сторонних библиотек свои лицензии.
