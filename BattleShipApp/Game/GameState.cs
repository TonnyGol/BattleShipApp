namespace BattleShipApp.Game
{
    // Everything that describes the current game, with no screen code in it.
    // Block ids run down a column: column = id / 5, row = id % 5.
    internal class GameState
    {
        // CLOCK & SCORE
        // ------------------------

        public TimeSpan Time { get; set; }                  // clock left
        public int Score { get; private set; }
        public TimeSpan? LastScoreTime { get; private set; }
        public TimeSpan? FleetDestroyedTime { get; set; }

        public void AddScore(int points)
        {
            Score += points;
            LastScoreTime = Time;
        }

        // BOARDS & SHIPS
        // ------------------------

        public string[][] MyBoard { get; set; } = NewBoard();
        public string[][] EnemyBoard { get; set; } = NewBoard();
        public List<int>[] MyShips { get; } = Enumerable.Range(0, 5).Select(_ => new List<int>()).ToArray();
        public List<int>[] EnemyShips { get; set; } = new List<int>[5];

        public HashSet<int> RepairedBlocks { get; } = new();
        public HashSet<int> EnemyRepairedBlocks { get; } = new();

        private static string[][] NewBoard() =>
            Enumerable.Range(0, 5).Select(_ => Enumerable.Repeat(Cell.Water, 10).ToArray()).ToArray();

        public void SetShip(int blockPosition, bool present)
        {
            int col = blockPosition / 5;
            int row = blockPosition % 5;

            if (row >= 0 && row < MyBoard.Length && col >= 0 && col < MyBoard[0].Length)
                MyBoard[row][col] = present ? Cell.Ship : Cell.Water;
        }

        // The ship holding this block still has a part that isn't destroyed.
        public bool IsMyShipAlive(int block)
        {
            foreach (var ship in MyShips)
            {
                if (ship != null && ship.Contains(block))
                    return ship.Any(part => MyBoard[part % 5][part / 5] != Cell.Destroyed);
            }
            return false;
        }

        // A destroyed part that belongs to a ship that is still afloat can be repaired.
        public bool HasRepairablePart()
        {
            for (int r = 0; r < MyBoard.Length; r++)
                for (int c = 0; c < MyBoard[r].Length; c++)
                    if (MyBoard[r][c] == Cell.Destroyed && IsMyShipAlive(c * 5 + r))
                        return true;
            return false;
        }

        // The enemy ship that was just hit, if every part of it is now destroyed.
        public List<int>? SunkEnemyShip(int hitBlock)
        {
            foreach (var ship in EnemyShips)
            {
                if (ship != null && ship.Contains(hitBlock))
                    return ship.All(part => EnemyBoard[part % 5][part / 5] == Cell.Destroyed) ? ship : null;
            }
            return null;
        }

        // PLACEMENT
        // ------------------------

        public int CurrentShipIndex { get; set; }
        public bool AllPlacementVideosDone { get; set; }
        public bool BoardFinalized { get; set; }
        public HashSet<int> OccupiedPositions { get; } = new();

        public void AssignShips(List<List<int>> ships)
        {
            for (int i = 0; i < MyShips.Length; i++)
                MyShips[i] = i < ships.Count ? ships[i] : new List<int>();
        }

        public void AutoFillForTesting()
        {
            MyShips[0] = new List<int> { 0, 1, 2, 3, 4 }; // Size 5
            MyShips[1] = new List<int> { 5, 6, 7, 8 };    // Size 4
            MyShips[2] = new List<int> { 10, 11, 12 };    // Size 3
            MyShips[3] = new List<int> { 15, 16, 17 };    // Size 3
            MyShips[4] = new List<int> { 20, 21 };        // Size 2

            foreach (var ship in MyShips)
                foreach (int blockId in ship)
                    SetShip(blockId, true);

            CurrentShipIndex = 5;
        }

        // CLUES
        // ------------------------

        public bool ShieldClueActive { get; set; } = true;
        public bool StrategyClueActive { get; set; } = true;
        public bool FixClueActive { get; set; } = true;
    }
}
