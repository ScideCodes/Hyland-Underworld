# Install Hyland Underworld

[Download the Windows installer](https://github.com/ScideCodes/Hyland-Underworld/releases/latest/download/HylandUnderworld-Setup.exe)

## First installation

1. Check that you are using **Schedule I 0.4.7f12, IL2CPP**, on Windows 64-bit.
2. Close the game. Keep a backup of any save you plan to use.
3. Run **HylandUnderworld-Setup.exe**.
4. Confirm the detected game folder, or choose the folder containing `Schedule I.exe`. Steam's **Manage → Browse local files** can help you find it.
5. Leave the included build selected and choose **Install / repair**.
6. Wait for setup to finish, then launch the game through Steam.

The installer includes MelonLoader 0.7.3, its local .NET 6.0.36 runtime, S1API Forked 3.2.4 and the mod. The included build works offline; **Check updates** lists online releases when you want them.

## Co-op

Every player needs the same game version and the same mod build. The current build identifier is **7D6BB884**; it appears at the bottom of the setup sidebar.

The host creates a lobby. Other players join that lobby before the host loads the save. Progress is stored with the host's world. Use a backup when trying the mod with an existing campaign.

## Update or repair

Close the game, download the latest setup and run **Install / repair** again. Update all co-op players together. Keep the release's listed game version in mind when choosing an older build.

## Remove the mod

Close the game, open setup, select the same game folder and choose **Uninstall**. Your saved games are preserved. Other installed mods and their shared requirements may still need separate management.

## If something goes wrong

| Problem | Next step |
| --- | --- |
| Game folder not found | Choose the folder that contains `Schedule I.exe`, rather than the Steam root or the game's data folder. |
| Setup cannot continue | Close Schedule I, check the selected folder and expand **Activity log** for the specific failure. |
| Co-op state differs | Check that every player has the same game version and build, then restart both games and create a fresh lobby. |
| A gameplay error repeats | [Report it](https://github.com/ScideCodes/Hyland-Underworld/issues/new/choose) with clear reproduction steps and the relevant log. |

The game's mod log is `MelonLoader/Latest.log` inside its installation folder. Review logs before posting and remove personal information.

## Release files

- **HylandUnderworld-Setup.exe** — recommended; standalone installer with the offline bundle.
- **HylandUnderworld-Installer-…zip** — the installer, mod archive and manifest together.
- **HylandUnderworld-Mod-…zip** — lightweight payload for existing compatible loader installations and the installer's online update flow. It does not contain the full offline dependencies.
- **HylandUnderworld-Manifest.json** — exact dependency versions and mod DLL checksum.
- **SHA256SUMS.txt** — checksums for the downloadable files.

GitHub's automatic **Source code** archives contain source files; use the installer to play.
