using System;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Connects two copies of the game on the same computer, without internet or Unity Cloud, to test
    /// the online game while working on it. There is only one game to join, so any code will do. The
    /// address and the port are those of the Unity Transport component.
    /// </summary>
    public sealed class LocalConnector : IMatchConnector
    {
        private const string Code = "LOCAL1";
        private const float LongestWait = 10f;

        private readonly NetworkManager network;

        public LocalConnector(NetworkManager network)
        {
            this.network = network;
        }

        public Task<string> HostAsync(int maxPlayers)
        {
            if (!network.StartHost())
            {
                throw new OnlineException("COULD NOT CREATE THE GAME. IS ANOTHER ONE OPEN ON THIS COMPUTER?");
            }

            return Task.FromResult(Code);
        }

        public async Task JoinAsync(string code)
        {
            bool started = network.StartClient();
            float giveUpAt = Time.realtimeSinceStartup + LongestWait;
            while (started && network != null && network.IsListening && !network.IsConnectedClient && Time.realtimeSinceStartup < giveUpAt)
            {
                await Awaitable.NextFrameAsync();
            }

            if (network == null || !network.IsConnectedClient)
            {
                throw new OnlineException("THERE IS NO GAME OPEN ON THIS COMPUTER");
            }
        }

        public Task LeaveAsync()
        {
            return Task.CompletedTask;
        }
    }
}
