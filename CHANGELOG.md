# Changelog

## v2.0 — sound fixed

* **Sound now works in the game, not only in the menus.** DSOAL payload is extracted into the **`Game` folder**
  (next to `Game.exe`) instead of the install root — Windows only resolves `dsound.dll` from the directory of the
  game executable. This was the reason v1.0 left the levels silent.
* The in-memory patch is now **skipped when DSOAL is installed**: the original code path succeeds, so the game keeps
  its real EAX/environmental audio instead of a no-op stub. `--patch` forces the old behaviour.
* `--check` reports the exact DSOAL layout: files in `Game\`, wrong size, missing `dsoal-aldrv.dll`,
  or a useless copy in the install root.
* Interactive wizard on double click: sound → resolution menu (Full HD default) → launch, with `Pause` at the end.
* `--fixres WxH` / `--res WxH`, `--install-dsoal`, `--shortcut`, `--debug`, `--game`, `--wait`.

## v1.0 — crash fixed

* Fixes `0xC0000005` at `Game.exe+0x0016F55C`: in-memory patch `xor eax,eax; ret` at `0x0056F540`
  (unchecked `QueryInterface(IID_IDirectSoundFXI3DL2Reverb)`), applied to a suspended child process.
* `--check` diagnostics (files, engine DLLs, registry display settings, CD-ROM, signature match).
* `--run` / `--debug` (CREATE_PROCESS/LOAD_DLL/EXCEPTION logging, EBP-chain stack walk) / `--shortcut`.
* Resolution selection (`--fixres`), opt-in DSOAL installation.
