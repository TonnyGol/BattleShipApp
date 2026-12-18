using System.Windows.Media;
using BattleShipApp.Config;
using BattleShipApp.Messaging;

namespace BattleShipApp.Game
{
    // The fight: attacks on our board, and the enemy's replies about our attacks on theirs. Also keeps the score.
    internal class CombatController
    {
        private readonly GameState _state;
        private readonly AppConfig _config;
        private readonly MqttService _mqtt;
        private readonly IGameView _view;
        private readonly ClueController _clues;

        public CombatController(GameState state, AppConfig config, MqttService mqtt, IGameView view, ClueController clues)
        {
            _state = state;
            _config = config;
            _mqtt = mqtt;
            _view = view;
            _clues = clues;
        }

        // The enemy attacked these blocks on our board.
        public async Task ProcessAttackAsync(int[] blocks)
        {
            foreach (int block in blocks)
            {
                switch (AttackResolver.Resolve(_state.MyBoard, block))
                {
                    case AttackOutcome.Hit:
                        // Hitting a part we had repaired earns the enemy nothing.
                        string score = _state.RepairedBlocks.Contains(block) ? "0" : _config.Scores["AttackScore"];
                        await _mqtt.PublishAsync(_config.MqttTopics["EnemyTeam"], $"u|{score},{block},green");
                        await _mqtt.PublishAsync(_config.MqttTopics["Led"], LedCommands.Red(block));
                        _clues.NotifyPartDestroyed(block);
                        break;

                    case AttackOutcome.ShieldAbsorbed:
                        await _mqtt.PublishAsync(_config.MqttTopics["EnemyTeam"], $"u|0,{block},orange");
                        await _mqtt.PublishAsync(_config.MqttTopics["Led"], LedCommands.Green(block));
                        await _mqtt.PublishAsync(_config.MqttTopics["EnemyTeamTablet"], $"shield|{block}");
                        break;

                    case AttackOutcome.AlreadyDestroyed:
                        await _mqtt.PublishAsync(_config.MqttTopics["EnemyTeamTablet"], $"{block}");
                        break;

                    case AttackOutcome.Miss:
                        await _mqtt.PublishAsync(_config.MqttTopics["EnemyTeam"], $"u|0,{block},red");
                        await _mqtt.PublishAsync(_config.MqttTopics["Led"], LedCommands.Red(block));
                        break;
                }
            }

            if (!AttackResolver.AnyShipRemaining(_state.MyBoard))
            {
                _state.FleetDestroyedTime = _state.Time;
                await _mqtt.PublishAsync(_config.MqttTopics["PlayFlow"], "Fleet_destroyed");
            }
        }

        // The enemy told us what our attack on one of their blocks did.
        public void ProcessEnemyUpdate(int score, int block, string color)
        {
            if (color == "green" && _state.EnemyRepairedBlocks.Contains(block))
                score = 0;

            if (score != 0)
                AddScore(score);

            int col = block / 5;
            int row = block % 5;

            switch (color)
            {
                case "green":
                    _state.EnemyBoard[row][col] = Cell.Destroyed;
                    _view.PlayHit(block, explosion: true, () =>
                    {
                        _view.PaintBlock(block, Brushes.Green);
                        CheckEnemyShipSunk(block);
                    });
                    break;

                case "orange":
                    _view.PlayHit(block, explosion: true, () => _view.PaintBlockImage(block, "shieldInfo.png"));
                    _state.EnemyBoard[row][col] = Cell.Ship;
                    break;

                case "red":
                    _view.PlayHit(block, explosion: false, () => _view.PaintBlock(block, Brushes.Red));
                    break;

                case "repair":
                    _state.EnemyBoard[row][col] = Cell.Ship;
                    _state.EnemyRepairedBlocks.Add(block);
                    _view.PaintBlockImage(block, "repair.png");
                    break;
            }
        }

        private void CheckEnemyShipSunk(int hitBlock)
        {
            if (_state.SunkEnemyShip(hitBlock) is not { } ship)
                return;

            foreach (int block in ship)
                _view.PaintBlock(block, Brushes.Blue);

            AddScore(50);
            AddScore(_config.Scores.TryGetValue("DestroyScore", out string? ds) && int.TryParse(ds, out int s) ? s : 50);
        }

        private void AddScore(int points)
        {
            _state.AddScore(points);
            _view.ShowScore(_state.Score, points);
        }
    }
}
