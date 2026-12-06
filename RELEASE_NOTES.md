### Madagascar (2005) on Windows 10/11 — launch, sound and Full HD in one file

* **Crash on start fixed.** The game dies with `0xC0000005` at `Game.exe+0x0016F55C`: it calls
  `QueryInterface(IID_IDirectSoundFXI3DL2Reverb)` on an object that modern Windows never creates and never
  checks the result. `MadagascarFix.exe` starts the game suspended and patches that helper to `xor eax,eax; ret`
  **in memory only** — the executable on disk is not modified (no admin needed, no CD check touched).
* **Sound fixed.** DirectSound on Windows 10/11 cannot create a single 3D (`CTRL3D`) buffer on this machine —
  `0x80070057 E_INVALIDARG` for every variant on every output device (measured, see `README.md`). That is why the
  menus had sound while the levels were silent. The tool extracts **DSOAL 0.9.9 + OpenAL Soft 1.24.3** next to
  `Game.exe`, so the original audio path succeeds and real EAX / environmental reverb works.
* **Full HD.** A resolution menu (default 1920×1080, also 2560×1440 / 1600×1200 / 1280×720) writes
  `HKCU\Software\Activision\Madagascar\Settings\Display\Resolution`.
* One `MadagascarFix.exe` (~1.6 MB), no installer, no dependencies, x86. Drop it into the game folder and
  double-click.
* MIT licensed. DSOAL / OpenAL Soft stay separate, replaceable DLLs (see `NOTICE.md`).

---

### «Мадагаскар» (2005) на Windows 10/11 — запуск, звук и Full HD одним файлом

* **Падение при запуске исправлено.** Игра падает с `0xC0000005` по адресу `Game.exe+0x0016F55C`: она вызывает
  `QueryInterface(IID_IDirectSoundFXI3DL2Reverb)` у объекта, который современная Windows не создаёт, и не
  проверяет результат. `MadagascarFix.exe` запускает игру приостановленной и правит эту функцию на
  `xor eax,eax; ret` **только в оперативной памяти** — файл на диске не меняется (права администратора и
  проверка диска не затрагиваются).
* **Звук исправлен.** DirectSound в Windows 10/11 на этой машине не может создать ни один 3D-буфер (`CTRL3D`):
  `0x80070057 E_INVALIDARG` для всех вариантов и на всех устройствах вывода (замерено, см. `README.md`).
  Поэтому в меню звук был, а в уровнях — нет. Программа распаковывает **DSOAL 0.9.9 + OpenAL Soft 1.24.3**
  рядом с `Game.exe`, после чего штатный путь звука работает, включая настоящую EAX-реверберацию.
* **Full HD.** Меню разрешений (по умолчанию 1920×1080, также 2560×1440 / 1600×1200 / 1280×720) пишет
  `HKCU\Software\Activision\Madagascar\Settings\Display\Resolution`.
* Один `MadagascarFix.exe` (~1,6 МБ), без установщика и зависимостей, x86. Положить в папку игры и запустить.
* Лицензия MIT. DSOAL / OpenAL Soft остаются отдельными заменяемыми DLL (см. `NOTICE.md`).
