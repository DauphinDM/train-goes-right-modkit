using System;
using System.Globalization;
using System.Linq;
using TrainGoesRight.ModKit.Core;
using TrainGoesRight.ModKit.Game;
using UnityEngine;

namespace TrainGoesRight.ModKit.Commands
{
    public static class GameCommands
    {
        public static void Register(CommandRegistry registry, ModKitMod mod)
        {
            registry.Register("player", "player [info|pos|tp x y z|drop|carry]", "Local player helpers.", ctx =>
            {
                var action = ctx.Arg(0, "info");
                switch (action.ToLowerInvariant())
                {
                    case "info":
                        return GameApi.Player.Info();
                    case "pos":
                        return GameApi.Player.Position.ToString("0.###");
                    case "tp":
                    case "teleport":
                    {
                        ctx.Require(4, "player tp <x> <y> <z>");
                        var position = new Vector3(
                            float.Parse(ctx.Arg(1), CultureInfo.InvariantCulture),
                            float.Parse(ctx.Arg(2), CultureInfo.InvariantCulture),
                            float.Parse(ctx.Arg(3), CultureInfo.InvariantCulture));
                        GameApi.Player.Teleport(position);
                        return "Player teleported to " + position;
                    }
                    case "drop":
                        return GameApi.Player.Drop();
                    case "carry":
                        return GameApi.Player.IsCarrying(out var item)
                            ? "Carrying: " + item
                            : "Not carrying anything";
                    default:
                        throw new InvalidOperationException("Usage: player [info|pos|tp x y z|drop|carry]");
                }
            });

            registry.Register("train", "train [list|info|fuel kg|water kg|heat watts|damper 0-1|speed|tp x y z] [index]",
                "Locomotive simulation helpers.", ctx =>
            {
                var action = ctx.Arg(0, "info");
                var index = 0;
                if (IsIntegerAction(action) && ctx.Args.Length > 1 &&
                    int.TryParse(ctx.Arg(ctx.Args.Length - 1), out var parsedIndex))
                {
                    index = parsedIndex;
                }

                switch (action.ToLowerInvariant())
                {
                    case "list":
                    {
                        var trains = GameApi.Train.FindTrains();
                        return trains.Count == 0
                            ? "No trains"
                            : string.Join("\n", trains.Select((t, i) =>
                                i + ": " + ReflectionUtil.GetPath(t.transform)));
                    }
                    case "info":
                        return GameApi.Train.Info(index);
                    case "fuel":
                        ctx.Require(2, "train fuel <kg> [index]");
                        return GameApi.Train.AddFuel(ParseFloat(ctx.Arg(1)), ParseIndex(ctx.Arg(2), 0));
                    case "water":
                        ctx.Require(2, "train water <kg> [index]");
                        return GameApi.Train.AddWater(ParseFloat(ctx.Arg(1)), ParseIndex(ctx.Arg(2), 0));
                    case "heat":
                        ctx.Require(2, "train heat <watts> [index]");
                        return GameApi.Train.SetHeat(ParseFloat(ctx.Arg(1)), ParseIndex(ctx.Arg(2), 0));
                    case "damper":
                        ctx.Require(2, "train damper <0-1> [index]");
                        return GameApi.Train.SetDamper(ParseFloat(ctx.Arg(1)), ParseIndex(ctx.Arg(2), 0));
                    case "speed":
                        return GameApi.Train.Speed(index);
                    case "tp":
                    case "teleport":
                    {
                        ctx.Require(4, "train tp <x> <y> <z> [index]");
                        var position = new Vector3(
                            ParseFloat(ctx.Arg(1)),
                            ParseFloat(ctx.Arg(2)),
                            ParseFloat(ctx.Arg(3)));
                        return GameApi.Train.Teleport(position, ParseIndex(ctx.Arg(4), 0));
                    }
                    default:
                        throw new InvalidOperationException(
                            "Usage: train [list|info|fuel kg|water kg|heat watts|damper 0-1|speed|tp x y z] [index]");
                }
            });

            registry.Register("inv", "inv [list|give item [qty]|take item [qty]|items]", "Inventory helpers.", ctx =>
            {
                var action = ctx.Arg(0, "list");
                switch (action.ToLowerInvariant())
                {
                    case "list":
                        return GameApi.Inventory.List();
                    case "give":
                    {
                        ctx.Require(2, "inv give <item> [quantity]");
                        var quantity = int.TryParse(ctx.Arg(2, "1"), out var q) ? q : 1;
                        return GameApi.Inventory.Give(ctx.Arg(1), quantity);
                    }
                    case "take":
                    case "remove":
                    {
                        ctx.Require(2, "inv take <item> [quantity]");
                        var quantity = int.TryParse(ctx.Arg(2, "1"), out var q) ? q : 1;
                        return GameApi.Inventory.Remove(ctx.Arg(1), quantity);
                    }
                    case "items":
                        return GameApi.Inventory.ListAvailableItems();
                    default:
                        throw new InvalidOperationException("Usage: inv [list|give item [qty]|take item [qty]|items]");
                }
            });

            registry.Register("world", "world [info|scene|load <scene>|unlock|quit]", "World / scene helpers.", ctx =>
            {
                var action = ctx.Arg(0, "info");
                switch (action.ToLowerInvariant())
                {
                    case "info":
                        return GameApi.World.Info();
                    case "scene":
                        return GameApi.World.SceneName;
                    case "load":
                        ctx.Require(2, "world load <scene>");
                        return GameApi.World.LoadScene(ctx.Arg(1));
                    case "quit":
                        return GameApi.World.Quit();
                    case "unlock":
                    case "finish":
                        return GameApi.World.FinishLoading();
                    default:
                        throw new InvalidOperationException("Usage: world [info|scene|load <scene>|unlock|quit]");
                }
            });

            registry.Register("coop", "coop [status|host [max]|join <lobbyid>|invite|leave]",
                "Enable the game's dormant Steam/Netcode co-op stack.", ctx =>
            {
                var action = ctx.Arg(0, "status").ToLowerInvariant();
                switch (action)
                {
                    case "status":
                        return Coop.Status();
                    case "host":
                        return Coop.Host(int.TryParse(ctx.Arg(1, "4"), out var max) ? max : 4);
                    case "join":
                        ctx.Require(2, "coop join <lobbyid>");
                        return Coop.Join(ctx.Arg(1));
                    case "invite":
                        return Coop.Invite();
                    case "leave":
                        return Coop.Leave();
                    default:
                        throw new InvalidOperationException("Usage: coop [status|host [max]|join <lobbyid>|invite|leave]");
                }
            });

            registry.Register("qc", "qc <command>", "Run a command in the game's Quantum Console.", ctx =>
            {
                ctx.Require(1, "qc <command>");
                return GameApi.Quantum.Invoke(ctx.Rest(0));
            });

            registry.Register("qc.open", "qc.open", "Open the game's Quantum Console.", ctx => GameApi.Quantum.Open());
            registry.Register("qc.close", "qc.close", "Close the game's Quantum Console.", ctx => GameApi.Quantum.Close());

            registry.Register("game", "game", "Short game summary.", ctx =>
            {
                var player = GameApi.Player.FindPlayerObject();
                var trains = GameApi.Train.FindTrains();
                return "Scene: " + GameApi.World.SceneName +
                       "\nPlayer: " + (player != null ? ReflectionUtil.GetPath(player.transform) : "not found") +
                       "\nTrains: " + trains.Count +
                       "\nInventories: " + GameApi.Inventory.FindInventories().Count;
            });
        }

        private static bool IsIntegerAction(string action)
        {
            return action.Equals("info", StringComparison.OrdinalIgnoreCase) ||
                   action.Equals("speed", StringComparison.OrdinalIgnoreCase) ||
                   action.Equals("list", StringComparison.OrdinalIgnoreCase);
        }

        private static float ParseFloat(string value)
        {
            return float.Parse(value, CultureInfo.InvariantCulture);
        }

        private static int ParseIndex(string value, int fallback)
        {
            return int.TryParse(value, out var parsed) ? parsed : fallback;
        }
    }
}
