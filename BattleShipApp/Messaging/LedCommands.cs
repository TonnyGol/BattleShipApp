namespace BattleShipApp.Messaging
{
    // JSON the LED controller expects: paint one square ("Sq<block>") a solid colour.
    internal static class LedCommands
    {
        public static string Red(int block) => Solid(block, 255, 0, 0);
        public static string Green(int block) => Solid(block, 0, 255, 0);
        public static string Orange(int block) => Solid(block, 255, 165, 0);

        private static string Solid(int block, int r, int g, int b) =>
            "{\"Anims\":{\"0\":{\"Name\":\"Sq" + block + "\",\"Params\":{\"Paintr\":{\"statClr\":{\"red\":" + r + ",\"grn\":" + g + ",\"blu\":" + b + "}},\"Act\":\"run\"}}}}";
    }
}
