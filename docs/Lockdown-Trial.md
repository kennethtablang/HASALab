# HASA Guard lockdown trial (one spare lab PC)

**Goal:** prove on real hardware that a session locks the PC down and that **every** way out works, before any class uses it. Lockdown is the one part of HASA Lab that can leave a PC unusable if it misbehaves, so it must not be tried first on a class.

**Time:** about 2 hours (with the update push, §5). **People:** one person at the student PC, one at the teacher PC (can be the same person).

## What you need

| | |
|---|---|
| Student PC | A spare lab PC (Windows 10/11), like the others in the lab. **Two monitors** if any lab PC has two. Nothing important on it. |
| Windows accounts on it | An **administrator** account (for installing and checks) and a **standard** student account (no admin rights). |
| Teacher PC | HASA Console installed (`HASA-Console-Setup\setup.cmd`), signed in, a section with the trial student on its class list, an activity with one problem. |
| Packages | `HASA-Student-Setup` from `tools\Build-Release.ps1` (with compilers), and `tools\Test-HasaGuard.ps1`. |
| Recovery plan | If the PC ever stays locked: hold the power button, boot, sign in as administrator, run `"C:\Program Files\HASA Lab\Guard\HasaGuard.exe" restore`, then uninstall from Apps & features. |

Write the result of every step in the table at the end. **Stop at the first FAIL** and send the step, what happened and `Guard\data\guard.log`.

## 1. Install (administrator account)

1. In HASA Console: *Session* page → *Show lab secret*, copy it.
2. On the student PC, as administrator, in the `HASA-Student-Setup` folder:
   `setup.cmd LABSECRET=<the secret> HUBIP=<teacher PC name or IP>`
3. Run `tools\Test-HasaGuard.ps1 -ExpectLocked:$false` as administrator. **Expect:** *All checks passed.*

## 2. A normal session (standard student account)

1. Sign in as the student. **Expect:** HASA Student opens by itself. Before joining, open a browser and Notepad and leave them open.
2. Sign in to HASA Student and join the session with the PIN.
3. **Expect, on the student PC:**
   - HASA Student covers the whole screen, taskbar included; a second monitor shows *HASA Lab session in progress*.
   - The browser and Notepad are closed within a second or two.
   - These keys do nothing: Alt+Tab, Windows key, Win+D, Win+R, Win+Tab, Alt+F4, Ctrl+Esc, Ctrl+Shift+Esc, Alt+Esc, PrtScn.
   - Typing, Tab, Ctrl+C / Ctrl+V inside HASA Student still work.
   - Ctrl+Alt+Del: the screen opens, but *Task Manager*, *Lock*, *Sign out* and *Change a password* are missing. (Ctrl+Alt+Del itself can't be blocked by any app.)
   - The session bar shows *🛡 Locked down* and *Unlock PC…*.
4. **Expect, in HASA Console:** the student's tile says *locked down*; the live feed shows *⚠ Blocked app* for the browser and Notepad.
5. Run and submit code in **each language the lab uses** (C, C++, C#, Java, Python, PHP, JavaScript). **Expect:** every Run works and every submission is judged (the compilers are allowed).
6. In HASA Console, end the session. **Expect:** the student PC is back to normal at once (window, keys, Task Manager, taskbar).
7. As administrator: `Test-HasaGuard.ps1 -ExpectLocked:$false`. **Expect:** *All checks passed*, and *Restore journal empty*.

## 3. Every way out (start a new session before each one)

| # | Do this | Expect |
|---|---|---|
| 3a | In HASA Console press **Show** next to *Unlock code*; type the code on the student PC under *Unlock PC…*. | Released at once; tile says *lockdown released*; the session goes on. |
| 3b | Type a wrong code 5 times, then the right one. | *Too many wrong codes* for a minute, then the right code works. |
| 3c | In HASA Console: *Emergency release all*. | Released within seconds. |
| 3d | Unplug the student PC's network cable and wait 3 minutes. | Released after about 3 minutes, without the network. Plug it back in. |
| 3e | Switch user to the administrator (Ctrl+Alt+Del → Switch user), run `taskkill /im HasaStudent.exe /f`, switch back. | The student's desktop is unlocked (Task Manager etc. back) within a few seconds. |
| 3f | As administrator: `net stop HasaGuard`. | Released at once. Then `net start HasaGuard`. |
| 3g | During a session, **hold the power button** (hard power-off). Boot and sign in as the student. | Nothing is locked; Task Manager works. `Test-HasaGuard.ps1 -ExpectLocked:$false` passes. |

## 4. Options

1. Mark the activity **Strict lockdown**, start a session. **Expect:** the desktop and taskbar disappear (Explorer is closed); after the session they come back.
2. Reinstall with `BLOCKUSB=1`, start a session, plug in a USB drive. **Expect:** it doesn't appear; after the session it does.
3. With **Idle shield** on, leave the PC for longer than the idle time. **Expect:** the code is hidden; holding *Hold to show my code* for a second brings it back.

## 5. Update push (HASA Guard installs it)

On the teacher PC, publish a newer HASA Student than the one installed, with the same signing key the release was built with: `tools\Publish-StudentUpdate.ps1 -Version <installed + 0.0.1> -Feed C:\HasaUpdates -Notes "Trial"`. In HASA Console's **Updates** page choose `C:\HasaUpdates`. Then:

| # | Do | Expect |
|---|---|---|
| 5a | Sign in on the student PC (standard account, not in a session). Console → Updates → *Refresh*. | The PC is listed with the installed version and *Needs the update*. |
| 5b | Start a session the student joins, then *Push update to the lab*. | The notice says the PC in a session was skipped; nothing happens on the student PC. End the session. |
| 5c | *Push update to the lab* again. | Within a minute HASA Student closes and comes back **on the student's desktop, as the student**, with the new version in ⓘ. No UAC prompt. After the student signs in, the Console shows *Up to date*. `Guard\data\guard.log` says *HASA Student updated from … to …*. |
| 5d | As administrator, look in `C:\Program Files\HASA Lab\Guard\data`. | No `updates` folder left behind. `hasa-student.json` and the `Guard` folder are unchanged (check the dates). |
| 5e | Publish a package signed with a **different** key (`-KeyFile C:\temp\other-key.json`, version + 1) and push. | ⓘ says the update isn't signed by this lab's publisher; nothing changes. Push again at once: *Try again in a few minutes*. |
| 5f | In the ⓘ panel, set the update source to `\\<another PC>\share` and press *Install and restart* if an update is offered. | HASA Guard refuses (*only from an http address*); the PC never connects to that share. |

## 6. Uninstall (administrator)

*Apps & features* → *HASA Student (with HASA Guard)* → Uninstall. **Expect:** the HasaGuard service is gone, `C:\Program Files\HASA Lab` is gone, `Test-HasaGuard.ps1` reports nothing installed and no lockdown values set.

## Results

| Step | Pass / Fail | Notes |
|---|---|---|
| 1 Install | | |
| 2 Session (screen, keys, apps, Ctrl+Alt+Del, languages, release) | | |
| 3a Unlock code | | |
| 3b Wrong codes | | |
| 3c Emergency release | | |
| 3d Network unplugged | | |
| 3e HASA Student killed | | |
| 3f Service stopped | | |
| 3g Power cut | | |
| 4 Strict / USB / idle shield | | |
| 5 Update push (5a–5f) | | |
| 6 Uninstall | | |

**Go / no-go:** every row must pass before the pilot. A failure in 3a–3g is a stop: fix and repeat the whole trial.
