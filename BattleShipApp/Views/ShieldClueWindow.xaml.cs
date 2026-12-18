using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BattleShipApp.Views
{
    public partial class ShieldClueWindow : Window
    {
        private const string water = " ";
        private bool _isClosing = false;
        private readonly TaskCompletionSource<Point?> _selectionTcs = new TaskCompletionSource<Point?>();
        private Button[,]? _buttons;

        public Task<Point?> WaitForSelectionAsync() => _selectionTcs.Task;

        public Point SelectedCoordinate { get; private set; } = new Point(-1, -1);
        public ShieldClueWindow(string[][] gameBoard)
        {
            InitializeComponent();
            GenerateBoard(gameBoard);
            this.Closing += ShieldClueWindow_Closing;
        }

        private void ShieldClueWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isClosing)
            {
                e.Cancel = true;
                _isClosing = true;
                PlayCloseAnimation(true);
            }
            else
            {
                _selectionTcs.TrySetResult(SelectedCoordinate.X >= 0 ? SelectedCoordinate : null);
            }
        }

        private void PlayCloseAnimation(bool closeAfter = false)
        {
            var storyboard = new Storyboard();

            // Fade out
            var fadeAnim = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(0.25));
            Storyboard.SetTarget(fadeAnim, this);
            Storyboard.SetTargetProperty(fadeAnim, new PropertyPath("Opacity"));
            storyboard.Children.Add(fadeAnim);

            // Scale X down
            var scaleXAnim = new DoubleAnimation(1, 0.8, TimeSpan.FromSeconds(0.25));
            scaleXAnim.EasingFunction = new BackEase { EasingMode = EasingMode.EaseIn, Amplitude = 0.5 };
            Storyboard.SetTarget(scaleXAnim, MainBorder);
            Storyboard.SetTargetProperty(scaleXAnim, new PropertyPath("RenderTransform.ScaleX"));
            storyboard.Children.Add(scaleXAnim);

            // Scale Y down
            var scaleYAnim = new DoubleAnimation(1, 0.8, TimeSpan.FromSeconds(0.25));
            scaleYAnim.EasingFunction = new BackEase { EasingMode = EasingMode.EaseIn, Amplitude = 0.5 };
            Storyboard.SetTarget(scaleYAnim, MainBorder);
            Storyboard.SetTargetProperty(scaleYAnim, new PropertyPath("RenderTransform.ScaleY"));
            storyboard.Children.Add(scaleYAnim);

            if (closeAfter)
            {
                storyboard.Completed += (s, e) =>
                {
                    _selectionTcs.TrySetResult(SelectedCoordinate.X >= 0 ? SelectedCoordinate : null);
                    this.Close();
                };
            }

            storyboard.Begin();
        }

        public void UpdateCell(int r, int c, string status)
        {
            if (_buttons != null && r >= 0 && r < _buttons.GetLength(0) && c >= 0 && c < _buttons.GetLength(1))
            {
                Button? btn = _buttons[r, c];
                if (btn != null)
                {
                    if (status == "destroyed")
                    {
                        btn.Content = null;
                        btn.Background = Brushes.Red;
                        btn.IsEnabled = false;
                        btn.ToolTip = "Cannot shield destroyed part";
                        btn.Opacity = 0.7;
                    }
                }
            }
        }

        private void GenerateBoard(string[][] board)
        {
            ShieldGrid.Children.Clear();

            int rows = board.Length;
            int cols = rows > 0 && board[0] != null ? board[0].Length : 0;
            if (rows > 0 && cols > 0)
            {
                _buttons = new Button[rows, cols];
            }

            // Use board.Length to automatically adjust to the board size (usually 10)
            for (int r = 0; r < board.Length; r++)
            {
                for (int c = 0; c < board[r].Length; c++)
                {
                    Button btn = new Button();

                    // Style the button
                    btn.Margin = new Thickness(1);
                    btn.BorderThickness = new Thickness(0);
                    btn.Tag = new Point(r, c); // Store coordinate
                    btn.Click += GridCell_Click;

                    if (_buttons != null && r < rows && c < cols)
                    {
                        _buttons[r, c] = btn;
                    }

                    // Get value
                    string? cellValue = (board[r] != null && c < board[r].Length) ? board[r][c] : null;

                    // 1. Check if it is Water
                    if (cellValue == null || cellValue.Equals(water))
                    {
                        // Empty Water -> Disabled
                        btn.Background = new SolidColorBrush(Color.FromRgb(40, 40, 40));
                        btn.IsEnabled = false;
                        btn.Opacity = 0.5;
                    }
                    // 2. Check if it is DESTROYED (New Logic)
                    else if (cellValue == "destroyed")
                    {
                        // Destroyed Part -> Disabled (Red)
                        btn.Background = Brushes.Red;
                        btn.IsEnabled = false; // Cannot shield a destroyed part!
                        btn.ToolTip = "Cannot shield destroyed part";
                        btn.Opacity = 0.7;
                    }
                    // 3. It is a Healthy Ship
                    else
                    {
                        // Valid target for shield
                        btn.Content = "O"; // Optional: Show a symbol or the ship ID
                        btn.Foreground = Brushes.White;
                        btn.Background = Brushes.DodgerBlue; // Ship Color
                        btn.ToolTip = "Click to Shield this part";
                        btn.Cursor = System.Windows.Input.Cursors.Hand;
                    }

                    ShieldGrid.Children.Add(btn);
                }
            }
        }

        private async void GridCell_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is Point point)
            {
                btn.IsEnabled = false;
                SelectedCoordinate = point;
                
                if (!_isClosing)
                {
                    _isClosing = true;
                    PlayCloseAnimation(false);
                    await Task.Delay(250);
                    _selectionTcs.TrySetResult(point);
                    try
                    {
                        this.DialogResult = true;
                    }
                    catch (InvalidOperationException)
                    {
                        this.Close();
                    }
                }
            }
        }

    }
}