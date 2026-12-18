using System.Windows.Threading;

namespace BattleShipApp.Game
{
    // The countdown. Counts GameState.Time down once a second and tells the view; raises Expired at zero.
    internal class GameClock
    {
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
        private readonly GameState _state;
        private readonly IGameView _view;

        public event Action? Expired;

        public bool IsRunning => _timer.IsEnabled;

        public GameClock(GameState state, IGameView view, TimeSpan duration)
        {
            _state = state;
            _view = view;
            _state.Time = duration;
            _view.ShowTime(_state.Time);
            _timer.Tick += (_, _) => Tick();
        }

        public void Start() => _timer.Start();
        public void Stop() => _timer.Stop();

        public void AddMinutes(double minutes)
        {
            if (minutes <= 0) return;

            _state.Time += TimeSpan.FromMinutes(minutes);
            _view.ShowTime(_state.Time);

            // The clock stopped when time ran out; resume it if the game is still on.
            if (!IsRunning && _view.IsGameScreenActive && _state.Time > TimeSpan.Zero)
                Start();

            Console.WriteLine($"[EXTRA TIME] Added {minutes} minutes.");
        }

        private void Tick()
        {
            if (_state.Time <= TimeSpan.Zero)
            {
                Stop();
                Expired?.Invoke();
                return;
            }

            _state.Time -= TimeSpan.FromSeconds(1);
            _view.ShowTime(_state.Time, pulse: true);
        }
    }
}
