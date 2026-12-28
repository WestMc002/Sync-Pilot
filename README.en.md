# Sync Pilot

[Deutsche Fassung](README.md) · **English**

Synchronize, back up and mirror folders – locally, on the network, via FTP and SFTP.
In the Windows 11 design (light and dark, with the Windows accent color), with a preview before every sync, conflict prompts, schedules, event triggers and control from your phone.

| Light | Dark |
|---|---|
| ![Jobs light](Screenshots/hell.png) | ![Jobs dark](Screenshots/dunkel.png) |

<details>
<summary>More screenshots</summary>

| Light | Dark |
|---|---|
| ![Analysis light](Screenshots/analyse-hell.png) | ![Analysis dark](Screenshots/analyse-dunkel.png) |
| ![Edit job light](Screenshots/aufgabe-hell.png) | ![Edit job dark](Screenshots/aufgabe-dunkel.png) |
| ![History light](Screenshots/verlauf-hell.png) | ![History dark](Screenshots/verlauf-dunkel.png) |
| ![Log light](Screenshots/protokoll-hell.png) | ![Log dark](Screenshots/protokoll-dunkel.png) |
| ![About light](Screenshots/info-hell.png) | ![About dark](Screenshots/info-dunkel.png) |

The screenshots show invented sample data in the German interface. The program creates them itself (`"Sync Pilot.exe" --screenshots`).
</details>

## Features

- **Three directions** per job:
  - Synchronize (A ⇄ B): changes in both directions; deletions are detected using the stored state of the last run
  - Back up (A → B): new and changed files to B, deletions only on request
  - Mirror (A → B): B becomes exactly like A
- **Analysis before syncing** – shows every planned action with filters (To B, To A, Delete, Conflicts); right-click to change or skip any action
- **Conflicts instead of overwriting** – if a file was changed on both sides, the user decides; if the stored state is missing or damaged, deleted files do not simply come back, Sync Pilot asks instead
- **Detects renames** – renamed and moved files and folders are renamed on the other side instead of being copied again
- **Many targets** – local folders, network shares (also with their own login), Windows variables (`%USERPROFILE%`), drives by their label (`%DRIVELETTER:MyUsbStick%`), FTP, FTPS (explicit and implicit) and SFTP; passwords encrypted with Windows' built-in protection
- **Filters** – exclude and include lists, each for files and folders, with wildcards and fixed paths; file size as a filter
- **Options** – apply deletions, recycle bin instead of permanent deletion, hidden files, compare content
- **Schedule** – fixed times with weekdays or every x minutes/hours, at logon; catch up on missed runs, skip silently without a connection (via the Windows Task Scheduler, runs even when the program is closed)
- **Start on events** – changes in folder A or B, trigger file, folder, computer or drive becomes available; optionally at most every x hours and only if something changed
- **Control from your phone** – jobs and history as a web page for phone and tablet (no app needed), login via QR code or password, optionally encrypted with your own certificate
- **History and logs** – every run with its result; clear logs with tiles, filters, search and errors marked in red (also on the phone), open a file or compare its content via right-click; logs are deleted after 30 days (adjustable)
- **Sync in the background** – several jobs run one after another in a queue; a bar at the top of the window shows the progress while you keep working
- **Connection at a glance** – the overview shows in front of the folders how they are connected (Local, SMB, FTP, FTPS, SFTP), encrypted connections with a lock
- **German and English** – language selectable in the settings (German, English or automatic according to Windows), also on the phone web page
- **More** – shortcuts for individual jobs, Explorer context menu, background operation in the notification area, start with Windows, update check via GitHub with "Update now"

## Installation

1. Download the latest `Sync-Pilot-<version>.zip` from [Releases](../../releases).
2. Extract `Sync Pilot.exe` (with `Liesmich.txt` and `Readme.txt`) into a folder of its own with write access, e.g. `C:\Tools\Sync Pilot`.
3. Start it, create a "New job", choose folder A and B and "Analyze" first – only then sync.

Requirements: Windows 10 or 11 with .NET Framework 4.7.2 or later – already included there.
Jobs, states and logs are stored under `%LOCALAPPDATA%\Sync Pilot`; the program folder stays unchanged.

## Building it yourself

Run `Erstellen.bat` in the main folder. It uses the C# compiler of the .NET Framework 4 that comes with Windows – Visual Studio is not needed.
The version (Major.Minor.Year.MonthDay) is incremented automatically, the previous EXE is saved under `Backup`. At the end there are two choices: "1 Nur Testbau" (test build only, automatically after 10 seconds) and "2 Release" (create and sign the package, then images and checks in a test VM; needs the publisher's key).

## Project structure

| Path | Content |
|---|---|
| `Quellcode\` | C# source files (WinForms, .NET Framework 4) and `app.manifest` |
| `Resources\` | Icon, GS logo, sample data `Demo.xml` for the screenshots and the phone web page `Web\` (embedded into the EXE) |
| `Screenshots\` | Images for this page, light and dark (created with `--screenshots`) |
| `Release\` | Release package of the current version: ZIP and signed manifest (created and signed by `Erstellen.bat` at the publisher) |
| `Erstellen.bat` | Build script |
| `Liesmich.txt` | Full description (German) |
| `Readme.txt` | Full description (English) |

## License

GNU General Public License v3.0 or later – see [LICENSE](LICENSE).

Exception: the GS logo (`Resources\GS-Logo.png`) is not covered by this license. All rights reserved; it may only be passed on unchanged together with the program.

This project is not affiliated with Microsoft or with the makers of Easy2Sync. Trademarks mentioned belong to their respective owners.

## Author

Günther Schoder · [www.westmc002.de](https://www.westmc002.de)
