using System.IO;
using System.Text.Json;
using System.Windows;

namespace BattleShipApp.Config
{
    internal static class ConfigLoader
    {
        // The game can't run without its config, so a bad file shows why and exits.
        public static AppConfig Load(string path = "config.json")
        {
            try
            {
                return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(path))
                    ?? throw new JsonException(path + " is empty");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Cannot load {path}: {ex.Message}", "BattleShipApp");
                Environment.Exit(1);
                throw;
            }
        }
    }
}
