namespace BattleShipApp.Game
{
    internal enum AttackOutcome { Miss, Hit, ShieldAbsorbed, AlreadyDestroyed, None }

    // What an incoming attack does to a board. Block ids run down a column: column = id / 5, row = id % 5.
    internal static class AttackResolver
    {
        // Updates the board (a hit destroys the part, a shield is used up) and says what happened.
        public static AttackOutcome Resolve(string[][] board, int blockPosition)
        {
            int col = blockPosition / 5;
            int row = blockPosition % 5;

            switch (board[row][col])
            {
                case Cell.Ship:
                    board[row][col] = Cell.Destroyed;
                    return AttackOutcome.Hit;
                case Cell.Shield:
                    board[row][col] = Cell.Ship;
                    return AttackOutcome.ShieldAbsorbed;
                case Cell.Destroyed:
                    return AttackOutcome.AlreadyDestroyed;
                case Cell.Water:
                    return AttackOutcome.Miss;
                default:
                    return AttackOutcome.None;
            }
        }

        public static bool AnyShipRemaining(string[][] board) =>
            board.Any(row => row.Any(cell => cell == Cell.Ship || cell == Cell.Shield));
    }
}
