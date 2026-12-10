using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainGoesRight.ModKit.Core;
using TrainGoesRight.ModKit.Game;
using UnityEngine;

namespace TrainGoesRight.ModKit.Commands
{
    public static class CoreCommands
    {
        public static void Register(CommandRegistry registry, ModKitMod mod)
        {
            registry.Register("help", "help [command]", "Show command help.", ctx =>
                ctx.Arg(0) != null ? mod.Commands.Help(ctx.Arg(0)) : mod.Commands.Help(), "?");

            registry.Register("status", "status", "Show mod, scene and server status.", ctx =>
            {
                var lines = new[]
                {
                    "ModKit " + BuildInfo.Version,
                    "Scene: " + GameApi.World.SceneName,
                    "Remote: " + (mod.Remote != null && mod.Remote.Running ? "listening on 127.0.0.1:" + mod.Remote.Port : "off"),
                    "Unity main thread queue: " + mod.Dispatcher.Pending,
                    "Runtime patches: " + mod.Patches.List().Replace("\n", " | "),
                    "Player: " + (GameApi.Player.FindPlayerObject()?.name ?? "not found"),
                    "Trains: " + GameApi.Train.FindTrains().Count,
                    "Inventories: " + GameApi.Inventory.FindInventories().Count
                };
                return string.Join("\n", lines);
            });

            registry.Register("clear", "clear", "Clear the in-game console output.", ctx =>
            {
                mod.ClearOutput();
                return "Cleared";
            });

            registry.Register("echo", "echo <text>", "Print text back.", ctx => ctx.Rest(0));

            registry.Register("ui", "ui [on|off|toggle]", "Show, hide or toggle the game's Quantum Console.", ctx =>
            {
                var mode = ctx.Arg(0, "toggle");
                if (string.Equals(mode, "on", StringComparison.OrdinalIgnoreCase))
                {
                    return GameApi.Quantum.Open();
                }

                if (string.Equals(mode, "off", StringComparison.OrdinalIgnoreCase))
                {
                    return GameApi.Quantum.Close();
                }

                var console = GameApi.Quantum.FindConsole();
                var active = console != null && ReflectionUtil.GetMember(console, "IsActive") is bool b && b;
                return active ? GameApi.Quantum.Close() : GameApi.Quantum.Open();
            });


            registry.Register("timescale", "timescale [value]", "Get or set Unity time scale.", ctx =>
            {
                if (ctx.Arg(0) == null)
                {
                    return GameApi.World.TimeScale.ToString("0.###");
                }

                GameApi.World.TimeScale = float.Parse(ctx.Arg(0), System.Globalization.CultureInfo.InvariantCulture);
                return "TimeScale = " + GameApi.World.TimeScale.ToString("0.###");
            });

            registry.Register("scene", "scene", "Show current scene.", ctx => GameApi.World.SceneName);

            registry.Register("quit", "quit", "Quit the game.", ctx => GameApi.World.Quit());

            registry.Register("screenshot", "screenshot [file]", "Capture a screenshot to persistentDataPath.", ctx =>
                GameApi.World.Screenshot(ctx.Arg(0)));

            registry.Register("gc", "gc", "Force a managed garbage collection.", ctx =>
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                return "GC complete";
            });


            registry.Register("findall", "findall <type>", "List all loaded objects of a type via Resources.", ctx =>
            {
                ctx.Require(1, "findall <type>");
                var type = TypeResolver.FindOrThrow(ctx.Arg(0));
                var objects = ReflectionUtil.FindAssetsOfType(type);
                return objects.Length == 0
                    ? "No objects"
                    : string.Join("\n", objects.Take(40).Select(o => o == null
                        ? "null"
                        : o.name + " [" + o.GetType().Name + "#" + o.GetInstanceID() + "]"));
            });
        }
    }
}
