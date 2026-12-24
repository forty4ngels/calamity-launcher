<p align="center"><picture><source media="(prefers-color-scheme: dark)" srcset="docs/banner-dark.png"><img src="docs/banner-light.png" alt="Zodiark Launcher" width="720"></picture></p>

# Zodiark Launcher

**A small Windows launcher that updates FINAL FANTASY XIV 1.0 to version 1.23b and starts it on a private server.**

Part of the FFXIV 1.0 restoration project: **Zodiark Launcher** · Zodiark Server (private for now) · [Zodiark Manager](https://github.com/forty4ngels/zodiark-manager)

**At a glance**

- **What it is:** A launcher for FINAL FANTASY XIV 1.23b ("1.0") private servers that run Project Meteor or a compatible server.
- **Who it's for:** Players joining such a server. Server owners can point their players here.
- **Start here:** [Quick start](#quick-start), seven steps from an installed game to playing.
- **Version:** 1.2.1 (tag `v1.2.1`), 24 December 2026, on the [Releases page](https://github.com/forty4ngels/zodiark-launcher/releases/latest). Signing in and playing with 1.2.1 has not been tried yet. See [Changes](#changes).
- **Formerly:** Calamity Launcher, up to version 1.1.1. Same program, new name ([why](#120-24-december-2026)).
- **Requirements:** Windows 10 or 11, the game installed from disc, the official patch files ([details](#requirements)).
- **License:** [MIT](#license)

## Contents

- [What it does](#what-it-does)
- [Quick start](#quick-start)
- [Requirements](#requirements)
- [Build](#build)
- [The installer](#the-installer)
- [The main window](#the-main-window)
- [Updating the game](#updating-the-game)
- [What the launcher does when you press Play](#what-the-launcher-does-when-you-press-play)
- [Security notes](#security-notes)
- [Troubleshooting](#troubleshooting)
- [Changes](#changes)
- [Known issues](#known-issues)
- [License](#license)

## What it does

The launcher does two things:

- **Updates your installed game to 1.23b** from the official patch files you already have.
- **Signs you in and starts the game** connected to the server you choose.

> [!IMPORTANT]
> **This repository contains the launcher only.** It includes no game files and no patch files, and it downloads none. You need your own legitimately obtained copy of the game and your own copy of the patch files.

## Quick start

You need three things: the game installed from your disc, the patch files, and the address of the server you want to join.

1. **Install the game** from your disc by running `ffxivsetup.exe`, if you have not already. A copy of the disc's files is not an installation: the launcher needs the installed folder. A fresh installation only contains `ffxivboot.exe`, `ffxivconfig.exe` and `ffxivupdater.exe`; that is normal. `ffxivgame.exe` is added by the first patch.
2. **Get the launcher:** from the Releases page, either run the installer `ZodiarkLauncherSetup-<version>.exe`, which adds a Start Menu shortcut and an uninstaller, or download `ZodiarkLauncher.exe` on its own, a single file you can put anywhere. You can also build both yourself (see [Build](#build) below). If Windows SmartScreen warns about an unknown publisher, choose **More info** and then **Run anyway**.
3. **Start the launcher** and check **Game folder**. If the game was installed with its own setup program, the launcher finds the folder itself (since 1.1.1). Otherwise press **Browse...** and pick `ffxivboot.exe` or `ffxivgame.exe` in your installation.
4. **Update the game.** If the line under the game folder says the game needs updating, press **Update...**, choose your patch files (the zip file as you downloaded it, or the folder you unpacked it to) and press **Update**. This takes from a few minutes on an SSD to about half an hour on a slow disk, and needs about 8 GB of free disk space. When it says the game is at version 1.23b, close the window.
5. **Enter the server address** the server's owner gave you. The login page fills itself in.
6. **Create your account:** click **Create an account on this server**, which opens the server's sign-up page in your browser. Then enter the username and password in the launcher.
7. Press **Play**.

> [!TIP]
> After the first time, only your password and step 7 are needed: the launcher remembers everything else.

## Requirements

- Windows 10 or 11 with .NET Framework 4.7.2 or later (already installed on current Windows).
- FINAL FANTASY XIV 1.x installed.
- The official patch files, 52 in total: one boot patch (`D2010.09.18.0000.patch`) and 51 game patches (`D2010.09.19.0000.patch` to `D2012.09.19.0001.patch`), about 6 GB. Keep the file names as they are. They can sit in any folder layout, or inside one zip file.
- A server to connect to, and an account on it.

## Build

No Visual Studio is needed:

```powershell
.\build.bat
```

This creates `bin\ZodiarkLauncher.exe` and runs its self-test. The build runs the compiler twice: the first pass makes a copy of the launcher that draws the application icon and the installer's pictures (in `obj`), and the second pass builds the launcher with that icon. The icon, like all the launcher's artwork, is drawn in code. The only images kept in the repository are the README's two banners, `docs/banner-light.png` and `docs/banner-dark.png`, which the launcher also draws: after a change to the art, run `bin\ZodiarkLauncher.exe --makebanner docs` and commit the new files. The art itself is in `src/ZodiarkArt.cs`, which the Zodiark Manager uses too.

If [Inno Setup 6](https://jrsoftware.org/isinfo.php) is installed (free; `winget install JRSoftware.InnoSetup`), `build.bat` also builds the installer, `bin\ZodiarkLauncherSetup-<version>.exe`, from `installer\ZodiarkLauncher.iss`. Without Inno Setup the installer step is skipped and the launcher is built as usual.

## The installer

`ZodiarkLauncherSetup-<version>.exe` installs the launcher for your Windows user only, into `%LOCALAPPDATA%\Programs\Zodiark Launcher`, without an administrator prompt. Before the wizard opens it asks whether to install for you only or for all users; all users needs administrator rights and installs into Program Files. It adds a Start Menu shortcut, optionally a desktop shortcut, and an entry under **Settings > Apps** to uninstall it. Running a newer installer updates the existing installation in place. That includes an installation of the Calamity Launcher (1.1.0 or 1.1.1): it stays in its folder, and its shortcuts and program file are replaced by the new ones.

Uninstalling removes the launcher and its shortcuts. Your settings in `%APPDATA%\ZodiarkLauncher` are kept, so a reinstall remembers them; delete that folder by hand to remove them too, and `%APPDATA%\CalamityLauncher` if you have it from an older version. A `banner.png` you put in the install folder is also left behind.

The installer does not change what the launcher needs at run time: updating a game installed under `C:\Program Files (x86)` still needs **Run as administrator**.

## The main window

- **Server address:** the host name or IPv4 address of the server, for example `127.0.0.1` for a server on your own PC, without `http://` and without a port. At most 19 characters; use the IP address if the host name is longer.
- **Username** and **Password:** your account on that server.
- **Game folder:** the folder the game is installed in. On the first start the launcher looks for it: next to the launcher, then where the game's own setup program recorded it in Windows, then in the default `SquareEnix\FINAL FANTASY XIV` folders. The line below it shows the installed version (green when it is 1.23b and ready), and an **Update...** button when the game is not at 1.23b yet.
- **Advanced settings:** a link that opens two settings most people never change. The link itself shows what they are set to.
  - **Login page:** filled in for you as `http://<server address>/login.php`. Change it only if the server's owner gave you a different address. Clear the box to make it follow the server address again. If you set a login page of your own, the advanced settings start opened.
  - **Limit the game to N CPU cores:** see below.
- **Play:** signs in, starts the game and closes the launcher.

Settings are saved in `%APPDATA%\ZodiarkLauncher\settings.xml`. The password is never saved. If the settings file is damaged, the launcher starts with its defaults and keeps the damaged file as `settings.xml.bak`. If you used the Calamity Launcher before, the first start copies its settings (and a `banner.png` of your own) from `%APPDATA%\CalamityLauncher`; the old folder is left as it is.

### Your own banner image

The banner at the top of the window (the name "Zodiark Launcher", and the project's emblem in front of a dark moon) is original artwork drawn by the launcher. To show an image of your own instead, put a file named `banner.png` next to `ZodiarkLauncher.exe` or in `%APPDATA%\ZodiarkLauncher`. It is fitted inside the banner over the dark violet background, keeping its proportions; a PNG with a transparent background looks best (about 520 x 140 pixels or larger). Remove the file to get the standard banner back. The launcher never ships or downloads such an image.

## Updating the game

The game records its version in two small text files in the game folder: `boot.ver` and `game.ver`. A fresh installation from the disc is at `2010.07.10.0000`; version 1.23b is `game.ver` = `2012.09.19.0001` with `boot.ver` = `2010.09.18.0000`. The patch that leads to a version carries its name, for example `D2012.09.19.0001.patch`.

The launcher reads the two files, works out which patches are still needed, and applies them in order:

- Before anything is changed it checks that every needed patch file is present and has exactly the size of the official file, so a truncated download or a wrong file is named before the update starts.
- Every needed patch file is then read and checked completely, block by block and file by file, against the checksums inside it. If one is damaged, the launcher names it and changes nothing.
- While applying, each block is carried out only after its checksum was right again. A new file is written to a temporary file and swapped in only after it passed.
- The files of a patch are written through to the disk before its version is recorded. After each patch the version file is updated. If the update is stopped or fails, press **Update** again and it continues from the last completed patch.
- A patch only ever writes inside the game folder, and a folder is removed only when it is empty (the official patches always empty it first).
- Only one launcher at a time can update a game folder. Close all of the game's programs first, the configuration tool too.
- If `ffxivgame.exe` is missing from a game at 1.23b, for example because a virus scanner took it, **Update** puts it back with the last patch.

If the game is installed under `C:\Program Files (x86)`, Windows only allows changes there for an administrator: right-click the launcher, choose **Run as administrator**, and update again.

To check a set of patch files without touching any game:

```powershell
.\ZodiarkLauncher.exe --checkpatches "C:\path\to\patches-or-zip" result.txt
```

This reads all 52 patches (about 6 GB) and verifies everything in them. The prompt comes back at once and nothing is shown meanwhile; `result.txt` appears when the check has finished, with `PASS`, or `FAIL` and the reason.

For scripts: the exit code is 0 for a pass, 1 for a fail, 2 for a switch the launcher doesn't know or that lacks something, and 3 when all went well but the result file could not be written.

### Limit the game to N CPU cores

This box is under **Advanced settings**. The 1.23b client closes itself right after you press the login button when it is allowed to use 16 or more logical CPU cores. With this box ticked, the launcher restricts the game to the number of cores you choose (1 to 15) before the game begins to run, which avoids the crash. It is ticked automatically on PCs with 16 or more logical cores. The game does not benefit from more than a few cores, so the default of 8 costs nothing.

The client itself asks Windows for every CPU as soon as it starts. On PCs with 32 or more logical cores Windows allows that, which used to undo the limit, so the game could still close now and then. Since 1.1.1 the launcher skips that one request in the game's memory while it is suspended, so the limit stays. The game file on disk is not changed.

## What the launcher does when you press Play

1. It sends your username and password to the server's login page (an HTTP form post) and reads the session id from the answer. Both kinds of Meteor login page are understood: `login.php` (answers with `ffxiv://login_success?sessionId=...`) and `login/index.php` (answers with an `<x-sqexauth>` tag). **Create an account on this server** opens `create_user.php` in the same folder as the login page. Meteor ships that file beside `login.php` only; with `login/index.php`, ask the server's owner where to sign up.
2. It starts `ffxivgame.exe` from your game folder in a suspended state, with the launch argument the client expects (session id, language and region, encrypted with Blowfish).
3. While the game is suspended it sets two values **in the memory of the running game**: the lobby server address (the client only knows `lobby01.ffxiv.com`) and the clock value used for the lobby handshake. It first checks that both places contain what the 1.23b client has there, and refuses any other file.
4. If the CPU core limit is ticked, it applies the limit and skips the client's own request for every CPU (a 2-byte jump in memory, made only when the 15 bytes there are exactly what 1.23b has), then lets the game run.

Starting the game changes nothing on disk. Game files are only ever changed by the update, and only with the official patch files.

## Security notes

- Your password is sent to the login page you entered. With an `http://` address it travels unencrypted; that is fine for a server on your own PC or home network, but use a password you use nowhere else. A server reachable over the internet should offer `https://`.
- The password is never written to disk.
- Before the password is sent to an `http://` login page on another computer, the launcher asks once for that server, and remembers the answer **Yes** in its settings. Login pages on this PC (`localhost`, `127.0.0.1`) and `https://` pages are not asked about.
- The password goes only to that login page. If the page redirects, the launcher follows it only on the same server, over the same connection or from `http://` to `https://`. For any other address it stops and shows you the new one.

## Troubleshooting

For the causes and step-by-step fixes of the most common problems (game folder not found, patch sizes, the unencrypted-login question, the game closing after login, error 30002, ports and firewall), see [Troubleshooting and FAQ](docs/FAQ.md).

| What you see | What to do |
|---|---|
| "The game is not in this folder." / "Choose the folder the game is installed in." | Press **Browse...** and pick `ffxivgame.exe` or `ffxivboot.exe` in your game folder ([more](docs/FAQ.md#the-launcher-cant-find-my-game-folder)). |
| "Could not reach the login page" | The server's web server is not running, the address is wrong, or a firewall blocks it. Open the login page address in a browser to check. |
| "The login page answered with an error (HTTP ...)" | The web server runs, but refused the request or didn't find the page. 403: it probably allows only its own PC, so tell the server's owner. 404: the login page address is wrong. 500 and above: the server has a problem. |
| "The server answered: Error while connecting to the database" | The web server runs, but its database doesn't. Tell the server's owner. |
| "The login page has moved to ..." | The login page sent the launcher to another address, and your password was not sent there. If you trust that address, enter it as the login page under **Advanced settings**. |
| "The server address is too long" / "Enter the server address without http:// and without a port" | The game takes only a name or an IPv4 address of at most 19 characters. |
| "Incorrect username." / "Incorrect password." | These come from the server. Create the account first if you have none. |
| "The page answered, but it did not return a session id" | The address is not the server's login page. |
| "This ffxivgame.exe is not the 1.23b client" | The version file says 1.23b, but `ffxivgame.exe` is another build or was modified. Nothing was changed. Put the original 1.23b `ffxivgame.exe` back, or install the game again and update it. With `--checkgame` it can also mean that the game isn't updated yet. |
| "Patch files have the wrong size" | Those files are incomplete or not the official patch files. Get them again; nothing was changed. |
| "Patch files are missing from the patch location" | The folder or zip does not hold all the patches that are still needed. The message names them. |
| "... does not match its checksum" | The patch file named in the message is damaged. Get it again, then press **Update**. The files are checked before anything is changed. |
| "Another launcher is already updating this game folder" | Wait until the other launcher has finished, or close it. |
| "A program of the game is running" | Close the game, its configuration tool and its own launcher, then press **Update** again. |
| "ffxivgame.exe is missing" / "ffxivgame.exe is damaged" | Missing: press **Update...** to put it back; if it disappears again, look at your virus scanner. Damaged: put the original 1.23b file back. |
| "Windows does not allow changes in the game folder" | Run the launcher as administrator for the update. |
| "Windows wants administrator rights" | Right-click the launcher and choose **Run as administrator**. |
| The game starts, then says the lobby cannot be reached | The server's Lobby Server is not running or port 54994 is blocked. |
| The game closes right after the login button | Tick the CPU core limit (see above). On a PC with 32 or more logical cores the limit only holds from 1.1.1 on, so update the launcher if yours is older ([more](docs/FAQ.md#the-game-closes-right-after-i-log-in)). |
| Error 30002 when you choose a character | A server setting: the server owner sets `public_address` in the Lobby Server's config ([more](docs/FAQ.md#error-30002-when-i-choose-a-character)). |
| You reach character select, pick a character, and nothing more happens | The World Server is not running or port 54992 is blocked. On a Meteor server without the `public_address` setting, its `servers` table may point at an address your PC cannot reach (see the server's setup guide). |

To test a game folder without starting the game:

```powershell
.\ZodiarkLauncher.exe --checkgame "C:\path\to\FINAL FANTASY XIV" result.txt
```

This prepares the client exactly as for a real start, confirms the values arrived, and ends the process before it runs. The result is written to `result.txt`.

## Changes

> [!NOTE]
> **In short:** 1.2.1 fixes what an audit of the whole launcher found, first of all that a damaged patch file could harm the game folder, that a redirect could take the password to another server, and that a start could fail now and then. 1.2.0 gives the launcher its new name, Zodiark Launcher, and a new look in violet and silver. 1.1.1 keeps the CPU core limit working on very large PCs, finds the game folder by itself, checks patch files before updating, and asks before sending a password over plain HTTP. 1.1.0 brought the dark look and the installer.

### 1.2.1 (24 December 2026)

The whole launcher was audited in four parts, with a second check of every finding and a fresh review of the fixes.

- **Updating: a damaged patch file can no longer harm the game folder.** Up to 1.2.0 a patch file of the right size, but damaged exactly in a file or folder name, could make the launcher delete or overwrite the wrong files before it stopped. Now every patch file an update needs is checked completely before anything is changed, each step is carried out only after its own checksum was right, and only empty folders are removed. The check adds roughly half a minute to two minutes to a full update. If an update with an older version ever stopped with a checksum message, install the game again and update it afresh to be sure.
- **Signing in: the password stays with the login page you see.** A login page that redirected in one certain way (HTTP 307) made the launcher send name and password to the new address without asking, even to another server or over an unencrypted connection. Redirects are now followed only on the same server and never to a less safe connection; otherwise the launcher stops and shows the new address.
- **Starting: a start no longer fails now and then without a message.** The game's launch argument depends on a clock that turns over every 65 seconds. If that happened just as the game started, the game closed at once; an estimated 0.2 to 2 of 100 starts. The launcher now gives the game the hint it needs for that case.
- Updating, also: files are written through to the disk before the new version is recorded, in case the power fails; only one launcher at a time updates a folder; a missing `ffxivgame.exe` is put back; other running programs of the game are noticed; one unreadable subfolder no longer stops the search for patch files; of several copies of a patch the complete one is used.
- Signing in, also: clear messages when the server refuses the PC or its database is down; a login page that never ends no longer holds the launcher up or fills the memory; the server address is checked before the password is sent, and a long one is no longer cut off silently.
- Windows and settings: texts and buttons grow together on large screens (tried from 100 to 250 percent); a game folder pasted with quotes works; the settings file is replaced whole or not at all; closing the launcher during a start leaves no invisible game process behind.
- Installer: uninstalling while the launcher is open now asks to close it first, instead of leaving the program file behind.
- Build: a self-test that crashes now fails the build. The self-test has 30 checks.
- Tested (24 December 2026): build and self-test; all 52 official patches give exactly the same game folder as with 1.2.0 (100,960 files and folders compared); an update ended by force 25 times while it was writing, then continued, matched one that ran through; a damaged copy of an official patch was refused with nothing changed; signing in at copies of both Meteor login pages (with a stand-in for the database) on an Apache server, also through its redirect of a folder; `--checkgame` with the real client; the hint for the start against the client's own code, for all 16 cases; the installer over 1.2.0, fresh, and its uninstall, also while the launcher was running. The installer tests were silent runs of a test copy with its own id; the published installer has not been run over a real installation yet. Not yet tested: signing in and playing with 1.2.1, a real power failure, a real high-resolution screen, clicking through the installer's pages, and an installation for all users.

### 1.2.0 (24 December 2026)

- **The launcher is now called Zodiark Launcher.** It was the Calamity Launcher up to 1.1.1. The project is renamed to avoid a conflict with an earlier FFXIV 1.23b server emulator that is already called [SeventhUmbral](https://github.com/jpd002/SeventhUmbral); all four parts of the project now share one name. How it signs in, updates and starts the game has not changed.
  - New names: the window, the program file `ZodiarkLauncher.exe`, the installer `ZodiarkLauncherSetup-<version>.exe`, the shortcuts, and the folder a new installation goes into. The repository moved to `forty4ngels/zodiark-launcher`; the old address forwards.
  - The installer upgrades an installed Calamity Launcher in place and removes its shortcuts and program file.
  - On its first start the launcher copies the settings from `%APPDATA%\CalamityLauncher` and never changes or deletes the old folder.
  - Entries below this one keep the old name.
- **New art, in violet and silver.** The project has an emblem of its own, drawn for it. It is the program's icon, and it stands in front of a dark moon at the top of the window and in the installer, in place of the red moon and the falling star. The buttons, the frame of the box you type in and the progress bar are silver instead of gold, links are violet, and the 1.0 badge is gone. As before, everything is drawn in code and nothing comes from the game.
- The README banner is now only the emblem and the name, in one version for light pages and one for dark ones. `--makebanner` takes a folder and writes both.
- The installer also installs the FAQ and the README's banners (in the folder `docs`), so the links in the installed README work.
- Tested (24 December 2026): build and self-test (now 15 checks); an upgrade from 1.1.1 with a desktop shortcut, also while the old launcher was running; the upgraded launcher's self-test; uninstall, which left only the user's own `banner.png`; a new installation; the first start with existing settings; `--checkgame` with the real client; `--checkpatches` with all 52 patches. With the new art, the upgrade from 1.1.1, the uninstall and `--checkgame` were run again, and both windows, a `banner.png` of the user's own, all looks of the main button and the installer's first page were checked in pictures. The installer tests were silent runs of a test copy with its own id; the published installer has not been run over a real installation yet. Also not yet tested: signing in and playing with 1.2.0 (the code that signs in and starts the game is the same as in 1.1.1, apart from the program's name), an upgrade through the wizard's pages, an upgrade from 1.1.0, and an installation for all users.

### 1.1.1 (24 December 2026)

- **The CPU core limit now holds on PCs with 32 or more logical cores.** The client asks Windows for every CPU when it starts, which on such PCs undid the limit and let the game crash now and then. The launcher now skips that request in memory before the game runs. Tested with the real game on a PC with 32 logical cores: with 1.1.0 the game was back on all 32 CPUs within a millisecond of starting; with 1.1.1 it stayed on 8. `--checkgame` checks the fix too. Not yet tested: a full play session.
- The game folder is found on the first start from where the game's own setup program recorded it in Windows, before the default folders are tried.
- Patch files are checked against the sizes of the 52 official patches before an update starts; a file of the wrong size is named and nothing is changed. Before this, a truncated patch was only found partway through applying it.
- Before a password is sent to an `http://` login page on another computer, the launcher asks once for that server (see [Security notes](#security-notes)).
- Tested: the self-test (now 14 checks) passes; the registered game folder was found on this PC; 52 patch files of the wrong size were refused before anything was applied; the full set of official patches passes `--checkpatches` with the size check; the password question was answered No (nothing sent) and Yes (remembered, not asked again), and is not asked for `127.0.0.1` or `https://`; old settings files still load. Not yet tested: a real sign-in to a server on another computer.
- Audited before merging (21 December 2026): edge cases checked for each change. Registry: a missing entry, blank, quoted or invalid paths, a non-default folder, a renamed game folder, a folder that no longer exists. Patches: only the needed patches are size-checked, missing files are reported first, sizes inside a zip, lower-case names. Password question: upper-case addresses, default and other ports, IPv6, https, ftp, empty addresses, saved answers. Fixed in the audit: an unusable path stored in Windows no longer stops the other folder guesses, IPv6 addresses are shown in their short form in the question, and the message after answering No says how to send the password anyway.
- **Troubleshooting and FAQ (21 December 2026):** a new guide, [docs/FAQ.md](docs/FAQ.md), with causes and fixes for the most common problems, linked from [Troubleshooting](#troubleshooting). Documentation only.
- **Documentation corrected (23 December 2026):** the FAQ no longer says that earlier releases list SHA-256 values. Documentation only.
- **Published (24 December 2026):** `CalamitySetup-1.1.1.exe` and `CalamityLauncher.exe` are on the Releases page, with their SHA-256 values in the release notes. The README and the FAQ no longer say that 1.1.1 cannot be downloaded yet.
- **README banner (on main since 17 December 2026):** a banner at the top of this README (`docs/banner.png`), drawn by the launcher's own artwork code. A new `--makebanner <file>` switch redraws it. The launcher's window and behaviour are unchanged.

### 1.1.0 (17 December 2026)

- **The installer:** `build.bat` builds `CalamitySetup-<version>.exe` with Inno Setup 6 when it is installed (see [The installer](#the-installer)). The wizard's side and corner pictures are drawn by the launcher during the build, in the same style as its banner. Tested with Inno Setup 6.7.3: a full install through the wizard (welcome, folder, shortcuts, install, finish with **Launch Calamity Launcher**), the installed files, Start Menu shortcut and Apps entry checked, the launcher started from the last page, and a silent uninstall that removed everything except the settings. The desktop-shortcut option was tested too: the shortcut was created with the right target and removed on uninstall. On 20 December 2026 the published `CalamitySetup-1.1.0.exe`, downloaded from the release, was installed silently; the installed launcher passed its self-test, and the uninstall left only the settings. Not yet tested: an install for all users, and upgrading over an older installation.
- **The new look:** nothing about signing in, updating or starting the game changed.
  - Dark theme for both windows, with a dark title bar on Windows 10 (version 2004 or later) and Windows 11.
  - A banner across the top: night sky, red moon and falling star, the "Calamity Launcher" wordmark and a 1.0 badge, all drawn in code (no game artwork). An optional `banner.png` replaces the wordmark with an image of your own (see [Your own banner image](#your-own-banner-image)).
  - An application icon (red moon on a dark square with a gold rim), drawn by the launcher at build time.
  - Drawn gold **Play** and **Update** buttons: rounded, with a gold gradient, a soft highlight, serif lettering and a play triangle on **Play**; they brighten under the mouse, darken when pressed, dim while the launcher is busy, and show a dotted outline when reached with the Tab key. Text boxes get a gold border while you type in them, and the update window a gold progress bar.
  - The game version line is green when the game is ready and red when it needs updating.
  - The login page and CPU core limit moved under **Advanced settings**; the link shows their current values.
  - Tested: build and self-test pass; the Play button checked in its normal, hover, pressed and disabled looks; both windows checked in screenshots, including advanced settings opened, a game that needs updating, the update window with progress shown, and a custom `banner.png`. Tested by the owner on 17 December 2026: signing in with **Play** works from the new window. Not yet tested: an update run from the new update window (the update code is unchanged).

### 1.0.1 (9 December 2026)

- A fresh installation from the disc is accepted as the game folder. It has no `ffxivgame.exe` until the first patch adds it, so before this the **Update...** button never appeared for a new install. A folder with `ffxivboot.exe` is now accepted, and **Browse...** lets you pick either exe. Not yet confirmed on a real fresh installation.

### 1.0.0 (8 December 2026)

- First release: sign in, update the client to 1.23b from the official patch files, start the game against the chosen server, optional CPU core limit.

## Known issues

> [!NOTE]
> **In short:** Windows may warn about the unsigned installer, there is no patch download, server addresses are limited to 19 characters, and only the 1.23b client is accepted.

- **Nothing tells you when the game is already running.** The client allows only one copy of itself: a second start waits up to 10 seconds for the first one to end and then closes without a message.
- **The installer is not code-signed,** so Windows SmartScreen may warn about an unknown publisher when you run it. Choose **More info** and then **Run anyway**. Only a code-signing certificate removes this warning.
- **Some parts stay in the light Windows style:** the arrows of the CPU core box, message boxes, and the file and folder pickers. On Windows 10 before version 2004 the title bar stays light too.
- **A taskbar pin of the Calamity Launcher stops working after the upgrade to 1.2.0,** because the program file has a new name. Unpin it and pin the Zodiark Launcher instead. The same goes for a shortcut you made yourself.
- **No patch download.** The launcher only applies patch files you already have; it does not download them, and the original online patcher is not set up by the server guide.
- **Server address is limited to 19 characters.** The client has room for no more. Use the IP address if the host name is longer.
- **Plain HTTP login.** The bundled Meteor login pages are HTTP unless the server owner puts them behind HTTPS (see [Security notes](#security-notes)).
- **A login page that accepts only TLS 1.3 cannot be reached** (tried on Windows 10). TLS 1.2 works, and nearly every web server offers it.
- **Only the 1.23b `ffxivgame.exe` is accepted for Play.** Any other build is refused before anything is changed; update the game first.
- **A CPU core limit applied from outside the launcher** (Task Manager or another tool, after the game has started) can still crash now and then, because the client counts the cores early. Use the launcher's box.

## License

MIT. See `LICENSE`.

FINAL FANTASY is a registered trademark of Square Enix Holdings Co., Ltd. This project is not affiliated with or endorsed by Square Enix.
