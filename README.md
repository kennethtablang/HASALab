# HASA Lab — Hands-on Assessment & Skills Arena

Offline, LAN-based programming practice and assessment for computer labs. The full design is in
[HASA-Lab-System-Specification.md](HASA-Lab-System-Specification.md).

## Status

Milestone 1 of the build order (§12.9): **the built-in compiler** and the first student workspace.

| Project | What's there |
|---|---|
| `src/HasaLab.Core` | Enums (`LanguageId`, `Verdict`, `CompareMode`, `DifficultyLevel`, …), run/judge models, `ILanguageRunner`, problem packages and the `.hasa` format |
| `src/HasaLab.Judge` | Runners for C, C++, C# (in-process Roslyn), Java, Python, PHP, JavaScript; Job Object sandbox (CPU, memory, single process, UI limits, kill-on-close); output comparers; `JudgeEngine` (compile once, run all cases, weighted score); `JudgeService` queue; blank/harness assembler; toolchain manifest + SHA-256 integrity check; health check |
| `src/HasaLab.Judge.Playground` | `hasa-judge` CLI for manual testing |
| `src/HasaLab.Student` | WPF workspace: practice problem bank (filters, solved status), AvalonEdit editor, **fill-in-the-blank** problems (locked template, Tab between blanks, hints), ▶ Run against sample cases + custom input, error markers on the exact lines, **✦ Find my mistakes** (AI hints), **ⓘ Info** panel with update checker and self-updater, light/dark theme; **account panel** (find HASA Hub, sign in, register, change password, Join Session) and live sessions (activity problems, timer with pause, teacher messages, screen lock, **⬆ Submit** with official verdicts and a Submissions tab, live code sent to the teacher, last code collected at time-up, external paste blocked when the activity says so, **lockdown** with HASA Guard: kiosk window on every monitor, keyboard hook, offline unlock code; the **Privacy Shield** hides solved code, with idle/F12 shields and hold-to-reveal); **My Work** outside sessions: returned work with the score breakdown, the code annotated with the teacher's and HASA Mentor's comments, and Request clarification |
| `src/HasaLab.Teacher` | **HASA Console** (`HasaConsole.exe`): first-run setup (asks before it creates the database), teacher sign-in and the embedded HASA Hub. Pages: **Session** (start with a PIN and a projector view, a **seat map** arranged like the room, each student's **live code** and last Run, a **Focus Wall** of 4/9/16 students, lock/message/collect code/remove for one student or everyone, pause/resume/extend the timer, results and violation feed, end), **Sections** (class-list import, enrollment codes, approvals, password resets), **Activities** (problems, points, languages, policies), **Problems** (browse, create and edit problems and test cases with code editors, fill-in templates with blank rules, validate and publish, duplicate, `.hasa` import/export), **Results** (gradebook, problem statistics, similarity check, code playback, **Review** of HASA Mentor's drafts or grading by hand, approve and **return work**, CSV and Excel export), **Inbox** (students' questions about returned work), **AI** (AI settings with no API key stored, Rubric Builder, AI usage) **Updates** (the update folder, each PC's version, push an update to the lab) and **Lab** (teachers, Teacher Invite Codes, difficulty levels); co-instructors create their account on the sign-in screen with an invite code; light/dark theme |
| `src/HasaLab.Guard` + `src/HasaLab.Guard.Service` | **HASA Guard** (`HasaGuard.exe`, Windows service): lockdown during sessions (§9). Policy keys through a restore journal, a process watchdog with whitelist rules, the named pipe to HASA Student, fail-safes (HASA Student gone, 3 minutes without HASA Hub, offline unlock code, restore at start); installs HASA Student updates the teacher pushes (signature, version and SHA-256 checked by the service, zip-slip refused, rollback, restarted on the student's desktop) |
| `src/HasaLab.Data` | EF Core 10 + SQL Server: HasaLabDb (§14), 28 tables, the §14.3 views, seed data, `ContentImporter` (loads `content/` into the database) |
| `src/HasaLab.Protocol` | Hub contracts (§15): `ILabHubServer`/`ILabHubClient`, REST records, UDP discovery |
| `src/HasaLab.Hub` | HASA Hub: Kestrel + SignalR + JWT sign-in, registration with enrollment codes, approvals, account management, class-list import, live sessions (PIN, join, lock, broadcast, end, timer with pause/extend and time-up, live code and Run mirroring, per-student controls, violations), teacher services for HASA Console (sections, activities, problem catalog and validation, problem editor with draft → publish, gradebook, live monitor), **official judging** of submissions (hidden tests, fill-in answers checked against blank rules (BLK) and filled into the Hub's own template, saved results, verdict push, resume after restart), rubrics and the **AI evaluation queue** (after the session by default; deferred while no AI answers), **review and Return Work** (score overrides with the AI's rows kept for the audit, My Work API, clarifications), UDP discovery; the read-only `/update/` feed and the lab-wide update push |
| `src/HasaLab.Mentor` | HASA Mentor: one prompt + JSON schema for every provider (practice hints and rubric evaluation, validated before use); **free local AI (Ollama + Qwen2.5-Coder) by default**; optional paid Claude API |
| `content/` | Curriculum and 47 practice problems, 3 of them fill-in-the-blank, (OOP + C#, Java, Python, C, C++, PHP, JavaScript tracks) |
| `tests/HasaLab.Data.Tests` | Migration, seed data, import (and re-import), constraints, delete rules and views on a throwaway LocalDB database |
| `tests/HasaLab.Hub.Tests` | The real Hub on a test server: registration, sign-in, lockout, password reset, approvals, invites, joining sessions without hidden data, teacher controls, single active login, discovery, submissions judged with the real compilers (accepted, wrong answer without hidden data, compile error, class harness, refusals, standings, resume), the teacher services (sections, activities, validation, problem editing, publishing and locking, `.hasa` round trip and unsafe packages, gradebook and CSV, live monitor), fill-in submit/BLK/authoring, live monitoring (live code, runs, snapshots, violations, pause/extend, time-up collection, one-student lock/remove, seat layout); results analytics; AI settings, rubrics and the evaluation queue with a fake AI; review, return, My Work and clarifications; HASA Student's locked blank editor; and HASA Student's own `HubClient` against it; the update feed and push |
| `tests/HasaLab.Guard.Tests` | Unlock codes and the lab secret, process rules and the watchdog, the restore journal (with a fake registry and a throwaway HKCU key), the engine's fail-safes, and the real named pipe (engage, wrong and right unlock codes, refusing other programs); the update installer (signed install, foreign key, swapped package, rollback, zip-slip, non-http feeds, lockdown) |
| `tests/HasaLab.Judge.Tests` | AC / WA / TLE / RE / CE in all 7 languages, OLE, MLE, sleep watchdog, process-spawn block, env isolation, Unicode, scoring, queue, comparers, parser, blank templates and answer extraction; Mentor parsing/routing/Ollama client, the evaluation prompt and its validation; update manifest |

Next per the roadmap (§19): the lockdown trial on a spare lab PC (`docs/Lockdown-Trial.md`, now with the update push) and a code-signing certificate, then the Pilot (Phase 13).

## Releasing

- `tools\Build-Release.ps1 -Version 0.9.0 [-CertificateThumbprint <thumbprint>]` builds the two self-contained packages in `publish\` (see spec §18.4): `HASA-Student-Setup` for lab PCs (`setup.cmd /quiet LABSECRET=… HUBIP=…`) and `HASA-Console-Setup` for the teacher PC. Every setup script has `-DryRun`.
- Before a class uses it: run the lockdown trial on one spare lab PC (`docs/Lockdown-Trial.md`, with `tools\Test-HasaGuard.ps1`), then the pilot with one section (`docs/Pilot-Plan.md`).

## Developer setup

Requires Windows 10/11 x64 and the .NET 10 SDK (or newer; projects target `net10.0`).

```powershell
# 1. Fetch the portable compilers into .\toolchains (≈2 GB, git-ignored) and write toolchains.json
powershell -ExecutionPolicy Bypass -File tools\Get-Toolchains.ps1

# 2. Build and test
dotnet build HASALab.slnx
dotnet test --project tests\HasaLab.Judge.Tests

# 3. Try the judge from the command line
dotnet run --project src\HasaLab.Judge.Playground -- check
dotnet run --project src\HasaLab.Judge.Playground -- run path\to\Main.java --stdin input.txt

# 4. Run the student workspace
dotnet run --project src\HasaLab.Student

# 5. Run HASA Console (the teacher app). On first run it offers to create HasaLabDb on SQL Server Express,
#    imports the problem bank, creates the first teacher account, and then runs HASA Hub on port 5080.
dotnet run --project src\HasaLab.Teacher

# 6. Or create and inspect HasaLabDb from the command line (--db "<connection string>" or HASA_DB for another server)
dotnet run --project src\HasaLab.Judge.Playground -- db init
dotnet run --project src\HasaLab.Judge.Playground -- db status
```

To try HASA Console without touching SQL Server Express, firewall prompts or the LAN, point it at LocalDB and this PC only:

```powershell
$env:HASA_DB = 'Server=(localdb)\MSSQLLocalDB;Database=HasaLabTry;Trusted_Connection=True;TrustServerCertificate=True'
$env:HASA_HUB_URLS = 'http://127.0.0.1:5099'; $env:HASA_HUB_DISCOVERY = '0'
dotnet run --project src\HasaLab.Teacher
```

Then HASA Student connects with `"hubAddress": "127.0.0.1:5099"` in `hasa-student.json` next to `HasaStudent.exe`.

Run HASA Hub without a window (for scripted testing; HASA Console runs the same Hub inside its own process):

```powershell
dotnet run --project src\HasaLab.Judge.Playground -- hub teacher msreyes "Teach2026" --name "Ms. Reyes"
dotnet run --project src\HasaLab.Judge.Playground -- hub section msreyes BSIT-2A IT1908 2026-2027 1   # prints the enrollment code
dotnet run --project src\HasaLab.Judge.Playground -- hub classlist msreyes BSIT-2A classlist.csv   # Student No., Last Name, First Name, MI
dotnet run --project src\HasaLab.Judge.Playground -- hub --lab "Computer Lab 2"   # http://0.0.0.0:5080, discovery on UDP 5081
```

While it runs, type teacher commands into its console: `start BSIT-2A 101 213 --minutes 45` (prints the Session PIN),
`say …` / `warn …` / `urgent …`, `lock [message]`, `unlock`, `end [summary]`, `pending`, `approve <username>`, `help`.
Each judged submission is printed as it comes in (`[09:56:35] Reyes, Ana M. · Hello, HASA!: Accepted 10/10`).
Add `--local` to listen on this PC only, with no discovery and no firewall prompt. HASA Student finds the Hub by
broadcast; where broadcasts are blocked, set `"hubAddress": "teacher-pc"` in `hasa-student.json`.

Database and Hub tests use SQL Server LocalDB (installed with Visual Studio) and drop their database afterwards; set
`HASA_TEST_DB` to use another server. After changing an entity, add a migration:
`dotnet ef migrations add <Name> --project src\HasaLab.Data`.

Toolchains are found via the `HASA_TOOLCHAINS` environment variable, or a `toolchains\toolchains.json`
in the app folder or any parent folder (the installed layout is `HASA Lab\Student\..\toolchains`).

## Free AI (HASA Mentor)

HASA Mentor's default AI is **free forever** (spec §13.7.3): Ollama (MIT) running the open-source
Qwen2.5-Coder model (Apache 2.0) on your own PC. No account, key, subscription or internet after setup.

```powershell
# once, while online (≈4.7 GB; use -Model qwen2.5-coder:1.5b on a PC without a GPU)
powershell -ExecutionPolicy Bypass -File tools\Install-FreeAI.ps1
# lab: run it on the teacher/AI PC with -ShareOnLan, then put this next to HasaStudent.exe on student PCs:
#   hasa-student.json → { "mentor": { "localEndpoint": "http://AI-PC:11434" } }
```

The paid Claude API is optional: set `"mentor": { "mode": "Auto" }` (free first, cloud as backup) or `"Cloud"`,
and sign in with `ant auth login` or `ANTHROPIC_API_KEY`. Keys are never stored in HASA's settings files.

## Publishing an update

```powershell
.\tools\Publish-StudentUpdate.ps1 -Version 0.4.1 -Feed \\teacher-pc\HasaUpdates -Notes "What changed"
```

The script signs the manifest with a publisher key that it creates on first use in
`%APPDATA%\HasaLab\update-signing-key.json` (DPAPI-encrypted; **back it up, never put it in the feed**) and builds
the public key into the app. Student PCs find the feed through `"updateFeed"` in `hasa-student.json` (or the ⓘ
panel's Update source box), accept only manifests signed by a trusted key, verify the SHA-256, then install and
restart (spec §18.3). Copies installed before the key existed need `"updatePublicKeys": ["<key>"]` in `hasa-student.json`
(setup's `UPDATEKEY=` writes it). `tools\Build-Release.ps1` builds the same public key into release installs.

**Pushing it to the lab (spec §18.3.1):** publish into any folder on the teacher PC, choose that folder in HASA Console's
**Updates** page, and press *Push update to the lab*. HASA Hub serves the folder read-only at `http://{hub}:5080/update/`
and tells every connected student PC that is out of date and not in a session. On each PC, **HASA Guard** checks the
signature, version and SHA-256 itself, waits for HASA Student to close, replaces its files (never its own folder or
`hasa-student.json`; the old files come back if anything fails) and starts it again on the student's desktop. No
administrator is needed.
