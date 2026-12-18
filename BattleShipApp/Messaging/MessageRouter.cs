using System.Text.Json;

namespace BattleShipApp.Messaging
{
    internal record ScoreMessage(int Score, TimeSpan? FleetDestroyed, TimeSpan? LastScore);
    internal record EnemyUpdate(int Score, int Block, string Color);
    internal record BlockChange(int Block, bool Placed);

    // Reads the raw MQTT strings. Anything malformed returns false (or is skipped), so a bad message can't crash the game.
    internal static class MessageRouter
    {
        private const int BoardRows = 5, BoardCols = 10, BlockCount = BoardRows * BoardCols;

        // "score:{score}:{fleetDestroyedSeconds}:{lastScoreSeconds}" - a missing or negative time means "never happened"
        public static bool TryParseScore(string message, out ScoreMessage result)
        {
            result = null!;
            string[] p = message.Replace("score:", "").Trim().Split(':');
            double fleet = -1, last = -1;
            if (!int.TryParse(p[0], out int score)
                || (p.Length > 1 && !double.TryParse(p[1], out fleet))
                || (p.Length > 2 && !double.TryParse(p[2], out last)))
                return false;

            result = new ScoreMessage(score,
                fleet >= 0 ? TimeSpan.FromSeconds(fleet) : null,
                last >= 0 ? TimeSpan.FromSeconds(last) : null);
            return true;
        }

        // "b|{board json}|{ships json}"
        public static bool TryParseBoard(string message, out string[][] board, out List<int>[] ships)
        {
            board = null!;
            ships = null!;
            try
            {
                string[] p = message.Substring(2).Split('|');
                board = JsonSerializer.Deserialize<string[][]>(p[0])!;
                ships = JsonSerializer.Deserialize<List<int>[]>(p[1])!;
                return board != null && ships != null && board.Length == BoardRows && board.All(r => r.Length == BoardCols);
            }
            catch (Exception ex) when (ex is JsonException or ArgumentException or IndexOutOfRangeException)
            {
                return false;
            }
        }

        // "f|5_12" - at most 2 attacked blocks
        public static bool TryParseAttack(string message, out int[] blocks)
        {
            blocks = [];
            if (message.Length < 3) return false;

            var list = new List<int>();
            foreach (string s in message.Substring(2).Split('_').Take(2))
            {
                if (!int.TryParse(s, out int block) || block < 0 || block >= BlockCount) return false;
                list.Add(block);
            }
            blocks = list.ToArray();
            return true;
        }

        // "u|5,12,green" - score, block, colour
        public static bool TryParseUpdate(string message, out EnemyUpdate update)
        {
            update = null!;
            if (message.Length < 3) return false;

            string[] p = message.Substring(2).Split(',');
            if (p.Length < 3 || !int.TryParse(p[0], out int score) || !int.TryParse(p[1], out int block)
                || block < 0 || block >= BlockCount)
                return false;

            update = new EnemyUpdate(score, block, p[2]);
            return true;
        }

        // "y12:n5:y7" - a block was put down (y) or lifted (n)
        public static IEnumerable<BlockChange> ParseBlocks(string message)
        {
            foreach (string raw in message.Split(':', StringSplitOptions.RemoveEmptyEntries))
            {
                string s = raw.Trim();
                if (s.Length == 0 || (s[0] != 'y' && s[0] != 'n')) continue;
                if (int.TryParse(s.TrimStart(s[0]), out int block) && block >= 0 && block < BlockCount)
                    yield return new BlockChange(block, s[0] == 'y');
            }
        }

        // "shield|12" or "shield:12"
        public static bool TryParseShield(string message, out int block)
        {
            block = -1;
            if (!message.StartsWith("shield|") && !message.StartsWith("shield:")) return false;

            string s = message.Contains('|') ? message.Split('|')[1] : message.Split(':')[1];
            return int.TryParse(s.Trim(), out block);
        }

        // "Extra-2", "Extra:2", "Extra_2" - minutes to add to the clock
        public static bool TryParseExtraTime(string message, out double minutes)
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

        // "english" -> true, "hebrew" / "normal" -> false
        public static bool TryParseLanguage(string message, out bool english)
        {
            string m = message.ToLower();
            english = m == "english";
            return english || m == "hebrew" || m == "normal";
        }
    }
}
