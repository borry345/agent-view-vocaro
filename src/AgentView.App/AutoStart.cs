using System;
using AgentView.Core.Logging;
using Microsoft.Win32;

namespace AgentView.App;

/// <summary>
/// F18 auto start: HKCU\Software\Microsoft\Windows\CurrentVersion\Run value "agentview" = "&lt;Environment.ProcessPath&gt;"
/// (quoted). The settings checkbox shows the real registry value read at startup. Setting the environment variable
/// AGENTVIEW_DISABLE_AUTOSTART=1 turns every registry access into a no-op (development runs with a fake home).
/// </summary>
internal static class AutoStart
{
    /// <summary>Run key under HKCU.</summary>
    public const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>Registry value name.</summary>
    public const string ValueName = "agentview";

    /// <summary>Environment variable that disables registry access.</summary>
    public const string DisableVariable = "AGENTVIEW_DISABLE_AUTOSTART";

    private const string LogCategory = "Ui";

    /// <summary>True when registry access is disabled through DisableVariable.</summary>
    public static bool Disabled => Environment.GetEnvironmentVariable(DisableVariable) == "1";

    /// <summary>Registry value for exePath: the path in double quotes.</summary>
    public static string CommandFor(string exePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(exePath);
        return "\"" + exePath.Trim('"') + "\"";
    }

    /// <summary>True when value (as stored) starts this exe (quotes and case ignored).</summary>
    public static bool Matches(string? value, string exePath)
    {
        if (string.IsNullOrWhiteSpace(value) || string.IsNullOrEmpty(exePath))
        {
            return false;
        }

        return string.Equals(value.Trim().Trim('"'), exePath.Trim('"'), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Reads the Run value and reports whether it points to this exe. False when disabled or unreadable.</summary>
    public static bool IsEnabled()
    {
        string? exe = Environment.ProcessPath;
        if (Disabled || exe is null)
        {
            return false;
        }

        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            return Matches(key?.GetValue(ValueName) as string, exe);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            AppLog.Write(LogLevel.Warn, LogCategory, "Auto start value could not be read: " + ex.Message);
            return false;
        }
    }

    /// <summary>Writes or deletes the Run value. Returns true on success (always false when disabled).</summary>
    public static bool SetEnabled(bool enabled)
    {
        string? exe = Environment.ProcessPath;
        if (Disabled || exe is null)
        {
            AppLog.Write(LogLevel.Info, LogCategory, "Auto start change skipped (disabled or no process path).");
            return false;
        }

        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true);
            if (enabled)
            {
                key.SetValue(ValueName, CommandFor(exe), RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            }

            AppLog.Write(LogLevel.Info, LogCategory, enabled ? "Auto start enabled." : "Auto start disabled.");
            return true;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            AppLog.Write(LogLevel.Warn, LogCategory, "Auto start value could not be written: " + ex.Message);
            return false;
        }
    }
}
