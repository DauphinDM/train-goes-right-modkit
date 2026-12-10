using System;
using System.IO;
using System.Reflection;
using MelonLoader;

[assembly: MelonInfo(typeof(TrainGoesRight.ModKit.Bootstrap.ModKitBootstrap),
    "Train Goes Right ModKit", "0.2.0", "DauphinDM",
    "https://github.com/DauphinDM/train-goes-right-modkit")]
[assembly: MelonGame(null, null)]
[assembly: MelonColor(255, 214, 168, 86)]

namespace TrainGoesRight.ModKit.Bootstrap
{
    /// <summary>
    /// Tiny MelonLoader entry point. The reflection-heavy runtime is loaded from
    /// Mods/ModKit/ only after the il2cpp support module is ready.
    /// </summary>
    public sealed class ModKitBootstrap : MelonMod
    {
        private object _runtime;
        private MethodInfo _update;
        private MethodInfo _shutdown;

        public override void OnInitializeMelon()
        {
            MelonLogger.Msg("ModKit bootstrap loaded");
        }

        public override void OnUpdate()
        {
            if (_runtime == null)
            {
                LoadRuntime();
            }

            try
            {
                _update?.Invoke(_runtime, null);
            }
            catch (Exception ex)
            {
                MelonLogger.Error("ModKit update failed: " + ex.Message);
            }
        }

        public override void OnDeinitializeMelon()
        {
            try
            {
                _shutdown?.Invoke(_runtime, null);
            }
            catch
            {
            }
        }

        private void LoadRuntime()
        {
            try
            {
                var baseDir = Path.GetDirectoryName(GetType().Assembly.Location) ?? "Mods";
                Assembly assembly = null;
                try
                {
                    assembly = Assembly.Load("TrainGoesRight.ModKit");
                }
                catch
                {
                }

                if (assembly == null)
                {
                    var candidates = new[]
                    {
                        Path.Combine(baseDir, "..", "UserLibs", "TrainGoesRight.ModKit.dll"),
                        Path.Combine(baseDir, "ModKit", "TrainGoesRight.ModKit.dll"),
                        Path.Combine(baseDir, "TrainGoesRight.ModKit.dll")
                    };

                    var runtimePath = Array.Find(candidates, File.Exists);
                    if (runtimePath == null)
                    {
                        MelonLogger.Error("ModKit runtime not found in UserLibs or Mods");
                        return;
                    }

                    assembly = Assembly.LoadFrom(runtimePath);
                    MelonLogger.Msg("ModKit runtime loaded from " + runtimePath);
                }
                else
                {
                    MelonLogger.Msg("ModKit runtime loaded from UserLibs");
                }
                var type = assembly.GetType("TrainGoesRight.ModKit.ModKitMod", true);
                var create = type.GetMethod("Create", BindingFlags.Public | BindingFlags.Static);
                _runtime = create?.Invoke(null, null);
                _update = type.GetMethod("Update", BindingFlags.Public | BindingFlags.Instance);
                _shutdown = type.GetMethod("Shutdown", BindingFlags.Public | BindingFlags.Instance);
            }
            catch (Exception ex)
            {
                MelonLogger.Error("ModKit runtime load failed: " + ex);
            }
        }
    }
}
