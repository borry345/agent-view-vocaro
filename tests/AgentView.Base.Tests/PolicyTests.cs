using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace AgentView.Base.Tests;

/// <summary>
/// Static policy checks (TECH_SPEC 5c, TA15-1, TA2-7): project reference graph, approved packages and text checks over
/// src/**/*.cs after removing comments. Text checks cannot see through aliases; code review complements them.
/// </summary>
public sealed class PolicyTests
{
    private static readonly string Root = TestSupport.RepoRoot();

    // The full graph is kept even for projects that do not exist yet (I2-I5), so they are checked as soon as they appear.
    private static readonly ProjectRule[] Graph =
    {
        new("AgentView.Core", "net8.0", false, false, Array.Empty<string>(), Array.Empty<string>()),
        new("AgentView.Data", "net8.0", false, false, new[] { "AgentView.Core" }, new[] { "JsonSchema.Net" }),
        new("AgentView.Ingest", "net8.0", false, false, new[] { "AgentView.Core" }, Array.Empty<string>()),
        new("AgentView.Save", "net8.0", false, false, new[] { "AgentView.Core", "AgentView.Data" }, Array.Empty<string>()),
        new("AgentView.Installer", "net8.0", false, false, new[] { "AgentView.Core", "AgentView.Save" }, Array.Empty<string>()),
        new("AgentView.Hook", "net8.0", false, false, Array.Empty<string>(), Array.Empty<string>()),
        new("AgentView.App", "net8.0-windows", true, true,
            new[] { "AgentView.Core", "AgentView.Data", "AgentView.Ingest", "AgentView.Save", "AgentView.Installer" }, new[] { "ChibiRig.Wpf" }),
    };

    // TECH_SPEC 5b approved packages; null version = any version.
    private static readonly Dictionary<string, string?> ApprovedPackages = new(StringComparer.Ordinal)
    {
        ["JsonSchema.Net"] = "8.0.5",
        ["ChibiRig.Wpf"] = "0.2.0",
        ["xunit"] = null,
        ["xunit.runner.visualstudio"] = null,
        ["Microsoft.NET.Test.Sdk"] = null,
    };

    private const string ClockAllowFile = "src/AgentView.Core/Time/SystemClock.cs";
    private const string ClockAllowFolder = "src/AgentView.Hook/";

    private static readonly Regex NetworkPattern = new(
        @"\bSystem\s*\.\s*Net\b|\b(HttpClient|WebClient|TcpClient|TcpListener|UdpClient|Socket|ClientWebSocket|WebSocket|HttpWebRequest|WebRequest|Dns)\b",
        RegexOptions.CultureInvariant);

    private static readonly Regex SoundPattern = new(
        @"\bSystem\s*\.\s*Media\b|\b(SoundPlayer|SystemSounds|MediaPlayer|MediaElement)\b|\bNAudio\b",
        RegexOptions.CultureInvariant);

    private static readonly Regex OsNotificationPattern = new(
        @"\b(ShowBalloonTip|BalloonTipClicked|BalloonTipText|ToastNotification\w*|Balloon)\b|\bWindows\s*\.\s*UI\s*\.\s*Notifications\b",
        RegexOptions.CultureInvariant);

    private static readonly Regex ClockPattern = new(
        @"\bDateTime\s*\.\s*(Now|UtcNow|Today)\b|\bDateTimeOffset\s*\.\s*(Now|UtcNow)\b|\bStopwatch\b|\bEnvironment\s*\.\s*TickCount(64)?\b",
        RegexOptions.CultureInvariant);

    private static readonly Regex SecretLiteralPattern = new(@"\.credentials|\.env(?![A-Za-z0-9_])", RegexOptions.CultureInvariant);

    private static readonly Regex GameNamespacePattern = new(@"\bAgentView\s*\.\s*Core\s*\.\s*Game\b", RegexOptions.CultureInvariant);

    private static readonly Regex CharacterSimPattern = new(@"\bCharacterSim\b", RegexOptions.CultureInvariant);

    [Fact]
    public void Graph_ListsAllSevenSourceProjects()
    {
        Assert.Equal(7, Graph.Select(r => r.Name).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void SourceTree_IsActuallyScanned()
    {
        List<SourceFile> files = SourceFiles().ToList();
        Assert.Contains(files, f => f.Relative == ClockAllowFile);
        Assert.True(files.Count >= 20, "Expected the src tree to be scanned, found " + files.Count + " files.");
        Assert.NotEmpty(SourceProjects());
    }

    [Fact]
    public void SourceProjects_MatchReferenceGraph_TA15_1()
    {
        var violations = new List<string>();
        foreach (string csproj in SourceProjects())
        {
            string name = Path.GetFileNameWithoutExtension(csproj);
            ProjectRule? rule = Graph.FirstOrDefault(r => r.Name == name);
            if (rule is null)
            {
                violations.Add(name + ": project is not in the TECH_SPEC 5c reference graph");
                continue;
            }

            XDocument doc = XDocument.Load(csproj);
            string? tfm = Property(doc, "TargetFramework");
            if (tfm != rule.Tfm || Property(doc, "TargetFrameworks") is not null)
            {
                violations.Add(name + ": TargetFramework is '" + tfm + "', expected '" + rule.Tfm + "'");
            }

            if (IsTrue(Property(doc, "UseWPF")) != rule.UseWpf)
            {
                violations.Add(name + ": UseWPF must be " + rule.UseWpf);
            }

            if (IsTrue(Property(doc, "UseWindowsForms")) != rule.UseWindowsForms)
            {
                violations.Add(name + ": UseWindowsForms must be " + rule.UseWindowsForms);
            }

            string[] refs = Items(doc, "ProjectReference").Select(i => Path.GetFileNameWithoutExtension(i.Replace('\\', '/'))).ToArray();
            if (!SameSet(refs, rule.References))
            {
                violations.Add(name + ": ProjectReference {" + string.Join(", ", refs) + "} expected {" + string.Join(", ", rule.References) + "}");
            }

            string[] packages = Items(doc, "PackageReference").ToArray();
            if (!SameSet(packages, rule.Packages))
            {
                violations.Add(name + ": PackageReference {" + string.Join(", ", packages) + "} expected {" + string.Join(", ", rule.Packages) + "}");
            }

            if (doc.Descendants().Any(e => e.Name.LocalName == "PackageReference" && e.Attribute("Version") is not null))
            {
                violations.Add(name + ": PackageReference must not carry a Version (central package management)");
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void CentralPackages_AreOnlyTheApprovedOnes()
    {
        XDocument doc = XDocument.Load(Path.Combine(Root, "Directory.Packages.props"));
        var violations = new List<string>();
        foreach (XElement item in doc.Descendants().Where(e => e.Name.LocalName == "PackageVersion"))
        {
            string id = item.Attribute("Include")?.Value ?? string.Empty;
            string version = item.Attribute("Version")?.Value ?? string.Empty;
            if (!ApprovedPackages.TryGetValue(id, out string? pinned))
            {
                violations.Add(id + ": not approved in TECH_SPEC 5b");
            }
            else if (pinned is not null && version != pinned)
            {
                violations.Add(id + ": version " + version + ", pinned " + pinned);
            }
        }

        Assert.Empty(violations);
        Assert.True(IsTrue(Property(doc, "ManagePackageVersionsCentrally")));
    }

    [Fact]
    public void NoNetworkApis_TA15_1()
    {
        Assert.Empty(CodeViolations(NetworkPattern, _ => true));
    }

    [Fact]
    public void NoSoundApis_TA15_1()
    {
        // Effect and notification sounds (user decision 2026-12-11) are made in one file only.
        Assert.Empty(CodeViolations(SoundPattern, f => f.Relative != "src/AgentView.App/Sounds.cs"));
    }

    [Fact]
    public void NoOsNotificationApis_TA13_26()
    {
        Assert.Empty(CodeViolations(OsNotificationPattern, _ => true));
    }

    [Fact]
    public void NoDirectClockReads_OutsideSystemClockAndHook_R6()
    {
        Assert.Empty(CodeViolations(ClockPattern, f => f.Relative != ClockAllowFile && !f.Relative.StartsWith(ClockAllowFolder, StringComparison.Ordinal)));
    }

    [Fact]
    public void NoCredentialsOrEnvLiterals_TA15_1()
    {
        var violations = new List<string>();
        foreach (SourceFile file in SourceFiles())
        {
            foreach ((int line, string literal) in file.Lexed.Literals)
            {
                if (SecretLiteralPattern.IsMatch(literal))
                {
                    violations.Add(file.Relative + ":" + line + ": literal \"" + literal + "\"");
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void AssignFolder_DoesNotReferenceGameNamespace_TA2_7()
    {
        Assert.Empty(CodeViolations(GameNamespacePattern, f => f.Relative.StartsWith("src/AgentView.Core/Assign/", StringComparison.Ordinal)));
    }

    [Fact]
    public void Chatter_DoesNotReferenceCharacterSim_TA10_3()
    {
        Assert.Empty(CodeViolations(CharacterSimPattern, f => f.Relative == "src/AgentView.Core/Game/Chatter.cs"));
    }

    [Fact]
    public void Lexer_IgnoresCommentsAndSeparatesLiterals()
    {
        const string Source =
            "// DateTime.Now in a comment\n" +
            "/* System.Net.Http\n   block */ var a = \"DateTime.Now\";\n" +
            "var b = @\"C:\\x\"\"q\"\"\"; var c = '\"'; var d = $\"{x}.env\";\n" +
            "var e = \"\"\"\nraw .credentials\n\"\"\";\n" +
            "var t = DateTime.UtcNow;\n";
        Lexed lexed = Lex(Source);

        Assert.DoesNotContain("System.Net", lexed.Code, StringComparison.Ordinal);
        Assert.DoesNotContain("DateTime.Now", lexed.Code, StringComparison.Ordinal);
        Assert.Contains("DateTime.UtcNow", lexed.Code, StringComparison.Ordinal);
        Assert.Equal(7, lexed.Code.Split('\n').Select((text, index) => (text, index)).First(p => p.text.Contains("UtcNow", StringComparison.Ordinal)).index);
        Assert.Contains(lexed.Literals, l => l.Text == "DateTime.Now" && l.Line == 3);
        Assert.Contains(lexed.Literals, l => l.Text == "C:\\x\"q\"");
        Assert.Contains(lexed.Literals, l => l.Text.EndsWith(".env", StringComparison.Ordinal));
        Assert.Contains(lexed.Literals, l => l.Text.Contains(".credentials", StringComparison.Ordinal));
    }

    private static List<string> CodeViolations(Regex pattern, Func<SourceFile, bool> applies)
    {
        var violations = new List<string>();
        foreach (SourceFile file in SourceFiles().Where(applies))
        {
            string[] lines = file.Lexed.Code.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                Match match = pattern.Match(lines[i]);
                if (match.Success)
                {
                    violations.Add(file.Relative + ":" + (i + 1) + ": " + match.Value);
                }
            }
        }

        return violations;
    }

    private static IEnumerable<string> SourceProjects() =>
        Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(p => !IsBuildOutput(p))
            .OrderBy(p => p, StringComparer.Ordinal);

    private static IEnumerable<SourceFile> SourceFiles()
    {
        foreach (string path in Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.cs", SearchOption.AllDirectories)
                     .Where(p => !IsBuildOutput(p)).OrderBy(p => p, StringComparer.Ordinal))
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            yield return new SourceFile(relative, Lex(File.ReadAllText(path, Encoding.UTF8)));
        }
    }

    private static bool IsBuildOutput(string path)
    {
        string normalized = path.Replace('\\', '/');
        return normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase) || normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase);
    }

    private static string? Property(XDocument doc, string name) =>
        doc.Descendants().FirstOrDefault(e => e.Name.LocalName == name && e.Parent?.Name.LocalName == "PropertyGroup")?.Value.Trim();

    private static IEnumerable<string> Items(XDocument doc, string itemName) =>
        doc.Descendants().Where(e => e.Name.LocalName == itemName)
            .Select(e => e.Attribute("Include")?.Value ?? string.Empty);

    private static bool IsTrue(string? value) => string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    private static bool SameSet(IEnumerable<string> actual, IEnumerable<string> expected) =>
        actual.OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(expected.OrderBy(x => x, StringComparer.Ordinal), StringComparer.Ordinal);

    /// <summary>Removes comments and replaces string/char literals with "" while recording literal text; newlines are kept.</summary>
    private static Lexed Lex(string source)
    {
        string s = source.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var code = new StringBuilder(s.Length);
        var literals = new List<(int Line, string Text)>();
        int line = 1;
        int i = 0;
        while (i < s.Length)
        {
            char c = s[i];
            char next = i + 1 < s.Length ? s[i + 1] : '\0';
            if (c == '/' && next == '/')
            {
                while (i < s.Length && s[i] != '\n')
                {
                    i++;
                }
            }
            else if (c == '/' && next == '*')
            {
                i += 2;
                while (i < s.Length && !(s[i] == '*' && i + 1 < s.Length && s[i + 1] == '/'))
                {
                    if (s[i] == '\n')
                    {
                        code.Append('\n');
                        line++;
                    }

                    i++;
                }

                i += 2;
            }
            else if (c == '\'')
            {
                i++;
                while (i < s.Length && s[i] != '\'' && s[i] != '\n')
                {
                    i += s[i] == '\\' ? 2 : 1;
                }

                i++;
                code.Append("' '");
            }
            else if (c == '"' || ((c == '@' || c == '$') && LiteralStartsAt(s, i)))
            {
                int startLine = line;
                bool verbatim = false;
                while (s[i] == '@' || s[i] == '$')
                {
                    verbatim |= s[i] == '@';
                    i++;
                }

                int quotes = 0;
                while (i + quotes < s.Length && s[i + quotes] == '"')
                {
                    quotes++;
                }

                var text = new StringBuilder();
                if (quotes >= 3)
                {
                    // Raw string literal: ends at the same number of quotes.
                    string fence = new string('"', quotes);
                    i += quotes;
                    int end = s.IndexOf(fence, i, StringComparison.Ordinal);
                    end = end < 0 ? s.Length : end;
                    text.Append(s, i, end - i);
                    i = Math.Min(s.Length, end + quotes);
                }
                else
                {
                    i++;
                    while (i < s.Length)
                    {
                        if (verbatim && s[i] == '"' && i + 1 < s.Length && s[i + 1] == '"')
                        {
                            text.Append('"');
                            i += 2;
                        }
                        else if (!verbatim && s[i] == '\\' && i + 1 < s.Length)
                        {
                            text.Append(s[i + 1] == '"' ? "\"" : s.Substring(i, 2));
                            i += 2;
                        }
                        else if (s[i] == '"' || (!verbatim && s[i] == '\n'))
                        {
                            i++;
                            break;
                        }
                        else
                        {
                            text.Append(s[i]);
                            i++;
                        }
                    }
                }

                string literal = text.ToString();
                literals.Add((startLine, literal));
                code.Append("\"\"");
                foreach (char ch in literal)
                {
                    if (ch == '\n')
                    {
                        code.Append('\n');
                        line++;
                    }
                }
            }
            else
            {
                if (c == '\n')
                {
                    line++;
                }

                code.Append(c);
                i++;
            }
        }

        return new Lexed(code.ToString(), literals);
    }

    private static bool LiteralStartsAt(string s, int i)
    {
        int j = i;
        while (j < s.Length && (s[j] == '@' || s[j] == '$'))
        {
            j++;
        }

        return j > i && j < s.Length && s[j] == '"';
    }

    private sealed record ProjectRule(string Name, string Tfm, bool UseWpf, bool UseWindowsForms, string[] References, string[] Packages);

    private sealed record Lexed(string Code, List<(int Line, string Text)> Literals);

    private sealed record SourceFile(string Relative, Lexed Lexed);
}
