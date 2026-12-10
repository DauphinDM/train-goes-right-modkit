using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using TrainGoesRight.ModKit.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TrainGoesRight.ModKit.Core
{
    /// <summary>
    /// Resolves game, Unity and framework types by friendly name.
    /// </summary>
    public static class TypeResolver
    {
        private static readonly Dictionary<string, Type> Cache =
            new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);

        private static readonly object Sync = new object();

        public static Type Find(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            name = name.Trim();
            lock (Sync)
            {
                if (Cache.TryGetValue(name, out var cached))
                {
                    return cached;
                }
            }

            Type found = null;
            foreach (var candidate in Candidates(name))
            {
                found = Type.GetType(candidate, false);
                if (found != null)
                {
                    break;
                }

                foreach (var assembly in SafeAssemblies())
                {
                    try
                    {
                        found = assembly.GetType(candidate, false);
                        if (found != null)
                        {
                            break;
                        }
                    }
                    catch
                    {
                        // Some dynamic / IL2CPP assemblies throw on GetType. Ignore and continue.
                    }
                }

                if (found != null)
                {
                    break;
                }
            }

            if (found == null && !name.Contains("."))
            {
                foreach (var assembly in SafeAssemblies())
                {
                    try
                    {
                        found = assembly.GetTypes().FirstOrDefault(t =>
                            string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
                        if (found != null)
                        {
                            break;
                        }
                    }
                    catch
                    {
                    }
                }
            }

            if (found != null)
            {
                lock (Sync)
                {
                    Cache[name] = found;
                }
            }

            return found;
        }

        public static Type FindOrThrow(string name)
        {
            var type = Find(name);
            if (type == null)
            {
                throw new InvalidOperationException("Type not found: " + name);
            }

            return type;
        }

        public static List<Type> FindTypes(string pattern, int limit = 100)
        {
            var results = new List<Type>();
            var needle = pattern ?? string.Empty;
            foreach (var assembly in SafeAssemblies())
            {
                try
                {
                    foreach (var type in assembly.GetTypes())
                    {
                        if (type.FullName == null)
                        {
                            continue;
                        }

                        if (type.FullName.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            type.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            results.Add(type);
                        }
                    }
                }
                catch
                {
                }
            }

            return results
                .GroupBy(t => t.FullName)
                .Select(g => g.First())
                .OrderBy(t => t.FullName)
                .Take(limit)
                .ToList();
        }

        public static IEnumerable<Assembly> SafeAssemblies()
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (assembly.IsDynamic)
                {
                    continue;
                }

                yield return assembly;
            }
        }

        private static IEnumerable<string> Candidates(string name)
        {
            yield return name;

            // IL2CPP interop assemblies prefix namespaces with Il2Cpp.
            if (!name.StartsWith("Il2Cpp", StringComparison.OrdinalIgnoreCase) &&
                !name.StartsWith("UnityEngine", StringComparison.OrdinalIgnoreCase) &&
                !name.StartsWith("System", StringComparison.OrdinalIgnoreCase))
            {
                yield return "Il2Cpp" + name;
            }

            if (name.StartsWith("Il2Cpp", StringComparison.OrdinalIgnoreCase))
            {
                yield return name.Substring(6);
            }

            // Try common Unity namespaces for short names.
            if (!name.Contains("."))
            {
                yield return "UnityEngine." + name;
                yield return "UnityEngine.SceneManagement." + name;
                yield return "Il2Cpp" + name;
            }
        }
    }

    public static class ReflectionUtil
    {
        private const BindingFlags InstanceFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.IgnoreCase;

        private const BindingFlags StaticFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.IgnoreCase;

        private static readonly HashSet<string> IgnoredMembers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "NativeMethodInfoPtr", "NativeFieldInfoPtr", "NativeClassPtr"
        };

        public static UnityEngine.Object TryCastObject(UnityEngine.Object obj, Type type)
        {
            if (obj == null || type == null)
            {
                return null;
            }

            if (type.IsInstanceOfType(obj))
            {
                return obj;
            }

            try
            {
                if (obj is Il2CppObjectBase il2CppObject)
                {
                    var method = typeof(Il2CppObjectBase).GetMethod("TryCast");
                    if (method != null)
                    {
                        var cast = method.MakeGenericMethod(type).Invoke(il2CppObject, null);
                        return cast as UnityEngine.Object;
                    }
                }
            }
            catch
            {
            }

            return null;
        }

        public static GameObject AsGameObject(UnityEngine.Object obj)
        {
            return obj as GameObject ?? TryCastObject(obj, typeof(GameObject)) as GameObject;
        }

        public static Component AsComponent(UnityEngine.Object obj)
        {
            return obj as Component ?? TryCastObject(obj, typeof(Component)) as Component;
        }

        public static object GetMember(object target, string path)
        {
            if (target == null)
            {
                return null;
            }

            foreach (var segment in (path ?? string.Empty).Split('.'))
            {
                if (string.IsNullOrWhiteSpace(segment))
                {
                    continue;
                }

                target = target is Type type
                    ? GetStaticMember(type, segment.Trim())
                    : GetInstanceMember(target, segment.Trim());
            }

            return target;
        }

        public static object GetInstanceMember(object target, string name)
        {
            var type = target.GetType();
            var property = type.GetProperty(name, InstanceFlags);
            if (property != null && property.GetIndexParameters().Length == 0 && property.CanRead)
            {
                return property.GetValue(target);
            }

            var field = type.GetField(name, InstanceFlags);
            if (field != null)
            {
                return field.GetValue(target);
            }

            var method = type.GetMethod(name, InstanceFlags, null, Type.EmptyTypes, null);
            if (method != null)
            {
                return method.Invoke(target, null);
            }

            throw new MissingMemberException(type.FullName, name);
        }

        public static object GetStaticMember(Type type, string name)
        {
            var property = type.GetProperty(name, StaticFlags);
            if (property != null && property.GetIndexParameters().Length == 0 && property.CanRead)
            {
                return property.GetValue(null);
            }

            var field = type.GetField(name, StaticFlags);
            if (field != null)
            {
                return field.GetValue(null);
            }

            var method = type.GetMethod(name, StaticFlags, null, Type.EmptyTypes, null);
            if (method != null)
            {
                return method.Invoke(null, null);
            }

            throw new MissingMemberException(type.FullName, name);
        }

        public static object SetMember(object target, string path, string value)
        {
            var parts = (path ?? string.Empty).Split('.');
            if (parts.Length == 0)
            {
                throw new InvalidOperationException("Missing member path");
            }

            object owner = target;
            for (var i = 0; i < parts.Length - 1; i++)
            {
                owner = owner is Type type
                    ? GetStaticMember(type, parts[i])
                    : GetInstanceMember(owner, parts[i]);
            }

            var leaf = parts[parts.Length - 1];
            if (owner is Type staticType)
            {
                var property = staticType.GetProperty(leaf, StaticFlags);
                if (property != null && property.CanWrite)
                {
                    property.SetValue(null, ConvertValue(value, property.PropertyType));
                    return property.GetValue(null);
                }

                var field = staticType.GetField(leaf, StaticFlags);
                if (field != null)
                {
                    field.SetValue(null, ConvertValue(value, field.FieldType));
                    return field.GetValue(null);
                }

                throw new MissingMemberException(staticType.FullName, leaf);
            }
            else
            {
                var type = owner.GetType();
                var property = type.GetProperty(leaf, InstanceFlags);
                if (property != null && property.CanWrite)
                {
                    property.SetValue(owner, ConvertValue(value, property.PropertyType));
                    return property.GetValue(owner);
                }

                var field = type.GetField(leaf, InstanceFlags);
                if (field != null)
                {
                    field.SetValue(owner, ConvertValue(value, field.FieldType));
                    return field.GetValue(owner);
                }

                throw new MissingMemberException(type.FullName, leaf);
            }
        }

        public static object SetMemberValue(object target, string path, object value)
        {
            var parts = (path ?? string.Empty).Split('.');
            if (parts.Length == 0)
            {
                throw new InvalidOperationException("Missing member path");
            }

            object owner = target;
            for (var i = 0; i < parts.Length - 1; i++)
            {
                owner = owner is Type type
                    ? GetStaticMember(type, parts[i])
                    : GetInstanceMember(owner, parts[i]);
            }

            var leaf = parts[parts.Length - 1];
            if (owner is Type staticType)
            {
                var property = staticType.GetProperty(leaf, StaticFlags);
                if (property != null && property.CanWrite)
                {
                    property.SetValue(null, value);
                    return property.GetValue(null);
                }

                var field = staticType.GetField(leaf, StaticFlags);
                if (field != null)
                {
                    field.SetValue(null, value);
                    return field.GetValue(null);
                }

                throw new MissingMemberException(staticType.FullName, leaf);
            }

            var instanceType = owner.GetType();
            var instanceProperty = instanceType.GetProperty(leaf, InstanceFlags);
            if (instanceProperty != null && instanceProperty.CanWrite)
            {
                instanceProperty.SetValue(owner, value);
                return instanceProperty.GetValue(owner);
            }

            var instanceField = instanceType.GetField(leaf, InstanceFlags);
            if (instanceField != null)
            {
                instanceField.SetValue(owner, value);
                return instanceField.GetValue(owner);
            }

            throw new MissingMemberException(instanceType.FullName, leaf);
        }

        public static object Call(object target, string methodName, string[] args)
        {
            var type = target is Type staticType ? staticType : target.GetType();
            var flags = target is Type ? StaticFlags : InstanceFlags;
            var candidates = type.GetMethods(flags)
                .Where(m => string.Equals(m.Name, methodName, StringComparison.OrdinalIgnoreCase))
                .Where(m => !m.IsGenericMethodDefinition)
                .Where(m => m.GetParameters().Length == args.Length)
                .ToList();

            if (candidates.Count == 0)
            {
                var any = type.GetMethods(flags)
                    .Where(m => string.Equals(m.Name, methodName, StringComparison.OrdinalIgnoreCase))
                    .Select(m => m.Name + "(" + string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name)) + ")")
                    .Distinct()
                    .Take(12)
                    .ToList();
                throw new MissingMethodException(
                    type.FullName + "." + methodName,
                    any.Count == 0 ? "no overloads found" : string.Join(" | ", any));
            }

            Exception last = null;
            foreach (var method in candidates)
            {
                try
                {
                    var parameters = method.GetParameters();
                    var converted = new object[args.Length];
                    for (var i = 0; i < args.Length; i++)
                    {
                        converted[i] = ConvertValue(args[i], parameters[i].ParameterType);
                    }

                    return method.Invoke(target is Type ? null : target, converted);
                }
                catch (Exception ex)
                {
                    last = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                }
            }

            throw new InvalidOperationException("No suitable overload for " + methodName + ": " + last?.Message, last);
        }

        public static object CallTyped(object target, string methodName, params object[] args)
        {
            var type = target is Type staticType ? staticType : target.GetType();
            var flags = target is Type ? StaticFlags : InstanceFlags;
            var candidates = type.GetMethods(flags)
                .Where(m => string.Equals(m.Name, methodName, StringComparison.OrdinalIgnoreCase))
                .Where(m => !m.IsGenericMethodDefinition)
                .Where(m => m.GetParameters().Length == (args?.Length ?? 0))
                .ToList();

            Exception last = null;
            foreach (var method in candidates)
            {
                try
                {
                    var parameters = method.GetParameters();
                    var converted = new object[args?.Length ?? 0];
                    for (var i = 0; i < converted.Length; i++)
                    {
                        var arg = args[i];
                        var parameterType = parameters[i].ParameterType;
                        if (arg == null || parameterType.IsInstanceOfType(arg))
                        {
                            converted[i] = arg;
                        }
                        else
                        {
                            converted[i] = Convert.ChangeType(arg, parameterType, CultureInfo.InvariantCulture);
                        }
                    }

                    return method.Invoke(target is Type ? null : target, converted);
                }
                catch (Exception ex)
                {
                    last = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                }
            }

            throw new InvalidOperationException("No suitable overload for " + methodName + ": " + last?.Message, last);
        }

        public static object ConvertValue(string text, Type type)
        {
            if (type == null)
            {
                return text;
            }

            if (text == null)
            {
                return null;
            }

            text = text.Trim();
            if (string.Equals(text, "null", StringComparison.OrdinalIgnoreCase) && !type.IsValueType)
            {
                return null;
            }

            if (type == typeof(string) || type == typeof(object))
            {
                return text;
            }

            if (type == typeof(bool))
            {
                if (bool.TryParse(text, out var b))
                {
                    return b;
                }

                if (text == "1") return true;
                if (text == "0") return false;
                throw new FormatException("Expected bool, got: " + text);
            }

            if (type.IsEnum)
            {
                return Enum.Parse(type, text, true);
            }

            if (type == typeof(Vector2))
            {
                var v = ParseFloats(text, 2);
                return new Vector2(v[0], v[1]);
            }

            if (type == typeof(Vector3))
            {
                var v = ParseFloats(text, 3);
                return new Vector3(v[0], v[1], v[2]);
            }

            if (type == typeof(Vector4))
            {
                var v = ParseFloats(text, 4);
                return new Vector4(v[0], v[1], v[2], v[3]);
            }

            if (type == typeof(Quaternion))
            {
                var v = ParseFloats(text, 3);
                return Quaternion.Euler(v[0], v[1], v[2]);
            }

            if (type == typeof(Color))
            {
                var v = ParseFloats(text, 3);
                return new Color(v[0], v[1], v[2]);
            }

            if (type == typeof(Type))
            {
                return TypeResolver.FindOrThrow(text);
            }

            if (typeof(UnityEngine.Object).IsAssignableFrom(type))
            {
                var obj = TargetResolver.ResolveObject(text);
                if (obj == null)
                {
                    throw new InvalidOperationException("Unity object not found: " + text);
                }

                if (!type.IsInstanceOfType(obj))
                {
                    var component = ReflectionUtil.GetComponent(obj, type);
                    if (component != null)
                    {
                        return component;
                    }

                    throw new InvalidOperationException(
                        "Object '" + text + "' is not a " + type.Name);
                }

                return obj;
            }

            if (type == typeof(char) && text.Length == 1)
            {
                return text[0];
            }

            try
            {
                return Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
            }
            catch
            {
                // IL2CPP structs can expose fields but not primitive conversion.
                var ctor = type.GetConstructor(new[] { typeof(string) });
                if (ctor != null)
                {
                    return ctor.Invoke(new object[] { text });
                }

                throw;
            }
        }

        private static float[] ParseFloats(string text, int count)
        {
            var parts = text
                .Replace("(", string.Empty)
                .Replace(")", string.Empty)
                .Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < count)
            {
                throw new FormatException("Expected " + count + " numbers, got: " + text);
            }

            var result = new float[count];
            for (var i = 0; i < count; i++)
            {
                result[i] = float.Parse(parts[i], CultureInfo.InvariantCulture);
            }

            return result;
        }

        public static UnityEngine.Object FindObjectByInstanceId(int instanceId)
        {
            try
            {
                var method = typeof(UnityEngine.Object).GetMethod(
                    "FindObjectFromInstanceID",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (method != null)
                {
                    var obj = method.Invoke(null, new object[] { instanceId }) as UnityEngine.Object;
                    return AsGameObject(obj) ?? (UnityEngine.Object)AsComponent(obj) ?? obj;
                }
            }
            catch
            {
            }

            return null;
        }

        public static UnityEngine.Object[] FindObjectsOfType(Type type, bool includeInactive = true)
        {
            if (type == null || !typeof(UnityEngine.Object).IsAssignableFrom(type))
            {
                return Array.Empty<UnityEngine.Object>();
            }

            if (typeof(ScriptableObject).IsAssignableFrom(type))
            {
                return FindAssetsOfType(type);
            }

            if (!typeof(Component).IsAssignableFrom(type) && type != typeof(GameObject))
            {
                return Array.Empty<UnityEngine.Object>();
            }

            var il2CppType = Il2CppType.From(type);

            // Resources.FindObjectsOfTypeAll sees DontDestroyOnLoad objects and
            // prefab instances that SceneManager.GetRootGameObjects misses.
            try
            {
                var all = Resources.FindObjectsOfTypeAll(il2CppType);
                if (all != null)
                {
                    var results = new List<UnityEngine.Object>();
                    foreach (var obj in all)
                    {
                        if (obj == null)
                        {
                            continue;
                        }

                        var typed = TryCastObject(obj, type);
                        if (typed != null)
                        {
                            results.Add(typed);
                            continue;
                        }

                        var go = AsGameObject(obj);
                        if (go != null)
                        {
                            results.Add(go);
                            continue;
                        }

                        var component = AsComponent(obj);
                        if (component != null)
                        {
                            results.Add(component);
                        }
                    }

                    if (results.Count > 0)
                    {
                        return results.Distinct().ToArray();
                    }
                }
            }
            catch (Exception ex)
            {
                ModKitMod.Instance?.Error("FindObjectsOfType(" + type.FullName + "): " + ex.Message);
            }

            // Fallback: walk every loaded scene manually.
            try
            {
                var results = new List<UnityEngine.Object>();
                for (var sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
                {
                    var scene = SceneManager.GetSceneAt(sceneIndex);
                    if (!scene.isLoaded)
                    {
                        continue;
                    }

                    foreach (var root in scene.GetRootGameObjects())
                    {
                        var components = root.GetComponentsInChildren(il2CppType, includeInactive);
                        foreach (var component in components)
                        {
                            if (component != null)
                            {
                                results.Add(component);
                            }
                        }
                    }
                }

                return results.Distinct().ToArray();
            }
            catch
            {
            }

            return Array.Empty<UnityEngine.Object>();
        }

        public static UnityEngine.Object[] FindAssetsOfType(Type type)
        {
            if (type == null || !typeof(UnityEngine.Object).IsAssignableFrom(type))
            {
                return Array.Empty<UnityEngine.Object>();
            }

            try
            {
                var objects = Resources.FindObjectsOfTypeAll(Il2CppType.From(type));
                if (objects == null)
                {
                    return Array.Empty<UnityEngine.Object>();
                }

                var results = new List<UnityEngine.Object>();
                foreach (var obj in objects)
                {
                    var cast = TryCastObject(obj, type);
                    if (cast != null)
                    {
                        results.Add(cast);
                    }
                }

                return results.ToArray();
            }
            catch (Exception ex)
            {
                ModKitMod.Instance?.Error("FindAssetsOfType(" + type.FullName + "): " + ex.Message);
                return Array.Empty<UnityEngine.Object>();
            }
        }

        public static UnityEngine.Component GetComponent(UnityEngine.Object obj, Type type)
        {
            var il2CppType = Il2CppType.From(type);
            if (obj is GameObject go)
            {
                return go.GetComponent(il2CppType);
            }

            if (obj is Component component)
            {
                if (type.IsInstanceOfType(component))
                {
                    return component;
                }

                return component.gameObject.GetComponent(il2CppType);
            }

            return null;
        }

        public static GameObject GetGameObject(object obj)
        {
            if (obj is GameObject go)
            {
                return go;
            }

            if (obj is Component component)
            {
                return component.gameObject;
            }

            return null;
        }

        public static GameObject FindGameObject(string nameOrPath)
        {
            if (string.IsNullOrWhiteSpace(nameOrPath))
            {
                return null;
            }

            var direct = GameObject.Find(nameOrPath);
            if (direct != null)
            {
                return direct;
            }

            foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>(true))
            {
                if (string.Equals(go.name, nameOrPath, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(GetPath(go.transform), nameOrPath, StringComparison.OrdinalIgnoreCase) ||
                    GetPath(go.transform).EndsWith("/" + nameOrPath, StringComparison.OrdinalIgnoreCase))
                {
                    return go;
                }
            }

            return null;
        }

        public static string GetPath(Transform transform)
        {
            var parts = new List<string>();
            var current = transform;
            while (current != null)
            {
                parts.Add(current.name);
                current = current.parent;
            }

            parts.Reverse();
            return string.Join("/", parts);
        }

        public static string Format(object value, int depth = 0)
        {
            if (value == null)
            {
                return "null";
            }

            if (value is string text)
            {
                return text;
            }

            if (value is bool flag)
            {
                return flag ? "true" : "false";
            }

            if (value is float f)
            {
                return f.ToString("0.###", CultureInfo.InvariantCulture);
            }

            if (value is double d)
            {
                return d.ToString("0.###", CultureInfo.InvariantCulture);
            }

            if (value is UnityEngine.Object unityObject)
            {
                if (unityObject == null)
                {
                    return "null";
                }

                return unityObject.name + " (" + unityObject.GetType().Name + "#" + unityObject.GetInstanceID() + ")";
            }

            if (value is System.Collections.IEnumerable enumerable && depth < 2)
            {
                var values = new List<string>();
                var count = 0;
                foreach (var item in enumerable)
                {
                    values.Add(Format(item, depth + 1));
                    if (++count >= 20)
                    {
                        values.Add("...");
                        break;
                    }
                }

                return "[" + string.Join(", ", values) + "]";
            }

            return value.ToString();
        }

        public static string DescribeType(Type type, bool includeNonPublic = true)
        {
            var lines = new List<string>
            {
                type.FullName + (type.IsAbstract ? " (abstract)" : string.Empty) +
                (type.IsSealed ? " (sealed)" : string.Empty),
                "Assembly: " + type.Assembly.GetName().Name,
                "Base: " + (type.BaseType?.FullName ?? "none")
            };

            var flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
            if (includeNonPublic)
            {
                flags |= BindingFlags.NonPublic;
            }

            lines.Add("Properties:");
            foreach (var property in type.GetProperties(flags)
                .Where(p => !IgnoredMembers.Any(i => p.Name.StartsWith(i, StringComparison.Ordinal)))
                .OrderBy(p => p.Name))
            {
                lines.Add("  " + (property.GetMethod?.IsStatic == true ? "static " : string.Empty) +
                          property.PropertyType.Name + " " + property.Name +
                          (property.CanRead ? " get" : string.Empty) +
                          (property.CanWrite ? " set" : string.Empty));
            }

            lines.Add("Fields:");
            foreach (var field in type.GetFields(flags)
                .Where(f => !IgnoredMembers.Any(i => f.Name.StartsWith(i, StringComparison.Ordinal)))
                .OrderBy(f => f.Name))
            {
                lines.Add("  " + (field.IsStatic ? "static " : string.Empty) +
                          field.FieldType.Name + " " + field.Name);
            }

            lines.Add("Methods:");
            foreach (var method in type.GetMethods(flags)
                .Where(m => !m.IsSpecialName)
                .Where(m => !IgnoredMembers.Any(i => m.Name.StartsWith(i, StringComparison.Ordinal)))
                .OrderBy(m => m.Name))
            {
                var parameters = string.Join(", ", method.GetParameters()
                    .Select(p => p.ParameterType.Name + " " + p.Name));
                lines.Add("  " + (method.IsStatic ? "static " : string.Empty) +
                          method.ReturnType.Name + " " + method.Name + "(" + parameters + ")");
            }

            return string.Join("\n", lines.Take(400));
        }
    }

    public sealed class TargetRef
    {
        public object Value { get; set; }
        public Type StaticType { get; set; }
        public string Description { get; set; }

        public bool IsStatic => StaticType != null;

        public override string ToString()
        {
            return Description ?? (StaticType != null ? "type:" + StaticType.FullName : Value?.ToString() ?? "null");
        }
    }

    public static class TargetResolver
    {
        public static TargetRef Resolve(string target)
        {
            if (string.IsNullOrWhiteSpace(target))
            {
                throw new InvalidOperationException("Missing target");
            }

            target = target.Trim();
            if (target.StartsWith("type:", StringComparison.OrdinalIgnoreCase))
            {
                var type = TypeResolver.FindOrThrow(target.Substring(5));
                return new TargetRef { StaticType = type, Description = "type:" + type.FullName };
            }

            if (target.StartsWith("obj:", StringComparison.OrdinalIgnoreCase) ||
                target.StartsWith("go:", StringComparison.OrdinalIgnoreCase))
            {
                var name = target.Substring(target.IndexOf(':') + 1);
                var go = ReflectionUtil.FindGameObject(name);
                if (go == null)
                {
                    throw new InvalidOperationException("GameObject not found: " + name);
                }

                return new TargetRef { Value = go, Description = "obj:" + ReflectionUtil.GetPath(go.transform) };
            }

            if (target.StartsWith("comp:", StringComparison.OrdinalIgnoreCase))
            {
                var parts = target.Substring(5).Split(new[] { ':' }, 2);
                if (parts.Length != 2)
                {
                    throw new InvalidOperationException("Use comp:<gameobject>:<type>");
                }

                var go = ReflectionUtil.FindGameObject(parts[0]);
                if (go == null)
                {
                    throw new InvalidOperationException("GameObject not found: " + parts[0]);
                }

                var type = TypeResolver.FindOrThrow(parts[1]);
                var component = ReflectionUtil.GetComponent(go, type);
                if (component == null)
                {
                    throw new InvalidOperationException(type.Name + " not found on " + parts[0]);
                }

                return new TargetRef { Value = component, Description = "comp:" + parts[0] + ":" + type.Name };
            }

            if (target.StartsWith("asset:", StringComparison.OrdinalIgnoreCase))
            {
                var parts = target.Substring(6).Split(new[] { ':' }, 2);
                if (parts.Length != 2)
                {
                    throw new InvalidOperationException("Use asset:<type>:<name-or-instanceId>");
                }

                var type = TypeResolver.FindOrThrow(parts[0]);
                var assets = ReflectionUtil.FindAssetsOfType(type);
                var match = assets.FirstOrDefault(a =>
                    string.Equals(a.name, parts[1], StringComparison.OrdinalIgnoreCase) ||
                    a.GetInstanceID().ToString() == parts[1]);
                if (match == null)
                {
                    throw new InvalidOperationException("Asset not found: " + parts[1]);
                }

                return new TargetRef { Value = match, Description = "asset:" + parts[0] + ":" + match.name };
            }

            if (target.StartsWith("id:", StringComparison.OrdinalIgnoreCase))
            {
                if (!int.TryParse(target.Substring(3), out var id))
                {
                    throw new InvalidOperationException("Invalid instance id: " + target);
                }

                var obj = ReflectionUtil.FindObjectByInstanceId(id);
                if (obj == null)
                {
                    throw new InvalidOperationException("Instance id not found: " + id);
                }

                return new TargetRef { Value = obj, Description = "id:" + id };
            }

            if (string.Equals(target, "player", StringComparison.OrdinalIgnoreCase))
            {
                var player = GameApi.Player.FindPlayerObject();
                if (player == null)
                {
                    throw new InvalidOperationException("No local player found");
                }

                return new TargetRef { Value = player, Description = "player:" + ReflectionUtil.GetPath(player.transform) };
            }

            if (string.Equals(target, "train", StringComparison.OrdinalIgnoreCase))
            {
                var train = GameApi.Train.FindNearestTrainObject();
                if (train == null)
                {
                    throw new InvalidOperationException("No train found");
                }

                return new TargetRef { Value = train, Description = "train:" + train.name };
            }

            var asType = TypeResolver.Find(target);
            if (asType != null)
            {
                return new TargetRef { StaticType = asType, Description = "type:" + asType.FullName };
            }

            var asObject = ReflectionUtil.FindGameObject(target);
            if (asObject != null)
            {
                return new TargetRef { Value = asObject, Description = "obj:" + ReflectionUtil.GetPath(asObject.transform) };
            }

            throw new InvalidOperationException("Target not found: " + target);
        }

        public static UnityEngine.Object ResolveObject(string target)
        {
            if (string.IsNullOrWhiteSpace(target))
            {
                return null;
            }

            var resolved = Resolve(target);
            if (resolved.Value is UnityEngine.Object obj)
            {
                return obj;
            }

            if (resolved.StaticType != null)
            {
                return null;
            }

            return null;
        }
    }
}
