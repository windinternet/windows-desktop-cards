using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace DesktopCards;

internal sealed class DesktopIconVisibility : IDisposable
{
    private sealed record HiddenEntry(long Created, FileAttributes Added);

    // The System flag keeps the item out of the desktop view even when ordinary hidden files are shown.
    private const FileAttributes Concealed = FileAttributes.Hidden | FileAttributes.System;
    private const uint AttributesChanged = 0x00000800;
    private const uint NotifyPath = 0x0005;
    private readonly string desktop;
    private readonly string journal;
    private Dictionary<string, HiddenEntry> owned = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string>? previous;
    private bool journalHealthy = true;

    internal DesktopIconVisibility()
    {
        desktop = Path.TrimEndingDirectorySeparator(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        journal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AnyThing", "DesktopCards", "hidden-icons.json");
        try
        {
            if (File.Exists(journal))
            {
                var read = JsonSerializer.Deserialize<Dictionary<string, HiddenEntry>>(File.ReadAllText(journal));
                owned = new(read?.Where(pair => pair.Value is not null && pair.Value.Added != 0 &&
                    (pair.Value.Added & ~Concealed) == 0 && IsDesktopPath(pair.Key)) ??
                    Enumerable.Empty<KeyValuePair<string, HiddenEntry>>(), StringComparer.OrdinalIgnoreCase);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            journalHealthy = false;
            Trace.TraceWarning("Cannot read the desktop-card icon journal: {0}", error.Message);
        }
    }

    internal void Sync(IEnumerable<string> paths)
    {
        if (!journalHealthy)
        {
            return;
        }
        var wanted = new HashSet<string>(paths.Where(IsDesktopPath).Select(Path.GetFullPath),
            StringComparer.OrdinalIgnoreCase);
        if (previous?.SetEquals(wanted) == true)
        {
            return;
        }

        bool complete = true;
        var restored = new Dictionary<string, HiddenEntry>(owned, StringComparer.OrdinalIgnoreCase);
        foreach (var entry in owned.Where(pair => !wanted.Contains(pair.Key)))
        {
            if (TryUpdate(() => Restore(entry.Key, entry.Value)))
            {
                restored.Remove(entry.Key);
            }
            else
            {
                complete = false;
            }
        }
        if (restored.Count != owned.Count)
        {
            complete &= TryUpdate(() => Persist(restored));
        }
        foreach (string path in wanted)
        {
            complete &= TryUpdate(() => Hide(path));
        }
        // Retain failed entries in the journal so a later refresh can retry them.
        previous = complete ? wanted : null;
    }

    private static bool TryUpdate(Action change)
    {
        try
        {
            change();
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceWarning("Cannot update desktop-card icon visibility: {0}", error.Message);
            return false;
        }
    }

    private void Hide(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
        {
            return;
        }
        var attributes = File.GetAttributes(path);
        long created = File.GetCreationTimeUtc(path).Ticks;
        if (owned.TryGetValue(path, out var existing) && existing.Created == created)
        {
            if ((attributes & Concealed) != Concealed)
            {
                WriteAttributes(path, attributes | Concealed);
            }
            return;
        }

        FileAttributes added = Concealed & ~attributes;
        if (added != 0)
        {
            // Record ownership before hiding so a normal restart can recover after an abrupt exit.
            Persist(new Dictionary<string, HiddenEntry>(owned, StringComparer.OrdinalIgnoreCase)
            {
                [path] = new(created, added)
            });
            WriteAttributes(path, attributes | Concealed);
        }
    }

    private static void Restore(string path, HiddenEntry entry)
    {
        if ((!File.Exists(path) && !Directory.Exists(path)) || File.GetCreationTimeUtc(path).Ticks != entry.Created)
        {
            return;
        }
        var attributes = File.GetAttributes(path);
        if ((attributes & entry.Added) != 0)
        {
            WriteAttributes(path, attributes & ~entry.Added);
        }
    }

    private static void WriteAttributes(string path, FileAttributes attributes)
    {
        var flags = attributes & ~FileAttributes.Normal;
        File.SetAttributes(path, flags == 0 ? FileAttributes.Normal : flags);
        SHChangeNotify(AttributesChanged, NotifyPath, path, IntPtr.Zero);
    }

    private bool IsDesktopPath(string path)
    {
        if (string.IsNullOrEmpty(desktop) || string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            return false;
        }
        try
        {
            return string.Equals(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path))),
                desktop, StringComparison.OrdinalIgnoreCase);
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private void Persist(Dictionary<string, HiddenEntry> next)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(journal)!);
        string temporary = journal + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(next));
        File.Move(temporary, journal, overwrite: true);
        owned = next;
    }

    public void Dispose()
    {
        previous = null;
        Sync([]);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern void SHChangeNotify(uint eventId, uint flags, string path, IntPtr unused);
}
