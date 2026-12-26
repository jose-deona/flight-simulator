using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace FlightSimulator.Online
{
    /// <summary>
    /// Connects players over the internet through Unity Relay. The players' computers never talk to each
    /// other directly, so nobody has to open ports on their router and nobody sees the others' address.
    /// A session gives the game its code. Players are anonymous: there is no account to create.
    ///
    /// It needs the project linked to Unity Cloud (Project Settings, Services).
    /// </summary>
    public sealed class RelayConnector : IMatchConnector
    {
        private ISession session;

        public async Task<string> HostAsync(int maxPlayers)
        {
            try
            {
                await SignInAsync();

                // Private: it can only be found with the code.
                SessionOptions options = new SessionOptions { MaxPlayers = maxPlayers, IsPrivate = true }.WithRelayNetwork();
                IHostSession hosted = await MultiplayerService.Instance.CreateSessionAsync(options);
                session = hosted;
                return hosted.Code;
            }
            catch (Exception reason)
            {
                throw Explain(reason);
            }
        }

        public async Task JoinAsync(string code)
        {
            try
            {
                await SignInAsync();
                session = await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
            }
            catch (Exception reason)
            {
                throw Explain(reason);
            }
        }

        public async Task LeaveAsync()
        {
            ISession left = session;
            session = null;
            if (left == null)
            {
                return;
            }

            // When the host goes there is no game left, so its code must stop working.
            if (left.IsHost)
            {
                await left.AsHost().DeleteAsync();
            }
            else
            {
                await left.LeaveAsync();
            }
        }

        private static async Task SignInAsync()
        {
            if (string.IsNullOrEmpty(Application.cloudProjectId))
            {
                throw new OnlineException("ONLINE PLAY IS NOT SET UP: THE PROJECT IS NOT LINKED TO UNITY CLOUD");
            }

            if (UnityServices.State != ServicesInitializationState.Initialized)
            {
                await UnityServices.InitializeAsync(new InitializationOptions().SetProfile(Profile()));
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        /// <summary>
        /// Name this copy of the game signs in with. Two copies on the same computer would share it and be
        /// taken for the same player, so each player of the editor has its own, from its folder.
        /// </summary>
        private static string Profile()
        {
            return Application.isEditor ? $"editor-{(uint)Animator.StringToHash(Application.dataPath)}" : "player";
        }

        private static OnlineException Explain(Exception reason)
        {
            if (reason is OnlineException known)
            {
                return known;
            }

            string message = "COULD NOT CONNECT. CHECK YOUR INTERNET CONNECTION AND TRY AGAIN";
            if (reason is SessionException failed)
            {
                message = failed.Error switch
                {
                    SessionError.SessionNotFound => "THERE IS NO GAME WITH THAT CODE",
                    SessionError.InvalidSessionIdentifier => "THERE IS NO GAME WITH THAT CODE",
                    SessionError.InvalidParameter => "THERE IS NO GAME WITH THAT CODE",
                    SessionError.SessionDeleted => "THAT GAME IS OVER",
                    SessionError.Forbidden => "THAT GAME IS FULL OR CLOSED",
                    SessionError.RateLimitExceeded => "TOO MANY TRIES. WAIT A FEW SECONDS",
                    _ => message,
                };
            }

            return new OnlineException(message, reason);
        }
    }
}
