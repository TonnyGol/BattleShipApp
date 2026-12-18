using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using BattleShipApp.Animation;
using BattleShipApp.Config;
using BattleShipApp.Game;
using BattleShipApp.Messaging;
using BattleShipApp.Services;

namespace BattleShipApp
{
    // The game screen. It only shows things (IGameView) and forwards user/media events;
    // the rules live in Game/, the messages in Messaging/. The constructor wires everything together.
    public partial class MainWindow : Window, IGameView
    {
        private readonly AppConfig _config = ConfigLoader.Load();
        private readonly MqttService _mqtt = new();
        private readonly LanguageService _language = new();
        private readonly SpriteAnimator _explosionAnim = new("pack://application:,,,/resources/explosionAnimation/explosion_", 48, 50);
        private readonly SpriteAnimator _missAnim = new("pack://application:,,,/resources/missAnimation/miss_", 14, 100);
        private readonly List<Window> _windowsHiddenByCaptain = new();

        private readonly PlacementController _placement;
        private readonly ClueController _clues;
        private readonly MessageDispatcher _dispatcher;

        public MainWindow()
        {
            InitializeComponent();

            var state = new GameState();
            var popups = new PopupService();
            var clock = new GameClock(state, this, TimeSpan.FromMinutes(_config.GameDurationMinutes));
            ShowScore(state.Score, 0);

            _clues = new ClueController(state, _config, _mqtt, this, popups);
            _placement = new PlacementController(state, _config, _mqtt, this);
            var combat = new CombatController(state, _config, _mqtt, this, _clues);
            var endGame = new EndGameController(state, _config, _mqtt, this, clock);
            _dispatcher = new MessageDispatcher(_config, state, this, _language, clock, _placement, combat, _clues, endGame);

            // MQTT arrives on a background thread; the game runs on the UI thread.
            _mqtt.MessageReceived += (message, topic) => Dispatcher.Invoke(() => _dispatcher.Handle(message, topic));
            _ = new BrokerSession(_mqtt, _config).StartAsync();
        }

        // USER & MEDIA EVENTS
        // ------------------------

        private async void PlacementVideoPlayer_MediaEnded(object sender, RoutedEventArgs e) => await _placement.OnVideoEndedAsync();

        private async void FixMark_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => await _clues.OnFixMarkClickedAsync();

        private void InstructionVideo_MediaEnded(object sender, RoutedEventArgs e)
        {
            InstructionVideo.Visibility = Visibility.Collapsed;
            InstructionVideo.Close();
            StandbyImage.Visibility = Visibility.Collapsed;
            beforePlacementImage.Visibility = Visibility.Visible;
        }

        private void InstructionVideoFailed(object sender, ExceptionRoutedEventArgs e) =>
            Console.WriteLine($"InstructionVideo Failed: {e.ErrorException.Message}");

        private void CaptainVideoElement_MediaEnded(object sender, RoutedEventArgs e)
        {
            CaptainVideoElement.Stop();
            CaptainVideoElement.Visibility = Visibility.Collapsed;

            foreach (Window window in _windowsHiddenByCaptain)
            {
                window.Visibility = Visibility.Visible;
                window.Activate();
                window.Focus();
            }
            _windowsHiddenByCaptain.Clear();
        }

        // Test keys: send the console's commands to ourselves.
        private async void Window_KeyDown(object sender, KeyEventArgs e)
        {
            string? command = e.Key switch
            {
                Key.S => "run",
                Key.R => "ACTION,reset@",
                Key.Space => "skip",
                Key.A => "placement_ships",
                _ => null
            };

            if (command != null)
                await _mqtt.PublishAsync(_config.MqttTopics["PlayFlow"], command);
            else if (e.Key == Key.Escape)
                Close();
        }

        // IGameView: INTRO & PLACEMENT
        // ------------------------

        public async Task ShowStandbyAsync()
        {
            await UiAnimations.FadeAsync(InitialScreen, Visibility.Visible);
            await UiAnimations.FadeAsync(StandbyImage, Visibility.Visible);
        }

        public async Task PlayIntroAsync()
        {
            await UiAnimations.FadeAsync(InstructionVideo, Visibility.Visible);
            InstructionVideo.Play();
        }

        public async Task SkipIntroAsync()
        {
            await UiAnimations.FadeAsync(InstructionVideo, Visibility.Collapsed);
            InstructionVideo.Close();
            await UiAnimations.FadeAsync(StandbyImage, Visibility.Collapsed);
            await UiAnimations.FadeAsync(beforePlacementImage, Visibility.Visible);
        }

        public Task HidePlacementPromptAsync() => UiAnimations.FadeAsync(beforePlacementImage, Visibility.Collapsed);

        public void PlayPlacementVideo(string file)
        {
            try
            {
                PlacementVideoPlayer.Source = new Uri(Path.Combine(AppContext.BaseDirectory, _language.MediaPath(file)));
                PlacementVideoPlayer.Visibility = Visibility.Visible;
                PlacementVideoPlayer.Position = TimeSpan.Zero;
                PlacementVideoPlayer.Play();
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error playing video: " + ex.Message);
            }
        }

        public void HidePlacementVideo()
        {
            PlacementVideoPlayer.Stop();
            PlacementVideoPlayer.Visibility = Visibility.Collapsed;
        }

        public void SetNotEnoughShipsVisible(bool visible) =>
            notEnoughShipsImage.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

        public void ShowBoardLocked() => afterPlacementImage.Visibility = Visibility.Visible;

        public async Task RevealGameAsync(bool hidePlacementPrompt)
        {
            if (hidePlacementPrompt)
                await UiAnimations.FadeAsync(beforePlacementImage, Visibility.Collapsed);
            await UiAnimations.FadeAsync(afterPlacementImage, Visibility.Collapsed);
            await UiAnimations.FadeAsync(InitialScreen, Visibility.Collapsed);
        }

        public bool IsGameScreenActive => InitialScreen.Visibility == Visibility.Collapsed;

        public void PlayCaptainVideo()
        {
            // Hide open dialogs so they don't cover the video; they come back when it ends.
            foreach (Window window in Application.Current.Windows)
            {
                if (window != this && window.Visibility == Visibility.Visible)
                {
                    window.Visibility = Visibility.Collapsed;
                    _windowsHiddenByCaptain.Add(window);
                }
            }

            CaptainVideoElement.Visibility = Visibility.Visible;
            CaptainVideoElement.Position = TimeSpan.Zero;
            CaptainVideoElement.Play();
        }

        // IGameView: SCORE & CLOCK
        // ------------------------

        public void ShowScore(int score, int delta)
        {
            ScoreText.Text = score.ToString();
            if (delta == 0) return;

            UiAnimations.Pop(ScoreScale, 1.5, 0.3, new BounceEase { Bounces = 1, Bounciness = 2 });

            // Flash green for points won, red for points lost, then settle to white.
            var brush = new SolidColorBrush(Colors.White);
            ScoreText.Foreground = brush;
            brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation
            {
                From = delta >= 0 ? Colors.LimeGreen : Colors.Red,
                To = Colors.White,
                Duration = TimeSpan.FromSeconds(0.5)
            });
        }

        public void ShowTime(TimeSpan time, bool pulse = false)
        {
            TimerText.Text = $"{(int)time.TotalMinutes:D2}:{time.Seconds:D2}";

            if (time.TotalSeconds > 30)
            {
                TimerText.Foreground = Brushes.White;
            }
            else if (pulse && time.TotalSeconds > 0)
            {
                TimerText.Foreground = Brushes.Red;
                UiAnimations.Pop(TimerScale, 1.2, 0.5, new SineEase { EasingMode = EasingMode.EaseOut });
            }
        }

        // IGameView: ENEMY BOARD
        // ------------------------

        public void PaintBlock(int block, Brush brush)
        {
            if (FindName($"B_{block + 1}") is Border cell)
                cell.Background = brush;
        }

        public void PaintBlockImage(int block, string file) =>
            PaintBlock(block, new ImageBrush(new BitmapImage(new Uri(_language.PackUri(file)))));

        public void PlayHit(int block, bool explosion, Action? onComplete)
        {
            if (FindName($"B_{block + 1}") is Border cell)
                (explosion ? _explosionAnim : _missAnim).Play(cell, onComplete);
        }

        // IGameView: FIX CLUE
        // ------------------------

        public bool FixClueShown => FixImage.Visibility == Visibility.Visible;

        public void SetFixClueShown(bool shown)
        {
            FixImage.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            FixMark.BorderBrush = shown ? Brushes.White : Brushes.Black;
        }

        // The root grid is 2560x1440, so the overlay rests at its centre (1280, 720).
        public Task AnimateFixClueAsync() =>
            UiAnimations.FlyIntoAsync(FixClueAnimOverlay, FixClueScale, FixClueTranslate, FixMark, new Point(1280, 720), 400);

        // IGameView: END GAME
        // ------------------------

        public async Task ShowTransitionAsync(TimeSpan duration)
        {
            TransitionImage.Visibility = Visibility.Visible;
            await Task.Delay(duration);
            TransitionImage.Visibility = Visibility.Collapsed;
        }

        public void ShowResult(bool win) => (win ? WinImage : LoseImage).Visibility = Visibility.Visible;

        // IGameView: LANGUAGE
        // ------------------------

        public void ApplyLanguage()
        {
            try
            {
                (Image Target, string File)[] images =
                {
                    (bgImage, "bg.jpg"),
                    (opacityImage, "redScreen.jpg"),
                    (borderImage, "border.png"),
                    (FixImage, "repair.png"),
                    (afterPlacementImage, "closegrid.png"),
                    (notEnoughShipsImage, "ExclamationMark.png"),
                    (beforePlacementImage, "opengrid.jpg"),
                    (StandbyImage, "startImage.jpg"),
                    (TransitionImage, "transitionImage.jpg"),
                    (WinImage, "win.jpg"),
                    (LoseImage, "lose.jpg"),
                    (FixClueAnimOverlay, "repair.png"),
                };
                foreach (var (image, file) in images)
                    image.Source = new BitmapImage(new Uri(_language.ImagePath(file), UriKind.Relative));

                InstructionVideo.Source = new Uri(_language.MediaPath("Instructions.mp4"), UriKind.Relative);
                CaptainVideoElement.Source = new Uri(_language.MediaPath("CaptainVideo.mp4"), UriKind.Relative);
            }
            catch (Exception ex)
            {
                Console.WriteLine("Error setting language: " + ex.Message);
            }
        }
    }
}
