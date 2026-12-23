using System;
using System.Collections;
using System.Reflection;
using Bolt;
using UdpKit;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sjg.ServerConnect
{
    /// <summary>
    /// Server-side bootstrap for the headless game server.
    ///
    /// The retail headless server boots Bolt with BoltLauncher.StartServer(-1) and never
    /// loads a map scene, so the game's [BoltGlobalBehaviour(Server, map scenes)]
    /// ServerCallbacks is never instantiated and no client ConnectRequest is accepted.
    /// This component makes sure a ServerCallbacks instance is alive and, after a grace
    /// period, loads the map itself so the match becomes playable.
    /// </summary>
    public class ServerBootstrapBehaviour : MonoBehaviour
    {
        private static ServerBootstrapBehaviour _instance;
        private GameObject _callbacksHost;
        private Type _callbacksType;
        private bool _warnedMissingType;
        private bool _forcedMapScene;
        private float _forceMapAfter;

        public static void Install()
        {
            if (_instance != null) return;
            GameObject host = new GameObject("SjgServerBootstrap");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<ServerBootstrapBehaviour>();
        }

        private void Awake()
        {
            _instance = this;
            DontDestroyOnLoad(gameObject);
            StartCoroutine(Watch());
        }

        private IEnumerator Watch()
        {
            yield return new WaitForSeconds(3f);
            while (true)
            {
                yield return new WaitForSeconds(2f);
                try
                {
                    if (!BoltNetwork.IsServer) continue;
                    EnsureServerCallbacks();
                    ForceMapScene();
                }
                catch (Exception e) { ServerConnectPlugin.Log.LogWarning("ServerBootstrap watch error: " + e.Message); }
            }
        }

        private void ForceMapScene()
        {
            if (_forcedMapScene) return;
            string map = Sjg.Auth.LocalMatchBridge.HostMap;
            if (string.IsNullOrEmpty(map)) return;

            string active = "";
            try { active = SceneManager.GetActiveScene().name; } catch { }
            if (active == map) { _forcedMapScene = true; return; }

            if (Time.realtimeSinceStartup < _forceMapAfter) return;
            if (_forceMapAfter == 0f) { _forceMapAfter = Time.realtimeSinceStartup + 8f; return; }

            _forcedMapScene = true;
            ServerConnectPlugin.Log.LogWarning("[server] loading '" + map + "' directly (active was '" + active + "').");
            try { BoltNetwork.LoadScene(map); }
            catch (Exception e) { ServerConnectPlugin.Log.LogError("[server] BoltNetwork.LoadScene failed: " + e); }
        }

        private void EnsureServerCallbacks()
        {
            if (_callbacksType == null)
            {
                _callbacksType = FindType("ServerCallbacks");
                if (_callbacksType == null)
                {
                    if (!_warnedMissingType)
                    {
                        _warnedMissingType = true;
                        ServerConnectPlugin.Log.LogWarning("[server] could not find the game's ServerCallbacks type.");
                    }
                    return;
                }
            }
            int count = FindObjectsOfType(_callbacksType).Length;
            if (count == 0 && _callbacksHost == null)
            {
                _callbacksHost = new GameObject("SjgServerCallbacks");
                DontDestroyOnLoad(_callbacksHost);
                _callbacksHost.AddComponent(_callbacksType);
                ServerConnectPlugin.Log.LogInfo("[server] created a ServerCallbacks instance (Bolt had none).");
            }
            else if (_callbacksHost != null && count > 1)
            {
                Destroy(_callbacksHost);
                _callbacksHost = null;
            }
        }

        private static Type FindType(string simpleName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { Type t = asm.GetType(simpleName, false); if (t != null) return t; }
                catch { }
            }
            return null;
        }
    }
}
