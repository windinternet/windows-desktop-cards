using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

using static DesktopCards.UiText;

namespace DesktopCards;

internal sealed class CardStore
{
    private static readonly string DefaultPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AnyThing", "DesktopCards", "cards.json");
    private readonly string path;

    private sealed record State(CardPlacement[] Layout, Dictionary<int, string[]> Items, LayoutOptions Options,
        CardAppearance? Appearance = null, string? Language = null);
    private sealed record PreviousPlacement(int Id, int Right, int Top, int Width, int Height);
    private sealed record PreviousState(PreviousPlacement[] Layout, Dictionary<int, string[]> Items);

    private State state = new(CardPlacement.DefaultLayout(), new(), new());

    internal CardStore(string? path = null)
    {
        this.path = path ?? DefaultPath;
        if (!File.Exists(this.path))
        {
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(this.path));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new JsonException(T("InvalidJson"));
            }

            if (document.RootElement.TryGetProperty(nameof(State.Layout), out _))
            {
                var loaded = document.RootElement.TryGetProperty(nameof(State.Options), out _)
                    ? document.RootElement.Deserialize<State>()
                    : MigrateLayout(document.RootElement.Deserialize<PreviousState>());
                if (loaded?.Layout is null || loaded.Items is null || loaded.Options is null ||
                    !Enum.IsDefined(loaded.Options.Mode) || !Enum.IsDefined(loaded.Options.Origin) ||
                    loaded.Options.GridStep is < LayoutOptions.MinimumGridStep or > LayoutOptions.MaximumGridStep ||
                    loaded.Layout.Any(card => card is null) ||
                    loaded.Layout.Select(card => card.Id).Distinct().Count() != loaded.Layout.Length)
                {
                    throw new JsonException(T("InvalidLayout"));
                }
                state = loaded with
                {
                    Appearance = loaded.Appearance?.Normalized(),
                    Layout = loaded.Layout.Select(card => card with
                    {
                        Appearance = card.Appearance?.Normalized(),
                        Title = card.Title is { Length: > CardAppearance.MaximumTitleLength } title
                            ? title[..CardAppearance.MaximumTitleLength] : card.Title
                    }).ToArray()
                };
            }
            else
            {
                // The original version stored only the three cards' item lists.
                state = state with { Items = document.RootElement.Deserialize<Dictionary<int, string[]>>() ?? new() };
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            LoadError = error.Message;
        }
    }

    internal string? LoadError { get; }
    internal IReadOnlyList<CardPlacement> Layout => state.Layout;
    internal LayoutOptions Options => state.Options;
    internal CardAppearance Appearance => state.Appearance ?? CardAppearance.Default;
    internal string? Language => state.Language;
    internal event Action? ItemsChanged;

    private static State? MigrateLayout(PreviousState? previous) =>
        previous?.Layout is null || previous.Items is null || previous.Layout.Any(card => card is null)
            ? null
            : new(previous.Layout.Select(card =>
                new CardPlacement(card.Id, card.Right, card.Top, card.Width, card.Height)).ToArray(),
                previous.Items, new());

    internal IReadOnlyList<string> Read(int card) =>
        state.Items.TryGetValue(card, out var items) && items is not null ? items : Array.Empty<string>();

    internal void Save(int card, string[] items)
    {
        if (!state.Layout.Any(entry => entry.Id == card))
        {
            throw new IOException(T("CardDeleted"));
        }
        Persist(state with { Items = new(state.Items) { [card] = items } });
        ItemsChanged?.Invoke();
    }

    internal void SaveLayout(IReadOnlyList<CardPlacement> layout, LayoutOptions options, CardAppearance appearance,
        string language)
    {
        var ids = layout.Select(card => card.Id).ToHashSet();
        var items = state.Items.Where(pair => ids.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value);
        Persist(new State(layout.ToArray(), items, options, appearance, language));
    }

    private void Persist(State next)
    {
        if (LoadError is not null)
        {
            throw new IOException(T("KeepingSettings", LoadError));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(next));
        File.Move(temporaryPath, path, overwrite: true);
        state = next;
    }
}
