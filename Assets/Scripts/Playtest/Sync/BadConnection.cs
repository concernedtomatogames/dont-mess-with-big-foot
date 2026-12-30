using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Utilities;
using UnityEngine;

namespace DontMess.Playtest
{
    /// <summary>
    /// Makes the local connection as bad as a real one: "-latency 100" adds 100 ms to the round trip and "-loss 2" loses
    /// 2% of the packets in each direction. Give every instance the same numbers.
    /// </summary>
    sealed class BadConnection : INetworkStreamDriverConstructor
    {
        readonly uint sendDelay;
        readonly float loss;

        BadConnection(uint sendDelay, float loss)
        {
            this.sendDelay = sendDelay;
            this.loss = loss;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            LaunchOptions options = LaunchOptions.Current;
            int latency = options.GetInt("latency", 0);
            float loss = options.GetFloat("loss", 0f);
            if (latency > 0 || loss > 0f)
            {
                // Each side delays what it sends, so the round trip pays both halves.
                UnityTransport.s_DriverConstructor = new BadConnection((uint)latency / 2, loss);
            }
        }

        public void CreateDriver(
            UnityTransport transport,
            out NetworkDriver driver,
            out NetworkPipeline unreliableFragmentedPipeline,
            out NetworkPipeline unreliableSequencedFragmentedPipeline,
            out NetworkPipeline reliableSequencedPipeline)
        {
            NetworkSettings settings = transport.GetDefaultNetworkSettings();
            settings.WithNetworkSimulatorParameters(
                receivePacketLossPercent: loss, sendDelayMS: sendDelay, sendJitterMS: sendDelay / 5);
            driver = NetworkDriver.Create(new UDPNetworkInterface(), settings);
            transport.GetDefaultPipelineConfigurations(
                ref driver, out var unreliableFragmented, out var unreliableSequencedFragmented, out var reliableSequenced);
            unreliableFragmentedPipeline = driver.CreatePipeline(unreliableFragmented);
            unreliableSequencedFragmentedPipeline = driver.CreatePipeline(unreliableSequencedFragmented);
            reliableSequencedPipeline = driver.CreatePipeline(reliableSequenced);
        }
    }
}
