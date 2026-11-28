using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DesktopCards;

internal static class LoginStartup
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Entry = "DesktopCards";
    private static string Command => $"\"{Application.ExecutablePath}\"";

    internal static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return Matches(key?.GetValue(Entry));
    }

    internal static void Save(bool enabled, Action saveSettings)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        var previous = key.GetValue(Entry, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (Matches(previous) == enabled)
        {
            saveSettings();
            return;
        }

        var kind = previous is null ? RegistryValueKind.None : key.GetValueKind(Entry);
        if (enabled)
        {
            string command = Command;
            if (command.Length > 260)
            {
                throw new IOException(UiText.T("StartupPathTooLong"));
            }
            key.SetValue(Entry, command, RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(Entry, throwOnMissingValue: false);
        }

        try
        {
            saveSettings();
        }
        catch
        {
            if (previous is null)
            {
                key.DeleteValue(Entry, throwOnMissingValue: false);
            }
            else
            {
                key.SetValue(Entry, previous, kind);
            }
            throw;
        }
    }

    private static bool Matches(object? value) =>
        value is string command && string.Equals(command, Command, StringComparison.OrdinalIgnoreCase);
}
