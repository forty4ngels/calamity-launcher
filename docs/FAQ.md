# Troubleshooting and FAQ

Answers to the problems Zodiark Launcher users run into most often, with what causes each one and how to fix it. For a one-line list of the most common error messages, see [Troubleshooting](../README.md#troubleshooting) in the README.

The Zodiark Launcher was called Calamity Launcher up to version 1.1.1. This guide describes version 1.2.1 of 24 December 2026, the newest version on the [Releases page](https://github.com/forty4ngels/zodiark-launcher/releases/latest). In 1.1.1 the names below read `CalamityLauncher` instead of `ZodiarkLauncher`; everything else is the same. What is marked "since 1.1.1" is not in 1.1.0 or older versions.

> [!NOTE]
> **In short:** most problems are a game folder the launcher can't find, patch files that are incomplete, a server that is not reachable from your PC, or a PC with many CPU cores. Each has a fix below. None of them damage your game: the launcher checks first and changes nothing when something is wrong.

## Contents

- [The launcher can't find my game folder](#the-launcher-cant-find-my-game-folder)
- [The update says patch files have the wrong size](#the-update-says-patch-files-have-the-wrong-size)
- [The launcher warns about an unencrypted login page](#the-launcher-warns-about-an-unencrypted-login-page)
- [The game closes right after I log in](#the-game-closes-right-after-i-log-in)
- [Error 30002 when I choose a character](#error-30002-when-i-choose-a-character)
- [Which ports and firewall rules are needed?](#which-ports-and-firewall-rules-are-needed)
- [Other questions](#other-questions)

## The launcher can't find my game folder

**What you see:** the **Game folder** box is empty, or the line below it says "The game is not in this folder.", or pressing **Play** says "Choose the folder the game is installed in."

**Why:** on the first start the launcher looks for the game in this order:

1. the folder the launcher itself is in;
2. the folder the game's own setup program recorded in Windows (since 1.1.1);
3. `SquareEnix\FINAL FANTASY XIV` under `C:\Program Files (x86)` and `C:\Program Files`.

A game copied from another PC or unpacked from an archive has no record in Windows, and the record of a game moved after installing still names the old folder, so only steps 1 and 3 can find it.

**What to do:** press **Browse...** and pick `ffxivgame.exe` or `ffxivboot.exe` inside your game folder. A fresh installation from the disc has only `ffxivboot.exe` until the first update adds `ffxivgame.exe`; either file is fine. The launcher remembers the folder once you press **Play** with the game at 1.23b.

## The update says patch files have the wrong size

**What you see:** "Patch files have the wrong size, so they are incomplete or not the official files", followed by the names of the files, their size and the size they should have.

**Why:** since 1.1.1 the launcher compares every patch file the update needs with the exact size of the official file before it changes anything. A different size almost always means a download that stopped early, a file damaged while copying, or a file that is not the official patch. Only the patches your game still needs are checked.

**What to do:**

1. Get the files named in the message again, from the same place you got your patch set.
2. If your patches are in a zip, check that the zip itself downloaded completely. The launcher reads the sizes from inside the zip.
3. Press **Update** again.

Nothing was changed in your game folder, so it is safe to try again. To check a whole patch set without a game folder, see `--checkpatches` under [Updating the game](../README.md#updating-the-game) in the README.

A size that matches is not yet proof that a file is undamaged, so since 1.2.1 the launcher also reads every needed patch file completely and compares it with the checksums inside it before it changes anything. A damaged one is named with "... does not match its checksum"; get that file again and press **Update**. Versions up to 1.2.0 checked during the update, where a damaged file could, in rare cases, harm the game folder first. If that message ever stopped an update with an older version, install the game again and update it afresh to be sure.

## The launcher warns about an unencrypted login page

**What you see:** a box titled **Unencrypted login page** when you press **Play**, saying the server's login page uses `http://`, not `https://`.

**Why:** your password goes to the server's login page. With `http://` it travels unencrypted, so anyone who can watch the network between your PC and the server could read it. Since 1.1.1 the launcher asks once per server before it sends a password that way. It does not ask for a login page on your own PC (`localhost`, `127.0.0.1`) or for `https://` pages.

**What to do:**

- **On your own home network**, or over a private network such as Tailscale or ZeroTier, this is usual. Answer **Yes**. The launcher remembers that server and does not ask again.
- **Over the internet**, ask the server's owner whether they offer an `https://` login page. If you go ahead anyway, use a password you use nowhere else.
- **Answered No by mistake?** Nothing was sent. Press **Play** again and answer **Yes**.

The launcher keeps the list of servers you said yes to in its settings file, `%APPDATA%\ZodiarkLauncher\settings.xml`. The password itself is never written to disk.

## The game closes right after I log in

**What you see:** the game starts, you press the login button, and the game closes without a message.

**Why:** the 1.23b client fails when it is allowed to use 16 or more logical CPU cores. Task Manager shows how many your PC has: **Performance**, then **CPU**, "Logical processors".

**What to do:** open **Advanced settings** and tick **Limit the game to ... CPU cores**. The launcher ticks it by itself on PCs with 16 or more logical cores, and the default of 8 cores costs the game nothing.

**Still closing on a PC with 32 or more logical cores?** Update the launcher to 1.1.1 or later from the [Releases page](https://github.com/forty4ngels/zodiark-launcher/releases/latest). The client asks Windows for every CPU as soon as it starts. On PCs with 32 or more logical cores Windows allows that, which undid the limit, so the game could still close now and then. Since 1.1.1 the launcher skips that one request in the game's memory before the game runs, so the limit holds. The game file on disk is not changed.

To check the limit is working, open Task Manager while the game runs, go to **Details**, right-click `ffxivgame.exe` and choose **Set affinity**: only the number of cores you chose should be ticked.

> [!TIP]
> A core limit set from outside the launcher (Task Manager or another tool, after the game has started) comes too late and can still crash. Use the launcher's box.

## Error 30002 when I choose a character

**What you see:** you log in and see your characters, but choosing one fails with error 30002. Players on the server's own PC can play.

**Why:** this is a server setting, not a launcher problem. The server's Lobby Server tells your game where to find the World Server. For players outside the server's own network it needs the server's outside address in the setting `public_address`. When that setting is empty, outside players get error 30002, and the server's Lobby log says `public_address is not set`.

**What to do (server owner):**

1. Put the address outside players use to reach the server after `public_address=` in the Lobby Server's `lobby_config.ini`. That is the public IP for players over the internet, or the Tailscale or ZeroTier address for a private network.
2. Set it in the copy in the server's `Data` folder, not only in the copy next to the Lobby Server program. A **Rebuild** in Visual Studio, or any build after the `Data` file has changed, copies the `Data` file over the other one, so a value set only there gets lost.
3. Restart the Lobby Server.

Players don't change anything in the launcher. Their **Server address** stays the address they were given. For the Zodiark Server, whose repository is private for now, its setup guide covers this in the section "Letting someone else connect".

## Which ports and firewall rules are needed?

**On a player's PC:** nothing to open. The launcher and the game only make outgoing connections.

**On the server's PC**, for players outside it, these must be reachable (the Zodiark Server's default ports):

| Part | Port (TCP) | Open to other players? |
|---|---|---|
| Web login page | 80 (your web server's port) | Yes |
| Lobby Server | 54994 | Yes |
| World Server | 54992 | Yes |
| Map Server | 1989 | **No**, it only talks to the World Server on the same PC |
| MySQL database | 3306 (your MySQL port) | **No** |

- **Windows Firewall:** the first time each server starts, Windows asks whether to allow it. Allow it on private networks.
- **Over the internet:** the router must also forward TCP ports 80, 54994 and 54992 to the server's PC.
- **The web server** may answer only requests from its own PC until it is set to allow others. The server's setup guide shows how to open only the login and account pages.

> [!WARNING]
> Never open MySQL (3306) or the Map Server (1989) to the internet. A private network such as Tailscale or ZeroTier avoids opening any ports at all.

**How the errors look from the player's side:**

| What the player sees | Usually blocked |
|---|---|
| "Could not reach the login page" | The web login page (port 80) |
| "The login page answered with an error (HTTP 403)" | Nothing on the way; the web server probably allows only its own PC. The server's owner must open the login pages to others |
| The game starts, then says the lobby cannot be reached | The Lobby Server (54994) |
| Characters are listed, but choosing one does nothing or fails | The World Server (54992), `public_address` (see [error 30002](#error-30002-when-i-choose-a-character)), or, on a Meteor server without that setting, a world address in its `servers` table that the player's PC cannot reach |

## Other questions

**Does the launcher download the game or the patches?**
No. You need your own installed game and your own copy of the official patch files. The launcher never downloads anything and contains no game files.

**Does the launcher change my game files?**
Only when you press **Update**, and then only with the official patches. Starting the game changes nothing on disk: the server address and the other settings are written into the game's memory while it starts.

**Can I check my game folder without starting the game?**
Yes:

```powershell
.\ZodiarkLauncher.exe --checkgame "C:\path\to\FINAL FANTASY XIV" result.txt
```

It prepares the game exactly as for a real start, including the core-limit fix (since 1.1.1), checks that everything arrived, and ends the game before it runs. The result is written to `result.txt`.

**Windows SmartScreen warns about the launcher or the installer.**
The files are not signed. Choose **More info**, then **Run anyway**. From 1.1.1 on, the release notes list the SHA-256 of each file.

**Where are my settings?**
In `%APPDATA%\ZodiarkLauncher\settings.xml`. Uninstalling the launcher keeps them. Delete that file to start over. If you also have the folder `%APPDATA%\CalamityLauncher` from an older version, delete that too, or the launcher copies the old settings from it again.

**What happened to the Calamity Launcher?**
It is the same program under a new name, to avoid a conflict with an earlier FFXIV 1.23b server emulator called SeventhUmbral. Run the new installer to upgrade: it replaces the old program and its shortcuts, and the first start takes over your settings. If you use `CalamityLauncher.exe` without the installer, download `ZodiarkLauncher.exe` and delete the old file yourself. A taskbar pin of the old launcher has to be made again.
