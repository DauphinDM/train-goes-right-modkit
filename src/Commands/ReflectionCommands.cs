using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TrainGoesRight.ModKit.Core;

namespace TrainGoesRight.ModKit.Commands
{
    public static class ReflectionCommands
    {
        public static void Register(CommandRegistry registry, ModKitMod mod)
        {
            registry.Register("types", "types <pattern> [limit]", "Search loaded types by name.", ctx =>
            {
                ctx.Require(1, "types <pattern> [limit]");
                var limit = int.TryParse(ctx.Arg(1, "60"), out var parsed) ? parsed : 60;
                var types = TypeResolver.FindTypes(ctx.Arg(0), Math.Max(1, Math.Min(limit, 500)));
                return types.Count == 0
                    ? "No matching types"
                    : string.Join("\n", types.Select(t => t.FullName));
            });

            registry.Register("type", "type <name>", "Show members of a type.", ctx =>
            {
                ctx.Require(1, "type <name>");
                return ReflectionUtil.DescribeType(TypeResolver.FindOrThrow(ctx.Arg(0)));
            });

            registry.Register("members", "members <target>", "Show members of a target's type.", ctx =>
            {
                ctx.Require(1, "members <target>");
                var target = TargetResolver.Resolve(ctx.Arg(0));
                var type = target.StaticType ?? target.Value.GetType();
                return ReflectionUtil.DescribeType(type);
            });

            registry.Register("find", "find <type> [limit]", "Find loaded objects of a type.", ctx =>
            {
                ctx.Require(1, "find <type> [limit]");
                var limit = int.TryParse(ctx.Arg(1, "30"), out var parsed) ? parsed : 30;
                var objects = DescribeObjects(ReflectionUtil.FindObjectsOfType(TypeResolver.FindOrThrow(ctx.Arg(0))),
                    Math.Max(1, Math.Min(limit, 500)));
                return objects;
            });

            registry.Register("objects", "objects [limit]", "List root GameObjects in the active scene.", ctx =>
            {
                var limit = int.TryParse(ctx.Arg(0, "60"), out var parsed) ? parsed : 60;
                var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
                var lines = roots.Take(Math.Max(1, Math.Min(limit, 500)))
                    .Select(go => go.name + " (" + go.transform.childCount + " children)");
                return string.Join("\n", lines);
            });

            registry.Register("components", "components <gameobject>", "List components on a GameObject.", ctx =>
            {
                ctx.Require(1, "components <gameobject>");
                var go = ReflectionUtil.FindGameObject(ctx.Arg(0));
                if (go == null)
                {
                    throw new InvalidOperationException("GameObject not found: " + ctx.Arg(0));
                }

                var components = go.GetComponents<UnityEngine.Component>();
                return components.Length == 0
                    ? "No components"
                    : string.Join("\n", components.Select((c, i) =>
                        i + ": " + c.GetType().FullName + " (" + c.GetType().Name + ")"));
            });

            registry.Register("get", "get <target> <member>", "Read a property, field or zero-arg method.", ctx =>
            {
                ctx.Require(2, "get <target> <member>");
                var target = TargetResolver.Resolve(ctx.Arg(0));
                var value = target.IsStatic
                    ? ReflectionUtil.GetStaticMember(target.StaticType, ctx.Arg(1))
                    : ReflectionUtil.GetMember(target.Value, ctx.Arg(1));
                return ReflectionUtil.Format(value);
            });

            registry.Register("set", "set <target> <member> <value...>", "Write a property or field.", ctx =>
            {
                ctx.Require(3, "set <target> <member> <value...>");
                var target = TargetResolver.Resolve(ctx.Arg(0));
                var value = ctx.Rest(2);
                object result;
                if (target.IsStatic)
                {
                    result = SetStatic(target.StaticType, ctx.Arg(1), value);
                }
                else
                {
                    result = ReflectionUtil.SetMember(target.Value, ctx.Arg(1), value);
                }

                return ReflectionUtil.Format(result);
            });

            registry.Register("call", "call <target> <method> [args...]", "Invoke a method.", ctx =>
            {
                ctx.Require(2, "call <target> <method> [args...]");
                var target = TargetResolver.Resolve(ctx.Arg(0));
                var args = ctx.Args.Skip(2).ToArray();
                var value = target.IsStatic
                    ? ReflectionUtil.Call(target.StaticType, ctx.Arg(1), args)
                    : ReflectionUtil.Call(target.Value, ctx.Arg(1), args);
                if (value is System.Threading.Tasks.Task task)
                {
                    try
                    {
                        task.Wait(5000);
                        value = task.GetType().GetProperty("Result")?.GetValue(task) ?? value;
                    }
                    catch (Exception ex)
                    {
                        value = "Task error: " + ex.Message;
                    }
                }
                return ReflectionUtil.Format(value);
            });

            registry.Register("callfield", "callfield <type> <static-member> <method> [args...]",
                "Invoke a method on a static field/property value.", ctx =>
            {
                ctx.Require(3, "callfield <type> <static-member> <method> [args...]");
                var type = TypeResolver.FindOrThrow(ctx.Arg(0));
                var target = ReflectionUtil.GetStaticMember(type, ctx.Arg(1));
                if (target == null)
                {
                    throw new InvalidOperationException("Static member is null: " + ctx.Arg(1));
                }

                var args = ctx.Args.Skip(3).ToArray();
                return ReflectionUtil.Format(ReflectionUtil.Call(target, ctx.Arg(2), args));
            });

            registry.Register("new", "new <type> [args...]", "Construct a new object.", ctx =>
            {
                ctx.Require(1, "new <type> [args...]");
                return ReflectionUtil.Format(Construct(TypeResolver.FindOrThrow(ctx.Arg(0)),
                    ctx.Args.Skip(1).ToArray()));
            });

            registry.Register("spawn", "spawn <prefab> [x y z]", "Instantiate a prefab asset by name.", ctx =>
            {
                ctx.Require(1, "spawn <prefab> [x y z]");
                var prefabs = ReflectionUtil.FindAssetsOfType(typeof(UnityEngine.GameObject));
                var prefab = prefabs.FirstOrDefault(p =>
                    string.Equals(p.name, ctx.Arg(0), StringComparison.OrdinalIgnoreCase));
                if (prefab == null)
                {
                    throw new InvalidOperationException("Prefab not found: " + ctx.Arg(0));
                }

                var instance = UnityEngine.Object.Instantiate(prefab);
                var instanceObject = ReflectionUtil.AsGameObject(instance);
                if (ctx.Args.Length >= 4 && instanceObject != null)
                {
                    instanceObject.transform.position = new UnityEngine.Vector3(
                        float.Parse(ctx.Arg(1), System.Globalization.CultureInfo.InvariantCulture),
                        float.Parse(ctx.Arg(2), System.Globalization.CultureInfo.InvariantCulture),
                        float.Parse(ctx.Arg(3), System.Globalization.CultureInfo.InvariantCulture));
                }

                return "Spawned " + instance.name + " [" + instance.GetType().Name + "#" +
                       instance.GetInstanceID() + "]";
            });

            registry.Register("clone", "clone <target> [x y z]", "Clone a GameObject or component.", ctx =>
            {
                ctx.Require(1, "clone <target> [x y z]");
                var target = TargetResolver.Resolve(ctx.Arg(0));
                var source = target.Value as UnityEngine.Object;
                if (source == null)
                {
                    throw new InvalidOperationException("Target is not a Unity object");
                }

                var instance = UnityEngine.Object.Instantiate(source);
                var instanceObject = ReflectionUtil.AsGameObject(instance);
                if (ctx.Args.Length >= 4 && instanceObject != null)
                {
                    instanceObject.transform.position = new UnityEngine.Vector3(
                        float.Parse(ctx.Arg(1), System.Globalization.CultureInfo.InvariantCulture),
                        float.Parse(ctx.Arg(2), System.Globalization.CultureInfo.InvariantCulture),
                        float.Parse(ctx.Arg(3), System.Globalization.CultureInfo.InvariantCulture));
                }

                return "Cloned " + instance.name + " [" + instance.GetType().Name + "#" +
                       instance.GetInstanceID() + "]";
            });

            registry.Register("setactive", "setactive <target> <true|false>", "Enable or disable a GameObject.",
                ctx =>
                {
                    ctx.Require(2, "setactive <target> <true|false>");
                    var target = TargetResolver.Resolve(ctx.Arg(0));
                    var go = ReflectionUtil.GetGameObject(target.Value) ??
                             ReflectionUtil.AsGameObject(target.Value as UnityEngine.Object);

                    if (go == null)
                    {
                        throw new InvalidOperationException("Target is not a GameObject/Component");
                    }

                    go.SetActive(bool.Parse(ctx.Arg(1)));
                    return "SetActive(" + go.activeSelf + "): " + ReflectionUtil.GetPath(go.transform);
                });

            registry.Register("destroy", "destroy <target>", "Destroy a Unity object.", ctx =>
            {
                ctx.Require(1, "destroy <target>");
                var target = TargetResolver.Resolve(ctx.Arg(0));
                if (target.Value is UnityEngine.Object unityObject)
                {
                    UnityEngine.Object.Destroy(unityObject);
                    return "Destroyed " + ReflectionUtil.Format(unityObject);
                }

                throw new InvalidOperationException("Target is not a Unity object");
            });

            registry.Register("enum", "enum <type>", "List enum values.", ctx =>
            {
                ctx.Require(1, "enum <type>");
                var type = TypeResolver.FindOrThrow(ctx.Arg(0));
                if (!type.IsEnum)
                {
                    throw new InvalidOperationException(type.FullName + " is not an enum");
                }

                return string.Join("\n", Enum.GetNames(type).Select(n => n + " = " +
                    Convert.ToInt64(Enum.Parse(type, n))));
            });

            registry.Register("resolve", "resolve <target>", "Resolve a target expression and describe it.", ctx =>
            {
                ctx.Require(1, "resolve <target>");
                var target = TargetResolver.Resolve(ctx.Arg(0));
                if (target.IsStatic)
                {
                    return target.Description + "\n" + ReflectionUtil.DescribeType(target.StaticType, false);
                }

                return target.Description + "\nRuntime type: " + target.Value.GetType().FullName;
            });
        }

        private static object SetStatic(Type type, string member, string value)
        {
            var property = type.GetProperty(member,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.IgnoreCase);
            if (property != null && property.CanWrite)
            {
                property.SetValue(null, ReflectionUtil.ConvertValue(value, property.PropertyType));
                return property.GetValue(null);
            }

            var field = type.GetField(member,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.IgnoreCase);
            if (field != null)
            {
                field.SetValue(null, ReflectionUtil.ConvertValue(value, field.FieldType));
                return field.GetValue(null);
            }

            throw new MissingMemberException(type.FullName, member);
        }

        private static string DescribeObjects(UnityEngine.Object[] objects, int limit)
        {
            if (objects == null || objects.Length == 0)
            {
                return "No objects found";
            }

            var lines = new List<string> { "Found " + objects.Length + " object(s)" };
            foreach (var obj in objects.Take(limit))
            {
                if (obj == null)
                {
                    continue;
                }

                var component = ReflectionUtil.AsComponent(obj);
                if (component != null)
                {
                    lines.Add(ReflectionUtil.GetPath(component.transform) + " [" +
                              obj.GetType().Name + "#" + component.GetInstanceID() + "]");
                    continue;
                }

                var go = ReflectionUtil.AsGameObject(obj);
                if (go != null)
                {
                    lines.Add(ReflectionUtil.GetPath(go.transform) + " [" +
                              obj.GetType().Name + "#" + go.GetInstanceID() + "]");
                    continue;
                }

                lines.Add(obj.name + " [" + obj.GetType().Name + "#" + obj.GetInstanceID() + "]");
            }

            if (objects.Length > limit)
            {
                lines.Add("... " + (objects.Length - limit) + " more");
            }

            return string.Join("\n", lines);
        }

        private static object Construct(Type type, string[] args)
        {
            if (args.Length == 0)
            {
                return Activator.CreateInstance(type);
            }

            var constructors = type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic |
                                                    BindingFlags.Instance)
                .Where(c => c.GetParameters().Length == args.Length)
                .ToList();

            Exception last = null;
            foreach (var constructor in constructors)
            {
                try
                {
                    var parameters = constructor.GetParameters();
                    var values = new object[args.Length];
                    for (var i = 0; i < args.Length; i++)
                    {
                        values[i] = ReflectionUtil.ConvertValue(args[i], parameters[i].ParameterType);
                    }

                    return constructor.Invoke(values);
                }
                catch (Exception ex)
                {
                    last = ex is TargetInvocationException tie && tie.InnerException != null
                        ? tie.InnerException
                        : ex;
                }
            }

            throw new InvalidOperationException("No suitable constructor: " + last?.Message, last);
        }
    }
}
