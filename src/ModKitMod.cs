using System;
using System.Collections.Generic;
using MelonLoader;
using TrainGoesRight.ModKit.Commands;
using TrainGoesRight.ModKit.Core;
using TrainGoesRight.ModKit.Game;
using TrainGoesRight.ModKit.Patches;
using TrainGoesRight.ModKit.Remote;

namespace TrainGoesRight.ModKit
{
    public static class BuildInfo
    {
        public const string Name = "Train Goes Right ModKit";
        public const string Version = "0.3.0";
        public const string Author = "DauphinDM";
        public const string DownloadLink = "https://github.com/DauphinDM/train-goes-right-modkit";
    }

    /// <summary>
    /// Runtime library. Loaded by the tiny MelonLoader bootstrap assembly so the
    /// heavy reflection code is not type-scanned during il2cpp support startup.
    /// </summary>
    public sealed class ModKitMod
    {
        private const int MaxOutputLines = 1000;
        private readonly List<string> _output = new List<string>();
        private readonly object _outputLock = new object();
        private bool _initialized;
        private float _lastLoaderKick;
        private float _lastJoinAttempt;
        private string _lastSceneName;
        private bool _joinAttempted;
        private float _worldReadyAt;

        private ModKitMod()
        {
        }

        public static ModKitMod Instance { get; private set; }

        public CommandRegistry Commands { get; private set; }
        public MainThreadDispatcher Dispatcher { get; private set; }
        public PatchManager Patches { get; private set; }
        public RemoteServer Remote { get; private set; }

        public event Action<float> OnUpdate;
        public event Action<string> OnCommand;

        public static ModKitMod Create()
        {
            if (Instance == null)
            {
                Instance = new ModKitMod();
            }

            return Instance;
        }

        public void Update()
        {
            if (!_initialized)
            {
                Initialize();
            }

            Dispatcher?.Process();
            Coop.Tick();

            try
            {
                OnUpdate?.Invoke(UnityEngine.Time.deltaTime);
            }
            catch (Exception ex)
            {
                Error("OnUpdate subscriber: " + ex.Message);
            }

            try
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                var inLoader = scene.name.IndexOf("Loader", StringComparison.OrdinalIgnoreCase) >= 0;
                if (_lastSceneName != scene.name)
                {
                    _lastSceneName = scene.name;
                    _joinAttempted = false;
                    _lastJoinAttempt = 0f;
                }

                if (inLoader && UnityEngine.Time.timeScale == 0f)
                {
                    UnityEngine.Time.timeScale = 1f;
                }

                var now = UnityEngine.Time.realtimeSinceStartup;
                if (inLoader && UnityEngine.SceneManagement.SceneManager.sceneCount <= 1 &&
                    now - _lastLoaderKick > 20f)
                {
                    _lastLoaderKick = now;
                    var result = GameApi.World.FinishLoading();
                    Print("[loader] auto-unlock: " + result.Replace("\n", " | "));
                }

                var sceneCount = UnityEngine.SceneManagement.SceneManager.sceneCount;
                var gameplay = GameApi.World.SceneName == "TrainGame";
                if (gameplay && sceneCount > 1 && _worldReadyAt <= 0f)
                {
                    _worldReadyAt = now;
                }
                else if (!gameplay || sceneCount <= 1)
                {
                    _worldReadyAt = 0f;
                }

                if (_worldReadyAt > 0f && !_joinAttempted && now - _worldReadyAt > 8f)
                {
                    _joinAttempted = true;
                    _lastJoinAttempt = now;
                    var player = GameApi.Player.EnsureLocalPlayer();
                    if (player != null && !player.activeInHierarchy)
                    {
                        player.SetActive(true);
                    }

                    if (player != null)
                    {
                        Print("[loader] local player ready: " + ReflectionUtil.GetPath(player.transform));
                    }
                }
            }
            catch
            {
            }
        }

        private void Initialize()
        {
            _initialized = true;
            Commands = new CommandRegistry();
            Dispatcher = new MainThreadDispatcher();
            Patches = new PatchManager();

            try
            {
                UnityEngine.Application.runInBackground = true;
            }
            catch
            {
            }

            var stage = Environment.GetEnvironmentVariable("TGR_MODKIT_STAGE") ?? "full";
            if (string.Equals(stage, "safe", StringComparison.OrdinalIgnoreCase))
            {
                MelonLogger.Msg("ModKit safe mode");
                return;
            }

            CoreCommands.Register(Commands, this);
            ReflectionCommands.Register(Commands, this);
            GameCommands.Register(Commands, this);
            PatchCommands.Register(Commands, this);

            if (string.Equals(stage, "commands", StringComparison.OrdinalIgnoreCase))
            {
                MelonLogger.Msg("ModKit commands-only mode");
                return;
            }

            var port = 27016;
            var configuredPort = Environment.GetEnvironmentVariable("TGR_MODKIT_PORT");
            if (!string.IsNullOrWhiteSpace(configuredPort) && int.TryParse(configuredPort, out var parsed))
            {
                port = parsed;
            }

            Remote = new RemoteServer(this, port);
            Remote.Start();

            if (string.Equals(stage, "remote", StringComparison.OrdinalIgnoreCase))
            {
                MelonLogger.Msg("ModKit remote-only mode");
                return;
            }

            MelonLogger.Msg("ModKit " + BuildInfo.Version + " ready; remote API on 127.0.0.1:" + port);
        }

        public void Shutdown()
        {
            try
            {
                Remote?.Stop();
            }
            catch
            {
            }

            try
            {
                Patches?.UnpatchAll();
            }
            catch
            {
            }
        }

        public string RunCommand(string command)
        {
            if (string.IsNullOrWhiteSpace(command))
            {
                return string.Empty;
            }

            Print("> " + command);
            try
            {
                OnCommand?.Invoke(command);
            }
            catch (Exception ex)
            {
                Error("OnCommand subscriber: " + ex.Message);
            }

            var result = Commands.Execute(this, command);
            if (!string.IsNullOrWhiteSpace(result))
            {
                Print(result);
            }

            return result ?? string.Empty;
        }

        public void Print(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            var lines = message.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            lock (_outputLock)
            {
                foreach (var line in lines)
                {
                    _output.Add(line);
                }

                var overflow = _output.Count - MaxOutputLines;
                if (overflow > 0)
                {
                    _output.RemoveRange(0, overflow);
                }
            }
        }

        public void Error(string message)
        {
            Print("[error] " + message);
            MelonLogger.Error(message);
        }

        public void ClearOutput()
        {
            lock (_outputLock)
            {
                _output.Clear();
            }
        }

        public string[] OutputSnapshot()
        {
            lock (_outputLock)
            {
                return _output.ToArray();
            }
        }
    }
}
