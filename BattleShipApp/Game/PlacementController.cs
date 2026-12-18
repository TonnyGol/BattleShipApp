using System.Text.Json;
using System.Windows.Threading;
using BattleShipApp.Config;
using BattleShipApp.Messaging;

namespace BattleShipApp.Game
{
    // Ship placement: plays the placement videos, follows the physical blocks being put down, and sends the finished board.
    internal class PlacementController
    {
        private readonly GameState _state;
        private readonly AppConfig _config;
        private readonly MqttService _mqtt;
        private readonly IGameView _view;
        private readonly DispatcherTimer _shipTimer = new();
        private bool _videoRunning;

        public PlacementController(GameState state, AppConfig config, MqttService mqtt, IGameView view)
        {
            _state = state;
            _config = config;
            _mqtt = mqtt;
            _view = view;
            _shipTimer.Interval = TimeSpan.FromSeconds(config.PlacementVideoDurationSeconds);
            _shipTimer.Tick += async (_, _) => await OnShipTimeElapsedAsync();
        }

        public void Start()
        {
            if (_videoRunning) return;

            _videoRunning = true;
            _state.CurrentShipIndex = 0;
            _state.AllPlacementVideosDone = false;
            _shipTimer.Start();
            _view.PlayPlacementVideo("Place_1_Ship.mp4");
        }

        // All placement videos finished: finalize if every part is down, otherwise ask for more.
        public async Task OnVideoEndedAsync()
        {
            _videoRunning = false;
            _view.HidePlacementVideo();
            _state.AllPlacementVideosDone = true;

            if (_state.OccupiedPositions.Count >= Fleet.TotalParts)
            {
                await FinalizeBoardAsync();
            }
            else
            {
                _view.SetNotEnoughShipsVisible(true);
                await _mqtt.PublishAsync(_config.MqttTopics["PluginTopic"], _config.PlacementErrorMessage);
            }
        }

        // A message from the physical grid: blocks put down ("y12") or lifted ("n12").
        public async Task OnBlocksMessageAsync(string message)
        {
            if (_state.BoardFinalized) return;

            foreach (BlockChange change in MessageRouter.ParseBlocks(message))
            {
                if (change.Placed) _state.OccupiedPositions.Add(change.Block);
                else _state.OccupiedPositions.Remove(change.Block);

                _state.SetShip(change.Block, change.Placed);
            }

            if (_state.AllPlacementVideosDone && _state.OccupiedPositions.Count >= Fleet.TotalParts)
                await FinalizeBoardAsync();
        }

        // Testing helper: start the game without anyone placing ships.
        public void AutoFill() => _state.AutoFillForTesting();

        public bool NothingPlacedYet => _state.CurrentShipIndex == 0;

        private async Task OnShipTimeElapsedAsync()
        {
            if (_state.CurrentShipIndex < Fleet.ShipSizes.Length)
            {
                _state.CurrentShipIndex++;
                await _mqtt.PublishAsync(_config.MqttTopics["PluginTopic"], _config.MqttMessages["ShipPlaced"]);
            }

            if (_state.CurrentShipIndex >= Fleet.ShipSizes.Length)
                _shipTimer.Stop();
        }

        private async Task FinalizeBoardAsync()
        {
            _state.BoardFinalized = true; // prevents finalizing twice
            _view.SetNotEnoughShipsVisible(false);

            _state.AssignShips(ShipPlacement.Group(_state.OccupiedPositions));

            string board = JsonSerializer.Serialize(_state.MyBoard);
            string ships = JsonSerializer.Serialize(_state.MyShips);
            await _mqtt.PublishAsync(_config.MqttTopics["EnemyTeam"], $"b|{board}|{ships}");
            await _mqtt.PublishAsync(_config.MqttTopics["PluginTopic"], _config.MqttMessages["TeamReady"]);
            _view.ShowBoardLocked();
        }
    }
}
