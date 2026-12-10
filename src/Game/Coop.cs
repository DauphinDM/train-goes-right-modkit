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
        private static string _pendingSave;
        private static float _pendingSaveAt;
        private static bool _privacyApplied;
        private static bool _desiredPrivate;
        private static bool _cheatsEnabled;
        private static bool _timeLock;
        private static float _timeScaleBeforeLock = 1f;
        private static float _lastPlayerTry;
        private static int _pendingMax;
        private static string _pendingClientSave;
        private static float _pendingClientAt;

        public static bool IsHost => _networkManager != null && ReadBool(_networkManager, "IsHost");
        public static bool IsClient => _networkManager != null && ReadBool(_networkManager, "IsClient");

        public sealed class LobbyEntry
        {
            public string Id;
            public string Name;
            public int Members;
            public int MaxMembers;
            public bool FriendLobby;
            public override string ToString() =>
                (FriendLobby ? "[friend] " : "") + (string.IsNullOrEmpty(Name) ? "Train Goes Right" : Name) +
                " (" + Members + "/" + MaxMembers + ") " + Id;
        }

        public static readonly List<LobbyEntry> PublicLobbies = new List<LobbyEntry>();
        public static readonly List<LobbyEntry> FriendLobbies = new List<LobbyEntry>();
        private static object _lobbyQueryTask;
        private static float _lastLobbyQuery;
        private static int _hostMax;

        public static string RefreshPublicLobbies()
        {
            try
            {
                var mmType = TypeResolver.Find("Il2CppSteamworks.SteamMatchmaking");
                if (mmType == null)
                {
                    return "SteamMatchmaking not loaded";
                }

                var query = ReflectionUtil.GetStaticMember(mmType, "LobbyList");
                ReflectionUtil.Call(query, "FilterDistanceWorldwide", Array.Empty<string>());
                ReflectionUtil.Call(query, "WithMaxResults", new[] { "20" });
                _lobbyQueryTask = ReflectionUtil.Call(query, "RequestAsync", Array.Empty<string>());
                _lastLobbyQuery = UnityEngine.Time.realtimeSinceStartup;
                return "Querying public lobbies...";
            }
            catch (Exception ex)
            {
                return "Lobby query failed: " + ex.Message;
            }
        }

        public static string RefreshFriendLobbies()
        {
            FriendLobbies.Clear();
            try
            {
                var friendsType = TypeResolver.Find("Il2CppSteamworks.SteamFriends");
                if (friendsType == null)
                {
                    return "SteamFriends not loaded";
                }

                var friends = ReflectionUtil.Call(friendsType, "GetFriends", Array.Empty<string>()) as System.Collections.IEnumerable;
                if (friends == null)
                {
                    return "No friends list";
                }

                foreach (var friend in friends)
                {
                    if (friend == null)
                    {
                        continue;
                    }

                    if (!(ReflectionUtil.GetMember(friend, "IsPlayingThisGame") is bool playing) || !playing)
                    {
                        continue;
                    }

                    var nullableLobby = ReflectionUtil.GetMember(friend, "Lobby");
                    if (nullableLobby == null)
                    {
                        continue;
                    }

                    object lobby = UnwrapNullable(nullableLobby);
                    if (lobby == null)
                    {
                        continue;
                    }

                    var id = ReflectionUtil.GetMember(lobby, "Id");
                    var name = ReflectionUtil.Call(lobby, "GetData", new[] { "name" });
                    var members = ReflectionUtil.GetMember(lobby, "MemberCount");
                    var max = ReflectionUtil.GetMember(lobby, "MaxMembers");
                    FriendLobbies.Add(new LobbyEntry
                    {
                        Id = ReflectionUtil.Format(id),
                        Name = ReflectionUtil.Format(name),
                        Members = members is int mi ? mi : 0,
                        MaxMembers = max is int ma ? ma : 0,
                        FriendLobby = true
                    });
                }

                return "Friend lobbies: " + FriendLobbies.Count;
            }
            catch (Exception ex)
            {
                return "Friend lobby query failed: " + ex.Message;
            }
        }

        public static string JoinLobby(string id)
        {
            return Join(id);
        }

        public static string JoinLobby(string id, string saveName)
        {
            var result = Join(id);
            _pendingClientSave = string.IsNullOrWhiteSpace(saveName) ? "Goes Right1" : saveName;
            _pendingClientAt = UnityEngine.Time.realtimeSinceStartup;
            return result;
        }

        public static bool IsPrivate => _desiredPrivate;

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

                    object value = UnwrapNullable(nullable);
                    if (value == null)
                    {
                        return "";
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

        public static string HostWithSave(string saveName, int maxMembers, bool privateLobby,
            bool cheatsEnabled, bool timeLock)
        {
            _desiredPrivate = privateLobby;
            _cheatsEnabled = cheatsEnabled;
            _timeLock = timeLock;
            _pendingSave = saveName;
            _pendingMax = maxMembers;
            _pendingSaveAt = UnityEngine.Time.realtimeSinceStartup;
            _privacyApplied = false;

            return "Loading save " + saveName + ", then starting a " +
                   (privateLobby ? "private" : "public") + " lobby for " + maxMembers +
                   (cheatsEnabled ? " (cheats)" : "") +
                   (timeLock ? " (time lock)" : "");
        }

        public static void Tick()
        {
            try
            {
                if (!string.IsNullOrEmpty(_pendingSave) &&
                    UnityEngine.Time.realtimeSinceStartup - _pendingSaveAt > 2f)
                {
                    var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                    if (!scene.Contains("GameSceneLoader", StringComparison.OrdinalIgnoreCase))
                    {
                        UnityEngine.SceneManagement.SceneManager.LoadScene("GameSceneLoader");
                        _pendingSaveAt = UnityEngine.Time.realtimeSinceStartup + 5f;
                    }
                    else
                    {
                        var loaderType = TypeResolver.Find("Il2CppLitho.TrainGame.GameSceneLoader");
                        var loader = loaderType == null
                            ? null
                            : ReflectionUtil.FindObjectsOfType(loaderType)
                                .Select(o => ReflectionUtil.AsComponent(o))
                                .FirstOrDefault(c => c != null);
                        if (loader != null)
                        {
                            var method = loaderType.GetMethod("LoadSaveAsync",
                                BindingFlags.NonPublic | BindingFlags.Instance);
                            if (method != null)
                            {
                                method.Invoke(loader, new object[] { _pendingSave });
                                _pendingSave = null;
                                PrintStatus("Loading save: " + saveNameSafe());
                            }
                        }
                    }
                }

                if (!IsHost && _pendingMax > 0 && GameApi.World.SceneName == "TrainGame" &&
                    UnityEngine.SceneManagement.SceneManager.sceneCount > 1 &&
                    UnityEngine.Time.realtimeSinceStartup - _pendingSaveAt > 10f)
                {
                    var player = GameApi.Player.EnsureLocalPlayer();
                    if (player != null)
                    {
                        var max = _pendingMax;
                        _pendingMax = 0;
                        PrintStatus(Host(max));
                    }
                }

                if (IsHost && !_privacyApplied && !string.IsNullOrEmpty(LobbyId))
                {
                    ApplyPrivacy(_desiredPrivate);
                    var lobby = GetLobby();
                    if (lobby != null)
                    {
                        try
                        {
                            ReflectionUtil.Call(lobby, "SetData", new[] { "name", "Train Goes Right Co-op" });
                            ReflectionUtil.Call(lobby, "SetData", new[] { "modkit", "1" });
                            ReflectionUtil.Call(lobby, "SetData", new[] { "cheats", _cheatsEnabled ? "1" : "0" });
                            ReflectionUtil.Call(lobby, "SetData", new[] { "max", _hostMax.ToString() });
                            ReflectionUtil.Call(lobby, "SetData", new[] { "time_lock", _timeLock ? "1" : "0" });
                        }
                        catch
                        {
                        }
                    }
                    _privacyApplied = true;
                }

                if (IsHost && _timeLock)
                {
                    ApplyTimeLock(true);
                }

                if (_lobbyQueryTask != null &&
                    ReflectionUtil.GetMember(_lobbyQueryTask, "IsCompleted") is bool done && done)
                {
                    PublicLobbies.Clear();
                    var results = ReflectionUtil.GetMember(_lobbyQueryTask, "Result") as System.Collections.IEnumerable;
                    if (results != null)
                    {
                        foreach (var lobby in results)
                        {
                            if (lobby == null)
                            {
                                continue;
                            }

                            var id = ReflectionUtil.GetMember(lobby, "Id");
                            var name = ReflectionUtil.Call(lobby, "GetData", new[] { "name" });
                            var modkit = ReflectionUtil.Call(lobby, "GetData", new[] { "modkit" });
                            if (modkit != null && !string.IsNullOrEmpty(modkit.ToString()) && modkit.ToString() != "1")
                            {
                                continue;
                            }
                            var members = ReflectionUtil.GetMember(lobby, "MemberCount");
                            var max = ReflectionUtil.GetMember(lobby, "MaxMembers");
                            PublicLobbies.Add(new LobbyEntry
                            {
                                Id = ReflectionUtil.Format(id),
                                Name = ReflectionUtil.Format(name),
                                Members = members is int mi ? mi : 0,
                                MaxMembers = max is int ma ? ma : 0
                            });
                        }
                    }

                    _lobbyQueryTask = null;
                    PrintStatus("Public lobbies: " + PublicLobbies.Count);
                }

                if (!string.IsNullOrEmpty(_pendingClientSave) &&
                    UnityEngine.Time.realtimeSinceStartup - _pendingClientAt > 3f)
                {
                    var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                    if (!scene.Contains("GameSceneLoader", StringComparison.OrdinalIgnoreCase))
                    {
                        UnityEngine.SceneManagement.SceneManager.LoadScene("GameSceneLoader");
                        _pendingClientAt = UnityEngine.Time.realtimeSinceStartup + 4f;
                    }
                    else
                    {
                        var loaderType = TypeResolver.Find("Il2CppLitho.TrainGame.GameSceneLoader");
                        var loader = loaderType == null
                            ? null
                            : ReflectionUtil.FindObjectsOfType(loaderType)
                                .Select(o => ReflectionUtil.AsComponent(o))
                                .FirstOrDefault(c => c != null);
                        if (loader != null)
                        {
                            var method = loaderType.GetMethod("LoadSaveAsync",
                                BindingFlags.NonPublic | BindingFlags.Instance);
                            if (method != null)
                            {
                                method.Invoke(loader, new object[] { _pendingClientSave });
                                PrintStatus("Client loading local save: " + _pendingClientSave);
                                _pendingClientSave = null;
                            }
                        }
                    }
                }

                if (GameApi.World.SceneName == "TrainGame" &&
                    UnityEngine.SceneManagement.SceneManager.sceneCount > 1 &&
                    UnityEngine.Time.realtimeSinceStartup - _lastPlayerTry > 4f)
                {
                    _lastPlayerTry = UnityEngine.Time.realtimeSinceStartup;
                    GameApi.Player.EnsureLocalPlayer();
                }
            }
            catch (Exception ex)
            {
                PrintStatus("Co-op tick: " + ex.Message);
            }
        }

        public static string SetPrivacy(bool privateLobby)
        {
            _desiredPrivate = privateLobby;
            if (!IsHost)
            {
                return "Privacy will apply when hosting";
            }

            var result = ApplyPrivacy(privateLobby);
            return result;
        }

        public static bool CheatsEnabled
        {
            get => _cheatsEnabled;
            set => _cheatsEnabled = value;
        }

        public static string SetTimeLock(bool locked)
        {
            _timeLock = locked;
            return ApplyTimeLock(locked);
        }

        private static string ApplyPrivacy(bool privateLobby)
        {
            var lobby = GetLobby();
            if (lobby == null)
            {
                return "Lobby object not ready";
            }

            var ok = privateLobby
                ? ReflectionUtil.Call(lobby, "SetPrivate", Array.Empty<string>())
                : ReflectionUtil.Call(lobby, "SetPublic", Array.Empty<string>());
            return "Lobby is now " + (privateLobby ? "private" : "public") + " (" + ReflectionUtil.Format(ok) + ")";
        }

        private static object UnwrapNullable(object value)
        {
            if (value == null)
            {
                return null;
            }

            try
            {
                if (ReflectionUtil.GetMember(value, "HasValue") is bool hasValue && !hasValue)
                {
                    return null;
                }
            }
            catch
            {
            }

            try
            {
                return ReflectionUtil.GetMember(value, "Value");
            }
            catch
            {
                return value;
            }
        }

        private static object GetLobby()
        {
            try
            {
                var lobbyId = LobbyId;
                if (string.IsNullOrEmpty(lobbyId) || !ulong.TryParse(lobbyId, out var numeric))
                {
                    return null;
                }

                var idType = TypeResolver.Find("Il2CppSteamworks.SteamId");
                var lobbyType = TypeResolver.Find("Il2CppSteamworks.Data.Lobby");
                if (idType == null || lobbyType == null)
                {
                    return null;
                }

                var op = idType.GetMethods(BindingFlags.Public | BindingFlags.Static)
                    .FirstOrDefault(m => m.Name == "op_Implicit" &&
                                         m.ReturnType == idType &&
                                         m.GetParameters().Length == 1 &&
                                         m.GetParameters()[0].ParameterType == typeof(ulong));
                var steamId = op?.Invoke(null, new object[] { numeric });
                return steamId == null ? null : Activator.CreateInstance(lobbyType, steamId);
            }
            catch
            {
                return null;
            }
        }

        private static string ApplyTimeLock(bool locked)
        {
            try
            {
                var type = TypeResolver.Find("Il2CppLitho.TrainGame.TimeCommands");
                var time = type == null
                    ? null
                    : ReflectionUtil.FindObjectsOfType(type)
                        .Select(o => ReflectionUtil.AsComponent(o))
                        .FirstOrDefault(c => c != null);
                if (time == null)
                {
                    return "TimeCommands not found";
                }

                if (locked)
                {
                    _timeScaleBeforeLock = UnityEngine.Time.timeScale;
                    ReflectionUtil.Call(time, "SetTimeScale",
                        new[] { "0" });
                    return "Time lock enabled";
                }

                ReflectionUtil.Call(time, "SetTimeScale",
                    new[] { "1" });
                return "Time lock disabled";
            }
            catch (Exception ex)
            {
                return "Time lock error: " + ex.Message;
            }
        }

        private static string saveNameSafe() => _pendingSave ?? "";

        private static void PrintStatus(string message)
        {
            ModKitMod.Instance?.Print("[coop] " + message);
        }

        public static string Host(int maxMembers = 4)
        {
            _hostMax = maxMembers;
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
                _pendingClientSave = "Goes Right1";
                _pendingClientAt = UnityEngine.Time.realtimeSinceStartup;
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
