using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.Networking.Transport.Relay;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace DontMess
{
    /// <summary>
    /// The way to a match over the internet. Unity's servers give the host a code and pass the messages along, so nobody
    /// has to open ports. <see cref="Session"/> still starts and ends the match itself.
    /// </summary>
    public sealed class OnlineMatch : INetworkHandler
    {
        const int CodeLength = 6;

        readonly Func<RelayServerData, bool, bool> start;
        readonly CancellationTokenSource cancel = new();
        ISession match;

        /// <param name="start">Starts the network through the relay. The second value is true for the host.</param>
        public OnlineMatch(Func<RelayServerData, bool, bool> start)
        {
            this.start = start;
        }

        /// <summary>False until the project is linked to Unity Cloud, in Project Settings > Services.</summary>
        public static bool IsAvailable => Application.cloudProjectId.Length > 0;

        /// <summary>What friends write to join, or nothing if there is no match.</summary>
        public string Code => match != null ? match.Code : "";

        public static bool IsCode(string text) =>
            text != null && text.Trim().Length == CodeLength && text.Trim().All(one => one < 128 && char.IsLetterOrDigit(one));

        public Task<SessionEnd> Host() => Open(() => MultiplayerService.Instance.CreateSessionAsync(
            new SessionOptions { MaxPlayers = Session.MaxPlayers, IsPrivate = true }.WithRelayNetwork().WithNetworkHandler(this),
            cancel.Token));

        public Task<SessionEnd> Join(string code) => Open(() => MultiplayerService.Instance.JoinSessionByCodeAsync(
            code.Trim().ToUpperInvariant(), new JoinSessionOptions().WithNetworkHandler(this), cancel.Token));

        async Task<SessionEnd> Open<T>(Func<Task<T>> open) where T : ISession
        {
            try
            {
                // Without a project or a network it can fail at once, before whoever asked knows that it has started.
                await Task.Yield();
                cancel.Token.ThrowIfCancellationRequested();
                await SignIn();
                cancel.Token.ThrowIfCancellationRequested();
                match = await open();
                if (!cancel.IsCancellationRequested)
                {
                    return SessionEnd.None;
                }

                // It was too late to stop it.
                Close();
                return SessionEnd.Left;
            }
            catch (Exception) when (cancel.IsCancellationRequested)
            {
                return SessionEnd.Left;
            }
            catch (Exception problem)
            {
                // The player gets a sentence, and the log all of it.
                Debug.LogWarning("The match over the internet did not open: " + problem);
                return WhyNot(problem);
            }
        }

        static SessionEnd WhyNot(Exception problem)
        {
            if (problem is not SessionException known)
            {
                return SessionEnd.NoInternet;
            }

            return known.Error switch
            {
                SessionError.SessionNotFound or SessionError.InvalidSessionIdentifier => SessionEnd.WrongCode,
                // The package has no error of its own for this one. Its message comes from the server.
                SessionError.Unknown when known.Message.Contains("full", StringComparison.OrdinalIgnoreCase) => SessionEnd.Full,
                _ => SessionEnd.NoInternet,
            };
        }

        /// <summary>Without an account: Unity gives each computer an anonymous one.</summary>
        static async Task SignIn()
        {
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                var options = new InitializationOptions();
                // Two games on the same computer would be the same person, and nobody can join their own match.
                string profile = LaunchOptions.Current.Get("profile");
                if (profile.Length > 0)
                {
                    options.SetProfile(profile);
                }

                await UnityServices.InitializeAsync(options);
            }

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }
        }

        /// <summary>Tells Unity's servers that this computer is out. For the host, it closes the match.</summary>
        public async void Close()
        {
            cancel.Cancel();
            ISession old = match;
            match = null;
            if (old == null)
            {
                return;
            }

            try
            {
                // If the host only left, another player would become the host of a match that is over.
                await (old.IsHost ? old.AsHost().DeleteAsync() : old.LeaveAsync());
            }
            catch (Exception problem)
            {
                // Without a connection the servers notice by themselves.
                Debug.Log("Could not say goodbye to the match: " + problem.Message);
            }
        }

        Task INetworkHandler.StartAsync(NetworkConfiguration configuration) =>
            ((INetworkHandler)this).StartAsync(configuration, CancellationToken.None);

        Task INetworkHandler.StartAsync(NetworkConfiguration configuration, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (cancel.IsCancellationRequested || !start(configuration.RelayServerData, configuration.Role == NetworkRole.Host))
            {
                throw new SessionException("The network did not start", SessionError.NetworkManagerStartFailed, null);
            }

            return Task.CompletedTask;
        }

        // Session has already done it, or is about to.
        Task INetworkHandler.StopAsync() => Task.CompletedTask;
    }
}
