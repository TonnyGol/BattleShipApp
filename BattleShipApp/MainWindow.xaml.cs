using BattleshipGame;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;



namespace BattleShipApp
{
    public partial class MainWindow
    {
        private AppConfig? _appConfig;
        private MqttService _mqttService;

        private bool _keepSending = true;

        private TimeSpan _time;
        private DispatcherTimer _gameTimer;
        
        private int _currentScore;
        private TimeSpan? _lastScoreTime;
        private TimeSpan? _fleetDestroyedTime;

        private string[][] _gameBoard;
        private string[][] _enemyBoard;

        private DispatcherTimer _placementTimer;
        private bool _isPlacementTimerRunning;

        private List<int>[] _myShips;
        private int _currentShipIndex = 0;
        private readonly int[] _shipSizes = { 5, 4, 3, 3, 2 };
        private const int _totalExpectedParts = 17; // 5+4+3+3+2

        private bool _allPlacementVideosDone = false;
        private bool _boardFinalized = false;
        private HashSet<int> _occupiedPositions = new HashSet<int>();
        private bool _placementVideoPlayed = false;
        private bool _isEnglish = false;

        private List<int>[] _enemyShips = new List<int>[5];

        private bool isShieldClueActive;
        private ShieldClueWindow? _activeShieldWindow;
        private bool isStrategiClueActive;
        private bool isFixClueActive;

        private HashSet<int> _repairedBlocks = new HashSet<int>();
        private HashSet<int> _enemyRepairedBlocks = new HashSet<int>();

        private SpriteAnimator _missAnim;
        private SpriteAnimator _explosionAnim;
        private SpriteAnimator _shieldBreakAnim;

        private const string shipPart = "ship";
        private const string shieldPart = "shield";
        private const string destroyedShipPart = "destroyed";

        private List<Window> _hiddenWindowsByCaptainVideo = new List<Window>();
        private static HashSet<int> _occupiedPopupSlots = new HashSet<int>();

        // Initializers
        // -----------------
        public MainWindow()
        {
            InitializeComponent();
           
            // 1. Read the text from the file
            string jsonString = File.ReadAllText("config.json");

            _appConfig = JsonSerializer.Deserialize<AppConfig>(jsonString);

            // 2. Create the MQTT Service
            _mqttService = new MqttService();

            _mqttService.MessageReceived += OnMqttMessageReceived;

            InitializeMqtt();

            InitializeGameStats();

            _ = StartPeriodicSender();

            // Initialize my board to check defense and attacks
            _gameBoard =
            [
                new string[10] { " ", " ", " ", " ", " ", " ", " ", " ", " ", " " },
                new string[10] { " ", " ", " ", " ", " ", " ", " ", " ", " ", " " },
                new string[10] { " ", " ", " ", " ", " ", " ", " ", " ", " ", " " },
                new string[10] { " ", " ", " ", " ", " ", " ", " ", " ", " ", " " },
                new string[10] { " ", " ", " ", " ", " ", " ", " ", " ", " ", " " }
            ];

            _enemyBoard =
            [
                new string[10] { " ", " ", " ", " ", " ", " ", " ", " ", " ", " " },
                new string[10] { " ", " ", " ", " ", " ", " ", " ", " ", " ", " " },
                new string[10] { " ", " ", " ", " ", " ", " ", " ", " ", " ", " " },
                new string[10] { " ", " ", " ", " ", " ", " ", " ", " ", " ", " " },
                new string[10] { " ", " ", " ", " ", " ", " ", " ", " ", " ", " " }
            ];

            _myShips = new List<int>[5];
            for (int i = 0; i < 5; i++)
            {
                _myShips[i] = new List<int>();
            }

            InitializeAnimations();

            _placementTimer = new DispatcherTimer();
            _placementTimer.Interval = TimeSpan.FromSeconds(_appConfig.PlacementVideoDurationSeconds);
            _placementTimer.Tick += OnPlacementTimerElapsed;
            
            _isPlacementTimerRunning = false;

        }

        private async void InitializeMqtt()
        {
            try
            {
                if (_appConfig == null)
                    throw new Exception("AppConfig is null");

                string clientId = _appConfig.ClientIdPrefix;
                await _mqttService.ConnectAsync(_appConfig.MqttBrokerIp, clientId);
                await _mqttService.SubscribeAsync(_appConfig.MqttTopics["I_am_alive"]);
                await _mqttService.SubscribeAsync(_appConfig.MqttTopics["MessagesReceive"]);
                await _mqttService.SubscribeAsync(_appConfig.MqttTopics["PlayFlow"]);
                await _mqttService.SubscribeAsync(_appConfig.MqttTopics["BlockRecive"]);
                await _mqttService.SubscribeAsync(_appConfig.MqttTopics["PluginTopic"]);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error reading config or connecting: " + ex.Message);
            }
        }

        private void InitializeGameStats()
        {
            _currentScore = 0; 
            ScoreText.Text = _currentScore.ToString();

            isShieldClueActive = true;
            isStrategiClueActive = true;
            isFixClueActive = true;

            // 2. Setup Timer
            _time = TimeSpan.FromMinutes(_appConfig.GameDurationMinutes); 
            TimerText.Text = string.Format("{0:D2}:{1:D2}", (int)_time.TotalMinutes, _time.Seconds);
            _gameTimer = new DispatcherTimer();
            _gameTimer.Interval = TimeSpan.FromSeconds(1); 
            _gameTimer.Tick += GameTimer_Tick;
        }

        private void InitializeAnimations()
        {
            _explosionAnim = new SpriteAnimator(
                "pack://application:,,,/resources/explosionAnimation/explosion_",
                48,
                50
                );
            _missAnim = new SpriteAnimator(
                "pack://application:,,,/resources/missAnimation/miss_",
                14,
                100
                );
        }

        // MQTT MESSAGE HANDLER
        // ------------------------

        private void OnMqttMessageReceived(string message, string topic)
        {
            if (_appConfig == null)
                throw new Exception("AppConfig is null");

            // We must use the Dispatcher to update the UI
            Dispatcher.Invoke(() =>
            {
                string playFlowTopic = _appConfig.MqttTopics["PlayFlow"];
                string receiveTopic = _appConfig.MqttTopics["MessagesReceive"];
                string blockReciveTopic = _appConfig.MqttTopics["BlockRecive"];

                if (topic == playFlowTopic)
                {
                    HandlePlayFlowMessages(message);
                }
                else if (topic == receiveTopic)
                {
                    HandleGameRecevieMessages(message);
                }
                else if (topic == blockReciveTopic)
                {
                    HandleBlockReciveMessage(message);
                }
                else 
                {
                    //MessageBox.Show($"Recived Message: ({message}) | topic: ({topic})");
                }
                
            });
        }

        private async void HandlePlayFlowMessages(string message)
        {
            if (_appConfig == null)
                throw new Exception("AppConfig is null");

            if (message == _appConfig.MqttMessages["Reset"])
            {
                await FadeVisibilityAsync(InitialScreen, Visibility.Visible);
                await FadeVisibilityAsync(StandbyImage, Visibility.Visible);
                ResetApp();
            }
            else if (message == _appConfig.MqttMessages["StartIntro"])
            {
                await FadeVisibilityAsync(InstructionVideo, Visibility.Visible);
                InstructionVideo.Play();
                // added timer for each ship placement after the video ends in the media ended event
            }
            else if (message == _appConfig.MqttMessages["Skip"])
            {
                await FadeVisibilityAsync(InstructionVideo, Visibility.Collapsed);
                InstructionVideo.Close();
                await FadeVisibilityAsync(StandbyImage, Visibility.Collapsed);
                await FadeVisibilityAsync(beforePlacementImage, Visibility.Visible);
            }
            else if (message == _appConfig.MqttMessages["PlacementStart"])
            {
                await FadeVisibilityAsync(beforePlacementImage, Visibility.Collapsed);
                RunPlacementVideo();
            }
            else if (message == _appConfig.MqttMessages["GameStart"])
            {
                // Auto-fill ships if none were placed (for testing)
                if (_currentShipIndex == 0)
                {
                    await FadeVisibilityAsync(beforePlacementImage, Visibility.Collapsed);
                    AutoFillMyBoardForTesting();
                }

                await FadeVisibilityAsync(afterPlacementImage, Visibility.Collapsed);
                await FadeVisibilityAsync(InitialScreen, Visibility.Collapsed);
                _gameTimer.Start();
            }
            else if (message == _appConfig.MqttMessages["CaptainVideo"])
            {
                // Hide any open dialogs so they don't block the video
                foreach (Window window in Application.Current.Windows)
                {
                    if (window != this && window.Visibility == Visibility.Visible)
                    {
                        window.Visibility = Visibility.Collapsed;
                        _hiddenWindowsByCaptainVideo.Add(window);
                    }
                }

                CaptainVideoElement.Visibility = Visibility.Visible;
                CaptainVideoElement.Position = TimeSpan.Zero;
                CaptainVideoElement.Play();
            }
            else if (TryParseExtraTime(message, out double extraMinutes))
            {
                AddExtraTime(extraMinutes);
            }
            else if (message.StartsWith("shield|") || message.StartsWith("shield:"))
            {
                string blockStr = message.Contains('|') ? message.Split('|')[1] : message.Split(':')[1];
                if (int.TryParse(blockStr.Trim(), out int blockPos))
                {
                    _ = ApplyShieldToBlock(blockPos);
                }
            }
            else if (message == _appConfig.MqttMessages["ShieldPuzzel"])
            {
                if (isShieldClueActive)
                {
                    _ = OpenShieldClueDialogAsync();
                }
                
            }
            else if (message == _appConfig.MqttMessages["StrategicPuzzel"])
            {
                if (isStrategiClueActive)
                {
                    isStrategiClueActive = false;
                    OpenStrategyClueDialog();
                }
            }
            else if (message == _appConfig.MqttMessages["FixPartsPuzzel"])
            {
                if (isFixClueActive)
                {
                    _ = OpenFixShipPartClueDialog();
                }
            }
            else if (message.ToLower() == "english")
            {
                SetLanguageToEnglish(true);
            }
            else if (message.ToLower() == "hebrew" || message.ToLower() == "normal")
            {
                SetLanguageToEnglish(false);
            }
            else 
            {
                //
            }
        }
        
        private async void HandleBlockReciveMessage(string message)
        {
            if (_appConfig == null)
                throw new Exception("AppConfig is null");

            // If the board has already been finalized and accepted, ignore further block messages
            if (_boardFinalized)
                return;

            // Track positions in real-time during placement (both during and after videos)
            string[] blocks = message.Split(new[] { ':' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (string rawBlockMsg in blocks)
            {
                string blockMsg = rawBlockMsg.Trim();

                if (blockMsg.StartsWith('y'))
                {
                    string cleanMessage = blockMsg.TrimStart('y');

                    if (int.TryParse(cleanMessage, out int blockPosition) && blockPosition <= 49)
                    {
                        _occupiedPositions.Add(blockPosition);
                        UpdateBoardData(blockPosition, true);
                    }
                }
                else if (blockMsg.StartsWith('n'))
                {
                    string cleanMessage = blockMsg.TrimStart('n');
                    
                    if (int.TryParse(cleanMessage, out int blockPosition) && blockPosition <= 49)
                    {
                        _occupiedPositions.Remove(blockPosition);
                        UpdateBoardData(blockPosition, false);
                    }
                }
            }

            // After all 5 placement videos are done, check if we have enough parts
            if (_allPlacementVideosDone && _occupiedPositions.Count >= _totalExpectedParts)
            {
                await FinalizeBoard();
            }
        }

        private void HandleGameRecevieMessages(string message)
        {
            if (_appConfig == null)
                throw new Exception("AppConfig is null");

            if (message.StartsWith("score"))
            {
                // Format: "score:{score}:{fleetDestroyedSeconds}" where -1 means not destroyed
                string[] scoreParts = message.Replace("score:", "").Trim().Split(':');
                int enemyTeamScore = int.Parse(scoreParts[0]);
                double enemyFleetDestroyedSeconds = scoreParts.Length > 1 ? double.Parse(scoreParts[1]) : -1;
                double enemyLastScoreSeconds = scoreParts.Length > 2 ? double.Parse(scoreParts[2]) : -1;

                TimeSpan? enemyFleetDestroyedTime = enemyFleetDestroyedSeconds >= 0
                    ? TimeSpan.FromSeconds(enemyFleetDestroyedSeconds)
                    : null;
                TimeSpan? enemyLastScoreTime = enemyLastScoreSeconds >= 0
                    ? TimeSpan.FromSeconds(enemyLastScoreSeconds)
                    : null;

                // If our game is still running, stop it and reply with our score
                if (_gameTimer.IsEnabled)
                {
                    _gameTimer.Stop();
                    TimerText.Text = "00:00";
                    string fleetTime = _fleetDestroyedTime.HasValue ? _fleetDestroyedTime.Value.TotalSeconds.ToString() : "-1";
                    string lastScore = _lastScoreTime.HasValue ? _lastScoreTime.Value.TotalSeconds.ToString() : "-1";
                    _mqttService.PublishAsync(_appConfig.MqttTopics["EnemyTeam"], $"score:{_currentScore}:{fleetTime}:{lastScore}");
                }

                _ = SendEndGameResultAsync(enemyTeamScore, enemyFleetDestroyedTime, enemyLastScoreTime);
            }
            else if (message.StartsWith('b'))
            {
                try
                {
                    string jsonPart = message.Substring(2);
                    string[] boardAndList = jsonPart.Split("|");
                    _enemyBoard = JsonSerializer.Deserialize<string[][]>(boardAndList[0]);
                    _enemyShips = JsonSerializer.Deserialize<List<int>[]>(boardAndList[1]);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Error parsing board: " + ex.Message);
                }

            }
            else if (message.StartsWith('f'))
            {
                // "f|5_12" - example format (2 attack blocks)
                try
                {
                    //MessageBox.Show($"{message}");
                    string[] cordinates = message.Substring(2).Split('_');
                    // Limit to 2 attack blocks
                    if (cordinates.Length > 2)
                        cordinates = cordinates.Take(2).ToArray();
                    ProcessAttack(cordinates);
                }
                catch (Exception ex)
                {
                    // Handle parsing errors (e.g., if message format is wrong)
                    Console.WriteLine($"Error parsing message: {message}. Error: {ex.Message}");
                }
            }
            else if (message.StartsWith('u'))
            {
                // "u|5,12,green" - example format
                string scoreBlockColor = message.Substring(2); // Removes "u|"

                string[] parts = scoreBlockColor.Split(',');

                int score = int.Parse(parts[0]);
                int blockPos = int.Parse(parts[1]);
                string color = parts[2];

                ProcessUpdateFromEnemy(score, blockPos, color);
            }
            else if (message == "End_game")
            {
                // Force end game even if time hasn't expired
                _gameTimer.Stop();
                TimerText.Text = "00:00";
                string fleetTime = _fleetDestroyedTime.HasValue ? _fleetDestroyedTime.Value.TotalSeconds.ToString() : "-1";
                string lastScore = _lastScoreTime.HasValue ? _lastScoreTime.Value.TotalSeconds.ToString() : "-1";
                _mqttService.PublishAsync(_appConfig.MqttTopics["EnemyTeam"], $"score:{_currentScore}:{fleetTime}:{lastScore}");
            }
            else if (TryParseExtraTime(message, out double extraMinutes))
            {
                AddExtraTime(extraMinutes);
            }
            else if (message.StartsWith("shield|") || message.StartsWith("shield:"))
            {
                string blockStr = message.Contains('|') ? message.Split('|')[1] : message.Split(':')[1];
                if (int.TryParse(blockStr.Trim(), out int blockPos))
                {
                    _ = ApplyShieldToBlock(blockPos);
                }
            }
            else
            {
                //
            }
        }

        // GAME LOGIC METHODS
        // ------------------------

        private void CheckIfShipSunk_enemy(int hitBlockID, string[][] currentEnemyBoard)
        {
            if (_enemyShips == null)
            {
                Console.WriteLine("[ERROR] _enemyShips is NULL! The Ship List never arrived.");
                return;
            }

            foreach (List<int> ship in _enemyShips)
            {
                if (ship.Contains(hitBlockID))
                {

                    bool isSunk = true;

                    foreach (int shipBlockID in ship)
                    {
                        int c = (shipBlockID) / 5;
                        int r = (shipBlockID) % 5;

                        string status = currentEnemyBoard[r][c];

                        if (status != destroyedShipPart)
                        {
                            isSunk = false;
                            break;
                        }
                    }

                    if (isSunk)
                    {
                        foreach (int shipBlockID in ship)
                        {
                            UpdateBoardUi(shipBlockID, System.Windows.Media.Brushes.Blue);
                        }
                        AddScore(50);
                        int destroyScore = (_appConfig != null && _appConfig.Scores.TryGetValue("DestroyScore", out string? ds) && int.TryParse(ds, out int s)) ? s : 50;
                        AddScore(destroyScore);
                    }
                    return;
                }
            }
        }

        private void UpdateBoardData(int blockPosition, bool isAdd = true)
        {
            int col = (blockPosition) / 5;
            int row = (blockPosition) % 5;

            if (row >= 0 && row < _gameBoard.Length && col >= 0 && col < _gameBoard[0].Length)
            {
                if (isAdd)
                    _gameBoard[row][col] = shipPart;
                else
                    _gameBoard[row][col] = " ";
            }
        }

        private void UpdateBoardUi(int blockPosition, System.Windows.Media.Brush color)
        {
            string borderName = $"B_{blockPosition + 1}";

            // We use pattern matching 'is' to keep it safe and clean
            if (this.FindName(borderName) is Border targetBorder)
            {
                targetBorder.Background = color;
                //targetBorder.BorderThickness = new Thickness(4);
                //targetBorder.BorderBrush = color;
            }
        }

        private void ProcessUpdateFromEnemy(int score, int blockPos, string color) 
        {
            if (color == "green" && _enemyRepairedBlocks.Contains(blockPos))
            {
                score = 0;
            }

            if (score != 0)
            {
                AddScore(score);
            }

            int c = (blockPos) / 5;
            int r = (blockPos) % 5;

            switch (color)
            {
                case "green":
                    _enemyBoard[r][c] = destroyedShipPart;
                    PlayHitAnimation(blockPos, color, () => 
                    {
                        UpdateBoardUi(blockPos, System.Windows.Media.Brushes.Green);
                        CheckIfShipSunk_enemy(blockPos, _enemyBoard);
                    });
                    break;

                case "orange":
                    PlayHitAnimation(blockPos, color, () => 
                    {
                        string shieldUri = _isEnglish ? "pack://application:,,,/resources/eng/shieldInfo.png" : "pack://application:,,,/resources/shieldInfo.png";
                        UpdateBoardUi(blockPos, new System.Windows.Media.ImageBrush(new System.Windows.Media.Imaging.BitmapImage(new System.Uri(shieldUri))));
                    });
                    _enemyBoard[r][c] = shipPart;
                    break;

                case "red":
                    PlayHitAnimation(blockPos, color, () => 
                    {
                        UpdateBoardUi(blockPos, System.Windows.Media.Brushes.Red);
                    });
                    break;

                case "repair":
                    _enemyBoard[r][c] = shipPart;
                    _enemyRepairedBlocks.Add(blockPos);
                    string repairUri = _isEnglish ? "pack://application:,,,/resources/eng/repair.png" : "pack://application:,,,/resources/repair.png";
                    UpdateBoardUi(blockPos, new System.Windows.Media.ImageBrush(new System.Windows.Media.Imaging.BitmapImage(new System.Uri(repairUri))));
                    break;
            }
        }

        private void PlayHitAnimation(int blockPosition, string color, System.Action onComplete = null)
        {
            string borderName = $"B_{blockPosition + 1}";
            if (this.FindName(borderName) is Border targetBorder)
            {
                switch (color)
                {
                    case "green":
                        _explosionAnim.Play(targetBorder, onComplete);
                        break;
                    case "orange":
                        _explosionAnim.Play(targetBorder, onComplete);
                        break;
                    case "red":
                        _missAnim.Play(targetBorder, onComplete);
                        break;
                }
            }
        }

        private void RunPlacementVideo()
        {
            if (!_isPlacementTimerRunning)
            {
                _isPlacementTimerRunning = true;
                _placementVideoPlayed = false;
                _currentShipIndex = 0;
                _allPlacementVideosDone = false;
                _placementTimer.Start();

                try
                {
                    // Point to the file (Make sure Build Action = Content)
                    string engPrefix = _isEnglish ? "eng" : "";
                    string videoPath = string.IsNullOrEmpty(engPrefix)
                        ? System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", "Place_1_Ship.mp4")
                        : System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "resources", engPrefix, "Place_1_Ship.mp4");
                    PlacementVideoPlayer.Source = new Uri(videoPath);

                    PlacementVideoPlayer.Visibility = Visibility.Visible;
                    PlacementVideoPlayer.Position = TimeSpan.Zero; // Rewind
                    PlacementVideoPlayer.Play(); 
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Error playing video: " + ex.Message);
                }
            }
        }

        private async void ProcessAttack(string[] cordinates)
        {
            if (_appConfig == null)
                throw new Exception("AppConfig is null");

            foreach (string block in cordinates)
            {
                int blockPosition = int.Parse(block);

                int col = (blockPosition) / 5;
                int row = (blockPosition) % 5;

                string cellContent = _gameBoard[row][col];
                string scoreToAdd = "0"; 
                string redLedCommand = "{\"Anims\":{\"0\":{\"Name\":\"Sq" + blockPosition.ToString() + "\",\"Params\":{\"Paintr\":{\"statClr\":{\"red\":255,\"grn\":0,\"blu\":0}},\"Act\":\"run\"}}}}";
                string greenLedCommand = "{\"Anims\":{\"0\":{\"Name\":\"Sq" + blockPosition.ToString() + "\",\"Params\":{\"Paintr\":{\"statClr\":{\"red\":0,\"grn\":255,\"blu\":0}},\"Act\":\"run\"}}}}";
                // string orangeLedCommand = "{\"Anims\":{\"0\":{\"Name\":\"Sq" + block + "\",\"Params\":{\"Paintr\":{\"statClr\":{\"red\":255,\"grn\":165,\"blu\":0}},\"Act\":\"run\"}}}}";

                switch (cellContent)
                {
                    case shipPart:
                        //MessageBox.Show("Ship Part Attacked !");
                        _gameBoard[row][col] = destroyedShipPart;
                        if (!_repairedBlocks.Contains(blockPosition))
                        {
                            scoreToAdd = _appConfig.Scores["AttackScore"];
                        }
                        await _mqttService.PublishAsync(_appConfig.MqttTopics["EnemyTeam"], $"u|{scoreToAdd},{blockPosition},green");
                        await _mqttService.PublishAsync(_appConfig.MqttTopics["Led"], redLedCommand);
                        _activeShieldWindow?.UpdateCell(row, col, destroyedShipPart);
                        break;

                    case shieldPart:
                        //MessageBox.Show("Shield Part Attacked, we are still ok.");
                        _gameBoard[row][col] = shipPart;
                        await _mqttService.PublishAsync(_appConfig.MqttTopics["EnemyTeam"], $"u|{scoreToAdd},{blockPosition},orange");
                        await _mqttService.PublishAsync(_appConfig.MqttTopics["Led"], greenLedCommand);
                        await _mqttService.PublishAsync(_appConfig.MqttTopics["EnemyTeamTablet"], $"shield|{blockPosition.ToString()}");
                        break;

                    case destroyedShipPart:
                        await _mqttService.PublishAsync(_appConfig.MqttTopics["EnemyTeamTablet"], $"{blockPosition}");
                        break;

                    case " ":
                        //MessageBox.Show("Miss :) LoL");
                        await _mqttService.PublishAsync(_appConfig.MqttTopics["EnemyTeam"], $"u|{scoreToAdd},{blockPosition},red");
                        await _mqttService.PublishAsync(_appConfig.MqttTopics["Led"], redLedCommand);
                        break;
                }
            }

            // Check if all ships have been destroyed
            bool anyShipRemaining = false;
            foreach (string[] row in _gameBoard)
            {
                foreach (string cell in row)
                {
                    if (cell == shipPart || cell == shieldPart)
                    {
                        anyShipRemaining = true;
                        break;
                    }
                }
                if (anyShipRemaining) break;
            }

            if (!anyShipRemaining)
            {
                _fleetDestroyedTime = _time;
                await _mqttService.PublishAsync(_appConfig.MqttTopics["PlayFlow"], "Fleet_destroyed");
            }
        }

        private async void OnPlacementTimerElapsed(object sender, EventArgs e)
        {
            if (_currentShipIndex < _shipSizes.Length)
            {
                _currentShipIndex++;
                await _mqttService.PublishAsync(_appConfig.MqttTopics["PluginTopic"], _appConfig.MqttMessages["ShipPlaced"]);
            }
            
            if (_currentShipIndex >= _shipSizes.Length)
            {
                _placementTimer.Stop();
            }
        }

        private async Task FinalizeBoard()
        {
            if (_appConfig == null)
                throw new Exception("AppConfig is null");

            // Prevent double-finalization
            _boardFinalized = true;

            // Hide error image if it was showing
            notEnoughShipsImage.Visibility = Visibility.Collapsed;

            // Group the occupied positions into ships using flood-fill
            GroupPositionsIntoShips(_occupiedPositions);

            // Send the final board to enemy
            string jsonBoard = JsonSerializer.Serialize(_gameBoard);
            string jsonShips = JsonSerializer.Serialize(_myShips);
            await _mqttService.PublishAsync(_appConfig.MqttTopics["EnemyTeam"], $"b|{jsonBoard}|{jsonShips}");
            await _mqttService.PublishAsync(_appConfig.MqttTopics["PluginTopic"], _appConfig.MqttMessages["TeamReady"]);
            afterPlacementImage.Visibility = Visibility.Visible;
        }

        // -------- NEW FUNCTION
        private void GroupPositionsIntoShips(HashSet<int> occupiedPositions)
        {
            // Reset _myShips
            for (int i = 0; i < _myShips.Length; i++)
            {
                _myShips[i] = new List<int>();
            }

            // Smart Parsing: Attempt to find exact ship sizes (5, 4, 3, 3, 2) even if they touch.
            int[] expectedSizes = new int[] { 5, 4, 3, 3, 2 };
            List<List<int>> foundShips = new List<List<int>>();
            HashSet<int> remaining = new HashSet<int>(occupiedPositions);

            if (occupiedPositions.Count == 17 && TryFindShips(expectedSizes, remaining, foundShips))
            {
                for (int i = 0; i < foundShips.Count; i++)
                {
                    _myShips[i] = foundShips[i];
                }
                return; // Success! Smart parsing worked.
            }

            // FALLBACK: Use flood-fill to find connected groups (old logic)
            // Neighbors: +1 (down in same col), -1 (up in same col), +5 (right col), -5 (left col)
            HashSet<int> visited = new HashSet<int>();
            List<List<int>> groups = new List<List<int>>();

            foreach (int pos in occupiedPositions)
            {
                if (visited.Contains(pos)) continue;

                // BFS to find all connected positions
                List<int> group = new List<int>();
                Queue<int> queue = new Queue<int>();
                queue.Enqueue(pos);
                visited.Add(pos);

                while (queue.Count > 0)
                {
                    int current = queue.Dequeue();
                    group.Add(current);

                    int currentCol = current / 5;
                    int currentRow = current % 5;

                    // Check vertical neighbors (same column: +1 and -1)
                    int up = current - 1;
                    if (up >= 0 && (up / 5) == currentCol && occupiedPositions.Contains(up) && !visited.Contains(up))
                    {
                        visited.Add(up);
                        queue.Enqueue(up);
                    }

                    int down = current + 1;
                    if ((down / 5) == currentCol && occupiedPositions.Contains(down) && !visited.Contains(down))
                    {
                        visited.Add(down);
                        queue.Enqueue(down);
                    }

                    // Check horizontal neighbors (adjacent columns: +5 and -5)
                    int left = current - 5;
                    if (left >= 0 && occupiedPositions.Contains(left) && !visited.Contains(left))
                    {
                        visited.Add(left);
                        queue.Enqueue(left);
                    }

                    int right = current + 5;
                    if (right < 50 && occupiedPositions.Contains(right) && !visited.Contains(right))
                    {
                        visited.Add(right);
                        queue.Enqueue(right);
                    }
                }

                group.Sort();
                groups.Add(group);
            }

            // Sort groups by size descending to match expected ship sizes (5,4,3,3,2)
            groups.Sort((a, b) => b.Count.CompareTo(a.Count));

            // Assign groups to _myShips (up to 5 ships)
            for (int i = 0; i < Math.Min(groups.Count, _myShips.Length); i++)
            {
                _myShips[i] = groups[i];
            }
        }

        // -------- NEW FUNCTION
        private bool TryFindShips(int[] shipSizesToFind, HashSet<int> remainingPositions, List<List<int>> foundShips)
        {
            if (shipSizesToFind.Length == 0)
            {
                return remainingPositions.Count == 0;
            }

            int currentSize = shipSizesToFind[0];
            int[] nextSizes = shipSizesToFind.Skip(1).ToArray();

            List<List<int>> possibleSegments = GetAllValidSegments(currentSize, remainingPositions);

            foreach (var segment in possibleSegments)
            {
                // Remove segment from remaining
                foreach (int pos in segment) remainingPositions.Remove(pos);
                foundShips.Add(segment);

                // Recursively find the rest
                if (TryFindShips(nextSizes, remainingPositions, foundShips))
                {
                    return true;
                }

                // Backtrack
                foundShips.RemoveAt(foundShips.Count - 1);
                foreach (int pos in segment) remainingPositions.Add(pos);
            }

            return false;
        }

        private List<List<int>> GetAllValidSegments(int size, HashSet<int> positions)
        {
            List<List<int>> segments = new List<List<int>>();

            foreach (int startPos in positions)
            {
                int startCol = startPos / 5;
                int startRow = startPos % 5;

                // Try horizontal segment (increasing columns -> +5)
                if (startCol + size <= 10)
                {
                    List<int> seg = new List<int>();
                    bool valid = true;
                    for (int i = 0; i < size; i++)
                    {
                        int p = startPos + (i * 5);
                        if (!positions.Contains(p)) { valid = false; break; }
                        seg.Add(p);
                    }
                    if (valid) segments.Add(seg);
                }

                // Try vertical segment (increasing rows -> +1)
                // Avoid duplicating segments of size 1 (though sizes are >= 2 here)
                if (size > 1 && startRow + size <= 5)
                {
                    List<int> seg = new List<int>();
                    bool valid = true;
                    for (int i = 0; i < size; i++)
                    {
                        int p = startPos + i;
                        if (!positions.Contains(p)) { valid = false; break; }
                        seg.Add(p);
                    }
                    if (valid) segments.Add(seg);
                }
            }

            return segments;
        }
        
        
        private void AutoFillMyBoardForTesting()
        {
            _myShips[0] = new List<int> { 0, 1, 2, 3, 4 }; // Size 5
            _myShips[1] = new List<int> { 5, 6, 7, 8 };    // Size 4
            _myShips[2] = new List<int> { 10, 11, 12 };    // Size 3
            _myShips[3] = new List<int> { 15, 16, 17 };    // Size 3
            _myShips[4] = new List<int> { 20, 21 };        // Size 2

            foreach (var ship in _myShips)
            {
                foreach (int blockId in ship)
                {
                    UpdateBoardData(blockId, true);
                }
            }
            _currentShipIndex = 5;
        }

        private void AddScore(int points)
        {
            _currentScore += points;
            _lastScoreTime = _time;
            ScoreText.Text = _currentScore.ToString();

            // Animate Score Pop
            var scaleXAnim = new DoubleAnimation(1.5, 1.0, TimeSpan.FromSeconds(0.3));
            scaleXAnim.EasingFunction = new BounceEase { Bounces = 1, Bounciness = 2 };
            var scaleYAnim = new DoubleAnimation(1.5, 1.0, TimeSpan.FromSeconds(0.3));
            scaleYAnim.EasingFunction = new BounceEase { Bounces = 1, Bounciness = 2 };
            
            // Color flash
            var colorAnim = new ColorAnimation();
            colorAnim.From = points >= 0 ? Colors.LimeGreen : Colors.Red;
            colorAnim.To = Colors.White;
            colorAnim.Duration = TimeSpan.FromSeconds(0.5);

            ScoreScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim);
            ScoreScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim);

            SolidColorBrush brush = new SolidColorBrush(Colors.White);
            ScoreText.Foreground = brush;
            brush.BeginAnimation(SolidColorBrush.ColorProperty, colorAnim);
        }

        private void ShowTemporaryMessage(string message, int durationMs = 3000)
        {
            // Create a simple temporary window
            Window msgWindow = new Window()
            {
                WindowStyle = WindowStyle.None,       // No title bar/borders
                ResizeMode = ResizeMode.NoResize,     // Cannot resize
                AllowsTransparency = true,            // Optional: for rounded corners if you want
                Background = Brushes.DarkRed,         // Theme Color (Red for Error)
                Width = 400,
                SizeToContent = SizeToContent.Height,
                MinHeight = 150,
                Topmost = true,                       // Always on top
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ShowInTaskbar = false                 // Don't show in Windows taskbar
            };

            // Add the Text
            Border border = new Border()
            {
                BorderThickness = new Thickness(2),
                BorderBrush = Brushes.White,
                Padding = new Thickness(20)
            };

            TextBlock textBlock = new TextBlock()
            {
                Text = message,
                Foreground = Brushes.White,
                FontSize = 20,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            border.Child = textBlock;
            msgWindow.Content = border;

            PositionPopup(msgWindow);

            msgWindow.Show();

            Task.Delay(durationMs).ContinueWith(_ =>
            {
                // Dispatcher to close the UI window safely
                Dispatcher.Invoke(() => msgWindow.Close());
            });
        }

        private Task ShowMessageWithOkButtonAsync(string message)
        {
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>();

            Window msgWindow = new Window()
            {
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true,
                Background = Brushes.DarkRed,
                Width = 400,
                SizeToContent = SizeToContent.Height,
                MinHeight = 200,
                Topmost = true,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ShowInTaskbar = false
            };

            Border border = new Border()
            {
                BorderThickness = new Thickness(2),
                BorderBrush = Brushes.White,
                Padding = new Thickness(20)
            };

            StackPanel stackPanel = new StackPanel()
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            TextBlock textBlock = new TextBlock()
            {
                Text = message,
                Foreground = Brushes.White,
                FontSize = 20,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 20)
            };

            Button okButton = new Button()
            {
                Content = "הבנתי", // Setting to Hebrew for "Got it" / "OK" since messages are in Hebrew
                Width = 100,
                Height = 30,
                FontSize = 16,
                Background = Brushes.White,
                Foreground = Brushes.DarkRed
            };

            okButton.Click += (s, e) =>
            {
                msgWindow.Close();
            };

            msgWindow.Closed += (s, e) =>
            {
                tcs.TrySetResult(true);
            };

            stackPanel.Children.Add(textBlock);
            stackPanel.Children.Add(okButton);
            border.Child = stackPanel;
            msgWindow.Content = border;

            PositionPopup(msgWindow);

            msgWindow.Show();

            return tcs.Task;
        }

        // CLUE DIALOG METHODS
        // ------------------------

        private async Task<bool> ApplyShieldToBlock(int blockPosition)
        {
            if (_appConfig == null)
                return false;

            if (blockPosition < 0 || blockPosition > 49)
            {
                Console.WriteLine($"[SHIELD] Invalid block position: {blockPosition}");
                return false;
            }

            int col = blockPosition / 5;
            int row = blockPosition % 5;

            // Ensure cell was not destroyed and contains a ship part (not empty water)
            if (_gameBoard[row][col] != destroyedShipPart && _gameBoard[row][col] != " ")
            {
                _gameBoard[row][col] = shieldPart;

                // Close active shield window if it was opened
                if (_activeShieldWindow != null)
                {
                    try
                    {
                        _activeShieldWindow.Close();
                    }
                    catch { }
                    _activeShieldWindow = null;
                }

                string orangeLedCommand = "{\"Anims\":{\"0\":{\"Name\":\"Sq" + blockPosition.ToString() + "\",\"Params\":{\"Paintr\":{\"statClr\":{\"red\":255,\"grn\":165,\"blu\":0}},\"Act\":\"run\"}}}}";
                await _mqttService.PublishAsync(_appConfig.MqttTopics["Led"], orangeLedCommand);
                Console.WriteLine($"[SHIELD] Successfully applied shield to block {blockPosition} (row {row}, col {col})");
                return true;
            }

            Console.WriteLine($"[SHIELD] Cannot apply shield to block {blockPosition}: cell content is '{_gameBoard[row][col]}'");
            return false;
        }

        private async Task OpenShieldClueDialogAsync()
        {
            if (_appConfig == null)
                throw new Exception("AppConfig is null");

            ShieldClueWindow shieldClue = new ShieldClueWindow(_gameBoard);
            _activeShieldWindow = shieldClue;
            PositionPopup(shieldClue);
            shieldClue.Topmost = true;

            try
            {
                shieldClue.Show();
                Point? selectedPoint = await shieldClue.WaitForSelectionAsync();

                if (selectedPoint.HasValue && selectedPoint.Value.X >= 0 && selectedPoint.Value.Y >= 0)
                {
                    System.Windows.Point p = selectedPoint.Value;
                    int r = (int)p.X;
                    int c = (int)p.Y;

                    int blockPosition = (c * 5) + r;
                    await ApplyShieldToBlock(blockPosition);
                }
            }
            finally
            {
                _activeShieldWindow = null;
            }
        }

        private async void OpenStrategyClueDialog()
        {
            int duration = _appConfig?.StrategyClueDurationSeconds ?? 3;
            await ShowMessageWithOkButtonAsync($"לוויני ריגול מופעלים\nברגע שתלחצו על הכפתור ייחשף בפניכם לוח הצוללות של היריב למשך {duration} שניות בלבד");

            SpyBoardWindow spyWindow = new SpyBoardWindow(_enemyBoard);
            PositionPopup(spyWindow);

            spyWindow.Show();

            await Task.Delay(duration * 1000);

            spyWindow.Close();
        }

        private bool IsMyShipAlive(int blockID_0Based, string[][] board)
        {
            foreach (var ship in _myShips)
            {
                if (ship != null && ship.Contains(blockID_0Based))
                {
                    foreach (int partID_0Based in ship)
                    {
                        int c = partID_0Based / 5;
                        int r = partID_0Based % 5;
                        if (board[r][c] != destroyedShipPart)
                        {
                            return true;
                        }
                    }
                    return false;
                }
            }
            return false;
        }

        private async Task OpenFixShipPartClueDialog()
        {
            bool hasDestroyedParts = false;
            for (int r = 0; r < _gameBoard.Length; r++)
            {
                for (int c = 0; c < _gameBoard[r].Length; c++)
                {
                    if (_gameBoard[r][c] == destroyedShipPart)
                    {
                        int blockID = c * 5 + r;
                        if (IsMyShipAlive(blockID, _gameBoard))
                        {
                            hasDestroyedParts = true;
                            break;
                        }
                    }
                }
                if (hasDestroyedParts) break;
            }

            if (!hasDestroyedParts)
            {
                FixImage.Visibility = Visibility.Visible;
                FixMark.BorderBrush = Brushes.White;
                await ShowMessageWithOkButtonAsync($"מדליון תיקון הופעל\nאין ברשותכם כרגע חלק הרוס באף מהצוללות\nלאחר לחיצה על אישור תישמר לכם האפשרות לתיקון בשלב מאוחר יותר");
                await AnimateFixClueToPosition();
                return;
            }

            ShowTemporaryMessage("הופעלה פעולת תיקון חלקי בצוללת\nבחרו חלק ספינה פגוע\n!לתיקון מיידי");

            // We pass the gameBoard so the window knows which parts are 'destroyed'
            FixShipWindow fixWindow = new FixShipWindow(_gameBoard, _myShips);
            PositionPopup(fixWindow);

            // Wait for the user to pick a block
            if (fixWindow.ShowDialog() == true)
            {
                int blockID = fixWindow.SelectedBlockID;
                _repairedBlocks.Add(blockID);
                int c = (blockID) / 5;
                int r = (blockID) % 5;

                _gameBoard[r][c] = shipPart;
                string greenLedCommand = "{\"Anims\":{\"0\":{\"Name\":\"Sq" + blockID.ToString() + "\",\"Params\":{\"Paintr\":{\"statClr\":{\"red\":0,\"grn\":255,\"blu\":0}},\"Act\":\"run\"}}}}";
                await _mqttService.PublishAsync(_appConfig.MqttTopics["Led"], greenLedCommand);
                await _mqttService.PublishAsync(_appConfig.MqttTopics["EnemyTeamTablet"], $"fix|{blockID}");
                await _mqttService.PublishAsync(_appConfig.MqttTopics["EnemyTeam"], $"u|0,{blockID},repair");
            }
            else
            {
                // User closed the window without selecting a part, restore the clue
                FixImage.Visibility = Visibility.Visible;
                FixMark.BorderBrush = Brushes.White;
            }
        }

        private void FixMark_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (FixImage.Visibility == Visibility.Visible)
            {
                FixImage.Visibility = Visibility.Collapsed;
                FixMark.BorderBrush = Brushes.Black;
                _ = OpenFixShipPartClueDialog();
            }
        }

        // EVENT HANDLERS
        // ------------------------

        private void InstructionVideo_MediaEnded(object sender, RoutedEventArgs e)
        {
            InstructionVideo.Visibility = Visibility.Collapsed;
            InstructionVideo.Close();
            StandbyImage.Visibility = Visibility.Collapsed;
            beforePlacementImage.Visibility = Visibility.Visible;
        }

        private void InstructionVideoFailed(object sender, ExceptionRoutedEventArgs e)
        {
            Console.WriteLine($"InstructionVideo Failed: {e.ErrorException.Message}");
        }

        private async void PlacementVideoPlayer_MediaEnded(object sender, RoutedEventArgs e)
        {
            _isPlacementTimerRunning = false;
            PlacementVideoPlayer.Stop();
            PlacementVideoPlayer.Visibility = Visibility.Collapsed;
            _allPlacementVideosDone = true;

            if (_occupiedPositions.Count >= _totalExpectedParts)
            {
                await FinalizeBoard();
            }
            else
            {
                // Not enough parts yet — show error image and wait for more block messages
                notEnoughShipsImage.Visibility = Visibility.Visible;
                await _mqttService.PublishAsync(_appConfig.MqttTopics["PluginTopic"], _appConfig.PlacementErrorMessage);
            }
        }
        
        private void CaptainVideoElement_MediaEnded(object sender, RoutedEventArgs e)
        {
            CaptainVideoElement.Stop();
            CaptainVideoElement.Visibility = Visibility.Collapsed;

            // Restore hidden windows
            foreach (var window in _hiddenWindowsByCaptainVideo)
            {
                window.Visibility = Visibility.Visible;
                window.Activate();
                window.Focus();
            }
            _hiddenWindowsByCaptainVideo.Clear();
        }

        // Key Down Event Handler (for testing purposes of mqtt messages recieve
        private async void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (_appConfig == null)
                throw new Exception("AppConfig is null");

            switch (e.Key)
            {
                case Key.S:
                    await _mqttService.PublishAsync(_appConfig.MqttTopics["PlayFlow"], "run");
                    break;

                case Key.R:
                    await _mqttService.PublishAsync(_appConfig.MqttTopics["PlayFlow"], "ACTION,reset@");
                    break;

                case Key.Space:
                    await _mqttService.PublishAsync(_appConfig.MqttTopics["PlayFlow"], "skip");
                    break;

                case Key.A:
                    await _mqttService.PublishAsync(_appConfig.MqttTopics["PlayFlow"], "placement_ships");
                    break;

                case Key.Escape:
                    this.Close();
                    break;

                case Key.F12:
                    // Control Panel was moved to a standalone web app
                    break;
            }
        }

        // -------- NEW FUNCTION
        private bool TryParseExtraTime(string message, out double minutes)
        {
            minutes = 0;
            if (string.IsNullOrWhiteSpace(message))
                return false;

            string numPart = string.Empty;
            if (message.StartsWith("Extra-", StringComparison.OrdinalIgnoreCase))
                numPart = message.Substring("Extra-".Length);
            else if (message.StartsWith("Extra:", StringComparison.OrdinalIgnoreCase))
                numPart = message.Substring("Extra:".Length);
            else if (message.StartsWith("Extra_", StringComparison.OrdinalIgnoreCase))
                numPart = message.Substring("Extra_".Length);
            else
                return false;

            // Strip any surrounding quotes or whitespace (e.g. Extra-"2" or Extra-2)
            numPart = numPart.Trim().Trim('"', '\'', ' ');
            return double.TryParse(numPart, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out minutes) && minutes > 0;
        }

        // -------- NEW FUNCTION
        private void AddExtraTime(double minutes)
        {
            if (minutes <= 0)
                return;

            _time = _time.Add(TimeSpan.FromMinutes(minutes));

            int totalMinutes = (int)_time.TotalMinutes;
            TimerText.Text = $"{totalMinutes:D2}:{_time.Seconds:D2}";

            if (_time.TotalSeconds > 30)
            {
                TimerText.Foreground = Brushes.White;
            }

            // If timer was stopped because time ran out, resume it if the game is active
            if (!_gameTimer.IsEnabled && InitialScreen.Visibility == Visibility.Collapsed && _time > TimeSpan.Zero)
            {
                _gameTimer.Start();
            }

            Console.WriteLine($"[EXTRA TIME] Added {minutes} minutes. New timer: {TimerText.Text}");
        }

        private async void GameTimer_Tick(object sender, EventArgs e)
        {
            if (_appConfig == null)
                throw new Exception("AppConfig is null");

            if (_time <= TimeSpan.Zero)
            {
                _gameTimer.Stop();
                TimerText.Text = "00:00";
                string fleetTime = _fleetDestroyedTime.HasValue ? _fleetDestroyedTime.Value.TotalSeconds.ToString() : "-1";
                string lastScore = _lastScoreTime.HasValue ? _lastScoreTime.Value.TotalSeconds.ToString() : "-1";
                await _mqttService.PublishAsync(_appConfig.MqttTopics["EnemyTeam"], $"score:{_currentScore}:{fleetTime}:{lastScore}");

                // MOCK enemy score for testing End Game UI
                // int mockEnemyScore = 15; 
                // _ = SendEndGameResultAsync(mockEnemyScore);
            }
            else
            {
                _time = _time.Add(TimeSpan.FromSeconds(-1));
                // Format as MM:SS (supports > 59 minutes too)
                int totalMinutes = (int)_time.TotalMinutes;
                TimerText.Text = $"{totalMinutes:D2}:{_time.Seconds:D2}";

                if (_time.TotalSeconds <= 30 && _time.TotalSeconds > 0)
                {
                    TimerText.Foreground = Brushes.Red;
                    
                    var scaleXAnim = new DoubleAnimation(1.2, 1.0, TimeSpan.FromSeconds(0.5));
                    scaleXAnim.EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut };
                    var scaleYAnim = new DoubleAnimation(1.2, 1.0, TimeSpan.FromSeconds(0.5));
                    scaleYAnim.EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut };
                    
                    TimerScale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnim);
                    TimerScale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnim);
                }
            }
        }

        private async Task SendEndGameResultAsync(int enemyTeamScore, TimeSpan? enemyFleetDestroyedTime, TimeSpan? enemyLastScoreTime)
        {
            if (_appConfig == null)
                throw new Exception("AppConfig is null");

            // Determine result: if scores are tied, use fleet destroyed time as tiebreaker
            // The team whose fleet was destroyed sooner (more remaining time on clock) loses
            bool isWin;
            bool isLose;
            bool isTie;

            if (_currentScore != enemyTeamScore)
            {
                isWin = _currentScore > enemyTeamScore;
                isLose = _currentScore < enemyTeamScore;
                isTie = false;
            }
            else
            {
                // Scores are equal — tiebreaker by fleet destroyed time
                // Higher remaining time = fleet destroyed earlier in the game = loses
                if (_fleetDestroyedTime.HasValue && !enemyFleetDestroyedTime.HasValue)
                {
                    // Only our fleet was destroyed — we lose
                    isWin = false; isLose = true; isTie = false;
                }
                else if (!_fleetDestroyedTime.HasValue && enemyFleetDestroyedTime.HasValue)
                {
                    // Only enemy fleet was destroyed — we win
                    isWin = true; isLose = false; isTie = false;
                }
                else if (_fleetDestroyedTime.HasValue && enemyFleetDestroyedTime.HasValue && _fleetDestroyedTime.Value != enemyFleetDestroyedTime.Value)
                {
                    // Both fleets destroyed at different times
                    if (_fleetDestroyedTime.Value > enemyFleetDestroyedTime.Value)
                    {
                        isWin = false; isLose = true; isTie = false;
                    }
                    else
                    {
                        isWin = true; isLose = false; isTie = false;
                    }
                }
                else
                {
                    // True tie on fleet destroyed (either both null, or both exact same time)
                    // Tiebreaker 2: Who reached the score FIRST?
                    // Higher remaining time = reached the score earlier = WINS!
                    if (_lastScoreTime.HasValue && !enemyLastScoreTime.HasValue)
                    {
                        isWin = true; isLose = false; isTie = false;
                    }
                    else if (!_lastScoreTime.HasValue && enemyLastScoreTime.HasValue)
                    {
                        isWin = false; isLose = true; isTie = false;
                    }
                    else if (_lastScoreTime.HasValue && enemyLastScoreTime.HasValue)
                    {
                        if (_lastScoreTime.Value > enemyLastScoreTime.Value)
                        {
                            // We reached the score earlier (higher remaining time)
                            isWin = true; isLose = false; isTie = false;
                        }
                        else if (_lastScoreTime.Value < enemyLastScoreTime.Value)
                        {
                            isWin = false; isLose = true; isTie = false;
                        }
                        else
                        {
                            // Exactly the same time
                            isWin = false; isLose = false; isTie = true;
                        }
                    }
                    else
                    {
                        // Neither scored (0-0 tie)
                        isWin = false; isLose = false; isTie = true;
                    }
                }
            }

            // Publish result to plugin
            if (_appConfig.MqttTopics["MessagesReceive"] == "Blue_pc_out")
            {
                if (isTie)
                    await _mqttService.PublishAsync(_appConfig.MqttTopics["PluginTopic"], _appConfig.TieMessage);
                else if (isWin)
                    await _mqttService.PublishAsync(_appConfig.MqttTopics["PluginTopic"], _appConfig.WinMessage);
                else
                    await _mqttService.PublishAsync(_appConfig.MqttTopics["PluginTopic"], _appConfig.LoseMessage);
            }

            // Show transition image before the final result
            TransitionImage.Visibility = Visibility.Visible;
            await Task.Delay(TimeSpan.FromSeconds(_appConfig.TransitionDurationSeconds));
            TransitionImage.Visibility = Visibility.Collapsed;

            if (isWin)
            {
                WinImage.Visibility = Visibility.Visible;
            }
            else
            {
                LoseImage.Visibility = Visibility.Visible;
            }
        }
        
        // -------- NEW FUNCTION
        private void SetLanguageToEnglish(bool isEnglish)
        {
            _isEnglish = isEnglish;
            string prefix = isEnglish ? "/resources/eng/" : "/resources/";
            
            Dispatcher.Invoke(() =>
            {
                try {
                    bgImage.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "bg.jpg", System.UriKind.Relative));
                    opacityImage.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "redScreen.jpg", System.UriKind.Relative));
                    borderImage.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "border.png", System.UriKind.Relative));
                    FixImage.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "repair.png", System.UriKind.Relative));
                    afterPlacementImage.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "closegrid.png", System.UriKind.Relative));
                    notEnoughShipsImage.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "ExclamationMark.png", System.UriKind.Relative));
                    beforePlacementImage.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "opengrid.jpg", System.UriKind.Relative));
                    StandbyImage.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "startImage.jpg", System.UriKind.Relative));
                    TransitionImage.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "transitionImage.jpg", System.UriKind.Relative));
                    WinImage.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "win.jpg", System.UriKind.Relative));
                    LoseImage.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "lose.jpg", System.UriKind.Relative));
                    FixClueAnimOverlay.Source = new System.Windows.Media.Imaging.BitmapImage(new System.Uri(prefix + "repair.png", System.UriKind.Relative));

                    string mediaPrefix = isEnglish ? "resources/eng/" : "resources/";
                    InstructionVideo.Source = new System.Uri(mediaPrefix + "Instructions.mp4", System.UriKind.Relative);
                    if (CaptainVideoElement != null)
                    {
                        CaptainVideoElement.Source = new System.Uri(mediaPrefix + "CaptainVideo.mp4", System.UriKind.Relative);
                    }
                } catch (Exception ex) {
                    Console.WriteLine("Error setting language: " + ex.Message);
                }
            });
        }

        private void ResetApp()
        {
            try
            {
                string exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName!;
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = exePath,
                    UseShellExecute = true
                });
                Application.Current.Shutdown();

            }
            catch (Exception ex)
            {
                Application.Current.Shutdown();
                MessageBox.Show("Error restarting application: " + ex.Message);
            }
        }

        private async Task StartPeriodicSender()
        {
            if (_appConfig == null)
                throw new Exception("AppConfig is null");

            while (_keepSending)
            {
                try
                {
                    if (_mqttService != null)
                    {
                        await _mqttService.PublishAsync(_appConfig.MqttTopics["I_am_alive"], 
                            _appConfig.MqttMessages["I_am_alive"]);
                    }

                    await Task.Delay(10000); // 10 seconds
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Background send failed: {ex.Message}");
                    await Task.Delay(5000); // Wait a bit before retrying
                }
            }
        }

        // -----------------------------------------------------------------------------------------
        // XAML Altering Extra functions and features
        
        // -------- NEW FUNCTION
        private Task FadeVisibilityAsync(UIElement element, Visibility targetVisibility, double durationSeconds = 0.5)
        {
            var tcs = new TaskCompletionSource<bool>();
            
            if (targetVisibility == Visibility.Visible)
            {
                if (element.Visibility == Visibility.Visible && element.Opacity == 1)
                {
                    tcs.SetResult(true);
                    return tcs.Task;
                }
                
                element.Opacity = 0;
                element.Visibility = Visibility.Visible;
                var anim = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(durationSeconds));
                anim.Completed += (s, e) => tcs.SetResult(true);
                element.BeginAnimation(UIElement.OpacityProperty, anim);
            }
            else
            {
                if (element.Visibility != Visibility.Visible)
                {
                    element.Visibility = targetVisibility;
                    tcs.SetResult(true);
                    return tcs.Task;
                }
                
                var anim = new DoubleAnimation(element.Opacity, 0, TimeSpan.FromSeconds(durationSeconds));
                anim.Completed += (s, e) =>
                {
                    element.Visibility = targetVisibility;
                    tcs.SetResult(true);
                };
                element.BeginAnimation(UIElement.OpacityProperty, anim);
            }
            return tcs.Task;
        }
        
        // -------- NEW FUNCTION
        private async Task AnimateFixClueToPosition()
        {
            // Reset transforms
            FixClueScale.ScaleX = 1;
            FixClueScale.ScaleY = 1;
            FixClueTranslate.X = 0;
            FixClueTranslate.Y = 0;

            // Show overlay at center of screen
            FixClueAnimOverlay.Visibility = Visibility.Visible;

            // Force layout so we can calculate positions
            FixClueAnimOverlay.UpdateLayout();

            // Calculate target position: FixMark's position relative to the root grid
            // The root grid is 2560x1440, overlay starts centered (1280, 720)
            GeneralTransform transform = FixMark.TransformToAncestor((Visual)FixClueAnimOverlay.Parent);
            Point fixMarkPos = transform.Transform(new Point(FixMark.ActualWidth / 2, FixMark.ActualHeight / 2));

            // The overlay image is centered, so its center is at (1280, 720)
            double targetX = fixMarkPos.X - 1280;
            double targetY = fixMarkPos.Y - 720;

            // Target scale: shrink to roughly the size of the FixMark cell
            double targetScaleX = FixMark.ActualWidth / 400.0;
            double targetScaleY = FixMark.ActualHeight / 400.0;
            double targetScale = Math.Min(targetScaleX, targetScaleY);

            TimeSpan holdDuration = TimeSpan.FromSeconds(0.6);
            TimeSpan animDuration = TimeSpan.FromSeconds(0.8);
            TimeSpan totalDuration = holdDuration + animDuration;

            var storyboard = new Storyboard();

            // Scale X animation: hold at 1 then shrink
            var scaleXAnim = new DoubleAnimationUsingKeyFrames();
            scaleXAnim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(holdDuration)));
            scaleXAnim.KeyFrames.Add(new EasingDoubleKeyFrame(targetScale, KeyTime.FromTimeSpan(totalDuration),
                new CubicEase { EasingMode = EasingMode.EaseInOut }));
            Storyboard.SetTarget(scaleXAnim, FixClueAnimOverlay);
            Storyboard.SetTargetProperty(scaleXAnim, new PropertyPath("RenderTransform.Children[0].ScaleX"));
            storyboard.Children.Add(scaleXAnim);

            // Scale Y animation: hold at 1 then shrink
            var scaleYAnim = new DoubleAnimationUsingKeyFrames();
            scaleYAnim.KeyFrames.Add(new LinearDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(holdDuration)));
            scaleYAnim.KeyFrames.Add(new EasingDoubleKeyFrame(targetScale, KeyTime.FromTimeSpan(totalDuration),
                new CubicEase { EasingMode = EasingMode.EaseInOut }));
            Storyboard.SetTarget(scaleYAnim, FixClueAnimOverlay);
            Storyboard.SetTargetProperty(scaleYAnim, new PropertyPath("RenderTransform.Children[0].ScaleY"));
            storyboard.Children.Add(scaleYAnim);

            // Translate X animation: hold at 0 then move
            var translateXAnim = new DoubleAnimationUsingKeyFrames();
            translateXAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(holdDuration)));
            translateXAnim.KeyFrames.Add(new EasingDoubleKeyFrame(targetX, KeyTime.FromTimeSpan(totalDuration),
                new CubicEase { EasingMode = EasingMode.EaseInOut }));
            Storyboard.SetTarget(translateXAnim, FixClueAnimOverlay);
            Storyboard.SetTargetProperty(translateXAnim, new PropertyPath("RenderTransform.Children[1].X"));
            storyboard.Children.Add(translateXAnim);

            // Translate Y animation: hold at 0 then move
            var translateYAnim = new DoubleAnimationUsingKeyFrames();
            translateYAnim.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(holdDuration)));
            translateYAnim.KeyFrames.Add(new EasingDoubleKeyFrame(targetY, KeyTime.FromTimeSpan(totalDuration),
                new CubicEase { EasingMode = EasingMode.EaseInOut }));
            Storyboard.SetTarget(translateYAnim, FixClueAnimOverlay);
            Storyboard.SetTargetProperty(translateYAnim, new PropertyPath("RenderTransform.Children[1].Y"));
            storyboard.Children.Add(translateYAnim);

            var tcs = new TaskCompletionSource<bool>();
            storyboard.Completed += (s, e) =>
            {
                FixClueAnimOverlay.Visibility = Visibility.Collapsed;
                tcs.SetResult(true);
            };

            storyboard.Begin();
            await tcs.Task;
        }
        
        // -------- NEW FUNCTION
        private void PositionPopup(Window popup)
        {
            popup.WindowStartupLocation = WindowStartupLocation.Manual;
            popup.Left = -20000;
            popup.Top = -20000;

            int assignedSlot = 0;

            popup.Loaded += (s, e) =>
            {
                double screenWidth = SystemParameters.PrimaryScreenWidth;
                double screenHeight = SystemParameters.PrimaryScreenHeight;
                
                double left = (screenWidth - popup.ActualWidth) / 2;
                double top = (screenHeight - popup.ActualHeight) / 2;

                // Find first available slot
                while (_occupiedPopupSlots.Contains(assignedSlot))
                {
                    assignedSlot++;
                }
                _occupiedPopupSlots.Add(assignedSlot);

                if (assignedSlot > 0)
                {
                    left += assignedSlot * (popup.ActualWidth + 20);
                }

                popup.Left = left;
                popup.Top = top;
            };

            popup.Closed += (s, e) =>
            {
                _occupiedPopupSlots.Remove(assignedSlot);
            };
        }

    }
}