using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace Sjg.ServerConnect
{
    [Serializable]
    internal class ServerInfo
    {
        public string id;
        public string name;
        public string ip;
        public int port;
        public int players;
        public int maxPlayers;
        public string map;
        public string region;
        public string state;
        public bool @private;
        public bool password;
        public bool @static;
    }

    /// <summary>The server list, fetched from the backend's /servers endpoint.</summary>
    internal static class ServerBrowser
    {
        private static List<ServerInfo> _servers = new List<ServerInfo>();
        private static string _status = "not fetched yet";
        private static bool _loading;

        internal static void Refresh()
        {
            if (_loading) return;
            if (ServerConnectPlugin.Instance == null || !ServerConnectPlugin.HasApi) { _status = "no Server.ApiBaseUrl configured"; return; }
            ServerConnectPlugin.Instance.StartCoroutine(FetchRoutine());
        }

        internal static bool Loading => _loading;

        internal static ServerInfo Best()
        {
            ServerInfo best = null;
            foreach (ServerInfo s in _servers)
            {
                if (s == null || string.IsNullOrEmpty(s.ip) || s.port <= 0) continue;
                if (s.@static) continue;
                bool accepting = string.IsNullOrEmpty(s.state)
                    || string.Equals(s.state, "AcceptingPlayers", StringComparison.OrdinalIgnoreCase);
                if (!accepting) continue;
                if (s.maxPlayers > 0 && s.players >= s.maxPlayers) continue;
                if (best == null || s.players > best.players) best = s;
            }
            return best;
        }

        private static IEnumerator FetchRoutine()
        {
            _loading = true;
            using (UnityWebRequest req = UnityWebRequest.Get(ServerConnectPlugin.ApiUrl("servers")))
            {
                req.timeout = 6;
                yield return req.SendWebRequest();
                if (req.isNetworkError || req.isHttpError) _status = "error: " + req.error;
                else
                {
                    try
                    {
                        _servers = JsonConvert.DeserializeObject<List<ServerInfo>>(req.downloadHandler.text) ?? new List<ServerInfo>();
                        _status = _servers.Count + " server(s)";
                    }
                    catch (Exception e) { _status = "bad response: " + e.Message; }
                }
            }
            _loading = false;
        }

        internal static List<string> Describe()
        {
            var lines = new List<string> { "status: " + _status };
            for (int i = 0; i < _servers.Count; i++)
            {
                ServerInfo s = _servers[i];
                lines.Add($"[{i}] {s.name}  {s.ip}:{s.port}  {s.players}/{s.maxPlayers}"
                    + (string.IsNullOrEmpty(s.state) ? "" : "  " + s.state)
                    + (string.IsNullOrEmpty(s.map) ? "" : "  " + s.map));
            }
            if (_servers.Count == 0) lines.Add("(no servers - press F9 to refresh)");
            return lines;
        }

        internal static void JoinIndex(int index)
        {
            if (index < 0 || index >= _servers.Count) return;
            Join.JoinAddress(_servers[index].ip, _servers[index].port);
        }
    }
}
