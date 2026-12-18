using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BattleShipApp.Views
{
    public partial class FixShipWindow : Window
    {
        public int SelectedBlockID { get; private set; } = -1;
        private bool _isClosing = false;

        public FixShipWindow(string[][] board, List<int>[] myShips)
        {
            InitializeComponent();
            GenerateFixGrid(board, myShips);
            this.Closing += FixShipWindow_Closing;
        }

        private void FixShipWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_isClosing)
            {
                e.Cancel = true;
                _isClosing = true;
                PlayCloseAnimation(true);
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
            Storyboard.SetTarget(scaleXAnim, MainGrid);
            Storyboard.SetTargetProperty(scaleXAnim, new PropertyPath("RenderTransform.ScaleX"));
            storyboard.Children.Add(scaleXAnim);

            // Scale Y down
            var scaleYAnim = new DoubleAnimation(1, 0.8, TimeSpan.FromSeconds(0.25));
            scaleYAnim.EasingFunction = new BackEase { EasingMode = EasingMode.EaseIn, Amplitude = 0.5 };
            Storyboard.SetTarget(scaleYAnim, MainGrid);
            Storyboard.SetTargetProperty(scaleYAnim, new PropertyPath("RenderTransform.ScaleY"));
            storyboard.Children.Add(scaleYAnim);

            if (closeAfter)
            {
                storyboard.Completed += (s, e) =>
                {
                    this.Close();
                };
            }

            storyboard.Begin();
        }

        private void GenerateFixGrid(string[][] board, List<int>[] myShips)
        {
            for (int r = 0; r < board.Length; r++)
            {
                for (int c = 0; c < board[r].Length; c++)
                {
                    int id = c * 5 + r;
                    Button btn = new Button();

                    btn.Margin = new Thickness(1);
                    btn.BorderThickness = new Thickness(0);

                    // 1. Is the block DESTROYED?
                    if (board[r][c] == "destroyed")
                    {
                        if (IsShipAlive(id, board, myShips))
                        {
                            btn.Background = Brushes.Red;
                            btn.Cursor = System.Windows.Input.Cursors.Hand;
                            btn.ToolTip = "Click to Repair (Ship is still active)";

                            btn.Tag = id;
                            btn.Click += Btn_Click;
                        }
                        else
                        {
                            btn.Background = Brushes.DarkRed;
                            btn.IsEnabled = false;
                            btn.ToolTip = "Cannot Repair: Ship is completely Sunk";
                            btn.Opacity = 0.5;
                        }
                    }
                    else
                    {
                        btn.Background = Brushes.LightGray;
                        btn.IsEnabled = false;
                        btn.Opacity = 0.3;
                    }

                    FixGrid.Children.Add(btn);
                }
            }
        }

        // FIX IS HERE
        private bool IsShipAlive(int blockID_0Based, string[][] board, List<int>[] myShips)
        {
            foreach (var ship in myShips)
            {
                if (ship.Contains(blockID_0Based))
                {
                    // Check all blocks in this specific ship
                    foreach (int partID_0Based in ship)
                    {
                        int c = partID_0Based / 5;
                        int r = partID_0Based % 5;

                        // If any part is NOT destroyed, the ship is alive
                        if (board[r][c] != "destroyed")
                        {
                            return true;
                        }
                    }
                    return false; // All parts destroyed
                }
            }
            return false;
        }

        private async void Btn_Click(object sender, RoutedEventArgs e)
        {
            Button clickedBtn = (Button)sender;
            clickedBtn.IsEnabled = false;
            SelectedBlockID = (int)clickedBtn.Tag;
            
            if (!_isClosing)
            {
                _isClosing = true;
                PlayCloseAnimation(false);
                await Task.Delay(250);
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