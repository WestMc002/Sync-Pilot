SYNC PILOT 1
============

Sync, back up and mirror folders.
Current version: see the About window (click the version number) or
Properties > Details of the EXE.
German manual: Liesmich.txt

Versions:
  1.27.2026.1106 New per job: own labels for A and B (e.g. PC and NAS) in
                 the analysis, the log and on the phone; rule for conflicts
                 (ask, newer file, A or B wins); never delete in A or B;
                 keep older versions; ignore daylight saving offset (1 h);
                 copy NTFS permissions; lock file against simultaneous
                 syncing from several PCs; commands before and after
                 copying. Right-click > "Reset saved state"; after "Sync
                 all" optionally shut down or go to sleep; import jobs from
                 Easy2Sync (optionally with groups and short names);
                 spelling (upper/lower case) of folders and files is
                 aligned; option "Include subfolders"; an analysis without
                 differences counts as a run ("Up to date", state is
                 saved); job list as tiles or compact list, sorted by group
                 (collapsible, "Sync group"), filters (scheduled,
                 errors/conflicts, not run for a while), multiple selection
                 and sorting; on the phone just as compact by group with
                 filters; fixed: descenders cut off in path fields, version
                 badge with 12 spacing to the name, job icon on the phone
                 larger
  1.24.2026.1105 First pre-release on GitHub; updates also find
                 pre-releases; version badge smaller and closer to the name;
                 fixed: cut-off texts at "Save & analyze", at the filter
                 "Conflicts & skipped", in the descriptions of the options
                 and in the hint for the folder entries; history and
                 analysis without horizontal scroll bar, long error
                 messages in the history are shortened with "…"; in dark
                 mode no more column lines below the last row
  1.9.2026.1105  Schedule like Easy2Sync: several fixed times with weekdays
                 or every x minutes/hours, catch up on missed runs, skip
                 silently when offline; start on events: changes in folder
                 A/B, trigger file, folder/computer/drive becomes
                 available; shortcut on the desktop or in a folder; menu of
                 a job by right-click (without "..." button), job list more
                 compact; logs are deleted after 30 days (adjustable),
                 automatic runs without changes write no log; if the saved
                 state is damaged or missing, deleted files do not come
                 back: Sync Pilot asks (backup of the state as .bak, Ctrl+A
                 in the analysis); updates via GitHub: check at start,
                 notice with "Update now" (About window > Updates); combo
                 boxes in Windows 11 style; data now under
                 %LOCALAPPDATA%\Sync Pilot (taken over from %APPDATA% at
                 the first start); header with icon, version badge and
                 short explanation; settings are only applied with "Save",
                 "Cancel" discards them; phone page: tapping the version
                 shows the info with logo and copyright (footer removed)
  1.8.2026.1105  Renamed and moved folders and files are renamed on the
                 other side instead of copied again; file size as filter;
                 disable jobs; "..." at the filter lists to select from
                 folder A/B; navigation can be collapsed and pinned
  1.7.2026.1104  Filters like Easy2Sync: exclude and include list, each for
                 files and folders; after syncing, the list shows what was
                 done (done or error); "Exit" in the navigation and Ctrl+Q;
                 fixed: the analysis did not start when opening a job
                 ("Sync now" stayed off)
  1.4.2026.1102  SFTP targets (sftp://): own SSH connection with password
                 sign-in, server key is confirmed the first time; Explorer
                 context menu (can be turned on under Settings): choose
                 folder A, then folder B, then set the direction; settings
                 for phone access rebuilt: QR code directly visible (signs
                 in without password, renews itself), address for the
                 phone, certificate also as .crt + .key, check and rule for
                 the Windows Firewall, http is redirected to https, IPv6;
                 switch "Access from the Internet" (off = home network and
                 VPN only), lock per address after 5 failed attempts (10
                 minutes) and for all access from outside after 15 failed
                 attempts within an hour (1 hour); a port in use is
                 reported
  1.3.2026.1102  Window starts larger; device icons per folder; sign-in for
                 network shares; placeholders %VARIABLE% and
                 %DRIVELETTER:Name%; FTP targets (ftp://, ftps://,
                 ftpsim://); schedules follow the program when it is moved;
                 phone access via a built-in web page with password,
                 pairing by QR code and HTTPS with own certificate;
                 background operation in the notification area, start with
                 Windows, page "Settings"; only one interface at a time
  1.2.2026.1101  Program icon in the header showed pixel noise: icon file
                 created again (small sizes as BMP, 256 as PNG)
  1.1.2026.1101  Screenshots for GitHub from sample data ("Sync Pilot.exe"
                 --screenshots, light and dark, into Screenshots);
                 Erstellen.bat asks (no answer within 10 seconds = no,
                 never with /nopause); no more warnings when building
  1.0.2026.1101  First version: jobs with folder pairs, analysis with
                 preview, sync / back up / mirror, deletion detection,
                 conflicts, filters and options, schedule, logs and history

Features
--------
Jobs
  Any number of folder pairs (A and B) with name, direction, options and
  schedule. Right-click a job (or the context menu key): Edit, Duplicate,
  Enable/Disable, Create shortcut, open folders, Open last log, Delete.

Specifying folders
  D:\Data\Photos                    local folder
  \\Server\Share\Folder             network share (UNC); if needed via
                                    "Sign-in" with own user and password
  %USERPROFILE%\Documents           Windows variables are filled in
  %DRIVELETTER:MyUsbStick%:\Backup  drive by its name, no matter which
                                    letter Windows gives it
  ftp://server.example/path         FTP (unencrypted)
  ftps://server.example:21/path     FTPS with explicit TLS (AUTH TLS)
  ftpsim://server.example:990/path  FTPS with implicit TLS
                                    (FTPS at least TLS 1.2)
  sftp://server.example:22/path     SFTP (via SSH)
  The path starts at the home folder after sign-in (like in most FTP
  programs); with two slashes (ftp://server.example//var/www) at the root
  of the server. User and password are under "Sign-in". On FTP servers,
  files are deleted permanently (no Recycle Bin). Servers with MLSD
  deliver times accurate to the second; older servers without MLSD only
  rough times - there, the same size counts as equal at the first sync.
  Names from the server that are not valid on Windows (e.g. with / \ : * ?
  " < > |, ".." or device names like CON) are skipped and reported in the
  log; a file with the same name on the other side is then not considered
  deleted.
  SFTP: enter user and password under "Sign-in" and click "Test
  connection" once - this confirms and stores the server key
  (fingerprint SHA256:...). If it changes later, Sync Pilot stops with a
  warning. As with FTP, the path starts at the home folder, with // in
  front at the root (sftp://nas//volume1/backup).
  Supported: key exchange curve25519 or Diffie-Hellman (group 14/16),
  server keys Ed25519, ECDSA and RSA, AES-CTR with HMAC-SHA2 (also ETM),
  sign-in with password or keyboard-interactive. Sign-in with a key file
  will follow if needed. On SFTP servers, files are deleted permanently.
  To the left of each folder you choose a device icon (or "Automatic").
  The password is stored encrypted with built-in Windows means and can only
  be read with your own Windows account on this computer.
  If a folder does not exist yet when saving, but the drive or share is
  reachable, Sync Pilot offers to create it.

Directions
  Sync (A <-> B)     Changes in both directions. Deletions are detected
                     via the saved state of the last run.
  Back up (A -> B)   New and changed files to B. Deletions only if "Apply
                     deletions" is turned on.
  Mirror (A -> B)    B becomes exactly like A.

Analysis and preview
  Before syncing, the analysis shows every planned action. Filters: To B,
  To A, Delete, Conflicts. Every action can be changed or skipped with a
  right-click. If a file was changed on both sides, it is never
  overwritten automatically but shown as a conflict.

Showing the log
  In the history by double-click or right-click > "Show log", in the jobs
  via right-click > "Open last log". At the top result, mode and tiles
  (Copied, Deleted, Conflicts, Errors; a click filters), below every action
  with its time. Filters by direction, Deleted, Renamed, Conflicts &
  skipped, Errors (red) and Script & notes (there also the output of the
  scripts); search box (Ctrl+F) for file or message.
  Right-click: open file, compare content, show in folder, copy lines
  (also Ctrl+C); double-click shows the file in Explorer.
  "Open as text" shows the log file in the editor.
  "Open file" only works while the job still has the same folders as during
  the run. If Sync Pilot runs as administrator, files, folders, logs, links
  and WinMerge still open with normal rights. If that is not possible,
  Sync Pilot opens nothing and states the reason.
  The log itself is always written in German.

Options
  Apply deletions, To the Recycle Bin, Hidden files,
  Always compare content (with the same size but a different date; slow,
  because both sides are read; files on FTP servers are loaded completely
  into a temporary file for this).
  Compare content only on conflicts (default): if a file was changed on
  both sides and has the same size, Sync Pilot checks the content. If it
  is the same (only the date differs), it is not a conflict. Reads only
  these few files and is therefore hardly slower.
  Content comparison on the first run (default 10 MB): as long as there is
  no saved state yet (first run, newly created job), Sync Pilot reads only
  files up to this size for both content comparisons. Larger files are
  judged by size and modification date only; with the same size but a
  different date they remain a conflict or are decided by the conflict
  rule. This saves a lot of time with large folders and FTP. Limitation:
  files with the same size and the same date count as equal, as always,
  even if their content differs. 0 = no limit. From the second run on the
  limit no longer applies.
  Include subfolders (default): off = only sync the files directly in the
  selected folder (like Easy2Sync without "including subdirectories"). A
  "*" entered with the folders in earlier versions is converted into this
  option.
  Keep older versions: overwritten and deleted files are first moved to
  the folder "_Sync Pilot Versionen" on the same side (name with date and
  time). The folder is never synced and not emptied automatically. Also
  works on NAS and FTP/SFTP (there is no Recycle Bin there).
  Ignore daylight saving offset (default): same size and exactly 1 hour
  time difference counts as equal (FAT drives, USB sticks, some NAS).
  Symbolic links and junctions in the sync folder are never synced (their
  target can be outside the folder); cloud files (e.g. OneDrive) count as
  normal files.
  Copy NTFS permissions: explicitly set access rights and the inheritance
  protection are copied as well (only between Windows drives and shares).
  If this fails, a warning appears in the log.

Labels for A and B
  Below the folders you can enter your own names, e.g. "PC" and "NAS".
  They appear instead of "A" and "B" in the analysis ("To NAS"), in the
  log, in the right-click menu and on the phone.

For experts (per job)
  File changed on both sides: "Always ask" (conflict, default), "Newer
    file wins", "A wins" or "B wins". With a rule, you are no longer
    asked; if a file was deleted on one side and changed on the other,
    the changed file is always kept.
  Never delete in A or B: nothing is ever deleted on this side, not even
    via right-click in the analysis.
  Lock file: as long as the file exists, the job counts as busy
    (e.g. \\NAS\Temp\Sync Pictures.ini, enter the same file on all PCs).
    Automatic runs wait up to 30 minutes, manual runs stop. The lock
    applies from the analysis on: other PCs see the run right away, and
    nobody else syncs the same folders while they are being read. After an
    analysis without a sync it is released again and taken again when
    syncing. The lock file is created in one step and stays open for the whole run; other PCs
    and programs can then only read it, but neither replace nor delete
    it. Only the run that created it releases it; if it lacks the right
    to delete it, the file stays marked as released and counts as free
    right away. Several jobs with the
    same lock file therefore run one after the other, even within the
    same Sync Pilot. An existing lock is only taken over if nobody has it
    open any more and it is orphaned: older than 6 hours, or from this PC
    if the Sync Pilot process that created it is no longer running (e.g.
    after a crash). So a sync that takes longer than 6 hours keeps its
    lock. An existing file that is not a complete Sync Pilot lock file
    (empty, incomplete or different content, e.g. a leftover Easy2Sync lock
    or an accidentally chosen wrong path) is never overwritten or deleted: saving the job reports it, and a
    run stops with a message until it is removed or another path is
    chosen. As with Easy2Sync, otherwise only the existence of the file
    counts - so both programs lock each other if they use the same file.
    If a job is currently locked by another PC or program, the "Jobs" page
    shows the status "Locked" (checked about every 15 seconds). Hovering
    over it shows in the tooltip who holds the lock (PC and user, which
    job is running), since when, from when the lock counts as orphaned at
    the earliest, and which lock file it is. If the lock comes
    from this PC and its Sync Pilot is still running (e.g. a run from Task
    Scheduler without being signed in, or a script with /run), it shows
    "Running ..." instead of "Locked", and the tooltip names start time
    and process.
  Command before and after copying: runs with cmd.exe (e.g. net stop mysql
    or "C:\Scripts\Done.bat"), output and exit code are shown in the log.
    Join several commands with " & ". Variables: %SYNCPILOT_A%,
    %SYNCPILOT_B%, %SYNCPILOT_AUFGABE% (job), afterwards additionally
    %SYNCPILOT_ERGEBNIS% (result, in German). "Only if there is something
    to do" (default): without changes, the commands do not run. "After"
    also runs after errors and cancellation. Commands with administrator
    rights (net stop) only work if Sync Pilot or the scheduled task runs
    with administrator rights.
  After the "Before" script, Sync Pilot reads both sides again and syncs
  according to the current state (files deleted or created by the script,
  e.g. a fresh database backup, are taken into account). Actions changed
  by hand are kept. If the new state triggers the safety stop (e.g. many
  deletions), nothing is synced. If deletions were confirmed before (the
  warning or the question about deleting permanently), the confirmation
  only applies to exactly the deletions planned at that time; if further
  files are to be deleted after the script, the run stops (the additional
  deletions are listed in the log).
  Scripts: an exit code other than 0 counts as an error of the run (red
  status, notice in the notification area). Paths with spaces do not need
  quotes. If "only if there is something to do" is off, the button in the
  analysis without changes is called "Run scripts" and starts the
  commands anyway.

After "Sync all"
  Settings > "General": Do nothing, Shut down, Hibernate or Sleep. Before
  that, a countdown with "Cancel" appears for 60 seconds. After a
  cancellation, nothing happens.

Syncing in the background
  "Sync all", "Sync group", "Sync selected" and the play button run in the
  background: during the run, you can switch pages and open jobs. On the
  other pages, a bar at the top shows status and progress ("Job 2 of 5")
  with "Show" and "Cancel". Further jobs are added to the end (jobs with
  administrator rights only after the run). The bar also shows runs started
  by schedule, event or phone.
  The bar and the strip on the "Jobs" page show what is happening: while
  reading the number of entries per folder, while comparing the progress
  ("1,200 of 11,000 compared"), while copying actions, amount of data
  ("1.2 GB of 3.4 GB"), speed, estimated time left and the current file,
  plus the running time. The bar shows the share as long as it is known
  (while reading it moves along). If you leave a job's page while it is
  still analyzing after "Synchronize", the job continues in the background like
  with the play button (the analysis starts over; with conflicts or many
  deletions nothing is synced). A plain analysis (without a sync
  afterwards) is cancelled when you leave, and a notice says so. A running sync keeps the
  page. The "Jobs" page shows "Running ..." already during the analysis.
  After the run, the strip on the "Jobs" page shows the result: "OK"
  disappears after 5 seconds, errors, conflicts and cancellation stay
  until you click the strip or its ✕.
  Messages look the same everywhere: one line with a symbol (green check,
  blue info, orange warning, red error). Success messages disappear after
  5 seconds, notes, warnings and errors stay (at the top, a click hides
  them). On pages with "Cancel" and "Save" the line is left of the
  buttons. If the text is too long, the tooltip shows all of it.
  In a narrow window the name in the job list keeps a minimum width: the
  "Folders" column gets narrower first, then Status and "Last run"; if
  there is still not enough room, "Folders" is hidden.

Swapping source and target
  Right-click a job > "Swap source and target …" or in "Edit job" > "Swap
  A and B". Folders, device, label, sign-in, monitoring, "never delete"
  and the conflict rule ("A wins" becomes "B wins") are swapped. The saved
  state is turned around as well. With "Back up" and "Mirror", this
  changes the direction - "Analyze" before the first run.

Resetting the saved state
  Right-click a job > "Reset saved state …": the next run is like a first
  sync - files present on one side only are copied, nothing is deleted.

Importing jobs from Easy2Sync
  Settings > "Backup and restore" > "From Easy2Sync" > select the file
  easy2sync.sdb.
  Imported are name, folders, direction (replication as "Mirror A -> B"),
  "including subdirectories", filter lists (including the global defaults
  of Easy2Sync), labels of the sides, lock file and commands before/after
  the sync. Not imported: passwords (encrypted in Easy2Sync - Sync Pilot
  tells you where a sign-in must be added), schedule, folder monitoring
  and the saved file states. Jobs with an existing name are skipped. The
  first run deletes nothing; "Analyze" first.
  Names like "Sync PC <-> NAS (Documents)" can optionally be split: group
  "NAS", name "Documents" (the group is the other device; if the target is
  this PC, the source).
  FTP targets from Easy2Sync (e.g. a Linux server) are imported as ftp://
  address; please add the sign-in. Jobs that cannot be read are listed
  by Sync Pilot with the reason before importing.

Job list: tiles, list, groups, filters
  If there are disabled jobs, the eye icon next to "Grouped" hides or
  shows them again (remembered).
  At the top right, switch between tiles and compact list (remembered).
  The list shows name, folders (or labels like "PC ⇄ NAS"), status and
  last run.
  Order: jobs are kept in your own order, which Sync Pilot saves (also
  used on the phone). Drag a job (or all selected ones) to another
  place; a line shows where it will go. Drag whole groups by their
  header. A click on "Name" sorts the list permanently by name (A–Z,
  again Z–A); afterwards you can still change the order by dragging.
  The arrow at "Name" is shown only while the order matches the
  sorting. A click on "Folders", "Status" or "Last run" only sorts the view
  (again: reverse, a third time: back to your own order). On the first
  start of version 1.146 or later, the jobs are sorted alphabetically
  once, as the list looked before.
  In front of the folders, tiles, list and phone page show the
  connection: "Local" (also USB), "SMB" (network share or network drive),
  "FTP", "FTPS" or "SFTP". Encrypted connections have a lock behind the
  name, unencrypted FTP an open lock in orange. If both sides are on the network, the more
  notable one is shown; the tooltip names both.
  Group: in "Edit job" next to the name (e.g. "NAS"). Groups can be
  collapsed (remembered) and synced in one go with "Sync group";
  "Grouped" turns the grouping off. The same names are allowed in
  different groups. If there are no groups yet, "Grouped" optionally
  creates them from names like "Sync PC <-> NAS (Documents)".
  Moving: drag a job (or all selected ones) with the mouse onto a group
  header (it is placed there alphabetically) or to a specific place
  between the jobs of the other group.
  Or right-click > "Move to group" > existing group, "No group" or "New
  group …" (applies to all selected jobs).
  Filters: All, Scheduled (also start on events), Errors / conflicts, Not
  run for a while (over 7 days) - together with the search.
  List: Ctrl+click or Shift+click selects several jobs, then "Sync
  selected"; Ctrl+A selects all, Esc clears the selection; double-click
  edits, right-click opens the menu.
  Phone: the same filters, collapsible groups with a "Sync group" icon, a
  compact row per job; tapping shows Analyze/Synchronize. An analysis on
  the phone is valid for 15 minutes and only for the state of the job it ran
  with: if the job is changed on the PC afterwards (e.g. other folders), the
  phone keeps showing the folders of the analysis, and syncing is only
  possible after a new analysis.

Filters (one pattern per line, like Easy2Sync)
  Do not sync (exclude list), separately for files and folders:
    Thumbs.db, *.tmp     file name (* and ? as wildcards)
    .well-known          folder with this name, no matter where
    \writable\cache      fixed path from the start folder of the job
  Blank lines for structure are kept, lines starting with # are comments -
  neither counts when syncing.
  Sync only these (include list): empty = everything. Otherwise ONLY
  matching files or folders (with everything in them) are synced;
  everything else stays untouched on both sides.
  The "..." button above each list takes over names or name + path by
  selecting from folder A or B (only for Windows folders, not for
  FTP/SFTP).
  File size: do not sync files smaller or larger than a limit (e.g.
  500 KB, 2 MB). If a file does not fit on one side, it stays untouched on
  both sides.
  Older jobs are switched to the separate lists automatically when
  opened.

Renaming and moving
  If a folder or file is renamed or moved on one side, Sync Pilot repeats
  this on the other side instead of deleting everything and copying it
  again ("Rename folder in B" or "Rename in B"). This is detected by the
  content: same files with the same size and time (for folders the whole
  content; with "Always compare content" also by the content). Only
  unambiguous cases; otherwise delete and copy as before. Right-click >
  "Skip" leaves out the renaming for this run. A previous sync (saved
  state) is required, except when mirroring.
  Only upper/lower case changed (e.g. "photos" -> "Photos"): is aligned on
  the other side without copying again ("Spelling changed in A"). The
  saved state shows which side was changed. When backing up and
  mirroring, the spelling of A always applies. When syncing without a
  saved state (new job or imported from Easy2Sync, state from an older
  version), Sync Pilot asks (conflict) - except with the rule "A wins" or
  "B wins". Right-click "Apply spelling from A to B" or "from B to A" sets
  the direction, also to turn a proposal around.

Exporting and importing jobs
  Settings > "Backup and restore". There, "Open data folder" shows the
  folder with jobs, settings, history and logs in Explorer.
  Export saves all jobs in an XML file - as a backup or for another PC.
  Passwords are not saved with them (they are bound to the Windows user);
  please enter them again after importing. Saved states, history and
  settings are not included.
  Import leaves existing jobs unchanged; jobs with the same name in the
  same group are skipped. Jobs with a schedule or event start can be
  imported active or disabled. The first run syncs like the first time
  (nothing is deleted). The ID is kept if it is free - calls with /run
  then keep working.
  Before importing, Sync Pilot shows the jobs. Commands before/after
  copying and "Run with administrator rights" are highlighted and only
  imported with the check mark "Take over scripts and administrator rights"
  (off by default). Confirmed server certificates and keys (FTPS, SFTP)
  are not imported - confirm them again when connecting in the job,
  together with the password. The file may be at most 16 MB.

Administrator rights
  Commands before/after copying like "net stop" need administrator rights.
  Per job: "For experts" > "Run with administrator rights". The schedule
  then runs with highest rights without asking (Windows asks once when
  saving; "At sign-in" runs via the Task Scheduler for this). Manually,
  Sync Pilot asks whether it should restart as administrator and then
  starts the job.
  For the whole program: Settings > Startup and background > "Always start as
  administrator" (Windows asks at every start, also at autostart). Then
  events and phone requests run that way too.
  As administrator, mapped network drives (e.g. Z:) are often not
  visible - then use \\Server\Share. /run from your own script runs with
  the rights of this script.
  Protection against changes from outside: the jobs are stored in a
  folder that every program running under your own account can change.
  So that nobody gains administrator rights this way, Sync Pilot stores a
  check value when saving, covering all settings that determine what is
  read, written, deleted or run (also the certificate or host key of the
  remote side and the content of called script files). Only
  administrators can change this check value (Windows asks). A job only
  runs with administrator rights if the check value matches - no matter
  whether by schedule, by hand, from the phone or on events. If it does
  not match (job changed outside Sync Pilot or never confirmed), the run
  stops with a notice, and at the next start Sync Pilot asks whether the
  jobs should be confirmed. After changes from outside, open and check
  the job first. If you change a script file yourself, simply confirm
  again afterwards. The notice names what has changed since the
  confirmation ("job settings" or the script file); for confirmations from
  version 1.150 or older only after the next confirmation. A job that has
  been confirmed once stays confirmed: if it is changed later, Sync Pilot
  asks for administrator rights again when saving, even if the job itself
  does not run with administrator rights. This way the check value also
  matches when another program with administrator rights starts it (e.g.
  a script in Task Scheduler with "Sync Pilot.exe" /run). Exactly the
  state shown in the question is confirmed; if a job or script file
  changes while the question is open, nothing is confirmed and Sync Pilot
  asks again. Long lists come in parts of 12 jobs so that every confirmed
  job is visible. If a script
  file cannot be read at that moment (e.g.
  because another program is writing it), no check value is created:
  Sync Pilot names the file, and the job does not run with administrator
  rights until it has been confirmed again.
  With administrator rights, Sync Pilot only starts scripts and programs
  from protected folders (owner and write access only administrators or
  SYSTEM, e.g. under "Program Files" or Windows). A folder you created
  yourself, like C:\Scripts, usually inherits "Authenticated Users:
  Modify" - then the job stops with a notice. To protect it (command
  prompt as administrator):
    icacls "C:\Scripts" /setowner *S-1-5-32-544 /T
    icacls "C:\Scripts" /inheritance:r /grant:r *S-1-5-32-544:(OI)(CI)F
           *S-1-5-18:(OI)(CI)F *S-1-5-11:(OI)(CI)RX   (one line)
  The same applies to Sync Pilot itself for jobs "Run as administrator":
  best install it under "Program Files".
  Before every run with administrator rights, Sync Pilot also checks the
  commands before and after copying and the scripts they call (.bat,
  .cmd, .ps1): another PowerShell must start with -NoProfile before the
  script (e.g. powershell -NoProfile -File x.ps1), another command prompt
  with /d before /c (cmd /d /c ...). Otherwise they would load profile
  scripts or the AutoRun entry, which any program can change. FORFILES
  therefore needs /C with this protection, e.g.
  FORFILES /P "D:\Data" /D -30 /C "cmd /d /c del /q @path".
  "for /f ... in ('command')" starts the command in a command prompt
  without /d and therefore does not run with administrator rights.
  Instead, write the output to a file in a separate line and read that
  file, e.g. dir /b > list.txt and for /f "usebackq delims=" %%a in
  ("list.txt").
  What cannot be checked unambiguously (shell call via a variable,
  Invoke-Expression, faulty script) does not run with administrator
  rights; the notice names script and line.
  Limit: what programs (.exe) or files loaded by the script start
  internally cannot be checked by Sync Pilot this way.

Disabling a job
  Turn off "Job active" in the job or right-click the job > "Disable". It
  then does not run on schedule or with "Sync all"; analyzing still
  works.

Schedule (also runs when Sync Pilot is closed)
  At fixed times (any number, each with weekdays, e.g. "Mon–Fri 12:00" and
  "Daily 23:10"), every x minutes/hours or at Windows sign-in.
  Runs via the Windows Task Scheduler (folder "Sync Pilot") or autostart,
  without a window; conflicts are skipped.
  Catch up on missed run: if the PC was off at the scheduled time, the job
  runs as soon as it is on again.
  Skip silently when offline: if the drive, share or server is missing,
  an automatic run is skipped without an error message (also applies to
  the events below). A missing folder itself remains an error.
  Older schedules ("Daily at", "Hourly") are taken over automatically at
  the first start.
  If the EXE is moved, Sync Pilot switches the schedules to the new
  location by itself at the next start (opening the program once is
  enough).

Start on events (as long as Sync Pilot is running, even in the
notification area only)
  Changes in the folder: monitor folder A and/or B; the job starts when
  nothing has changed for this many seconds (e.g. 1800). Not for
  FTP/SFTP; less reliable for network shares than for local folders.
  Trigger file: if the file exists, it is deleted and the job is started
  (e.g. created from another PC).
  When something becomes available: folder (e.g. \\Laptop\Share),
  computer name or IP, drive name (e.g. MyUsbStick). It is checked every x
  seconds and started after the set wait time. If it is already there
  when the program starts, the job runs once.
  At most every: limits how often events start the job (e.g. every 4
  hours, counted from the last run, also manual or scheduled). An earlier
  event is collected and handled at the earliest allowed time; changes
  are not lost this way.
  Only if something has changed (default): an event checks first; if
  there is nothing to do on either side, it is skipped silently (no
  history entry, no log, no scripts) - e.g. when a laptop on Wi-Fi keeps
  dropping out and coming back.
  When saving, Sync Pilot offers to start with Windows and keep running in
  the notification area. Errors are reported by a notice at the
  notification area.

Shortcut
  Right-click a job > Create shortcut > On the desktop or In another
  folder. A double-click opens Sync Pilot, analyzes and syncs (with
  conflicts, the preview waits).

Safety net
  - If folder A or B is missing (e.g. USB stick not plugged in), the run
    stops.
  - With suspiciously many deletions (more than 30 % and at least 20 files,
    or one side is empty), the program asks; scheduled runs stop.
  - What is not readable or hidden on one side never counts as deleted.
  - Network drives have no Recycle Bin; files are deleted permanently
    there (shown in the log). If it cannot be determined whether a drive
    is local or a network drive, Sync Pilot deletes nothing there but
    reports an error - better delete nothing than delete permanently by
    mistake.
  - Sync Pilot syncs paths with 260 or more characters (locally and on
    shares). The analysis shows the notice "long paths" (a click shows
    the list), and so does the log: Explorer and many other programs often
    cannot open such files. They cannot be moved to the Recycle Bin -
    Sync Pilot then does not delete them but reports an error (delete
    them by hand or turn off "To the Recycle Bin"). Best shorten folder or
    file names.
  - Saved state damaged: Sync Pilot uses the backup from the run before
    last (Status\<ID>.state.bak). If both are missing or damaged although
    the job has already been synced, files and folders that exist on one
    side only are not copied when syncing but shown as a question ("State
    missing: new in A or deleted in B?") - otherwise deleted files would
    come back. Select them (Ctrl+A for all) and right-click "Copy to B" or
    "Delete in A". Automatic runs skip these entries until you decide;
    open questions are remembered.

Updates
  Sync Pilot queries the latest version on GitHub
  (github.com/WestMc002/Sync-Pilot, Releases). Only the public release
  list is read; no data is transmitted and no sign-in is needed.
  - Shortly after every start, a silent check takes place (also when Sync
    Pilot only runs in the notification area). Can be turned off under
    Settings > Updates: switch "Check automatically".
  - Switch "Update automatically" (below it, off by default, only with
    "Check automatically"): if the automatic check finds a new version,
    Sync Pilot installs it without asking and restarts - in the
    notification area if the window was closed before. If a sync is
    running, a dialog is open or the page has unsaved changes, it waits
    and tries again every 5 minutes. Under "Program Files", Windows asks
    for administrator rights, unless Sync Pilot already runs as
    administrator ("Always start as administrator").
  - In the About window, the row "Updates" shows the state with an icon
    (Up to date, Version x available, Check not possible, Not checked
    yet) and below it when the last check took place (with the check
    turned off "Automatic check off", the date is then in the tooltip).
    The two switches are only in the settings. The button on the
    right is called "Check now", with a new version "Update" (or "Release
    page" in the project folder). The result of a manual check is only
    shown there.
  - If there is a newer version, a notice appears at the top of the
    window: "Update now" downloads the ZIP, closes Sync Pilot, replaces
    EXE and manual and restarts the program. Only signed updates are
    installed: next to the ZIP there is a manifest with the checksum
    (SHA-256), signed with the publisher's key. If the signature is
    missing or does not match, the About window shows "Not signed." or
    "Signature invalid." and only offers the release page. Only the EXE,
    Liesmich.txt and Readme.txt are taken from the ZIP. The update from
    1.114 or older does not bring the Readme.txt yet (the update script comes from
    the previous version); it arrives with the next update. Under "Program
    Files", the update runs with administrator rights in a protected
    folder; Sync Pilot then restarts with normal rights (with "Always
    start as administrator" again as administrator). Jobs, settings,
    state and history (%LOCALAPPDATA%\Sync Pilot) are kept. From the start
    of the update, Sync Pilot starts no new syncs; if one is running
    (also by schedule), the update waits until it has finished. The new
    files are first written completely and then exchanged in one step.
    If that fails, the update restores the previous files; Sync Pilot
    reports "Update not installed" and writes the details to the error
    log (About window > Logs, file "Update-Fehler.txt", in German). If an
    update was not completed (e.g. power failure), Sync Pilot offers to
    restore the previous version at the next update.
    "Release page" opens the page in the browser, "Later" hides the
    notice until the next check. The window grows by the height of the
    bar, as far as the screen allows.
  - In the notification area: once per version and program start a
    notice (a click starts the update) and in the menu above "About" in
    bold "Install update to ..."; the menu header then shows "v1.x -> 1.y". If Sync Pilot runs for days, it looks every
    6 hours whether the check is due (at most once in 20 hours).
  - If the program folder is under "Program Files" or similar without
    write access, Windows asks for administrator rights when updating.
  - In the project folder (with Erstellen.bat), nothing is ever replaced,
    because the EXE is created there when building; "Update now" then
    opens the release page.
  - Download and helper script are stored in the Temp folder under "Sync
    Pilot-Update".

Explorer context menu (page "Settings" > Explorer)
  1. Right-click folder A > Sync Pilot > Choose as folder A
     (a notice briefly appears at the bottom right)
  2. Right-click folder B > Sync Pilot > Sync with "A" ...
  3. Choose the direction (Sync, Back up, Mirror; "Swap" swaps A and B),
     then "Analyze" - nothing is copied until "Synchronize" in the
     preview. "More options ..." opens the new job with filters and
     schedule. If there is already a job for the two folders, Sync Pilot
     offers to analyze it.
  Works on folders, drives and in the empty area of a folder.
  On Windows 11, the entry is under "Show more options" (or Shift+F10).
  Turn off the switch before deleting the program, otherwise the entry
  stays in the menu.

Language
  Settings > "General" > Language: Automatic, Deutsch or English.
  Automatic: the window follows the Windows display language (German for
  German, otherwise English), the phone page follows the browser
  language. A fixed choice applies to both; the window switches right
  after saving. "Manual" in the About window opens Readme.txt (English) or
  Liesmich.txt (German). History and logs are shown in the chosen
  language as well, older entries included: they are stored in German and
  translated when displayed. Output of scripts and messages from Windows
  and servers stay as they are; error messages from Sync Pilot appear in
  the language that was set during the run. "Open as text" shows the
  German log file. The error log and technical details stay in German, as
  do saved names (e.g. "(Kopie)" for a duplicated job).

Navigation
  ☰ at the top left collapses the navigation (icons only) or expands it.
  With the pin, it stays expanded (pinned); otherwise it opens over the
  content and closes again after a selection. When not pinned, it also
  opens when the mouse rests on it briefly.

Notification area icon
  A click on the icon opens Sync Pilot, a right-click shows the menu: at
  the top name, version and status (sync running, jobs run automatically,
  phone access not started; "ADMIN" with administrator rights), below it
  "Open", "Settings ...", "Sync all ...", "Start with Windows" (switch, the
  menu stays open), with a new version "Install update to ...", "About
  Sync Pilot" and "Exit".

Page "Settings"
  Changes are only applied with "Save" (at the bottom right below the
  cards, Enter); "Cancel" (Esc) discards them. If you switch to another
  page or close the window with unsaved changes, you are asked whether
  to discard them (also when editing a job). Errors are shown in red to
  the left of the buttons; after saving, the page stays open and a short
  message appears at the top. The web server only restarts when needed
  (on/off, port, HTTPS, certificate). A new password and "Sign out all
  phones" also only take effect when saving.
  Layout: cards "General", "Startup and background", "Appearance",
  Explorer and phone access, "Window", "Updates", "Backup and restore";
  two columns in wide windows.
  Keep running in the notification area
                       When the window is closed, Sync Pilot keeps running
                       at the bottom right. To quit completely: "Exit" at
                       the bottom left (below "Settings"), Ctrl+Q or
                       right-click the icon > Exit. If a sync is running
                       when you close the window, Sync Pilot asks: keep
                       running in the notification area, cancel the sync
                       and exit, or go back to the window.
  Start with Windows   Starts invisibly in the notification area after
                       sign-in ("Sync Pilot.exe" /tray). Can also be
                       switched in the icon's menu (applies at once).
  Prevent sleep while  On by default: while a sync or analysis is running
  syncing              (also by schedule, on events or from the phone),
                       the PC does not go to sleep on its own; the screen
                       may turn off. Closing the lid, choosing Sleep by
                       hand and an almost empty battery still work. As
                       administrator, "powercfg /requests" shows the
                       entry "Sync Pilot: sync in progress".
  Row height           Card "Appearance": height of the rows in the task
                       list (list view): Compact, Normal (default) or
                       Large. Applies to this PC only.
  Window               Sync Pilot remembers size and "maximized" by
                       itself; the window always opens centered on the
                       screen it was on last. "Remember window position"
                       (off by default): opens where it was last instead.
                       "Default size" > "Restore" resets the size.
  Updates              "Check automatically" and "Update automatically"
                       (see Updates).
  Phone control       Own small web server (default port 8090, IPv4 and
                       IPv6). "Address for the phone": computer name, IP
                       or domain/DynDNS name (as in the certificate),
                       empty = automatic. Password with at least 8
                       characters (12 with access from the Internet),
                       enter it twice.
  Encryption (HTTPS)   Certificate file (.crt/.pem/.cer with private key
                       .key/.pem, or .pfx/.p12 with password) or Windows
                       certificate store (by domain, always the newest
                       valid one; searched are user, computer and the
                       store "WebHosting" of win-acme). Test with "Check
                       and apply" (applied only with "Save"). Renewed
                       files (e.g. Let's Encrypt) are taken over within 30
                       seconds. Requests via http:// are redirected to
                       https://.
  Without HTTPS        Only with "Allow unencrypted in the home network
                       (HTTP)" (off by default, with a warning); without
                       HTTPS and without this switch the phone page does
                       not start, "Save" reports it. Password and data
                       then travel readable through the home network. A
                       sign-in over HTTP is valid for at most 12 hours and
                       only until the browser is closed; older, longer
                       valid sign-ins have to sign in again once over
                       HTTP. Sign-ins issued over HTTP are never valid
                       over HTTPS and are revoked when switching to HTTPS
                       (from 1.163). After updating from 1.168 or
                       older, all phones sign in again once, because
                       HTTP and HTTPS now use separate cookies.
                       If the phone page was already used without
                       HTTPS, the switch is turned on once by the update.
  Access from the internet
                       Only needed with port forwarding in the router,
                       only with HTTPS and a password of 12 characters or
                       more. Off: the page only accepts connections from
                       the home network and via VPN (private addresses,
                       100.64.x.x, IPv6 fc00::/7 and fe80::/10).
  Protection at sign-in: after 5 wrong passwords (or QR codes), the address
  is locked for 10 minutes. After 15 failed attempts from outside within an
  hour, no matter from which address, sign-in from the Internet is locked
  for 1 hour; in the home network it still works.
  Opening on the phone: the QR code is shown directly in the settings and
  signs the phone in without a password (one-time code, only valid while
  it is visible, at most 10 minutes, renews itself); afterwards the phone
  stays signed in for 30 days (over HTTP at most 12 hours). Without a camera, open the link and enter
  the password. Below: status and Windows Firewall with "Allow ..."
  (creates the rule "Sync Pilot (Handy)", asks for administrator rights).
  The rule only applies to TCP, this port, exactly this EXE and the
  networks "Private" and "Domain"; without "Also reachable from the internet" only
  for home network and VPN addresses. The display reports if the rule was
  changed by hand and reaches further (then "Allow ..." again), and after
  switching "Also reachable from the internet". If another firewall is active (e.g.
  ESET), the display names it: the port must be opened for Sync Pilot
  there. Tip: "Add to home screen".

Command line
  "Sync Pilot.exe" /run <name or ID>           e.g. /run "Replication 2"
  "Sync Pilot.exe" /run "<group>\<name>"       for the same name in several
                                               groups
  "Sync Pilot.exe" /runall
  "Sync Pilot.exe" /sync <name or ID>          open, analyze, sync
  "Sync Pilot.exe" /tray                       start invisibly in the
                                               notification area
  "Sync Pilot.exe" /ordner-a "<folder>"        remember folder A (Explorer
                                               menu)
  "Sync Pilot.exe" /ordner-b "<folder>"        choose folder B, set the
                                               direction
  "Sync Pilot.exe" /ordner-x                   forget the remembered
                                               folder A
  "Sync Pilot.exe" --screenshots [folder]      screenshots from sample data
                                               (default: folder Screenshots)
  The ID is unique and stays the same when renaming: right-click the job
  > "Copy command line", or when editing under "For experts" >
  "Command-line call". With the name, all jobs of this name run (different
  groups); upper/lower case does not matter.
  /run and /runall wait until the sync including scripts has finished.
  Exit code: 0 = OK
             1 = error or cancellation (also: script reports exit code <> 0)
             2 = job not found
             3 = job list not readable
             4 = job disabled, not run (only /run)
             5 = target not reachable, skipped without error
                 ("Skip silently when offline"; with /runall: at least one)
  In a .bat file, the command prompt waits by itself (%ERRORLEVEL%);
  by hand: start "" /wait "Sync Pilot.exe" /run "Name"
  PowerShell: (Start-Process "Sync Pilot.exe" '/run "Name"' -Wait -PassThru).ExitCode

Data
  %LOCALAPPDATA%\Sync Pilot
    aufgaben.xml       jobs
    einstellungen.xml  language, background, autostart, window size, Explorer, phone
                       access (password encrypted, signed-in devices only
                       as checksum)
    verlauf.xml        history (the last 1000 runs; the last run of every
                       job is always kept. If it is missing, e.g. after
                       "Clear history", the job shows "No history" and, as
                       "Last run", the time of the saved state)
    If one of these three files is damaged or comes from a newer version,
    Sync Pilot reports it at startup with path and reason and does not write
    it until restart. "Start over" creates an empty file; the old one is kept
    as a copy in the same folder (e.g. aufgaben-alt-<date>.xml). Details are
    in Protokolle\Daten-Fehler.txt.
    If Sync Pilot runs as administrator and the data folder is redirected
    (link, profile folder on a server), it writes nothing there and reports
    it. With normal rights such a folder works.
    Status\            state of the last run per job (<ID>.state) and the
                       one before last as backup (<ID>.state.bak)
    Protokolle\        one log per run; logs older than 30 days are
                       deleted (Settings > General), automatic runs
                       without changes write none (the history is enough)
  HKCU\Software\Sync Pilot\Explorer          remembered folder A
  HKCU\Software\Classes\...\shell\SyncPilot  context menu (folders, drives,
                                             folder background)

Building
  Run Erstellen.bat (csc.exe from .NET Framework 4, included in Windows).
  Erstellen.bat increases the version automatically; the previous EXE and
  the whole project are backed up under Backup\Sync Pilot v<Version>. At the
  end there are two choices: "1 Nur Testbau" (test build only, automatically
  after 10 seconds) and "2 Release" (create and sign the package, then images
  and checks in a test VM; needs the publisher's key).

Project structure
  Quellcode   C# source files (VersionInfo.cs is created by Erstellen.bat)
  Resources   icon (SyncPilot.ico), GS-Logo.png, sample data for the
              screenshots (Demo.xml) and the phone web page (Web\), all
              embedded in the EXE
  Design      drafts (icon proposals)
  Screenshots images for GitHub (created by --screenshots)
  Backup      backups per version

Author: Günther Schoder · www.westmc002.de