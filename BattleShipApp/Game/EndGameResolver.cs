namespace BattleShipApp.Game
{
    internal enum GameResult { Win, Lose, Tie }

    // Decides who won. Times are the clock left when it happened, so a bigger value means "earlier in the game".
    internal static class EndGameResolver
    {
        public static GameResult Resolve(int myScore, TimeSpan? myFleetDestroyed, TimeSpan? myLastScore,
                                         int enemyScore, TimeSpan? enemyFleetDestroyed, TimeSpan? enemyLastScore)
        {
            if (myScore != enemyScore)
                return myScore > enemyScore ? GameResult.Win : GameResult.Lose;

            // Tie-break 1: the fleet destroyed earlier (more clock left) loses
            if (myFleetDestroyed.HasValue != enemyFleetDestroyed.HasValue)
                return myFleetDestroyed.HasValue ? GameResult.Lose : GameResult.Win;
            if (myFleetDestroyed.HasValue && myFleetDestroyed != enemyFleetDestroyed)
                return myFleetDestroyed > enemyFleetDestroyed ? GameResult.Lose : GameResult.Win;

            // Tie-break 2: who reached the final score first (more clock left) wins
            if (myLastScore.HasValue != enemyLastScore.HasValue)
                return myLastScore.HasValue ? GameResult.Win : GameResult.Lose;
            if (myLastScore.HasValue && myLastScore != enemyLastScore)
                return myLastScore > enemyLastScore ? GameResult.Win : GameResult.Lose;

            return GameResult.Tie;
        }
    }
}
