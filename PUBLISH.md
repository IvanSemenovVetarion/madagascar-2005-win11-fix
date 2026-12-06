# Как выложить на GitHub / How to publish to GitHub

> ✅ **Опубликовано / Published:** https://github.com/IvanSemenovVetarion/madagascar-2005-win11-fix
> — ветка `main`, релиз `v2.0` с прикреплённым архивом
> https://github.com/IvanSemenovVetarion/madagascar-2005-win11-fix/releases/download/v2.0/madagascar-fix-v2.0.zip
>
> Инструкции ниже оставлены для повторной публикации/форка (или публикации через **GitHub Desktop**:
> Add local repository → `C:\Users\Vetar\Desktop\DeepSeek\madagascar-fix` → Publish/Push).
> The instructions below are kept for re-publishing, forking, or publishing through GitHub Desktop.

---

## Что лежит в папке / What is inside

```
madagascar-fix/
├── src/MadagascarFix.cs      # C# source (single file, .NET Framework 4, x86)
├── payload/                  # embedded binaries: dsound.dll, dsoal-aldrv.dll, alsoft.ini
├── dist/MadagascarFix.exe    # ready-to-use build (1.6 MB, self-contained)
├── dist/madagascar-fix-v2.0.zip
├── build.ps1                 # rebuilds dist/ with csc.exe only
├── README.md                 # English + Русская версия
├── CHANGELOG.md  LICENSE  NOTICE.md  .gitignore
```

## Вариант A — через сайт GitHub (без установки git) / Web UI

1. https://github.com/new → **Repository name:** `madagascar-2005-win11-fix`
2. **Description (EN):**
   `Launch, sound and widescreen fixes for Madagascar (2005, Activision/Beenox) on Windows 10/11 — one file, no admin, in-memory DirectSound crash patch + DSOAL.`
3. **Description (RU):** `Запуск, звук и Full HD для «Мадагаскара» (2005) на Windows 10/11 — один файл: фикс падения DirectSound в памяти + DSOAL.`
4. Public → **Create repository** → «uploading an existing file» → перетащите **всё содержимое** папки `madagascar-fix`
   (можно перетащить папку целиком; `dist/` лучше тоже загрузить, чтобы .exe был доступен без сборки) → **Commit changes**.
5. ⚙️ Settings → **Topics:** `madagascar`, `activision`, `beenox`, `renderware`, `directsound`, `dsoal`,
   `windows-11`, `retro-gaming`, `game-fix`, `full-hd`, `ea ` — и вкладка **About**: ✅ Releases, ✅ Topics.
6. **Releases → Draft a new release** → Tag `v2.0`, Title `v2.0 — sound fixed`, вставить текст ниже,
   прикрепить `dist/madagascar-fix-v2.0.zip` → **Publish release**.

## Вариант B — git CLI

```powershell
cd "C:\Users\Vetar\Desktop\DeepSeek\madagascar-fix"
git init -b main
git add .
git commit -m "v2.0: fix launch crash, in-game sound (DSOAL) and Full HD for Madagascar (2005) on Win10/11"
git remote add origin https://github.com/<ВАШ_ЛОГИН>/madagascar-2005-win11-fix.git
git push -u origin main
gh release create v2.0 dist/madagascar-fix-v2.0.zip --title "v2.0 — sound fixed" --notes-file RELEASE_NOTES.md
```

Перед публикацией проверьте: `git status` не должен содержать `madagascar_fix.log` (он в `.gitignore`),
а `dist/MadagascarFix.exe` — 1 628 160 байт.

---

## Текст релиза / Release notes (v2.0)

### English

**Madagascar (2005) on Windows 10/11 — launch, sound and Full HD in one file.**

* **Crash on start fixed.** The game crashes with `0xC0000005` at `Game.exe+0x0016F55C`: it calls
  `QueryInterface(IID_IDirectSoundFXI3DL2Reverb)` on an object that modern Windows never creates and
  does not check the result. `MadagascarFix.exe` launches the game suspended and patches that helper to
  `xor eax,eax; ret` **in memory only** — the executable on disk is never modified.
* **Sound fixed.** Windows 10/11 DirectSound cannot create any 3D (`CTRL3D`) buffer here
  (`0x80070057 E_INVALIDARG` for every variant, on every output device — measured), so the game has
  menu sounds but silent levels. The tool extracts **DSOAL 0.9.9 + OpenAL Soft 1.24.3** into the `Game`
  folder, so the original audio path succeeds and real EAX/environmental reverb works.
* **Full HD.** A resolution menu (default 1920×1080) writes `Settings\Display\Resolution`.
* One `MadagascarFix.exe` (~1.6 MB), no installer, no dependencies, x86, works without admin
  (admin is only needed if the game is under `C:\Program Files*`).
* MIT licensed; DSOAL/OpenAL Soft stay separate, replaceable LGPL/MIT DLLs (see `NOTICE.md`).

### Русский

**«Мадагаскар» (2005) на Windows 10/11 — запуск, звук и Full HD одним файлом.**

* **Падение при запуске исправлено.** Игра падает с `0xC0000005` по адресу `Game.exe+0x0016F55C`:
  она вызывает `QueryInterface(IID_IDirectSoundFXI3DL2Reverb)` у объекта, который современная Windows
  не создаёт, и не проверяет результат. `MadagascarFix.exe` запускает игру приостановленной и правит
  эту функцию на `xor eax,eax; ret` **только в оперативной памяти** — файл на диске не меняется.
* **Звук исправлен.** DirectSound в Windows 10/11 здесь не может создать ни один 3D-буфер (`CTRL3D`):
  `0x80070057 E_INVALIDARG` для всех вариантов и на всех устройствах вывода (замерено) — поэтому в меню
  звук есть, а в уровнях нет. Программа распаковывает **DSOAL 0.9.9 + OpenAL Soft 1.24.3** в папку `Game`,
  после чего штатный путь звука работает, включая настоящий EAX-реверберацию.
* **Full HD.** Меню разрешений (по умолчанию 1920×1080) пишет `Settings\Display\Resolution`.
* Один `MadagascarFix.exe` (~1,6 МБ), без установщика и зависимостей, x86, работает без прав
  администратора (они нужны только если игра лежит в `C:\Program Files*`).
* Лицензия MIT; DSOAL/OpenAL Soft остаются отдельными заменяемыми DLL (см. `NOTICE.md`).

---

## Соцсети / короткий анонс

EN: *Madagascar (2005) crashes on Win11, and its levels are silent because DirectSound has no 3D buffers anymore.
Fixed with an in-memory patch + DSOAL — one 1.6 MB exe, MIT, source included: <ссылка>*

RU: *«Мадагаскар» (2005) на Windows 11: падение при старте и тишина в уровнях — вылечено правкой в памяти
плюс DSOAL. Один exe на 1,6 МБ, исходники и MIT-лицензия: <ссылка>*
