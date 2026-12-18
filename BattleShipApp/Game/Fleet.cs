namespace BattleShipApp.Game
{
    // The ships every team places.
    internal static class Fleet
    {
        public static readonly int[] ShipSizes = { 5, 4, 3, 3, 2 };
        public static readonly int TotalParts = ShipSizes.Sum();
    }
}
