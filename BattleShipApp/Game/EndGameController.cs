using BattleShipApp.Config;
using BattleShipApp.Messaging;
using BattleShipApp.Services;

namespace BattleShipApp.Game
{
    // Finishing the game: send our score to the other team, and once theirs arrives decide the result.
    internal class EndGameController
    {
        private readonly GameState _state;
        private readonly AppConfig _config;
        private readonly MqttService _mqtt;
        private readonly IGameView _view;
        private readonly GameClock _clock;

        public EndGameController(GameState state, AppConfig config, MqttService mqtt, IGameView view, GameClock clock)
        {
            _state = state;
            _config = config;
            _mqtt = mqtt;
            _view = view;
            _clock = clock;
            _clock.Expired += () => _ = EndNowAsync();
        }

        // Stop the clock and send our final score (time ran out, or the console said "End_game").
        public Task EndNowAsync()
        {
            _clock.Stop();
            _view.ShowTime(TimeSpan.Zero);
            return PublishFinalScoreAsync();
        }

        // The other team sent its score: if we are still playing, finish and reply with ours, then show the result.
        public async Task OnEnemyScoreAsync(ScoreMessage enemy)
        {
            if (_clock.IsRunning)
                _ = EndNowAsync();

            await ShowResultAsync(enemy);
        }

        private Task PublishFinalScoreAsync()
        {
            string fleetTime = _state.FleetDestroyedTime?.TotalSeconds.ToString() ?? "-1";
            string lastScore = _state.LastScoreTime?.TotalSeconds.ToString() ?? "-1";
            return _mqtt.PublishAsync(_config.MqttTopics["EnemyTeam"], $"score:{_state.Score}:{fleetTime}:{lastScore}");
        }

        private async Task ShowResultAsync(ScoreMessage enemy)
        {
            GameResult result = EndGameResolver.Resolve(_state.Score, _state.FleetDestroyedTime, _state.LastScoreTime,
                enemy.Score, enemy.FleetDestroyed, enemy.LastScore);

            if (_config.MqttTopics["MessagesReceive"] == "Blue_pc_out")
            {
                string message = result switch
                {
                    GameResult.Win => _config.WinMessage,
                    GameResult.Lose => _config.LoseMessage,
                    _ => _config.TieMessage
                };
                await _mqtt.PublishAsync(_config.MqttTopics["PluginTopic"], message);
            }

            await _view.ShowTransitionAsync(TimeSpan.FromSeconds(_config.TransitionDurationSeconds));
            _view.ShowResult(result == GameResult.Win);
        }
    }
}
