using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using AgentView.Core.Types;
using Xunit;

namespace AgentView.App.Tests;

/// <summary>Small window-free parts: room metrics, string fallback, auto start value, affection bar, consent path (TA16-4 review aid).</summary>
public sealed class AppLogicTests
{
    [Fact]
    public void ArtWidth_IsWallsPlusZonesPlusDoor()
    {
        Assert.Equal(16 + (40 * 4) + 32 + 16, BandMetrics.ArtWidth(4));
        Assert.Equal(72, BandMetrics.ArtHeight);
    }

    [Fact]
    public void UiText_MissingKeyShowsTheKey_FormatReplacesPlaceholders()
    {
        var text = new UiText(new StringTable(1, new Dictionary<string, string> { ["a"] = "{x} and {y}" }));

        Assert.Equal("missing.key", text.Get("missing.key"));
        Assert.Equal("missing.key", text.Format("missing.key", ("x", "1")));
        Assert.Equal("1 and {y}", text.Format("a", ("x", "1")));
    }

    [Fact]
    public void AutoStart_ValueIsTheQuotedProcessPath_AndMatchingIgnoresQuotesAndCase()
    {
        Assert.Equal("\"C:\\Apps\\agentview\\agentview.exe\"", AutoStart.CommandFor(@"C:\Apps\agentview\agentview.exe"));
        Assert.True(AutoStart.Matches("\"c:\\apps\\agentview\\AGENTVIEW.exe\"", @"C:\Apps\agentview\agentview.exe"));
        Assert.False(AutoStart.Matches(null, @"C:\a.exe"));
        Assert.False(AutoStart.Matches("\"C:\\other.exe\"", @"C:\a.exe"));
        Assert.Equal(@"Software\Microsoft\Windows\CurrentVersion\Run", AutoStart.RunKeyPath);
        Assert.Equal("agentview", AutoStart.ValueName);
    }

    [Fact]
    public void AffectionBar_RunsFromTheStageThresholdToTheNext()
    {
        AffectionConfig config = Fx.Defaults.Affection;
        CharacterView half = new("hatsune_miku", "Miku", "default", 50, MoodBand.Mid, 150, 2, false, 0);
        CharacterView max = half with { AffectionMax = true };

        Assert.Equal(0.25, AffectionGauge.Fraction(half, config), 6);
        Assert.Equal(1, AffectionGauge.Fraction(max, config));
    }

    [Fact]
    public void TA16_4_SettingsJsonIsWrittenOnlyFromTheConsentPath()
    {
        string app = Path.Combine(Fx.RepoRoot(), "src", "AgentView.App");
        var sources = Directory.EnumerateFiles(app, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                        && !p.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .ToDictionary(p => Path.GetFileName(p), File.ReadAllText);

        // HookInstaller.Install is called in exactly one place (App.InstallHooks) ...
        var installCalls = sources.Where(s => Regex.IsMatch(s.Value, @"\.Install\(")).Select(s => s.Key).ToList();
        Assert.Equal(new[] { "App.xaml.cs" }, installCalls);

        // ... and App.InstallHooks is only reached from button click handlers (onboarding, guide, settings).
        var callers = sources.Where(s => s.Key != "App.xaml.cs" && s.Value.Contains("InstallHooks()", StringComparison.Ordinal))
            .Select(s => s.Key).OrderBy(k => k, StringComparer.Ordinal).ToList();
        Assert.Equal(new[] { "InstallGuideWindow.xaml.cs", "OnboardingWindow.xaml.cs", "SettingsWindow.xaml.cs" }, callers);
        Assert.Contains("InstallButton.Click += (_, _) => OnInstall();", sources["OnboardingWindow.xaml.cs"], StringComparison.Ordinal);
        Assert.DoesNotContain("InstallHooks()", sources["App.xaml.cs"].Replace("internal (InstallResult Result, HookStatus Status) InstallHooks()", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }
}
