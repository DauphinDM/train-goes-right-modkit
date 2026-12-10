using System;
using TrainGoesRight.ModKit.Core;

namespace TrainGoesRight.ModKit.Commands
{
    public static class PatchCommands
    {
        public static void Register(CommandRegistry registry, ModKitMod mod)
        {
            registry.Register("patch", "patch log|block <type> <method> | patch list | patch off <id>",
                "Add, list or remove runtime Harmony patches.", ctx =>
            {
                ctx.Require(1, "patch log|block <type> <method> | patch list | patch off <id>");
                var action = ctx.Arg(0).ToLowerInvariant();
                switch (action)
                {
                    case "list":
                        return mod.Patches.List();
                    case "off":
                    case "remove":
                    case "unpatch":
                    {
                        ctx.Require(2, "patch off <id>");
                        var record = mod.Patches.Unpatch(int.Parse(ctx.Arg(1)));
                        return "Removed patch #" + record.Id + " " + record.TypeName + "." + record.MethodName;
                    }
                    case "log":
                    case "block":
                    {
                        ctx.Require(3, "patch " + action + " <type> <method>");
                        var record = mod.Patches.Patch(ctx.Arg(1), ctx.Arg(2), action);
                        return "Patch #" + record.Id + " " + record.TypeName + "." + record.MethodName +
                               " [" + record.Mode + "]";
                    }
                    default:
                        throw new InvalidOperationException(
                            "Usage: patch log|block <type> <method> | patch list | patch off <id>");
                }
            });
        }
    }
}
