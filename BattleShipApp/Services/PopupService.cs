using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BattleShipApp.Services
{
    // Small pop-up windows and where they appear; several open at once sit side by side.
    internal class PopupService
    {
        private readonly HashSet<int> _occupiedSlots = new();

        public void ShowTemporaryMessage(string message, int durationMs = 3000)
        {
            Window window = CreateWindow(minHeight: 150);
            window.Content = Frame(CreateText(message));
            Position(window);
            window.Show();

            Task.Delay(durationMs).ContinueWith(_ => Application.Current.Dispatcher.Invoke(window.Close));
        }

        public Task ShowMessageWithOkButtonAsync(string message)
        {
            var tcs = new TaskCompletionSource<bool>();
            Window window = CreateWindow(minHeight: 200);

            TextBlock text = CreateText(message);
            text.Margin = new Thickness(0, 0, 0, 20);

            var ok = new Button
            {
                Content = "הבנתי", // "Got it"
                Width = 100,
                Height = 30,
                FontSize = 16,
                Background = Brushes.White,
                Foreground = Brushes.DarkRed
            };
            ok.Click += (_, _) => window.Close();
            window.Closed += (_, _) => tcs.TrySetResult(true);

            var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            panel.Children.Add(text);
            panel.Children.Add(ok);
            window.Content = Frame(panel);

            Position(window);
            window.Show();
            return tcs.Task;
        }

        // Centres the window on screen once it knows its size, shifting right if another popup already holds the centre.
        public void Position(Window popup)
        {
            popup.WindowStartupLocation = WindowStartupLocation.Manual;
            popup.Left = -20000;
            popup.Top = -20000;

            int slot = 0;

            popup.Loaded += (_, _) =>
            {
                while (_occupiedSlots.Contains(slot)) slot++;
                _occupiedSlots.Add(slot);

                double left = (SystemParameters.PrimaryScreenWidth - popup.ActualWidth) / 2;
                popup.Left = left + slot * (popup.ActualWidth + 20);
                popup.Top = (SystemParameters.PrimaryScreenHeight - popup.ActualHeight) / 2;
            };

            popup.Closed += (_, _) => _occupiedSlots.Remove(slot);
        }

        private static Window CreateWindow(double minHeight) => new()
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            AllowsTransparency = true,
            Background = Brushes.DarkRed,
            Width = 400,
            SizeToContent = SizeToContent.Height,
            MinHeight = minHeight,
            Topmost = true,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ShowInTaskbar = false
        };

        private static TextBlock CreateText(string message) => new()
        {
            Text = message,
            Foreground = Brushes.White,
            FontSize = 20,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        private static Border Frame(UIElement child) => new()
        {
            BorderThickness = new Thickness(2),
            BorderBrush = Brushes.White,
            Padding = new Thickness(20),
            Child = child
        };
    }
}
