using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Klondike.App;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer statusTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };

    public MainWindow()
    {
        InitializeComponent();
        Icon = new WindowIcon(new Bitmap(System.IO.Path.Combine(AppContext.BaseDirectory, "cards", "black_joker.png")));
        Board.Victory += ShowVictory;
        statusTimer.Tick += (_, _) => UpdateStatus();
        statusTimer.Start();
        UpdateStatus();
        KeyDown += OnKeyDown;
    }

    private void UpdateStatus()
    {
        long seconds = Board.Game.ElapsedSeconds();
        Status.Text = $"Score: {Board.Game.Score}   Moves: {Board.Game.Moves}   Time: {seconds / 60:00}:{seconds % 60:00}   Draw: {Board.Game.DrawCount}";
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F2) { Board.NewGame(); e.Handled = true; }
        else if (e.Key == Key.Z && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { Board.Undo(); e.Handled = true; }
        else if (e.Key == Key.Q && e.KeyModifiers.HasFlag(KeyModifiers.Control)) { Close(); e.Handled = true; }
    }

    private void NewGameClick(object? sender, RoutedEventArgs e) => Board.NewGame();
    private void UndoClick(object? sender, RoutedEventArgs e) => Board.Undo();
    private void ExitClick(object? sender, RoutedEventArgs e) => Close();

    private void DrawOneClick(object? sender, RoutedEventArgs e)
    {
        Board.Game.SetDrawCount(1); DrawOne.IsChecked = true; DrawThree.IsChecked = false;
    }

    private void DrawThreeClick(object? sender, RoutedEventArgs e)
    {
        Board.Game.SetDrawCount(3); DrawOne.IsChecked = false; DrawThree.IsChecked = true;
    }

    private void AboutClick(object? sender, RoutedEventArgs e)
    {
        var dialog = new Window {
            Title = "About Klondike-CSharp", Width = 460, Height = 230, CanResize = false,
            Content = new TextBlock { Margin = new Avalonia.Thickness(20), TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                Text = "Klondike-CSharp\nC# Avalonia Klondike Solitaire\n\nCard artwork: Karnival Dose Redux (CC0)\nApplication license: GPL-2.0-only" }
        };
        dialog.ShowDialog(this);
    }

    private void ShowVictory()
    {
        var dialog = new Window {
            Title = "Victory!", Width = 360, Height = 190, CanResize = false,
            Content = new TextBlock { Margin = new Avalonia.Thickness(20), TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                Text = $"You won!\n\nScore: {Board.Game.Score}\nMoves: {Board.Game.Moves}" }
        };
        dialog.ShowDialog(this);
    }
}
