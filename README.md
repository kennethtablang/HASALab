# HASA Lab — Hands-on Assessment & Skills Arena

Offline, LAN-based programming practice and assessment for computer labs. The full design is in
[HASA-Lab-System-Specification.md](HASA-Lab-System-Specification.md).

## Status

Milestone 1 of the build order (§12.9): **the built-in compiler** and the first student workspace.

| Project | What's there |
|---|---|
| `src/HasaLab.Core` | Enums (`LanguageId`, `Verdict`, `CompareMode`, `DifficultyLevel`, …), run/judge models, `ILanguageRunner` |
| `src/HasaLab.Judge` | Runners for C, C++, C# (in-process Roslyn), Java, Python, PHP, JavaScript; Job Object sandbox (CPU, memory, single process, UI limits, kill-on-close); output comparers; `JudgeEngine` (compile once, run all cases, weighted score); `JudgeService` queue; blank/harness assembler; toolchain manifest + SHA-256 integrity check; health check |
| `src/HasaLab.Judge.Playground` | `hasa-judge` CLI for manual testing |
| `src/HasaLab.Student` | WPF workspace: language picker, AvalonEdit editor, ▶ Run against sample cases + custom input, test results, clickable compile errors, light/dark theme |
| `tests/HasaLab.Judge.Tests` | AC / WA / TLE / RE / CE in all 7 languages, OLE, MLE, sleep watchdog, process-spawn block, env isolation, Unicode, scoring, queue, comparers, parser |

Next per the roadmap (§19): Data (EF Core + SQL Server) → Hub (Kestrel + SignalR + accounts) → Teacher → Guard → Mentor.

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
```

Toolchains are found via the `HASA_TOOLCHAINS` environment variable, or a `toolchains\toolchains.json`
in the app folder or any parent folder (the installed layout is `HASA Lab\Student\..\toolchains`).
