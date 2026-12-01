using Klondike.Core;
using Xunit;

namespace Klondike.Tests;

public sealed class GameTests
{
    [Fact]
    public void CardAssetNamesMatchBundledFiles()
    {
        Assert.Equal("ace_of_clubs.png", new Card(Suit.Clubs, Rank.Ace, true).AssetName());
        Assert.Equal("jack_of_clubs2.png", new Card(Suit.Clubs, Rank.Jack, true).AssetName());
        Assert.Equal("queen_of_hearts2.png", new Card(Suit.Hearts, Rank.Queen, true).AssetName());
        Assert.Equal("king_of_spades2.png", new Card(Suit.Spades, Rank.King, true).AssetName());
    }

    [Fact]
    public void InitialDealAndUndo()
    {
        var game = new Game();
        Assert.Equal(24, game.Stock.Count);
        for (int column = 0; column < 7; ++column)
        {
            Assert.Equal(column + 1, game.Tableaus[column].Count);
            Assert.True(game.Tableaus[column][^1].FaceUp);
            Assert.All(game.Tableaus[column].Take(column), card => Assert.False(card.FaceUp));
        }
        Assert.True(game.DrawFromStock());
        Assert.Equal(3, game.Waste.Count);
        Assert.True(game.Undo());
        Assert.Equal(24, game.Stock.Count);
        Assert.Empty(game.Waste);
    }

    [Fact]
    public void ExactStackMoveAndUndo()
    {
        var game = new Game(); game.ResetEmptyForTests();
        game.Tableaus[0].AddRange([
            new Card(Suit.Spades, Rank.King, false), new Card(Suit.Hearts, Rank.Queen, false),
            new Card(Suit.Clubs, Rank.Seven, true), new Card(Suit.Hearts, Rank.Six, true), new Card(Suit.Clubs, Rank.Five, true)]);
        game.Tableaus[1].AddRange([
            new Card(Suit.Diamonds, Rank.King, false), new Card(Suit.Hearts, Rank.Ten, true),
            new Card(Suit.Spades, Rank.Nine, true), new Card(Suit.Diamonds, Rank.Eight, true)]);
        Assert.True(game.MoveTableauTableau(0, 2, 1));
        Assert.Equal(2, game.Tableaus[0].Count);
        Assert.True(game.Tableaus[0][^1].FaceUp);
        Assert.Equal(7, game.Tableaus[1].Count);
        Assert.True(game.Undo());
        Assert.Equal(5, game.Tableaus[0].Count);
        Assert.Equal(4, game.Tableaus[1].Count);
    }

    [Fact]
    public void EmptyTableauRequiresKing()
    {
        var game = new Game(); game.ResetEmptyForTests();
        game.Tableaus[0].Add(new Card(Suit.Spades, Rank.Queen, true));
        Assert.False(game.MoveTableauTableau(0, 0, 1));
        game.Tableaus[0][0] = new Card(Suit.Spades, Rank.King, true);
        Assert.True(game.MoveTableauTableau(0, 0, 1));
    }

    [Fact]
    public void WinBonusAndUndo()
    {
        var game = new Game(); game.ResetEmptyForTests();
        foreach (Suit suit in Enum.GetValues<Suit>())
            foreach (Rank rank in Enum.GetValues<Rank>())
                if (suit != Suit.Clubs || rank != Rank.King)
                    game.Foundations[(int)suit].Add(new Card(suit, rank, true));
        game.Waste.Add(new Card(Suit.Clubs, Rank.King, true));
        Assert.True(game.MoveWasteFoundation(0));
        Assert.True(game.Won);
        Assert.Equal(1010, game.Score);
        Assert.True(game.Undo());
        Assert.False(game.Won);
    }

    [Fact]
    public void VictoryAnimationLaunchesAllCardsAndFinishes()
    {
        var game = new Game(); game.ResetEmptyForTests();
        foreach (Suit suit in Enum.GetValues<Suit>())
            foreach (Rank rank in Enum.GetValues<Rank>())
                game.Foundations[(int)suit].Add(new Card(suit, rank, true));
        var animation = new WinAnimation();
        animation.Start(game, new Layout(), 1000, 700);
        int frames = 0;
        while (animation.Running && frames < 5000) { animation.Step(); ++frames; }
        Assert.Equal(52, animation.LaunchedCount);
        Assert.False(animation.Running);
        Assert.True(frames < 5000);
    }
}
