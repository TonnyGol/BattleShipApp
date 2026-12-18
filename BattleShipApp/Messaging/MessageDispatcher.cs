using BattleShipApp.Config;
using BattleShipApp.Game;
using BattleShipApp.Services;

namespace BattleShipApp.Messaging
{
    // Reads each incoming MQTT message and hands it to the controller that owns that part of the game.
    // Must be called on the UI thread.
    internal class MessageDispatcher
    {
        private readonly AppConfig _config;
        private readonly GameState _state;
        private readonly IGameView _view;
        private readonly LanguageService _language;
        private readonly GameClock _clock;
        private readonly PlacementController _placement;
        private readonly CombatController _combat;
        private readonly ClueController _clues;
        private readonly EndGameController _endGame;

        public MessageDispatcher(AppConfig config, GameState state, IGameView view, LanguageService language, GameClock clock,
            PlacementController placement, CombatController combat, ClueController clues, EndGameController endGame)
        {
            _config = config;
            _state = state;
            _view = view;
            _language = language;
            _clock = clock;
            _placement = placement;
            _combat = combat;
            _clues = clues;
            _endGame = endGame;
        }

        public void Handle(string message, string topic)
        {
            if (topic == _config.MqttTopics["PlayFlow"])
                _ = HandlePlayFlowAsync(message);
            else if (topic == _config.MqttTopics["MessagesReceive"])
                HandleEnemyMessage(message);
            else if (topic == _config.MqttTopics["BlockRecive"])
                _ = _placement.OnBlocksMessageAsync(message);
        }

        // Console commands: moving through the intro, placement, start of game and the clues.
        private async Task HandlePlayFlowAsync(string message)
        {
            var m = _config.MqttMessages;

            if (message == m["Reset"])
            {
                await _view.ShowStandbyAsync();
                AppRestarter.Restart();
            }
            else if (message == m["StartIntro"])
            {
                await _view.PlayIntroAsync();
            }
            else if (message == m["Skip"])
            {
                await _view.SkipIntroAsync();
            }
            else if (message == m["PlacementStart"])
            {
                await _view.HidePlacementPromptAsync();
                _placement.Start();
            }
            else if (message == m["GameStart"])
            {
                bool autoFill = _placement.NothingPlacedYet; // nobody placed ships: fill them in (for testing)
                if (autoFill)
                    _placement.AutoFill();

                await _view.RevealGameAsync(hidePlacementPrompt: autoFill);
                _clock.Start();
            }
            else if (message == m["CaptainVideo"])
            {
                _view.PlayCaptainVideo();
            }
            else if (MessageRouter.TryParseExtraTime(message, out double minutes))
            {
                _clock.AddMinutes(minutes);
            }
            else if (MessageRouter.TryParseShield(message, out int block))
            {
                _ = _clues.ApplyShieldAsync(block);
            }
            else if (message == m["ShieldPuzzel"])
            {
                _ = _clues.OpenShieldAsync();
            }
            else if (message == m["StrategicPuzzel"])
            {
                _ = _clues.OpenStrategyAsync();
            }
            else if (message == m["FixPartsPuzzel"])
            {
                _ = _clues.OpenFixAsync();
            }
            else if (MessageRouter.TryParseLanguage(message, out bool english))
            {
                _language.IsEnglish = english;
                _view.ApplyLanguage();
            }
        }

        // Messages from the other team: their score, board, attacks and the result of our attacks.
        private void HandleEnemyMessage(string message)
        {
            if (message.StartsWith("score"))
            {
                if (MessageRouter.TryParseScore(message, out ScoreMessage enemy))
                    _ = _endGame.OnEnemyScoreAsync(enemy);
                else
                    Console.WriteLine($"Bad score message: {message}");
            }
            else if (message.StartsWith('b'))
            {
                if (MessageRouter.TryParseBoard(message, out string[][] board, out List<int>[] ships))
                {
                    _state.EnemyBoard = board;
                    _state.EnemyShips = ships;
                }
                else
                {
                    Console.WriteLine($"Error parsing board: {message}");
                }
            }
            else if (message.StartsWith('f'))
            {
                if (MessageRouter.TryParseAttack(message, out int[] blocks))
                    _ = _combat.ProcessAttackAsync(blocks);
                else
                    Console.WriteLine($"Error parsing message: {message}");
            }
            else if (message.StartsWith('u'))
            {
                if (MessageRouter.TryParseUpdate(message, out EnemyUpdate update))
                    _combat.ProcessEnemyUpdate(update.Score, update.Block, update.Color);
                else
                    Console.WriteLine($"Error parsing update: {message}");
            }
            else if (message == "End_game")
            {
                _ = _endGame.EndNowAsync();
            }
            else if (MessageRouter.TryParseExtraTime(message, out double minutes))
            {
                _clock.AddMinutes(minutes);
            }
            else if (MessageRouter.TryParseShield(message, out int block))
            {
                _ = _clues.ApplyShieldAsync(block);
            }
        }
    }
}
