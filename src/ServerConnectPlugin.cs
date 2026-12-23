using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Sjg.Api;
using UnityEngine;

namespace Sjg.ServerConnect
{
    /// <summary>
    /// Soviet Jump Game - Server Connect mod.
    ///
    /// The auth mod makes the game reach the menu offline. This mod adds the online
    /// half: it points the client's dead backend calls at a self-hosted server,
    /// stubs the PlayFab QoS probe, browses the server list, and connects. It also
    /// advertises a locally-hosted match so other players can find it.
    ///
    /// Requires SJG_AuthBypass (which requires SJG_API).
    /// </summary>
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency(SjgApi.PluginGuid)]
    [BepInDependency(Sjg.Auth.AuthPlugin.Guid)]
    public class ServerConnectPlugin : SjgMod
    {
        public const string Guid = "games.gfi.sjg.server";
        public const string Name = "Soviet Jump Game - Server Connect";
        public const string Version = "2.0.0";

        internal const string DefaultApiBase = "sjg.dnd.wtf";

        internal static ServerConnectPlugin Instance;
        internal static new ManualLogSource Log;

        internal static ConfigEntry<string> ApiBaseUrl;
        internal static ConfigEntry<string> DirectConnectAddress;
        internal static ConfigEntry<string> ConnectHotkey;
        internal static ConfigEntry<string> ServerBrowserHotkey;
        internal static ConfigEntry<string> MatchmakingAction;
        internal static ConfigEntry<bool> RegisterWithServer;
        internal static ConfigEntry<bool> KeepAliveWhenEmpty;

        internal static string ApiBase
        {
            get
            {
                string value = ApiBaseUrl == null ? "" : ApiBaseUrl.Value.Trim();
                if (value.Length == 0) value = DefaultApiBase;
                if (value.IndexOf("://", StringComparison.Ordinal) < 0) value = "https://" + value;
                return value.TrimEnd(new[] { '/' });
            }
        }

        internal static bool HasApi => !string.IsNullOrEmpty(ApiBase);

        internal static string ApiUrl(string path) => ApiBase + "/" + path.TrimStart(new[] { '/' });

        internal static string AdvertiseAddress
        {
            get
            {
                try
                {
                    string env = Environment.GetEnvironmentVariable("SJG_PUBLIC_HOST");
                    if (!string.IsNullOrEmpty(env)) return env.Trim();
                }
                catch { }
                return "";
            }
        }

        protected override void OnLoad()
        {
            Instance = this;
            Log = Logger;

            ApiBaseUrl = Config.Bind("Server", "ApiBaseUrl", "sjg.dnd.wtf",
                "Base URL of the Soviet Jump Game backend. A bare host is assumed HTTPS; "
                + "include a scheme for a local server, e.g. http://127.0.0.1:8080/ .");
            DirectConnectAddress = Config.Bind("Server", "DirectConnectAddress", "sjg.dnd.wtf:42010",
                "The server to join, as host:port.");
            ConnectHotkey = Config.Bind("Server", "ConnectHotkey", "F6",
                "Hotkey to join Server.DirectConnectAddress (empty to disable).");
            ServerBrowserHotkey = Config.Bind("Server", "ServerBrowserHotkey", "F9",
                "Hotkey to log the server list (empty to disable).");
            MatchmakingAction = Config.Bind("Server", "MatchmakingMode", "Auto",
                "What MATCHMAKING does: 'Auto' (join the best open server, else host), "
                + "'Connect' (join DirectConnectAddress), 'Host' (local bot match), or 'Vanilla'.");
            RegisterWithServer = Config.Bind("Server", "RegisterWithServer", true,
                "Advertise a locally-hosted match to the backend so others can find it.");
            KeepAliveWhenEmpty = Config.Bind("Server", "KeepAliveWhenEmpty", true,
                "On a dedicated server, keep running when nobody is connected.");

            var harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(ServerPatches));
            ServerPatches.PatchBoltInputReader(harmony);

            Log.LogInfo($"{Name} {Version} loaded (api={ApiBase}).");
        }

        protected override void OnApiReady()
        {
            ServerPatches.RedirectApi(ApiBase);
            StartCoroutine(HeartbeatWatch());
        }

        private void Update()
        {
            HandleHotkey(ConnectHotkey, () => Join.JoinConfigured());
            HandleHotkey(ServerBrowserHotkey, () =>
            {
                ServerBrowser.Refresh();
                foreach (string line in ServerBrowser.Describe())
                    Log.LogInfo("[servers] " + line);
            });
        }

        private System.Collections.IEnumerator HeartbeatWatch()
        {
            while (true)
            {
                yield return new WaitForSeconds(2f);
                try
                {
                    if (BoltNetwork.IsServer) continue;
                    if (HasApi && RegisterWithServer.Value)
                        HeartbeatBehaviour.Start(Sjg.Auth.LocalMatchBridge.HostPort, Sjg.Auth.LocalMatchBridge.HostMap);
                }
                catch { }
            }
        }

        private void HandleHotkey(ConfigEntry<string> entry, Action action)
        {
            if (entry == null || string.IsNullOrEmpty(entry.Value)) return;
            try
            {
                KeyCode key;
                if (Enum.TryParse(entry.Value, true, out key) && Input.GetKeyDown(key))
                    action();
            }
            catch (Exception e)
            {
                Log.LogError($"Invalid hotkey '{entry.Value}': {e.Message}");
                entry.Value = "";
            }
        }
    }
}
