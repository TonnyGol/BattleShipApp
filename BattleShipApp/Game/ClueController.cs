using System.Windows;
using BattleShipApp.Config;
using BattleShipApp.Messaging;
using BattleShipApp.Services;
using BattleShipApp.Views;

namespace BattleShipApp.Game
{
    // The three clues the players can earn: shield a part, spy on the enemy board, repair a destroyed part.
    internal class ClueController
    {
        private readonly GameState _state;
        private readonly AppConfig _config;
        private readonly MqttService _mqtt;
        private readonly IGameView _view;
        private readonly PopupService _popups;
        private ShieldClueWindow? _shieldWindow;

        public ClueController(GameState state, AppConfig config, MqttService mqtt, IGameView view, PopupService popups)
        {
            _state = state;
            _config = config;
            _mqtt = mqtt;
            _view = view;
            _popups = popups;
        }

        // SHIELD
        // ------------------------

        public async Task OpenShieldAsync()
        {
            if (!_state.ShieldClueActive) return;

            var window = new ShieldClueWindow(_state.MyBoard);
            _shieldWindow = window;
            _popups.Position(window);
            window.Topmost = true;

            try
            {
                window.Show();
                if (await window.WaitForSelectionAsync() is { X: >= 0, Y: >= 0 } p)
                    await ApplyShieldAsync(((int)p.Y * 5) + (int)p.X);
            }
            finally
            {
                _shieldWindow = null;
            }
        }

        // Shields a part that is still alive. Returns false for water, a destroyed part or a bad block.
        public async Task<bool> ApplyShieldAsync(int block)
        {
            if (block < 0 || block > 49)
            {
                Console.WriteLine($"[SHIELD] Invalid block position: {block}");
                return false;
            }

            int col = block / 5;
            int row = block % 5;

            if (_state.MyBoard[row][col] == Cell.Destroyed || _state.MyBoard[row][col] == Cell.Water)
            {
                Console.WriteLine($"[SHIELD] Cannot apply shield to block {block}: cell content is '{_state.MyBoard[row][col]}'");
                return false;
            }

            _state.MyBoard[row][col] = Cell.Shield;

            try { _shieldWindow?.Close(); } catch (InvalidOperationException) { } // it may already be closing
            _shieldWindow = null;

            await _mqtt.PublishAsync(_config.MqttTopics["Led"], LedCommands.Orange(block));
            return true;
        }

        // Keeps an open shield window in step when the enemy destroys a part.
        public void NotifyPartDestroyed(int block) => _shieldWindow?.UpdateCell(block % 5, block / 5, Cell.Destroyed);

        // STRATEGY (SPY)
        // ------------------------

        public async Task OpenStrategyAsync()
        {
            if (!_state.StrategyClueActive) return;
            _state.StrategyClueActive = false;

            int duration = _config.StrategyClueDurationSeconds;
            await _popups.ShowMessageWithOkButtonAsync($"לוויני ריגול מופעלים\nברגע שתלחצו על הכפתור ייחשף בפניכם לוח הצוללות של היריב למשך {duration} שניות בלבד");

            var spy = new SpyBoardWindow(_state.EnemyBoard);
            _popups.Position(spy);
            spy.Show();

            await Task.Delay(duration * 1000);
            spy.Close();
        }

        // FIX
        // ------------------------

        // The repair medal on the board was clicked: use it now.
        public async Task OnFixMarkClickedAsync()
        {
            if (!_view.FixClueShown) return;

            _view.SetFixClueShown(false);
            await OpenFixAsync();
        }

        public async Task OpenFixAsync()
        {
            if (!_state.FixClueActive) return;

            if (!_state.HasRepairablePart())
            {
                // Nothing to repair yet: keep the medal for later.
                _view.SetFixClueShown(true);
                await _popups.ShowMessageWithOkButtonAsync("מדליון תיקון הופעל\nאין ברשותכם כרגע חלק הרוס באף מהצוללות\nלאחר לחיצה על אישור תישמר לכם האפשרות לתיקון בשלב מאוחר יותר");
                await _view.AnimateFixClueAsync();
                return;
            }

            _popups.ShowTemporaryMessage("הופעלה פעולת תיקון חלקי בצוללת\nבחרו חלק ספינה פגוע\n!לתיקון מיידי");

            var window = new FixShipWindow(_state.MyBoard, _state.MyShips);
            _popups.Position(window);

            if (window.ShowDialog() == true)
            {
                int block = window.SelectedBlockID;
                _state.RepairedBlocks.Add(block);
                _state.MyBoard[block % 5][block / 5] = Cell.Ship;

                await _mqtt.PublishAsync(_config.MqttTopics["Led"], LedCommands.Green(block));
                await _mqtt.PublishAsync(_config.MqttTopics["EnemyTeamTablet"], $"fix|{block}");
                await _mqtt.PublishAsync(_config.MqttTopics["EnemyTeam"], $"u|0,{block},repair");
            }
            else
            {
                // Closed without choosing: give the medal back.
                _view.SetFixClueShown(true);
            }
        }
    }
}
