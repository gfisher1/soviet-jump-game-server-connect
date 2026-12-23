using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Sjg.ServerConnect
{
    /// <summary>
    /// Advertises a locally-hosted match to the backend (/server/heartbeat) so other
    /// players' server browsers can find it. Runs on its own DontDestroyOnLoad object.
    /// </summary>
    internal class HeartbeatBehaviour : MonoBehaviour
    {
        private ushort _port;
        private string _map;
        private bool _started;
        private static bool _active;

        internal static void Start(ushort port, string map)
        {
            if (_active) return;
            _active = true;
            var go = new GameObject("SjgHeartbeat");
            UnityEngine.Object.DontDestroyOnLoad(go);
            var hb = go.AddComponent<HeartbeatBehaviour>();
            hb._port = port;
            hb._map = map;
            ServerConnectPlugin.Log.LogInfo("Heartbeat object created (port=" + port + ").");
        }

        private void Start()
        {
            if (!_started) { _started = true; StartCoroutine(Loop()); }
        }

        private IEnumerator Loop()
        {
            float start = Time.realtimeSinceStartup;
            while (!IsServing() && Time.realtimeSinceStartup - start < 60f) yield return null;
            if (!IsServing()) { ServerConnectPlugin.Log.LogWarning("Not registering server: Bolt is not serving."); yield break; }

            string sid = System.Guid.NewGuid().ToString("N").Substring(0, 12);
            string name = "Comrade";
            try { if (Steamworks.SteamClient.IsValid) name = Steamworks.SteamClient.Name; } catch { }

            ServerConnectPlugin.Log.LogInfo("Advertising hosted match to " + ServerConnectPlugin.ApiUrl("server/heartbeat"));
            while (IsServing())
            {
                yield return Send(sid, name);
                yield return new WaitForSeconds(5f);
            }
        }

        private IEnumerator Send(string sid, string name)
        {
            string state = MatchState();
            string body = "{\"SessionId\":\"" + sid + "\",\"Address\":\"" + Esc(ServerConnectPlugin.AdvertiseAddress) + "\",\"Port\":" + _port +
                          ",\"Players\":" + PlayersJson() + ",\"Region\":\"USSR\",\"State\":\"" + state + "\",\"Private\":false" +
                          ",\"Metadata\":{\"Map\":\"" + Esc(_map) + "\",\"MaxPlayers\":20,\"Name\":\"" + Esc(name) + "\"}}";

            UnityWebRequest req = null;
            try
            {
                req = new UnityWebRequest(ServerConnectPlugin.ApiUrl("server/heartbeat"), "POST");
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = 5;
            }
            catch (Exception e) { ServerConnectPlugin.Log.LogWarning("Heartbeat setup failed: " + e.Message); }

            if (req != null)
            {
                yield return req.SendWebRequest();
                if (req.isNetworkError || req.isHttpError) ServerConnectPlugin.Log.LogWarning("Heartbeat failed: " + req.error);
                req.Dispose();
            }
        }

        private static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        private static bool IsServing() { try { return BoltNetwork.IsServer; } catch { return false; } }

        private static string MatchState()
        {
            try
            {
                RoundManager rm = RoundManager.CurrentRound;
                IRoundState st = rm == null ? null : rm.state;
                if (st == null || st.InGym) return "AcceptingPlayers";
                if (st.RoundInProgress) return "MatchRunning";
                return "ConfiguringGame";
            }
            catch { return "AcceptingPlayers"; }
        }

        private static string PlayersJson()
        {
            var names = new List<string>();
            try
            {
                foreach (PlayerObject p in PlayerObjectRegistry.Players)
                {
                    if (p == null || p.IsBot) continue;
                    string playerName = "Player";
                    try { if (p.Machine != null && !string.IsNullOrEmpty(p.Machine.Name)) playerName = p.Machine.Name; } catch { }
                    names.Add(playerName);
                }
            }
            catch { }

            var sb = new StringBuilder("[");
            for (int i = 0; i < names.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('\"').Append(Esc(names[i])).Append('\"');
            }
            return sb.Append(']').ToString();
        }
    }
}
