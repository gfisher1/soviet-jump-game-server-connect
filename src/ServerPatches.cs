using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using UdpKit;

namespace Sjg.ServerConnect
{
    /// <summary>Harmony patches that point the client at a self-hosted backend.</summary>
    internal static class ServerPatches
    {
        private static FieldInfo _apiBaseField;

        /// <summary>Point the custom backend calls at a self-hosted server.</summary>
        internal static void RedirectApi(string url)
        {
            try
            {
                if (_apiBaseField == null)
                    _apiBaseField = typeof(EPB.Networking.Backend.SovietAPI).GetField("BASE_API_URL", BindingFlags.Static | BindingFlags.NonPublic);
                if (_apiBaseField == null)
                {
                    ServerConnectPlugin.Log.LogError("Could not find SovietAPI.BASE_API_URL field.");
                    return;
                }
                _apiBaseField.SetValue(null, new Uri(url));
                ServerConnectPlugin.Log.LogInfo("SovietAPI base URL redirected to " + url);
            }
            catch (Exception e)
            {
                ServerConnectPlugin.Log.LogError("Failed to redirect API base URL: " + e);
            }
        }

        // The real QoS probe pings PlayFab's dead endpoints and throws, aborting the join.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(PlayFab.QoS.PlayFabQosApi), "GetQosResultAsync")]
        private static bool GetQosResultAsync_Prefix(ref Task<PlayFab.QoS.QosResult> __result)
        {
            try
            {
                var regions = new List<PlayFab.QoS.QosRegionResult>();
                var one = new PlayFab.QoS.QosRegionResult();
                try
                {
                    foreach (FieldInfo f in typeof(PlayFab.QoS.QosRegionResult).GetFields(BindingFlags.Public | BindingFlags.Instance))
                    {
                        string n = f.Name.ToLowerInvariant();
                        if (f.FieldType == typeof(string)) f.SetValue(one, "USSR");
                        else if (f.FieldType == typeof(int)) f.SetValue(one, (n.Contains("latency") || n.Contains("ping")) ? 50 : 0);
                    }
                }
                catch { }
                regions.Add(one);
                __result = Task.FromResult(new PlayFab.QoS.QosResult { RegionResults = regions, ErrorCode = 0, ErrorMessage = null });
                return false;
            }
            catch (Exception e)
            {
                ServerConnectPlugin.Log.LogWarning("QoS stub failed (continuing with the real probe): " + e.Message);
                return true;
            }
        }

        // Bolt's CommandChannel.ReadInput NREs on an unknown command type and drops the
        // connection. Swallow it so a malformed packet doesn't kick the player.
        private static bool _loggedInputNre;

        private static Exception CommandChannelReadInput_Finalizer(Exception __exception)
        {
            if (__exception is NullReferenceException)
            {
                if (!_loggedInputNre)
                {
                    _loggedInputNre = true;
                    ServerConnectPlugin.Log.LogWarning("Swallowed a malformed input packet (Bolt ReadInput NRE); connection stays alive.");
                }
                return null;
            }
            return __exception;
        }

        internal static void PatchBoltInputReader(Harmony harmony)
        {
            try
            {
                Type commandChannel = null;
                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type t = asm.GetType("Bolt.EntityChannel+CommandChannel", false) ?? asm.GetType("EntityChannel+CommandChannel", false);
                    if (t != null) { commandChannel = t; break; }
                }
                if (commandChannel == null) { ServerConnectPlugin.Log.LogWarning("Bolt CommandChannel not found."); return; }

                MethodInfo finalizer = typeof(ServerPatches).GetMethod("CommandChannelReadInput_Finalizer", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                int patched = 0;
                foreach (MethodInfo m in commandChannel.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (m.Name != "ReadInput") continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length != 1 || ps[0].ParameterType.Name != "Packet") continue;
                    harmony.Patch(m, finalizer: new HarmonyMethod(finalizer));
                    patched++;
                }
                if (patched > 0) ServerConnectPlugin.Log.LogInfo("Guarded Bolt ReadInput against malformed packets.");
            }
            catch (Exception e)
            {
                ServerConnectPlugin.Log.LogError("Failed to guard Bolt ReadInput: " + e);
            }
        }
    }
}
