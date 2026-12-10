using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Il2CppInterop.Runtime;
using TrainGoesRight.ModKit.Core;
using UnityEngine;

namespace TrainGoesRight.ModKit.Game
{
    /// <summary>
    /// Enables the game's dormant Steam/Netcode co-op stack: NetworkManager,
    /// FacepunchTransport and SteamLobby are created at runtime.
    /// </summary>
    public static class Coop
    {
        private static GameObject _root;
        private static Component _networkManager;
        private static Component _transport;
        private static Component _lobby;
        private static bool _starting;

        public static bool IsHost => _networkManager != null && ReadBool(_networkManager, "IsHost");
        public static bool IsClient => _networkManager != null && ReadBool(_networkManager, "IsClient");

        public static string LobbyId
        {
            get
            {
                if (_lobby == null)
                {
                    return "";
                }

                try
                {
                    var nullable = ReflectionUtil.GetMember(_lobby, "_lobby");
                    if (nullable == null)
                    {
                        return "";
                    }

                    object value = nullable;
                    try
                    {
                        value = ReflectionUtil.GetMember(nullable, "Value");
                    }
                    catch
                    {
                    }

                    var id = ReflectionUtil.GetMember(value, "Id");
                    var formatted = ReflectionUtil.Format(id);
                    if (!string.IsNullOrWhiteSpace(formatted))
                    {
                        return formatted;
                    }
                }
                catch
                {
                }

                // The nullable interop wrapper does not always expose Value/Id;
                // SteamLobby prints the authoritative ID to Player.log and the
                // clipboard. Parse the log as a fallback.
                try
                {
                    var candidates = new List<string>();
                    try { candidates.Add(UnityEngine.Application.consoleLogPath); } catch { }
                    try { candidates.Add(Path.Combine(UnityEngine.Application.persistentDataPath, "Player.log")); } catch { }
                    foreach (var path in candidates)
                    {
                        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                        {
                            continue;
                        }

                        var text = File.ReadAllText(path);
                        var matches = Regex.Matches(text, @"join-lobby (\d+)");
                        if (matches.Count > 0)
                        {
                            return matches[matches.Count - 1].Groups[1].Value;
                        }
                    }
                }
                catch
                {
                }

                return "";
            }
        }

        public static string Status()
        {
            if (_networkManager == null)
            {
                return "Co-op: not initialized";
            }

            var lobbyId = LobbyId;
            return "Co-op: initialized, host=" + IsHost + ", client=" + IsClient +
                   (string.IsNullOrEmpty(lobbyId) ? "" : ", lobby=" + lobbyId);
        }

        public static string Host(int maxMembers = 4)
        {
            if (_root != null && (IsHost || IsClient))
            {
                return "Co-op already initialized: " + Status();
            }

            try
            {
                EnsureComponents();
                _starting = true;
                var task = ReflectionUtil.Call(_lobby, "StartHost", new[] { maxMembers.ToString() });
                return "Host starting (lobby max " + maxMembers + "). " + TaskState(task);
            }
            catch (Exception ex)
            {
                return "Host failed: " + ex;
            }
        }

        public static string Join(string lobbyId)
        {
            try
            {
                EnsureComponents();
                var idType = TypeResolver.Find("Il2CppSteamworks.SteamId");
                if (idType == null)
                {
                    return "SteamId type not found";
                }

                var numericId = ulong.Parse(lobbyId);
                object steamId = null;
                var op = idType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "op_Implicit" &&
                                         m.ReturnType == idType &&
                                         m.GetParameters().Length == 1 &&
                                         m.GetParameters()[0].ParameterType == typeof(ulong));
                if (op != null)
                {
                    steamId = op.Invoke(null, new object[] { numericId });
                }

                if (steamId == null)
                {
                    steamId = Activator.CreateInstance(idType, new object[] { numericId });
                }

                var task = ReflectionUtil.CallTyped(_lobby, "StartClient", steamId);
                return "Join starting for " + lobbyId + ". " + TaskState(task);
            }
            catch (Exception ex)
            {
                return "Join failed: " + ex;
            }
        }

        public static string Invite()
        {
            if (_lobby == null)
            {
                return "Co-op not initialized";
            }

            ReflectionUtil.Call(_lobby, "OpenInviteOverlay", Array.Empty<string>());
            return "Steam invite overlay requested";
        }

        public static string Leave()
        {
            if (_lobby == null)
            {
                return "Co-op not initialized";
            }

            var wasHost = IsHost;
            if (wasHost)
            {
                ReflectionUtil.Call(_lobby, "StopServer", Array.Empty<string>());
            }
            else
            {
                ReflectionUtil.Call(_lobby, "Disconnect", Array.Empty<string>());
            }

            var root = _root;
            _root = null;
            _networkManager = null;
            _transport = null;
            _lobby = null;
            _starting = false;

            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            return wasHost ? "Co-op host stopped and cleaned up" : "Co-op disconnected and cleaned up";
        }

        private static void EnsureComponents()
        {
            if (_root != null)
            {
                return;
            }

            var nmType = TypeResolver.Find("Unity.Netcode.NetworkManager");
            var ftType = TypeResolver.Find("Il2CppNetcode.Transports.Facepunch.FacepunchTransport");
            var lobbyType = TypeResolver.Find("Il2CppLitho.TrainGame.Engine.Coop.SteamLobby");
            var configType = TypeResolver.Find("Unity.Netcode.NetworkConfig");
            if (nmType == null || ftType == null || lobbyType == null || configType == null)
            {
                throw new InvalidOperationException("Co-op types not loaded");
            }

            _root = new GameObject("ModKit Coop");
            UnityEngine.Object.DontDestroyOnLoad(_root);

            var nmComponent = _root.AddComponent(Il2CppType.From(nmType));
            var ftComponent = _root.AddComponent(Il2CppType.From(ftType));
            var lobbyComponent = _root.AddComponent(Il2CppType.From(lobbyType));

            _networkManager = ReflectionUtil.TryCastObject(nmComponent, nmType) as Component;
            _transport = ReflectionUtil.TryCastObject(ftComponent, ftType) as Component;
            _lobby = ReflectionUtil.TryCastObject(lobbyComponent, lobbyType) as Component;

            if (_networkManager == null || _transport == null || _lobby == null)
            {
                throw new InvalidOperationException("Co-op component cast failed");
            }

            var config = ReflectionUtil.GetMember(_networkManager, "NetworkConfig");
            if (config == null)
            {
                config = Activator.CreateInstance(configType);
                ReflectionUtil.SetMemberValue(_networkManager, "NetworkConfig", config);
            }

            try
            {
                ReflectionUtil.SetMemberValue(config, "NetworkTransport", _transport);
            }
            catch
            {
                ReflectionUtil.SetMemberValue(_networkManager, "NetworkConfig.NetworkTransport", _transport);
            }

            ReflectionUtil.SetMemberValue(_networkManager, "RunInBackground", true);
            ReflectionUtil.SetMemberValue(_lobby, "_networkManager", _networkManager);
            ReflectionUtil.SetMemberValue(_lobby, "_facepunchTransport", _transport);
        }

        private static bool ReadBool(object target, string member)
        {
            try
            {
                return ReflectionUtil.GetMember(target, member) is bool b && b;
            }
            catch
            {
                return false;
            }
        }

        private static string TaskState(object task)
        {
            if (task == null)
            {
                return "task=null";
            }

            try
            {
                var status = ReflectionUtil.GetMember(task, "Status");
                return "task=" + ReflectionUtil.Format(status);
            }
            catch
            {
                return "task=" + ReflectionUtil.Format(task);
            }
        }
    }
}
