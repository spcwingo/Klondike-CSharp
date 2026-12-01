namespace Klondike.Core;

public readonly record struct Point(double X, double Y);

public sealed class Layout
{
    public double CardWidth { get; private set; } = 79;
    public double CardHeight { get; private set; } = 123;
    public double HorizontalGap { get; private set; } = 10;
    public double VerticalGap { get; private set; } = 20;
    public double TableauStep { get; private set; } = 40;
    public double StartX { get; private set; } = 20;
    public double StartY { get; private set; } = 80;
    public void Update(double width, double height)
    {
        double scale = Math.Clamp(Math.Min(width / 653, height / 706), 0.7, 1.5);
        CardWidth = Math.Floor(79 * scale); CardHeight = Math.Floor(123 * scale);
        HorizontalGap = Math.Floor(10 * scale); VerticalGap = Math.Floor(20 * scale);
        TableauStep = Math.Max(20, Math.Floor(40 * scale));
        StartX = Math.Max(10, Math.Floor(20 * scale)); StartY = Math.Max(40, Math.Floor(80 * scale));
    }
    public double TableauY => StartY + CardHeight + VerticalGap;
    public Point Stock() => new(StartX, StartY);
    public Point Waste() => new(StartX + CardWidth + HorizontalGap, StartY);
    public Point Foundation(int index) => new(StartX + (3 + index) * (CardWidth + HorizontalGap), StartY);
    public Point Tableau(int column, int row) => new(StartX + column * (CardWidth + HorizontalGap), TableauY + row * TableauStep);
    public bool Contains(Point point, double x, double y) => x >= point.X && x < point.X + CardWidth && y >= point.Y && y < point.Y + CardHeight;
}

public sealed class FlyingCard
{
    public required Card Card { get; init; }
    public double X { get; set; }
    public double Y { get; set; }
    public double VelocityX { get; set; }
    public double VelocityY { get; set; }
}

public sealed class WinAnimation
{
    private readonly List<(Card card, double x, double y)> launches = [];
    private readonly List<FlyingCard> active = [];
    private readonly Random random = new();
    private int nextLaunch;
    private int countdown;
    private double width = 1, height = 1, cardWidth = 79, cardHeight = 123, gravity = 0.65;
    public bool Running { get; private set; }
    public int LaunchedCount => nextLaunch;
    public IReadOnlyList<FlyingCard> ActiveCards => active;

    public void Start(Game game, Layout layout, double width, double height)
    {
        launches.Clear(); active.Clear(); nextLaunch = 0; countdown = 0;
        for (int rank = 0; rank < 13; ++rank)
            for (int foundation = 0; foundation < 4; ++foundation)
                if (rank < game.Foundations[foundation].Count)
                {
                    var point = layout.Foundation(foundation);
                    launches.Add((game.Foundations[foundation][rank], point.X, point.Y));
                }
        Running = launches.Count > 0;
        Resize(width, height, layout);
    }

    public void Resize(double width, double height, Layout layout)
    {
        this.width = Math.Max(1, width); this.height = Math.Max(1, height);
        cardWidth = layout.CardWidth; cardHeight = layout.CardHeight;
        gravity = 0.65 * cardHeight / 123;
    }

    public bool Step()
    {
        if (!Running) return false;
        if (countdown == 0 && nextLaunch < launches.Count)
        {
            var launch = launches[nextLaunch++];
            double scale = cardHeight / 123;
            double speed = (5 + random.NextDouble() * 4) * scale;
            active.Add(new FlyingCard { Card = launch.card, X = launch.x, Y = launch.y,
                VelocityX = random.Next(2) == 0 ? speed : -speed,
                VelocityY = -(11 + random.NextDouble() * 5) * scale });
            countdown = 3;
        }
        else if (countdown > 0) --countdown;
        foreach (var card in active)
        {
            card.X += card.VelocityX; card.Y += card.VelocityY; card.VelocityY += gravity;
            double floor = height - cardHeight;
            if (card.Y >= floor && card.VelocityY > 0) { card.Y = floor; card.VelocityY *= -0.78; }
        }
        active.RemoveAll(card => card.X + cardWidth < 0 || card.X > width);
        if (nextLaunch == launches.Count && active.Count == 0) Running = false;
        return Running;
    }
}
