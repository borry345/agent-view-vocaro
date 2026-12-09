using System;
using System.IO;

namespace AgentView.TestKit;

/// <summary>A unique temporary directory per test, deleted on Dispose (failures to delete are ignored).</summary>
public sealed class TempDirectory : IDisposable
{
    /// <summary>Creates %TEMP%/agentview-tests/&lt;guid&gt;.</summary>
    public TempDirectory()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "agentview-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path);
    }

    /// <summary>Absolute directory path.</summary>
    public string Path { get; }

    /// <summary>Combines parts under the directory.</summary>
    public string Combine(params string[] parts)
    {
        string result = Path;
        foreach (string part in parts)
        {
            result = System.IO.Path.Combine(result, part);
        }

        return result;
    }

    /// <summary>Deletes the directory tree.</summary>
    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
        catch (IOException)
        {
            // Leftovers in %TEMP% do not affect other tests (unique names).
        }
        catch (UnauthorizedAccessException)
        {
            // Same as above.
        }
    }
}
