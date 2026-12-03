using HasaLab.Core.Enums;
using HasaLab.Judge.Toolchains;

namespace HasaLab.Judge.Runners;

/// <summary>Native languages: compile to <c>main.exe</c> in the sandbox folder, then run it directly.</summary>
public abstract class NativeRunner(ToolchainLocator toolchains, JudgeOptions options, LanguageId language)
    : ToolchainRunner(toolchains, options, language)
{
    protected override string DefaultRunArgs => "";
    protected override string? RunExecutable(string workDir) => Path.Combine(workDir, "main.exe");
    public override bool IsAvailable => File.Exists(CompileExecutable);

    // main.exe may load the MinGW runtime DLLs when not statically linked: keep the compiler's bin on PATH.
    protected override Dictionary<string, string> BuildEnvironment(string executable, string workDir)
    {
        var env = base.BuildEnvironment(executable, workDir);
        if (CompileExecutable is { } cc) env["PATH"] = Path.GetDirectoryName(cc)!;
        return env;
    }
}

public sealed class CRunner(ToolchainLocator toolchains, JudgeOptions options)
    : NativeRunner(toolchains, options, LanguageId.C)
{
    protected override string DefaultCompileArgs => "main.c -O2 -std=c17 -static -o main.exe -lm";
}

public sealed class CppRunner(ToolchainLocator toolchains, JudgeOptions options)
    : NativeRunner(toolchains, options, LanguageId.Cpp)
{
    protected override string DefaultCompileArgs => "main.cpp -O2 -std=c++17 -static -o main.exe";
}

public sealed class JavaRunner(ToolchainLocator toolchains, JudgeOptions options)
    : ToolchainRunner(toolchains, options, LanguageId.Java)
{
    protected override string DefaultCompileArgs => "-encoding UTF-8 Main.java";
    protected override string DefaultRunArgs =>
        "-Xmx256m -Xms16m -Xss64m -XX:+UseSerialGC -XX:TieredStopAtLevel=1 -XX:-UsePerfData " +
        "-Dstdout.encoding=UTF-8 -Dstderr.encoding=UTF-8 -cp . Main";
    protected override int RuntimeMemoryOverheadMb => 256;   // metaspace, code cache, thread stacks
    protected override string[] OutOfMemoryMarkers => ["java.lang.OutOfMemoryError"];
}

public sealed class PythonRunner(ToolchainLocator toolchains, JudgeOptions options)
    : ToolchainRunner(toolchains, options, LanguageId.Python)
{
    // -I isolated (ignores PYTHON* env vars and user site), -B no .pyc, -X utf8 for UTF-8 stdio on Windows
    protected override string DefaultCompileArgs => "-I -B -X utf8 -m py_compile main.py";
    protected override string DefaultRunArgs => "-I -B -X utf8 main.py";
    protected override string[] OutOfMemoryMarkers => ["MemoryError"];
}

public sealed class PhpRunner(ToolchainLocator toolchains, JudgeOptions options)
    : ToolchainRunner(toolchains, options, LanguageId.Php)
{
    // -n: no php.ini, so every PC behaves the same; errors go to stderr, not into the judged output
    protected override string DefaultCompileArgs => "-n -l main.php";
    protected override string DefaultRunArgs => "-n -d display_errors=stderr main.php";
    protected override string[] OutOfMemoryMarkers => ["Allowed memory size of"];
}

public sealed class JavaScriptRunner(ToolchainLocator toolchains, JudgeOptions options)
    : ToolchainRunner(toolchains, options, LanguageId.JavaScript)
{
    protected override string DefaultCompileArgs => "--check main.js";
    protected override string DefaultRunArgs => "main.js";
    protected override int RuntimeMemoryOverheadMb => 128;   // V8 heap reservations and code space
    protected override string[] OutOfMemoryMarkers => ["JavaScript heap out of memory"];
}
