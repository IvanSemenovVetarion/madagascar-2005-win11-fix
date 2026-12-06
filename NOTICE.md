# Third-party components / Сторонние компоненты

`MadagascarFix.exe` embeds the following 32-bit binaries (as .NET resources `DSOUND_DLL`,
`DSOAL_ALDRV_DLL`, `ALSOFT_INI`) and extracts them next to `Game.exe` at run time:

| Component | Version | Files | Source | License |
|---|---|---|---|---|
| **DSOAL** | 0.9.9 (commit `fbf9a27`) | `dsound.dll` | https://github.com/ThreeDeeJay/dsoal | MIT (see upstream `LICENSE`) |
| **OpenAL Soft** | 1.24.3 (commit `dc7d705`) | `dsoal-aldrv.dll` | https://github.com/kcat/openal-soft | LGPL (see upstream `COPYING`) |

`alsoft.ini` is the OpenAL Soft configuration shipped with the DSOAL release.

Both libraries are distributed as **separate, replaceable DLL files** next to the game executable —
they are not statically linked into `MadagascarFix.exe`'s own code, and users may substitute their own
builds of `dsound.dll` / `dsoal-aldrv.dll` at any time. No changes were made to their sources.

No game assets, executables, textures, audio or other content from *Madagascar* (2005) are included.
*Madagascar*, *Madagascar (TM)* and related marks belong to their respective owners (DreamWorks / Activision).

---

## Русский

В `MadagascarFix.exe` встроены 32-битные библиотеки **DSOAL 0.9.9** (MIT) и **OpenAL Soft 1.24.3** (LGPL)
в виде отдельных подменяемых файлов `dsound.dll` и `dsoal-aldrv.dll`; исходники не изменялись,
лицензии — в их репозиториях (ссылки в таблице выше).

Файлов самой игры в проекте нет. Права на «Мадагаскар» принадлежат их владельцам (DreamWorks / Activision).
