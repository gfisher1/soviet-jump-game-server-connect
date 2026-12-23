using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UdpKit;
using PlayFab.Internal;

namespace Sjg.ServerConnect
{
    /// <summary>Joining a self-hosted server, plus the matchmaking flow.</summary>
    internal static class Join
    {
        private static string Resolve(string host)
        {
            if (string.IsNullOrEmpty(host)) return host;
            System.Net.IPAddress parsed;
            if (System.Net.IPAddress.TryParse(host, out parsed)) return host;
            try
            {
                foreach (System.Net.IPAddress addr in System.Net.Dns.GetHostAddresses(host))
                    if (addr.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                        return addr.ToString();
            }
            catch (Exception e) { ServerConnectPlugin.Log.LogWarning("Could not resolve '" + host + "': " + e.Message); }
            return host;
        }

        internal static void JoinAddress(string host, int port)
        {
            try
            {
                if (string.IsNullOrEmpty(host) || port <= 0 || port > 65535)
                {
                    ServerConnectPlugin.Log.LogError("Invalid server address: " + host + ":" + port);
                    return;
                }
                string target = Resolve(host);
                ServerConnectPlugin.Log.LogInfo("Connecting to " + host + ":" + port);
                BoltPro.ConnectDirect(target, (ushort)port,
                    SingletonMonoBehaviour<PlayFabManager>.Instance?.CurrentPlayer?.CreateToken());
            }
            catch (Exception e)
            {
                ServerConnectPlugin.Log.LogError("Connect failed: " + e);
            }
        }

        internal static void JoinConfigured()
        {
            string addr = ServerConnectPlugin.DirectConnectAddress.Value;
            if (string.IsNullOrEmpty(addr)) { ServerConnectPlugin.Log.LogWarning("DirectConnectAddress is empty."); return; }
            int colon = addr.LastIndexOf(':');
            if (colon <= 0) { ServerConnectPlugin.Log.LogError("DirectConnectAddress must be host:port, got '" + addr + "'"); return; }
            int port;
            if (!int.TryParse(addr.Substring(colon + 1), out port)) { ServerConnectPlugin.Log.LogError("Bad port in DirectConnectAddress: '" + addr + "'"); return; }
            JoinAddress(addr.Substring(0, colon), port);
        }

        private const float MatchmakeTimeoutSeconds = 90f;
        private const float MatchmakeRetrySeconds = 5f;

        /// <summary>Join the best open server, retrying, else host a local bot match.</summary>
        internal static void Matchmake()
        {
            if (ServerConnectPlugin.Instance == null || !ServerConnectPlugin.HasApi)
            {
                Sjg.Auth.LocalMatchBridge.Host();
                return;
            }
            ServerConnectPlugin.Instance.StartCoroutine(MatchmakeRoutine());
        }

        private static IEnumerator MatchmakeRoutine()
        {
            float deadline = Time.realtimeSinceStartup + MatchmakeTimeoutSeconds;
            int attempt = 0;
            while (true)
            {
                attempt++;
                ServerBrowser.Refresh();
                float waited = 0f;
                while (ServerBrowser.Loading && waited < 8f) { waited += Time.unscaledDeltaTime; yield return null; }

                ServerInfo pick = ServerBrowser.Best();
                if (pick != null)
                {
                    ServerConnectPlugin.Log.LogInfo("Matchmaking: joining '" + (pick.name ?? "") + "' at " + pick.ip + ":" + pick.port);
                    JoinAddress(pick.ip, pick.port);
                    yield break;
                }

                float remaining = deadline - Time.realtimeSinceStartup;
                if (remaining <= 0f) break;
                ServerConnectPlugin.Log.LogInfo("Matchmaking: no open server (attempt " + attempt + "); retrying in " + MatchmakeRetrySeconds + "s.");
                yield return new WaitForSeconds(Mathf.Min(MatchmakeRetrySeconds, remaining));
            }
            ServerConnectPlugin.Log.LogInfo("Matchmaking: no open server; hosting a local bot match.");
            Sjg.Auth.LocalMatchBridge.Host();
        }
    }
}
