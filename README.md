# GTA VI Kurdish (Sorani) language mod

Complete Sorani Kurdish text for GTA VI, made by **DNiLX & WiNLAD**.
The installer builds the Kurdish `data.rpf` and `story000.rpf` from **your own game files**. No game files are included here.

## Download
Get `GTA6-Kurdish-Setup.exe` from the [latest release](../../releases/latest). The installer updates itself and the translation automatically.
Windows SmartScreen may warn about an unsigned app: check the SHA-256 in `latest.json` if you want to verify the download.

## Use
1. Close the game and the launcher (VODKA, Tequila or Ignition).
2. Run `GTA6-Kurdish-Setup.exe`. Choose the game folder (`game_scarlett_master.exe`, `data.rpf`) and the launcher folder (VODKA, Tequila or Ignition) yourself.
3. Tick what you want (Kurdish text, mod menu) and press Install. Tick and press Remove to uninstall: only files that this installer put there are removed.
   The switch button changes between Kurdish and English without reinstalling.
4. Start the game with the language set to **English**: the text shows in Kurdish.

## Verify the download
1. **Source code is public** in `installer/` (the installer) and `translation-tools/` (how the translation text is built) and `plugin/` (the plugin that lets the game open the rebuilt archives). Read it and compare. The Git history shows when each part was written.
2. **SHA-256:** `latest.json` lists the SHA-256 of every release file. Check yours with `certutil -hashfile GTA6-Kurdish-Setup.exe SHA256` (Windows).
3. **Provenance:** every release file is attested by GitHub Actions. With the GitHub CLI: `gh attestation verify GTA6-Kurdish-Setup.exe --repo dnil3x/gta6-kurdish`. This proves the file was published by this repository. It does not prove the contents are safe: read the source for that.
4. **Third-party files:** Kerosene and vicerpf are included unchanged from their authors (see credits). Compare them with the official downloads.

What is ours: the Kurdish translation, the shaping and wrapping tools, and the installer. The installer builds the archives from the player's own game files; no game files are published.

## Credits and sources (not made by us)
This project is only the Kurdish translation and the installer. The tools below belong to their authors; please support them.

| What | Author / source |
|---|---|
| **VODKA** (launcher / runtime) | skuza-oss, https://github.com/skuza-oss/vodka |
| **Kerosene** (mod menu, optional component) | ACDevKit, https://github.com/ACDevkit/Kerosene , https://kerosene.gg |
| **vicerpf** (RPF patch tool, MIT license, see `LICENSE-vicerpf.txt`) | Ethan Aldrich |

Kerosene is included only as an optional component of the installer; all rights belong to its authors. If you are an author and want something removed, open an issue and it will be removed.

This is an unofficial fan project, not affiliated with or endorsed by Rockstar Games, Take-Two Interactive, or the authors above. You need your own copy of the game.

---

## کوردی
وەرگێڕانی تەواوی کوردیی سۆرانی بۆ GTA VI، لەلایەن **DNiLX و WiNLAD**.
دامەزرێنەرەکە فایلی کوردیی یاریەکە لە فایلی خۆتەوە دروست دەکات. هیچ فایلێکی یاری لێرە نییە.

**دابەزاندن:** `GTA6-Kurdish-Setup.exe` لە [Releases](../../releases/latest) دابگرە. خۆی و وەرگێڕانەکە نوێ دەکاتەوە.

**سەرچاوەکان:** VODKA (skuza-oss)، Kerosene (ACDevKit)، vicerpf (Ethan Aldrich). ئەمانە هی ئێمە نین و مافەکانیان هی خاوەنەکانیانە.
