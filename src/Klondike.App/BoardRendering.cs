using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Klondike.Core;
using SkiaSharp;
using CorePoint = Klondike.Core.Point;

namespace Klondike.App;

public enum HitType { None, Stock, Waste, Foundation, Tableau }
public readonly record struct Hit(HitType Type, int Pile, int Row);

public sealed class DragState
{
    public HitType SourceType { get; init; }
    public int Column { get; init; } = -1;
    public int Row { get; init; } = -1;
    public Point Origin { get; init; }
    public Point Press { get; set; }
    public Point Current { get; set; }
    public bool Active { get; set; }
}

public sealed class BoardRenderer : IDisposable
{
    private readonly Dictionary<string, SKImage> images = new();
    private readonly SKPaint paint = new() { IsAntialias = true };
    private readonly SKSamplingOptions sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);
    private SKSurface? surface;
    private WriteableBitmap? bitmap;
    private int width;
    private int height;

    public BoardRenderer()
    {
        foreach (Suit suit in Enum.GetValues<Suit>())
            foreach (Rank rank in Enum.GetValues<Rank>())
                Load(new Card(suit, rank, true).AssetName());
        Load("back.png");
    }

    private void Load(string name)
    {
        images[name] = SKImage.FromEncodedData(System.IO.Path.Combine(AppContext.BaseDirectory, "cards", name))
            ?? throw new InvalidOperationException($"Unable to load card image {name}");
    }

    public void Ensure(int newWidth, int newHeight)
    {
        newWidth = Math.Max(1, newWidth); newHeight = Math.Max(1, newHeight);
        if (surface is not null && width == newWidth && height == newHeight) return;
        surface?.Dispose(); bitmap?.Dispose();
        width = newWidth; height = newHeight;
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        surface = SKSurface.Create(info);
        bitmap = new WriteableBitmap(new Avalonia.PixelSize(width, height), new Avalonia.Vector(96, 96),
            Avalonia.Platform.PixelFormat.Bgra8888, AlphaFormat.Premul);
    }

    public void ClearTrail() => surface?.Canvas.Clear(SKColors.Transparent);

    public void Present(DrawingContext context)
    {
        if (surface is null || bitmap is null) return;
        using var frame = bitmap.Lock();
        surface.ReadPixels(new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul), frame.Address, frame.RowBytes, 0, 0);
        context.DrawImage(bitmap, new Avalonia.Rect(0, 0, width, height), new Avalonia.Rect(0, 0, width, height));
    }

    public void DrawActive(WinAnimation animation, Layout layout)
    {
        if (surface is null) return;
        foreach (var card in animation.ActiveCards)
            DrawCard(card.Card, card.X, card.Y, layout, true);
    }

    public void DrawBoard(Game game, Layout layout, DragState? drag)
    {
        if (surface is null) return;
        surface.Canvas.Clear(new SKColor(0, 85, 0));
        var stock = layout.Stock();
        if (game.Stock.Count > 0) DrawCard(game.Stock[^1], stock.X, stock.Y, layout, false);
        else DrawSlot(stock, layout);
        var waste = layout.Waste();
        if (game.Waste.Count == 0) DrawSlot(waste, layout);
        else if (!Suppressed(drag, HitType.Waste, 0, 0)) DrawCard(game.Waste[^1], waste.X, waste.Y, layout, true);
        for (int foundation = 0; foundation < 4; ++foundation)
        {
            var point = layout.Foundation(foundation);
            var pile = game.Foundations[foundation];
            if (pile.Count > 0) DrawCard(pile[^1], point.X, point.Y, layout, true);
            else DrawSlot(point, layout);
        }
        for (int column = 0; column < 7; ++column)
        {
            var pile = game.Tableaus[column];
            if (pile.Count == 0) { DrawSlot(layout.Tableau(column, 0), layout); continue; }
            for (int row = 0; row < pile.Count; ++row)
            {
                if (Suppressed(drag, HitType.Tableau, column, row)) continue;
                var point = layout.Tableau(column, row);
                DrawCard(pile[row], point.X, point.Y, layout, pile[row].FaceUp);
            }
        }
        if (drag is { Active: true })
        {
            double x = drag.Origin.X + drag.Current.X - drag.Press.X;
            double y = drag.Origin.Y + drag.Current.Y - drag.Press.Y;
            if (drag.SourceType == HitType.Waste) DrawCard(game.Waste[^1], x, y, layout, true);
            else
            {
                for (int row = drag.Row; row < game.Tableaus[drag.Column].Count; ++row)
                    DrawCard(game.Tableaus[drag.Column][row], x, y + (row - drag.Row) * layout.TableauStep, layout, true);
            }
        }
    }

    private static bool Suppressed(DragState? drag, HitType type, int column, int row)
    {
        if (drag is not { Active: true }) return false;
        if (type == HitType.Waste) return drag.SourceType == HitType.Waste;
        return drag.SourceType == HitType.Tableau && drag.Column == column && row >= drag.Row;
    }

    private void DrawCard(Card card, double x, double y, Layout layout, bool faceUp)
    {
        var image = images[faceUp ? card.AssetName() : "back.png"];
        if (surface is null) return;
        var canvas = surface.Canvas;
        canvas.Save();
        canvas.Translate((float)x, (float)y);
        canvas.Scale((float)(layout.CardWidth / image.Width), (float)(layout.CardHeight / image.Height));
        canvas.DrawImage(image, 0, 0, sampling, paint);
        canvas.Restore();
    }

    private void DrawSlot(CorePoint point, Layout layout)
    {
        using var slotPaint = new SKPaint { IsAntialias = true, Style = SKPaintStyle.Stroke,
            Color = new SKColor(128, 128, 128, 150), StrokeWidth = 2,
            PathEffect = SKPathEffect.CreateDash([7, 7], 0) };
        surface?.Canvas.DrawRect((float)point.X + 2, (float)point.Y + 2,
            (float)layout.CardWidth - 4, (float)layout.CardHeight - 4, slotPaint);
    }

    public void Dispose()
    {
        surface?.Dispose(); bitmap?.Dispose(); paint.Dispose();
        foreach (var image in images.Values) image.Dispose();
    }
}
