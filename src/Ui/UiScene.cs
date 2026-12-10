using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrainGoesRight.ModKit.Ui
{
    public static class UiScene
    {
        private const float RetryInterval = 0.5f;

        private static readonly Dictionary<string, Transform> RootCache =
            new Dictionary<string, Transform>(StringComparer.Ordinal);

        private static readonly Dictionary<string, Component> ComponentCache =
            new Dictionary<string, Component>(StringComparer.Ordinal);

        private static readonly Dictionary<string, float> NextAttempts =
            new Dictionary<string, float>(StringComparer.Ordinal);

        private static readonly HashSet<string> Warned = new HashSet<string>(StringComparer.Ordinal);

        public static event Action<string> SceneChanged;

        static UiScene()
        {
            try
            {
                SceneManager.sceneUnloaded += Il2CppInterop.Runtime.DelegateSupport
                    .ConvertDelegate<UnityEngine.Events.UnityAction<Scene>>(
                        new Action<Scene>(OnSceneUnloaded));
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: scene hook failed: " + ex.Message);
            }
        }

        public static Transform FindRoot(string sceneName, string objectName)
        {
            if (string.IsNullOrWhiteSpace(objectName))
            {
                return null;
            }

            var key = "root|" + SceneKey(sceneName) + "|" + objectName;
            if (RootCache.TryGetValue(key, out var cached))
            {
                if (UiUtil.Alive(cached))
                {
                    return cached;
                }

                RootCache.Remove(key);
            }

            if (!CanAttempt(key))
            {
                return null;
            }

            Transform found = null;
            try
            {
                var scene = GetScene(sceneName);
                if (!scene.isLoaded)
                {
                    return null;
                }

                var roots = scene.GetRootGameObjects();
                var separator = objectName.IndexOf('/');
                if (separator >= 0)
                {
                    var first = objectName.Substring(0, separator);
                    var rest = objectName.Substring(separator + 1);
                    foreach (var root in roots)
                    {
                        if (root == null)
                        {
                            continue;
                        }

                        var hit = UiUtil.FindPathFromNamed(root.transform, first, rest);
                        if (hit != null)
                        {
                            found = hit.transform;
                            break;
                        }
                    }
                }
                else
                {
                    foreach (var root in roots)
                    {
                        if (root == null)
                        {
                            continue;
                        }

                        found = UiUtil.FindNamed(root.transform, objectName);
                        if (found != null)
                        {
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                WarnOnce("root|" + key, "lookup failed for " + sceneName + "/" + objectName + ": " + ex.Message);
            }

            if (found != null)
            {
                RootCache[key] = found;
                NextAttempts.Remove(key);
                return found;
            }

            return null;
        }

        public static T FindComponent<T>(string sceneName) where T : Component
        {
            var key = "component|" + SceneKey(sceneName) + "|" + typeof(T).FullName;
            if (ComponentCache.TryGetValue(key, out var cached))
            {
                var typed = SafeCast<T>(cached);
                if (typed != null && UiUtil.Alive(typed))
                {
                    return typed;
                }

                ComponentCache.Remove(key);
            }

            if (!CanAttempt(key))
            {
                return null;
            }

            T found = null;
            try
            {
                var scene = GetScene(sceneName);
                if (!scene.isLoaded)
                {
                    return null;
                }

                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root == null)
                    {
                        continue;
                    }

                    found = root.GetComponentInChildren<T>(true);
                    if (found != null)
                    {
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                WarnOnce("component|" + key, "component lookup failed for " + typeof(T).Name + ": " + ex.Message);
            }

            if (found != null)
            {
                ComponentCache[key] = found;
                NextAttempts.Remove(key);
                return found;
            }

            return null;
        }

        public static void ClearCache()
        {
            RootCache.Clear();
            ComponentCache.Clear();
            NextAttempts.Clear();
            Warned.Clear();
            UiText.ClearCache();
        }

        private static T SafeCast<T>(Component component) where T : Component
        {
            if (component == null)
            {
                return null;
            }

            try
            {
                return component.TryCast<T>();
            }
            catch
            {
                return component as T;
            }
        }

        private static Scene GetScene(string sceneName)
        {
            return string.IsNullOrWhiteSpace(sceneName)
                ? SceneManager.GetActiveScene()
                : SceneManager.GetSceneByName(sceneName);
        }

        private static string SceneKey(string sceneName)
        {
            return string.IsNullOrWhiteSpace(sceneName) ? "#active" : sceneName;
        }

        private static bool CanAttempt(string key)
        {
            var now = Time.realtimeSinceStartup;
            if (NextAttempts.TryGetValue(key, out var next) && now < next)
            {
                return false;
            }

            NextAttempts[key] = now + RetryInterval;
            return true;
        }

        private static void WarnOnce(string key, string message)
        {
            if (!Warned.Add(key))
            {
                return;
            }

            MelonLogger.Warning("ModKit UI: " + message);
        }

        private static void OnSceneUnloaded(Scene scene)
        {
            ClearCache();
            var handler = SceneChanged;
            if (handler == null)
            {
                return;
            }

            try
            {
                handler(scene.name);
            }
            catch (Exception ex)
            {
                MelonLogger.Warning("ModKit UI: scene change handler failed: " + ex.Message);
            }
        }
    }
}
