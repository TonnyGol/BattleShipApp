namespace BattleShipApp.Config
{
    public class AppConfig
    {
        public required string MqttBrokerIp { get; set; }
        public required Dictionary<string, string> MqttTopics { get; set; }
        public required Dictionary<string, string> MqttMessages { get; set; }
        public required string ClientIdPrefix { get; set; }
        public required Dictionary<string, string> Scores { get; set; }
        public int GameDurationMinutes { get; set; } = 5;
        public int StrategyClueDurationSeconds { get; set; } = 3;
        public string WinMessage { get; set; } = "win,ניצחון א[]";
        public string LoseMessage { get; set; } = "win,הפסד א[]";
        public string TieMessage { get; set; } = "win,תיקו א[]";
        public string PlacementErrorMessage { get; set; } = "play_music,A_SFX,Bad_mapping";
        public int PlacementVideoDurationSeconds { get; set; } = 20;
        public int TransitionDurationSeconds { get; set; } = 10;
        public int BoardCheckIntervalSeconds { get; set; } = 5;
    }
}
