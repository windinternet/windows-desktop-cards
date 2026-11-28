using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DesktopCards;

internal sealed class LayoutEditSession(CardStore store, Size workArea)
{
    private readonly List<CardPlacement> cards = store.Layout.ToList();
    private int nextId = store.Layout.Select(card => card.Id).DefaultIfEmpty(-1).Max() + 1;

    internal Size WorkArea { get; } = workArea;
    internal IReadOnlyList<CardPlacement> Cards => cards;
    internal LayoutOptions Options { get; private set; } = store.Options;
    internal CardAppearance Appearance { get; private set; } = store.Appearance;
    internal event Action? Changed;
    internal event Action<int>? SelectionRequested;

    internal void Select(int id) => SelectionRequested?.Invoke(id);

    internal void SetOptions(LayoutOptions options)
    {
        if (Options != options)
        {
            if (Options.Origin != options.Origin)
            {
                for (int index = 0; index < cards.Count; index++)
                {
                    var card = cards[index];
                    cards[index] = card.At(card.In(WorkArea, Options), WorkArea, options);
                }
            }
            Options = options;
            Changed?.Invoke();
        }
    }

    internal void SetBounds(int id, Rectangle bounds, bool resize) =>
        SetBounds(id, bounds, resize ? ResizeCorner.BottomRight : null);

    internal void Resize(int id, Rectangle initial, int dx, int dy, ResizeCorner corner) =>
        SetBounds(id, Rectangle.FromLTRB(
            initial.Left + (corner.FromLeft() ? dx : 0),
            initial.Top + (corner.FromTop() ? dy : 0),
            initial.Right + (corner.FromLeft() ? 0 : dx),
            initial.Bottom + (corner.FromTop() ? 0 : dy)), corner);

    private void SetBounds(int id, Rectangle bounds, ResizeCorner? corner)
    {
        int index = cards.FindIndex(card => card.Id == id);
        if (index < 0)
        {
            return;
        }
        var card = cards[index];
        var fitted = Fit(bounds, corner);
        var updated = card.At(fitted, WorkArea, Options);
        if (updated != card)
        {
            cards[index] = updated;
            Changed?.Invoke();
        }
    }

    private Rectangle Fit(Rectangle bounds, ResizeCorner? corner = null)
    {
        int Snap(int coordinate, int length, bool fromFarEdge)
        {
            if (Options.Mode != LayoutMode.Grid)
            {
                return coordinate;
            }
            int offset = fromFarEdge ? length - coordinate : coordinate;
            int aligned = (int)Math.Round((double)offset / Options.GridStep,
                MidpointRounding.AwayFromZero) * Options.GridStep;
            return fromFarEdge ? length - aligned : aligned;
        }

        int minWidth = Math.Min(CardPlacement.MinimumWidth, WorkArea.Width);
        int minHeight = Math.Min(CardPlacement.MinimumHeight, WorkArea.Height);
        if (corner is { } handle)
        {
            (int Start, int End) ResizeAxis(int start, int end, int available, int minimum,
                bool resizeStart, bool originAtEnd)
            {
                if (resizeStart)
                {
                    int fixedEnd = Math.Clamp(end, minimum, available);
                    return (Math.Clamp(Snap(start, available, originAtEnd), 0, fixedEnd - minimum), fixedEnd);
                }
                int fixedStart = Math.Clamp(start, 0, available - minimum);
                return (fixedStart, Math.Clamp(Snap(end, available, originAtEnd), fixedStart + minimum, available));
            }

            var x = ResizeAxis(bounds.Left, bounds.Right, WorkArea.Width, minWidth, handle.FromLeft(), Options.FromRight);
            var y = ResizeAxis(bounds.Top, bounds.Bottom, WorkArea.Height, minHeight, handle.FromTop(), Options.FromBottom);
            return Rectangle.FromLTRB(x.Start, y.Start, x.End, y.End);
        }

        int width = Math.Clamp(bounds.Width, minWidth, WorkArea.Width);
        int height = Math.Clamp(bounds.Height, minHeight, WorkArea.Height);
        int left = Options.FromRight ? Snap(bounds.X + width, WorkArea.Width, true) - width :
            Snap(bounds.X, WorkArea.Width, false);
        int top = Options.FromBottom ? Snap(bounds.Y + height, WorkArea.Height, true) - height :
            Snap(bounds.Y, WorkArea.Height, false);
        return new Rectangle(Math.Clamp(left, 0, WorkArea.Width - width),
            Math.Clamp(top, 0, WorkArea.Height - height), width, height);
    }

    internal int Add()
    {
        var card = new CardPlacement(nextId++, 20, 18, 252, 132);
        var target = card.In(WorkArea, Options);
        var occupied = cards.Select(entry => entry.In(WorkArea, Options)).ToArray();
        for (int y = 18; y + target.Height <= WorkArea.Height; y += target.Height + 12)
        {
            for (int x = 20; x + target.Width <= WorkArea.Width; x += target.Width + 12)
            {
                var candidate = Fit((card with { OffsetX = x, OffsetY = y }).In(WorkArea, Options));
                if (occupied.All(existing => !existing.IntersectsWith(candidate)))
                {
                    return Append(card.At(candidate, WorkArea, Options));
                }
            }
        }
        var fallback = card with { OffsetX = WorkArea.Width / 2, OffsetY = WorkArea.Height / 3 };
        return Append(card.At(Fit(fallback.In(WorkArea, Options)), WorkArea, Options));
    }

    private int Append(CardPlacement card)
    {
        cards.Add(card);
        Changed?.Invoke();
        return card.Id;
    }

    internal void Remove(int id)
    {
        if (cards.RemoveAll(card => card.Id == id) > 0)
        {
            Changed?.Invoke();
        }
    }

    internal void ToggleClosed(int id)
    {
        int index = cards.FindIndex(card => card.Id == id);
        if (index >= 0)
        {
            cards[index] = cards[index] with { Closed = !cards[index].Closed };
            Changed?.Invoke();
        }
    }

    internal void SetDefaultAppearance(CardAppearance appearance)
    {
        if (Appearance != appearance)
        {
            Appearance = appearance;
            Changed?.Invoke();
        }
    }

    internal void SetCardAppearance(int id, CardAppearance? appearance) =>
        UpdateCard(id, card => card with { Appearance = appearance });

    internal void SetCardTitle(int id, string title) =>
        UpdateCard(id, card => card with { Title = title.Length == 0 ? null : title });

    private void UpdateCard(int id, Func<CardPlacement, CardPlacement> update)
    {
        int index = cards.FindIndex(card => card.Id == id);
        if (index < 0)
        {
            return;
        }
        var changed = update(cards[index]);
        if (changed != cards[index])
        {
            cards[index] = changed;
            Changed?.Invoke();
        }
    }

    internal void Save(string language) => store.SaveLayout(cards, Options, Appearance, language);
}
