namespace AgentView.Ingest.Tests;

/// <summary>Outcome of one child process run; Describe() is used as the assertion message so failures are diagnosable.</summary>
internal sealed record ProcessResult(int ExitCode, string Stdout, string Stderr, string? StdinError)
{
    /// <summary>True when the child took its stdin and exited with code 0.</summary>
    public bool Clean => ExitCode == 0 && StdinError is null;

    /// <summary>One line with exit code (decimal and hex), stdin error and captured output.</summary>
    public string Describe() =>
        "exit=" + ExitCode + " (0x" + ExitCode.ToString("X8", System.Globalization.CultureInfo.InvariantCulture) + ") stdinError=[" + StdinError +
        "] stdout=[" + Stdout + "] stderr=[" + Stderr + "]";
}
