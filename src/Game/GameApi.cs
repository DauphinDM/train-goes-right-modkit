using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TrainGoesRight.ModKit.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrainGoesRight.ModKit.Game
{
    public static class GameApi
    {
        public static class Player
        {
            private static GameObject _cached;

            private static Component FindLocalJoin()
            {
                var type = TypeResolver.Find("Il2CppLitho.TrainGame.LocalPlayerJoin");
                return type == null
                    ? null
                    : ReflectionUtil.FindObjectsOfType(type)
                        .Select(o => ReflectionUtil.AsComponent(o))
                        .FirstOrDefault(c => c != null && c.gameObject.activeInHierarchy);
            }

            public static GameObject EnsureLocalPlayer()
            {
                var join = FindLocalJoin();
                if (join == null)
                {
                    return null;
                }

                var character = ReflectionUtil.GetMember(join, "Character") as UnityEngine.Object;
                if (character == null)
                {
                    try
                    {
                        ReflectionUtil.Call(join, "Join", Array.Empty<string>());
                        character = ReflectionUtil.GetMember(join, "Character") as UnityEngine.Object;
                    }
                    catch
                    {
                    }
                }

                var go = ReflectionUtil.AsGameObject(character) ??
                         ReflectionUtil.GetMember(character, "gameObject") as GameObject;
                if (go != null)
                {
                    _cached = go;
                }

                return _cached;
            }

            public static GameObject FindPlayerObject()
            {
                if (_cached != null && _cached.activeInHierarchy)
                {
                    return _cached;
                }

                var join = FindLocalJoin();
                if (join != null)
                {
                    var character = ReflectionUtil.GetMember(join, "Character") as UnityEngine.Object;
                    var joinedGo = ReflectionUtil.AsGameObject(character) ??
                                   ReflectionUtil.GetMember(character, "gameObject") as GameObject;
                    if (joinedGo != null && joinedGo.activeInHierarchy)
                    {
                        _cached = joinedGo;
                        return joinedGo;
                    }
                }

                var candidates = new[]
                {
                    "Il2CppMoreMountains.TopDownEngine.Character",
                    "Il2CppLitho.TrainGame.BoardVehicle",
                    "Il2CppLitho.TrainGame.LocalPlayerJoin",
                    "Il2CppLitho.TrainGame.CarryController"
                };

                foreach (var typeName in candidates)
                {
                    var type = TypeResolver.Find(typeName);
                    if (type == null)
                    {
                        continue;
                    }
                    var found = ReflectionUtil.FindObjectsOfType(type)
                        .Select(o => ReflectionUtil.AsComponent(o))
                        .Where(c => c != null && c.gameObject.activeInHierarchy)
                        .Where(c => !c.gameObject.name.Contains("EventSystem", StringComparison.OrdinalIgnoreCase))
                        .OrderBy(c => c.gameObject.name.Contains("Player", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                        .ToList();

                    if (found.Count > 0)
                    {
                        _cached = found[0].gameObject;
                        return _cached;
                    }
                }

                // Last resort: common object names at runtime.
                foreach (var name in new[] { "LocalPlayer", "Player", "Character" })
                {
                    var go = ReflectionUtil.FindGameObject(name);
                    if (go != null)
                    {
                        _cached = go;
                        return _cached;
                    }
                }

                return null;
            }


            public static Component FindCarryController(GameObject player)
            {
                if (player == null)
                {
                    return null;
                }

                var type = TypeResolver.Find("Il2CppLitho.TrainGame.CarryController");
                if (type == null)
                {
                    return null;
                }

                var direct = player.GetComponentInChildren(Il2CppInterop.Runtime.Il2CppType.From(type));
                var typedDirect = ReflectionUtil.TryCastObject(direct, type) as Component;
                if (typedDirect != null)
                {
                    return typedDirect;
                }

                // The handcart player is a BoardVehicle; its CarryController can
                // live on a sibling "Abilities" object. Pick the nearest active one.
                return ReflectionUtil.FindObjectsOfType(type)
                    .Select(o => ReflectionUtil.TryCastObject(o, type) as Component)
                    .Where(c => c != null && c.gameObject.activeInHierarchy)
                    .OrderBy(c => Vector3.Distance(c.transform.position, player.transform.position))
                    .FirstOrDefault();
            }

            public static Vector3 Position
            {
                get
                {
                    var player = FindPlayerObject();
                    if (player == null)
                    {
                        throw new InvalidOperationException("No local player found");
                    }

                    return player.transform.position;
                }
            }

            public static void Teleport(Vector3 position)
            {
                var player = FindPlayerObject();
                if (player == null)
                {
                    throw new InvalidOperationException("No local player found");
                }

                player.transform.position = position;
                var body = player.GetComponent<Rigidbody>();
                if (body != null)
                {
                    body.velocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }

                // Keep the saved player record in sync when available.
                try
                {
                    var dataType = TypeResolver.Find("Il2CppLitho.TrainGame.Data.Player");
                    var worldStateType = TypeResolver.Find("Il2CppLitho.TrainGame.Data.WorldState");
                    if (dataType != null && worldStateType != null)
                    {
                        var worldState = ReflectionUtil.FindObjectsOfType(worldStateType).FirstOrDefault();
                        if (worldState != null)
                        {
                            var players = ReflectionUtil.GetMember(worldState, "Players") as System.Collections.IEnumerable;
                            if (players != null)
                            {
                                foreach (var entry in players)
                                {
                                    var value = entry?.GetType().GetProperty("Value")?.GetValue(entry);
                                    if (value != null && value.GetType() == dataType)
                                    {
                                        ReflectionUtil.SetMember(value, "Position",
                                            position.x.ToString(CultureInfo.InvariantCulture) + "," +
                                            position.y.ToString(CultureInfo.InvariantCulture) + "," +
                                            position.z.ToString(CultureInfo.InvariantCulture));
                                    }
                                }
                            }
                        }
                    }
                }
                catch
                {
                    // Data synchronization is best-effort; transform teleport already succeeded.
                }
            }

            public static bool IsCarrying(out string item)
            {
                item = null;
                var player = FindPlayerObject();
                var controller = FindCarryController(player);
                if (controller == null)
                {
                    return false;
                }

                try
                {
                    var grabbing = ReflectionUtil.GetMember(controller, "IsGrabbing");
                    if (grabbing is bool flag && flag)
                    {
                        var resource = ReflectionUtil.GetMember(controller, "GrabbedResource");
                        item = resource != null ? ReflectionUtil.Format(resource) : "resource";
                        return true;
                    }
                }
                catch
                {
                }

                return false;
            }

            public static string Drop()
            {
                var player = FindPlayerObject();
                var controller = FindCarryController(player);
                if (controller == null)
                {
                    throw new InvalidOperationException("No CarryController on player");
                }

                ReflectionUtil.Call(controller, "Drop", Array.Empty<string>());
                return "Dropped carried item";
            }

            public static string Info()
            {
                var player = FindPlayerObject();
                if (player == null)
                {
                    return "No local player found";
                }

                var body = player.GetComponent<Rigidbody>();
                var velocity = body != null ? body.velocity : Vector3.zero;
                var lines = new List<string>
                {
                    "Object: " + ReflectionUtil.GetPath(player.transform),
                    "Position: " + player.transform.position,
                    "Velocity: " + velocity.ToString("0.###"),
                    "Active: " + player.activeInHierarchy
                };

                IsCarrying(out var item);
                lines.Add("Carrying: " + (item ?? "nothing"));
                return string.Join("\n", lines);
            }
        }

        public static class Train
        {
            private const string LocoTypeName = "Il2CppLitho.TrainGame.LocoSim.LocomotiveSimBehaviour";

            public static List<Component> FindTrains()
            {
                var type = TypeResolver.Find(LocoTypeName);
                if (type == null)
                {
                    return new List<Component>();
                }

                return ReflectionUtil.FindObjectsOfType(type)
                    .Select(o => ReflectionUtil.AsComponent(o))
                    .Where(c => c != null)
                    .OrderBy(c => c.gameObject.name)
                    .ToList();
            }

            public static GameObject FindNearestTrainObject()
            {
                var trains = FindTrains();
                if (trains.Count == 0)
                {
                    return null;
                }

                var player = Player.FindPlayerObject();
                var origin = player != null
                    ? player.transform.position
                    : (Camera.main != null ? Camera.main.transform.position : Vector3.zero);

                return trains
                    .OrderBy(t => Vector3.Distance(t.transform.position, origin))
                    .First()
                    .gameObject;
            }

            public static Component FindLoco(GameObject train)
            {
                if (train == null)
                {
                    train = FindNearestTrainObject();
                }

                if (train == null)
                {
                    return null;
                }

                var type = TypeResolver.Find(LocoTypeName);
                return type == null ? null : ReflectionUtil.GetComponent(train, type);
            }

            public static string Info(int index = 0)
            {
                var trains = FindTrains();
                if (trains.Count == 0)
                {
                    return "No LocomotiveSimBehaviour found";
                }

                if (index < 0 || index >= trains.Count)
                {
                    index = 0;
                }

                var loco = trains[index];
                var lines = new List<string>
                {
                    "Train[" + index + "]: " + ReflectionUtil.GetPath(loco.transform),
                    "Position: " + loco.transform.position
                };

                AddPacket(lines, loco, "firebox", new[] { "FuelLevelNormalized", "TemperatureCelsius", "HeatOutputWatts", "FuelMassKg" });
                AddPacket(lines, loco, "boiler", new[] { "PressurePsi", "TemperatureCelsius", "WaterLevelNormalized", "SteamMassKg" });
                AddPacket(lines, loco, "waterTank", new[] { "WaterLevelNormalized" });

                var body = loco.GetComponent<Rigidbody>();
                if (body != null)
                {
                    lines.Add("Speed: " + body.velocity.magnitude.ToString("0.###", CultureInfo.InvariantCulture) + " m/s");
                }

                return string.Join("\n", lines);
            }

            private static void AddPacket(List<string> lines, object loco, string componentName, string[] fields)
            {
                try
                {
                    var component = ReflectionUtil.GetMember(loco, componentName);
                    if (component == null)
                    {
                        return;
                    }

                    var packet = ReflectionUtil.GetMember(component, "LastPacket");
                    if (packet == null)
                    {
                        return;
                    }

                    var values = new List<string>();
                    foreach (var field in fields)
                    {
                        var value = TryGet(packet, field);
                        if (value != null)
                        {
                            values.Add(field + "=" + ReflectionUtil.Format(value));
                        }
                    }

                    if (values.Count > 0)
                    {
                        lines.Add(componentName + ": " + string.Join(", ", values));
                    }
                }
                catch
                {
                }
            }

            public static string AddFuel(float kg, int index = 0)
            {
                var firebox = GetComponent(index, "firebox");
                if (firebox == null)
                {
                    throw new InvalidOperationException("Firebox not found");
                }

                var added = ReflectionUtil.Call(firebox, "AddFuel",
                    new[] { kg.ToString(CultureInfo.InvariantCulture) });
                return "Firebox.AddFuel(" + kg + ") -> " + ReflectionUtil.Format(added);
            }

            public static string AddWater(float kg, int index = 0)
            {
                var boiler = GetComponent(index, "boiler");
                if (boiler == null)
                {
                    throw new InvalidOperationException("Boiler not found");
                }

                ReflectionUtil.Call(boiler, "AddWater", new[] { kg.ToString(CultureInfo.InvariantCulture) });
                var tank = GetComponent(index, "waterTank");
                if (tank != null)
                {
                    try
                    {
                        ReflectionUtil.Call(tank, "AddWater", new[] { kg.ToString(CultureInfo.InvariantCulture) });
                    }
                    catch
                    {
                    }
                }

                return "Added " + kg + " kg water";
            }

            public static string SetHeat(float watts, int index = 0)
            {
                var boiler = GetComponent(index, "boiler");
                if (boiler == null)
                {
                    throw new InvalidOperationException("Boiler not found");
                }

                ReflectionUtil.Call(boiler, "SetHeatInput", new[] { watts.ToString(CultureInfo.InvariantCulture) });
                return "Boiler.SetHeatInput(" + watts + ")";
            }

            public static string SetDamper(float position, int index = 0)
            {
                var firebox = GetComponent(index, "firebox");
                if (firebox == null)
                {
                    throw new InvalidOperationException("Firebox not found");
                }

                ReflectionUtil.Call(firebox, "SetDamperPosition", new[] { position.ToString(CultureInfo.InvariantCulture) });
                return "Firebox.SetDamperPosition(" + position + ")";
            }

            public static string Teleport(Vector3 position, int index = 0)
            {
                var trains = FindTrains();
                if (trains.Count == 0)
                {
                    throw new InvalidOperationException("No train found");
                }

                var train = trains[Math.Max(0, Math.Min(index, trains.Count - 1))];
                train.transform.position = position;
                var body = train.GetComponent<Rigidbody>();
                if (body != null)
                {
                    body.velocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }

                return "Train teleported to " + position;
            }

            public static string Speed(int index = 0)
            {
                var trains = FindTrains();
                if (trains.Count == 0)
                {
                    return "No train found";
                }

                var train = trains[Math.Max(0, Math.Min(index, trains.Count - 1))];
                var body = train.GetComponent<Rigidbody>();
                var speed = body != null ? body.velocity.magnitude : 0f;
                return speed.ToString("0.###", CultureInfo.InvariantCulture) + " m/s";
            }

            private static Component GetComponent(int index, string member)
            {
                var loco = FindLoco(null);
                if (loco == null)
                {
                    var trains = FindTrains();
                    if (trains.Count == 0)
                    {
                        return null;
                    }

                    loco = trains[Math.Max(0, Math.Min(index, trains.Count - 1))];
                }

                // Pick the requested train when the caller passed an index.
                var all = FindTrains();
                if (all.Count > 0)
                {
                    loco = all[Math.Max(0, Math.Min(index, all.Count - 1))];
                }

                return ReflectionUtil.GetMember(loco, member) as Component;
            }

            private static object TryGet(object target, string member)
            {
                try
                {
                    return ReflectionUtil.GetMember(target, member);
                }
                catch
                {
                    return null;
                }
            }
        }

        public static class Inventory
        {
            private const string InventoryTypeName = "Il2CppMoreMountains.InventoryEngine.Inventory";
            private const string ItemTypeName = "Il2CppMoreMountains.InventoryEngine.InventoryItem";

            public static List<Component> FindInventories()
            {
                var type = TypeResolver.Find(InventoryTypeName);
                if (type == null)
                {
                    return new List<Component>();
                }

                var all = ReflectionUtil.FindObjectsOfType(type)
                    .Select(o => ReflectionUtil.AsComponent(o))
                    .Where(c => c != null)
                    .ToList();
                var sceneInventories = all
                    .Where(c => c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded)
                    .ToList();
                return sceneInventories.Count > 0 ? sceneInventories : all;
            }

            public static Component FindPlayerInventory()
            {
                var inventories = FindInventories();
                if (inventories.Count == 0)
                {
                    return null;
                }

                return inventories
                    .OrderBy(i => ReadString(i, "PlayerID") == "Player0" ? 0 : 1)
                    .ThenBy(i => ReadString(i, "InventoryType") == "MainInventory" ? 0 : 1)
                    .First();
            }

            public static string List(Component inventory = null)
            {
                inventory ??= FindPlayerInventory();
                if (inventory == null)
                {
                    return "No Inventory component found";
                }

                var content = ReadMember(inventory, "Content") as System.Collections.IEnumerable;
                if (content == null)
                {
                    return "Inventory has no Content";
                }

                var lines = new List<string>
                {
                    "Inventory: " + ReflectionUtil.GetPath(inventory.transform) +
                    " (" + ReadString(inventory, "InventoryType") + ", " +
                    ReadString(inventory, "PlayerID") + ")"
                };

                foreach (var item in content)
                {
                    if (item == null)
                    {
                        continue;
                    }

                    var itemName = ReadString(item, "ItemName");
                    var itemId = ReadString(item, "ItemID");
                    var quantity = ReadMember(item, "Quantity") ?? ReadMember(item, "StackQuantity") ?? ReadMember(item, "Amount");
                    lines.Add("  " + (string.IsNullOrEmpty(itemName) ? itemId : itemName) +
                              " [" + itemId + "] x" + ReflectionUtil.Format(quantity ?? 0));
                }

                if (lines.Count == 1)
                {
                    lines.Add("  (empty)");
                }

                return string.Join("\n", lines);
            }

            public static string Give(string itemId, int quantity)
            {
                var inventory = FindPlayerInventory();
                if (inventory == null)
                {
                    throw new InvalidOperationException("No player Inventory component found");
                }

                var asset = FindItemAsset(itemId);
                if (asset == null)
                {
                    throw new InvalidOperationException("Item asset not found: " + itemId);
                }

                var result = ReflectionUtil.CallTyped(inventory, "AddItem", asset, quantity);
                return "AddItem(" + itemId + " x" + quantity + ") -> " + ReflectionUtil.Format(result);
            }

            public static string Remove(string itemId, int quantity)
            {
                var inventory = FindPlayerInventory();
                if (inventory == null)
                {
                    throw new InvalidOperationException("No player Inventory component found");
                }

                var result = ReflectionUtil.Call(inventory, "RemoveItemByID",
                    new[] { itemId, quantity.ToString(CultureInfo.InvariantCulture) });
                return "RemoveItemByID(" + itemId + " x" + quantity + ") -> " + ReflectionUtil.Format(result);
            }

            public static UnityEngine.Object FindItemAsset(string itemId)
            {
                var type = TypeResolver.Find(ItemTypeName);
                if (type == null)
                {
                    return null;
                }

                var assets = ReflectionUtil.FindAssetsOfType(type);
                return assets.FirstOrDefault(a =>
                    string.Equals(ReadString(a, "ItemID"), itemId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(ReadString(a, "ItemName"), itemId, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(a.name, itemId, StringComparison.OrdinalIgnoreCase));
            }

            public static string ListAvailableItems()
            {
                var type = TypeResolver.Find(ItemTypeName);
                if (type == null)
                {
                    return "InventoryItem type not loaded";
                }

                var assets = ReflectionUtil.FindAssetsOfType(type)
                    .Select(a => ReadString(a, "ItemID") + " (" + ReadString(a, "ItemName") + ")")
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct()
                    .OrderBy(s => s)
                    .Take(100)
                    .ToList();
                return assets.Count == 0 ? "No InventoryItem assets found" : string.Join("\n", assets);
            }

            private static object ReadMember(object target, string member)
            {
                try
                {
                    return ReflectionUtil.GetMember(target, member);
                }
                catch
                {
                    return null;
                }
            }

            private static string ReadString(object target, string member)
            {
                return ReadMember(target, member)?.ToString() ?? string.Empty;
            }
        }

        public static class World
        {
            public static float TimeScale
            {
                get => UnityEngine.Time.timeScale;
                set => UnityEngine.Time.timeScale = value;
            }

            public static string SceneName
            {
                get
                {
                    var active = SceneManager.GetActiveScene();
                    if (!active.name.Contains("Loader", StringComparison.OrdinalIgnoreCase))
                    {
                        return active.name;
                    }

                    // GameSceneLoader stays active while TrainGame is loaded
                    // additively; report the gameplay scene for tooling.
                    for (var i = 0; i < SceneManager.sceneCount; i++)
                    {
                        var scene = SceneManager.GetSceneAt(i);
                        if (scene.isLoaded && scene.name != "DontDestroyOnLoad" &&
                            !scene.name.Contains("Loader", StringComparison.OrdinalIgnoreCase))
                        {
                            return scene.name;
                        }
                    }

                    return active.name;
                }
            }

            public static string Info()
            {
                return "Scene: " + SceneName +
                       "\nTimeScale: " + TimeScale.ToString("0.###", CultureInfo.InvariantCulture) +
                       "\nFrame: " + UnityEngine.Time.frameCount +
                       "\nRealtime: " + UnityEngine.Time.realtimeSinceStartup.ToString("0.##", CultureInfo.InvariantCulture) +
                       "\nScreen: " + UnityEngine.Screen.width + "x" + UnityEngine.Screen.height;
            }

            public static string FinishLoading()
            {
                var messages = new List<string>();
                try
                {
                    var loaderType = TypeResolver.Find("Il2CppLitho.TrainGame.GameSceneLoader");
                    if (loaderType != null)
                    {
                        var instance = ReflectionUtil.GetStaticMember(loaderType, "_instance");
                        if (instance != null)
                        {
                            ReflectionUtil.Call(instance, "DoneLoading", Array.Empty<string>());
                            messages.Add("GameSceneLoader.DoneLoading");
                        }
                    }
                }
                catch (Exception ex)
                {
                    messages.Add("GameSceneLoader: " + ex.Message);
                }

                try
                {
                    var sceneLoaderType = TypeResolver.Find("Il2CppLitho.Core.SceneLoader");
                    if (sceneLoaderType != null)
                    {
                        var loaders = ReflectionUtil.FindObjectsOfType(sceneLoaderType);
                        foreach (var loader in loaders)
                        {
                            ReflectionUtil.Call(loader, "LoadScenes", Array.Empty<string>());
                            ReflectionUtil.Call(loader, "OnAllScenesLoaded", Array.Empty<string>());
                            messages.Add("SceneLoader.LoadScenes + OnAllScenesLoaded");
                        }
                    }
                }
                catch (Exception ex)
                {
                    messages.Add("SceneLoader: " + ex.Message);
                }

                return messages.Count == 0 ? "No loader found" : string.Join("\n", messages);
            }

            public static string LoadScene(string scene)
            {
                SceneManager.LoadScene(scene);
                return "Loading scene: " + scene;
            }

            public static string Quit()
            {
                UnityEngine.Application.Quit();
                return "Quit requested";
            }

            public static string Screenshot(string fileName = null)
            {
                fileName ??= "modkit_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
                var path = System.IO.Path.Combine(UnityEngine.Application.persistentDataPath, fileName);
                UnityEngine.ScreenCapture.CaptureScreenshot(path);
                return "Screenshot: " + path;
            }
        }

        public static class Quantum
        {
            public static Component FindConsole()
            {
                var type = TypeResolver.Find("Il2CppQFSW.QC.QuantumConsole");
                if (type == null)
                {
                    return null;
                }

                return ReflectionUtil.FindObjectsOfType(type).OfType<Component>().FirstOrDefault();
            }

            public static string Invoke(string command)
            {
                var console = FindConsole();
                if (console == null)
                {
                    throw new InvalidOperationException("Quantum Console not found");
                }

                string before;
                try
                {
                    before = ReflectionUtil.GetMember(console, "GetConsoleText")?.ToString() ?? string.Empty;
                }
                catch
                {
                    before = string.Empty;
                }

                var result = ReflectionUtil.Call(console, "InvokeCommand", new[] { command });
                string after;
                try
                {
                    after = ReflectionUtil.GetMember(console, "GetConsoleText")?.ToString() ?? string.Empty;
                }
                catch
                {
                    after = string.Empty;
                }

                var added = after.Length > before.Length && after.StartsWith(before, StringComparison.Ordinal)
                    ? after.Substring(before.Length)
                    : after;

                if (string.IsNullOrWhiteSpace(added))
                {
                    added = ReflectionUtil.Format(result);
                }

                var lines = added.Replace("\r", string.Empty).Split('\n');
                return string.Join("\n", lines.TakeLast(40)).Trim();
            }

            public static string Open()
            {
                var console = FindConsole();
                if (console == null)
                {
                    throw new InvalidOperationException("Quantum Console not found");
                }

                ReflectionUtil.Call(console, "Activate", new[] { "true" });
                return "Quantum Console opened";
            }

            public static string Close()
            {
                var console = FindConsole();
                if (console == null)
                {
                    throw new InvalidOperationException("Quantum Console not found");
                }

                ReflectionUtil.Call(console, "Deactivate", Array.Empty<string>());
                return "Quantum Console closed";
            }
        }
    }
}
