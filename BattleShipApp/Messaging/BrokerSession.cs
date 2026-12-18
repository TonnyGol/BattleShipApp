using System.Windows;
using BattleShipApp.Config;

namespace BattleShipApp.Messaging
{
    // Connects to the broker, listens on the game topics and keeps telling the others we are alive.
    internal class BrokerSession
    {
        private readonly MqttService _mqtt;
        private readonly AppConfig _config;

        public BrokerSession(MqttService mqtt, AppConfig config)
        {
            _mqtt = mqtt;
            _config = config;
        }

        public async Task StartAsync()
        {
            try
            {
                await _mqtt.ConnectAsync(_config.MqttBrokerIp, _config.ClientIdPrefix);
                foreach (string topic in new[] { "I_am_alive", "MessagesReceive", "PlayFlow", "BlockRecive", "PluginTopic" })
                    await _mqtt.SubscribeAsync(_config.MqttTopics[topic]);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error reading config or connecting: " + ex.Message);
            }

            _ = SendHeartbeatsAsync();
        }

        private async Task SendHeartbeatsAsync()
        {
            while (true)
            {
                try
                {
                    await _mqtt.PublishAsync(_config.MqttTopics["I_am_alive"], _config.MqttMessages["I_am_alive"]);
                    await Task.Delay(10000);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Background send failed: {ex.Message}");
                    await Task.Delay(5000);
                }
            }
        }
    }
}
