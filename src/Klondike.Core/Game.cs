using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Klondike.Tests")]

namespace Klondike.Core;

public enum Suit { Clubs, Diamonds, Hearts, Spades }
public enum Rank { Ace = 1, Two, Three, Four, Five, Six, Seven, Eight, Nine, Ten, Jack, Queen, King }

public readonly record struct Card(Suit Suit, Rank Rank, bool FaceUp)
{
    public string AssetName() => $"{RankName(Rank)}_of_{SuitName(Suit)}{(Rank >= Rank.Jack ? "2" : "")}.png";
    private static string SuitName(Suit suit) => suit.ToString().ToLowerInvariant();
    private static string RankName(Rank rank) => rank switch {
        Rank.Ace => "ace", Rank.Jack => "jack", Rank.Queen => "queen", Rank.King => "king",
        _ => ((int)rank).ToString()
    };
}

public sealed class Game
{
    private sealed record Snapshot(
        List<Card> Stock, List<Card> Waste, List<Card>[] Foundations, List<Card>[] Tableaus,
        int Score, int Moves, DateTimeOffset StartTime, bool Won);

    public List<Card> Stock { get; private set; } = [];
    public List<Card> Waste { get; private set; } = [];
    public List<Card>[] Foundations { get; private set; } = Piles(4);
    public List<Card>[] Tableaus { get; private set; } = Piles(7);
    public int Score { get; private set; }
    public int Moves { get; private set; }
    public bool Won { get; private set; }
    public int DrawCount { get; private set; } = 3;
    public DateTimeOffset StartTime { get; private set; } = DateTimeOffset.UtcNow;
    private readonly List<Snapshot> undoStack = [];
    private readonly Random random = new();

    public Game() => NewGame();
    private static List<Card>[] Piles(int count) => Enumerable.Range(0, count).Select(_ => new List<Card>()).ToArray();
    private static List<Card> Clone(List<Card> source) => new(source);
    private static List<Card>[] Clone(List<Card>[] source) => source.Select(Clone).ToArray();

    public void NewGame()
    {
        Stock = []; Waste = []; Foundations = Piles(4); Tableaus = Piles(7);
        undoStack.Clear(); Score = 0; Moves = 0; Won = false; StartTime = DateTimeOffset.UtcNow;
        var deck = new List<Card>();
        foreach (Suit suit in Enum.GetValues<Suit>())
            foreach (Rank rank in Enum.GetValues<Rank>()) deck.Add(new Card(suit, rank, false));
        for (int i = deck.Count - 1; i > 0; --i)
        {
            int j = random.Next(i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }
        int index = 0;
        for (int column = 0; column < 7; ++column)
            for (int row = 0; row <= column; ++row)
            {
                Tableaus[column].Add(deck[index] with { FaceUp = row == column });
                ++index;
            }
        Stock = deck.Skip(index).ToList();
    }

    public bool CanUndo => undoStack.Count > 0;
    public long ElapsedSeconds() => (long)(DateTimeOffset.UtcNow - StartTime).TotalSeconds;
    public void SetDrawCount(int count) => DrawCount = Math.Clamp(count, 1, 3);

    private void Save()
    {
        undoStack.Add(new Snapshot(Clone(Stock), Clone(Waste), Clone(Foundations), Clone(Tableaus), Score, Moves, StartTime, Won));
        if (undoStack.Count > 1000) undoStack.RemoveAt(0);
    }

    public bool Undo()
    {
        if (undoStack.Count == 0) return false;
        var state = undoStack[^1];
        undoStack.RemoveAt(undoStack.Count - 1);
        Stock = state.Stock; Waste = state.Waste; Foundations = state.Foundations; Tableaus = state.Tableaus;
        Score = state.Score; Moves = state.Moves; StartTime = state.StartTime; Won = state.Won;
        return true;
    }

    public bool DrawFromStock()
    {
        if (Stock.Count == 0 && Waste.Count == 0) return false;
        Save();
        if (Stock.Count == 0)
        {
            while (Waste.Count > 0)
            {
                var card = Waste[^1]; Waste.RemoveAt(Waste.Count - 1); Stock.Add(card with { FaceUp = false });
            }
            return true;
        }
        for (int i = 0; i < Math.Min(DrawCount, Stock.Count); ++i)
        {
            var card = Stock[^1]; Stock.RemoveAt(Stock.Count - 1); Waste.Add(card with { FaceUp = true });
        }
        ++Moves;
        return true;
    }

    public bool CanPlaceFoundation(Card card, int foundation)
    {
        if (foundation < 0 || foundation >= 4) return false;
        var pile = Foundations[foundation];
        if (pile.Count == 0) return card.Rank == Rank.Ace;
        var top = pile[^1];
        return card.Suit == top.Suit && card.Rank == top.Rank + 1;
    }

    public bool CanPlaceTableau(Card card, int destination)
    {
        if (destination < 0 || destination >= 7) return false;
        var pile = Tableaus[destination];
        if (pile.Count == 0) return card.Rank == Rank.King;
        var top = pile[^1];
        bool red = card.Suit is Suit.Diamonds or Suit.Hearts;
        bool topRed = top.Suit is Suit.Diamonds or Suit.Hearts;
        return card.Rank + 1 == top.Rank && red != topRed;
    }

    public bool CanDrag(int column, int row) => column >= 0 && column < 7 && row >= 0 && row < Tableaus[column].Count
        && Tableaus[column].Skip(row).All(card => card.FaceUp);

    private void FlipTop(int column)
    {
        var pile = Tableaus[column];
        if (pile.Count > 0 && !pile[^1].FaceUp)
        {
            pile[^1] = pile[^1] with { FaceUp = true };
            Score += 5;
        }
    }

    public bool MoveWasteFoundation(int foundation)
    {
        if (Waste.Count == 0 || !CanPlaceFoundation(Waste[^1], foundation)) return false;
        Save(); Foundations[foundation].Add(Waste[^1]); Waste.RemoveAt(Waste.Count - 1);
        Score += 10; ++Moves; CheckWin(); return true;
    }

    public bool MoveTableauFoundation(int column, int row, int foundation)
    {
        if (column < 0 || column >= 7) return false;
        var source = Tableaus[column];
        if (row != source.Count - 1 || !source[row].FaceUp || !CanPlaceFoundation(source[row], foundation)) return false;
        Save(); Foundations[foundation].Add(source[^1]); source.RemoveAt(source.Count - 1);
        FlipTop(column); Score += 10; ++Moves; CheckWin(); return true;
    }

    public bool AutoWasteFoundation()
    {
        for (int i = 0; i < 4; ++i) if (MoveWasteFoundation(i)) return true;
        return false;
    }

    public bool AutoTableauFoundation(int column, int row)
    {
        for (int i = 0; i < 4; ++i) if (MoveTableauFoundation(column, row, i)) return true;
        return false;
    }

    public bool MoveWasteTableau(int destination)
    {
        if (Waste.Count == 0 || !CanPlaceTableau(Waste[^1], destination)) return false;
        Save(); Tableaus[destination].Add(Waste[^1]); Waste.RemoveAt(Waste.Count - 1); ++Moves; return true;
    }

    public bool MoveTableauTableau(int source, int row, int destination)
    {
        if (source == destination || !CanDrag(source, row) || !CanPlaceTableau(Tableaus[source][row], destination)) return false;
        Save();
        var moving = Tableaus[source].Skip(row).ToList();
        Tableaus[source].RemoveRange(row, Tableaus[source].Count - row);
        Tableaus[destination].AddRange(moving);
        FlipTop(source); ++Moves; return true;
    }

    private void CheckWin()
    {
        if (Foundations.Sum(pile => pile.Count) == 52 && !Won) { Won = true; Score += 1000; }
    }

    internal void ResetEmptyForTests()
    {
        Stock = []; Waste = []; Foundations = Piles(4); Tableaus = Piles(7);
        undoStack.Clear(); Score = 0; Moves = 0; Won = false;
    }
}
