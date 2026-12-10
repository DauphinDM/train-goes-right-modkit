using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TrainGoesRight.ModKit.Core;

namespace TrainGoesRight.ModKit.Patches
{
    public sealed class PatchRecord
    {
        public int Id { get; set; }
        public string TypeName { get; set; }
        public string MethodName { get; set; }
        public string Mode { get; set; }
        public MethodInfo Original { get; set; }
        public bool Active { get; set; }
    }

    public sealed class PatchManager
    {
        private readonly HarmonyLib.Harmony _harmony;
        private readonly List<PatchRecord> _records = new List<PatchRecord>();
        private int _nextId = 1;

        public PatchManager()
        {
            _harmony = new HarmonyLib.Harmony("tgr.modkit.runtime");
        }

        public PatchRecord Patch(string typeName, string methodName, string mode)
        {
            var type = TypeResolver.FindOrThrow(typeName);
            var method = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                                         BindingFlags.Instance | BindingFlags.Static)
                .FirstOrDefault(m => string.Equals(m.Name, methodName, StringComparison.OrdinalIgnoreCase));

            if (method == null)
            {
                throw new InvalidOperationException("Method not found: " + type.FullName + "." + methodName);
            }

            if (method.IsAbstract || method.GetMethodBody() == null)
            {
                // IL2CPP interop wrappers still have bodies, so this is mostly a guard for true abstracts.
                if (method.IsAbstract)
                {
                    throw new InvalidOperationException("Cannot patch an abstract method");
                }
            }

            var prefixName = string.Equals(mode, "block", StringComparison.OrdinalIgnoreCase)
                ? nameof(BlockPrefix)
                : nameof(LogPrefix);
            var prefix = typeof(PatchManager).GetMethod(prefixName,
                BindingFlags.Static | BindingFlags.NonPublic);
            if (prefix == null)
            {
                throw new InvalidOperationException("Patch prefix not found");
            }

            _harmony.Patch(method, prefix: new HarmonyMethod(prefix));

            var record = new PatchRecord
            {
                Id = _nextId++,
                TypeName = type.FullName,
                MethodName = method.Name,
                Mode = mode,
                Original = method,
                Active = true
            };
            _records.Add(record);
            return record;
        }

        public PatchRecord Unpatch(int id)
        {
            var record = _records.FirstOrDefault(r => r.Id == id);
            if (record == null)
            {
                throw new InvalidOperationException("Patch id not found: " + id);
            }

            if (record.Active && record.Original != null)
            {
                _harmony.Unpatch(record.Original, HarmonyPatchType.All, _harmony.Id);
                record.Active = false;
            }

            return record;
        }

        public string List()
        {
            if (_records.Count == 0)
            {
                return "No runtime patches";
            }

            return string.Join("\n", _records.Select(r =>
                "#" + r.Id + " " + r.TypeName + "." + r.MethodName +
                " [" + r.Mode + "] " + (r.Active ? "active" : "removed")));
        }

        public void UnpatchAll()
        {
            foreach (var record in _records.Where(r => r.Active).ToList())
            {
                try
                {
                    Unpatch(record.Id);
                }
                catch
                {
                }
            }
        }

        private static void LogPrefix(MethodBase __originalMethod, object[] __args)
        {
            try
            {
                var owner = __originalMethod?.DeclaringType?.FullName + "." + __originalMethod?.Name;
                var args = __args == null
                    ? "[]"
                    : "[" + string.Join(", ", __args.Select(a => ReflectionUtil.Format(a))) + "]";
                ModKitMod.Instance?.Print("[patch] " + owner + args);
            }
            catch
            {
            }
        }

        private static bool BlockPrefix(MethodBase __originalMethod, object[] __args)
        {
            try
            {
                var owner = __originalMethod?.DeclaringType?.FullName + "." + __originalMethod?.Name;
                var args = __args == null
                    ? "[]"
                    : "[" + string.Join(", ", __args.Select(a => ReflectionUtil.Format(a))) + "]";
                ModKitMod.Instance?.Print("[patch:block] " + owner + args);
            }
            catch
            {
            }

            return false;
        }
    }
}
