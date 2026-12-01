using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Klondike.Core;
using CorePoint = Klondike.Core.Point;

namespace Klondike.App;

public sealed class BoardControl : Control, IDisposable
{
    private readonly BoardRenderer renderer = new();
    private readonly Layout layout = new();
    private readonly WinAnimation animation = new();
    private readonly DispatcherTimer animationTimer = new() { Interval = TimeSpan.FromMilliseconds(20) };
    private DragState? drag;
    private bool animating;
    private bool victory;
    public Game Game { get; } = new();
    public event Action? Victory;

    public BoardControl()
    {
        animationTimer.Tick += AnimationTick;
        DoubleTapped += OnDoubleTapped;
        Focusable = true;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        layout.Update(Bounds.Width, Bounds.Height);
        renderer.Ensure((int)Bounds.Width, (int)Bounds.Height);
        if (animating) animation.Resize(Bounds.Width, Bounds.Height, layout);
    }

    public override void Render(DrawingContext context)
    {
        layout.Update(Bounds.Width, Bounds.Height);
        renderer.Ensure((int)Bounds.Width, (int)Bounds.Height);
        if (!animating) renderer.DrawBoard(Game, layout, drag);
        renderer.Present(context);
    }

    private CorePoint Position(PointerEventArgs e) => e.GetPosition(this) is var p ? new CorePoint(p.X, p.Y) : new CorePoint();

    private Hit HitTest(double x, double y)
    {
        if (layout.Contains(layout.Stock(), x, y)) return new Hit(HitType.Stock, 0, 0);
        if (Game.Waste.Count > 0 && layout.Contains(layout.Waste(), x, y)) return new Hit(HitType.Waste, 0, Game.Waste.Count - 1);
        for (int foundation = 0; foundation < 4; ++foundation)
            if (layout.Contains(layout.Foundation(foundation), x, y))
                return new Hit(HitType.Foundation, foundation, Game.Foundations[foundation].Count - 1);
        for (int column = 0; column < 7; ++column)
        {
            var pile = Game.Tableaus[column];
            if (pile.Count == 0)
            {
                if (layout.Contains(layout.Tableau(column, 0), x, y)) return new Hit(HitType.Tableau, column, -1);
                continue;
            }
            for (int row = pile.Count - 1; row >= 0; --row)
                if (layout.Contains(layout.Tableau(column, row), x, y)) return new Hit(HitType.Tableau, column, row);
        }
        return new Hit(HitType.None, -1, -1);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var point = e.GetCurrentPoint(this);
        if (animating || !point.Properties.IsLeftButtonPressed) return;
        Focus(); e.Pointer.Capture(this); e.Handled = true;
        var position = Position(e);
        var hit = HitTest(position.X, position.Y);
        if (hit.Type == HitType.Stock) { Game.DrawFromStock(); AfterMove(); return; }
        drag = null;
        if (hit.Type == HitType.Waste) drag = new DragState { SourceType = HitType.Waste, Origin = layout.Waste(), Press = position, Current = position };
        else if (hit.Type == HitType.Tableau && Game.CanDrag(hit.Pile, hit.Row))
            drag = new DragState { SourceType = HitType.Tableau, Column = hit.Pile, Row = hit.Row,
                Origin = layout.Tableau(hit.Pile, hit.Row), Press = position, Current = position };
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (drag is null || animating) return;
        var current = Position(e); drag.Current = current;
        if (Math.Abs(current.X - drag.Press.X) + Math.Abs(current.Y - drag.Press.Y) >= 6) drag.Active = true;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (drag is null || animating) return;
        var point = Position(e);
        if (drag.Active)
        {
            var target = HitTest(point.X, point.Y);
            if (drag.SourceType == HitType.Waste)
            {
                if (target.Type == HitType.Foundation) Game.MoveWasteFoundation(target.Pile);
                else if (target.Type == HitType.Tableau) Game.MoveWasteTableau(target.Pile);
            }
            else
            {
                if (target.Type == HitType.Foundation && drag.Row == Game.Tableaus[drag.Column].Count - 1)
                    Game.MoveTableauFoundation(drag.Column, drag.Row, target.Pile);
                else if (target.Type == HitType.Tableau) Game.MoveTableauTableau(drag.Column, drag.Row, target.Pile);
            }
        }
        drag = null; e.Pointer.Capture(null); AfterMove();
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (animating) return;
        var point = e.GetPosition(this); var hit = HitTest(point.X, point.Y);
        if (hit.Type == HitType.Waste) Game.AutoWasteFoundation();
        else if (hit.Type == HitType.Tableau && hit.Row == Game.Tableaus[hit.Pile].Count - 1)
            Game.AutoTableauFoundation(hit.Pile, hit.Row);
        drag = null; AfterMove();
    }

    private void AfterMove()
    {
        if (Game.Won && !animating) StartAnimation();
        InvalidateVisual();
    }

    public void NewGame() { CancelAnimation(); Game.NewGame(); InvalidateVisual(); }
    public void Undo() { CancelAnimation(); Game.Undo(); InvalidateVisual(); }

    private void StartAnimation()
    {
        animating = true; victory = false; drag = null;
        renderer.Ensure((int)Bounds.Width, (int)Bounds.Height); renderer.ClearTrail();
        animation.Start(Game, layout, Bounds.Width, Bounds.Height);
        animationTimer.Start();
    }

    private void CancelAnimation()
    {
        animationTimer.Stop(); animating = false; victory = false; drag = null; renderer.ClearTrail();
    }

    private void AnimationTick(object? sender, EventArgs e)
    {
        if (!animating) return;
        animation.Step();
        renderer.DrawActive(animation, layout);
        if (!animation.Running && !victory)
        {
            victory = true; animationTimer.Stop(); Victory?.Invoke();
        }
        InvalidateVisual();
    }

    public void Dispose()
    {
        animationTimer.Stop(); renderer.Dispose();
    }
}
