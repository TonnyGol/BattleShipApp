using System.Diagnostics;
using System.Windows;

namespace BattleShipApp.Services
{
    internal static class AppRestarter
    {
        // Start a fresh copy of the game and close this one.
        public static void Restart()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = Process.GetCurrentProcess().MainModule!.FileName!,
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
    }
}
