using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace TrainGoesRight.ModKit.Core
{
    public static class CommandParser
    {
        public static string[] Split(string input)
        {
            var args = new List<string>();
            if (string.IsNullOrWhiteSpace(input))
            {
                return args.ToArray();
            }

            var current = new StringBuilder();
            var quote = '\0';
            var escaped = false;

            foreach (var c in input.Trim())
            {
                if (escaped)
                {
                    current.Append(c);
                    escaped = false;
                    continue;
                }

                if (c == '\\')
                {
                    escaped = true;
                    continue;
                }

                if (quote != '\0')
                {
                    if (c == quote)
                    {
                        quote = '\0';
                    }
                    else
                    {
                        current.Append(c);
                    }

                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    quote = c;
                    continue;
                }

                if (char.IsWhiteSpace(c))
                {
                    if (current.Length > 0)
                    {
                        args.Add(current.ToString());
                        current.Clear();
                    }

                    continue;
                }

                current.Append(c);
            }

            if (escaped)
            {
                current.Append('\\');
            }

            if (quote != '\0')
            {
                throw new FormatException("Unclosed quote in command");
            }

            if (current.Length > 0)
            {
                args.Add(current.ToString());
            }

            return args.ToArray();
        }
    }

    public sealed class CommandContext
    {
        public CommandContext(ModKitMod mod, string raw, string name, string[] args)
        {
            Mod = mod;
            Raw = raw;
            Name = name;
            Args = args;
        }

        public ModKitMod Mod { get; }
        public string Raw { get; }
        public string Name { get; }
        public string[] Args { get; }

        public string Arg(int index, string fallback = null)
        {
            return index >= 0 && index < Args.Length ? Args[index] : fallback;
        }

        public string Rest(int startIndex)
        {
            if (startIndex >= Args.Length)
            {
                return string.Empty;
            }

            return string.Join(" ", Args.Skip(startIndex));
        }

        public void Require(int count, string usage)
        {
            if (Args.Length < count)
            {
                throw new InvalidOperationException("Usage: " + usage);
            }
        }
    }

    public sealed class CommandDefinition
    {
        public string Name { get; set; }
        public string Usage { get; set; }
        public string Description { get; set; }
        public Func<CommandContext, string> Handler { get; set; }
        public List<string> Aliases { get; set; } = new List<string>();
    }

    public sealed class CommandRegistry
    {
        private readonly Dictionary<string, CommandDefinition> _commands =
            new Dictionary<string, CommandDefinition>(StringComparer.OrdinalIgnoreCase);

        public IEnumerable<CommandDefinition> All => _commands.Values
            .GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(c => c.Name);

        public void Register(string name, string usage, string description, Func<CommandContext, string> handler,
            params string[] aliases)
        {
            if (string.IsNullOrWhiteSpace(name) || handler == null)
            {
                return;
            }

            var definition = new CommandDefinition
            {
                Name = name.Trim(),
                Usage = usage ?? name,
                Description = description ?? string.Empty,
                Handler = handler,
                Aliases = aliases?.Where(a => !string.IsNullOrWhiteSpace(a)).ToList() ?? new List<string>()
            };

            _commands[definition.Name] = definition;
            foreach (var alias in definition.Aliases)
            {
                _commands[alias] = definition;
            }
        }

        public string Execute(ModKitMod mod, string line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                return string.Empty;
            }

            string[] parts;
            try
            {
                parts = CommandParser.Split(line);
            }
            catch (Exception ex)
            {
                return "Parse error: " + ex.Message;
            }

            if (parts.Length == 0)
            {
                return string.Empty;
            }

            var name = parts[0];
            if (!_commands.TryGetValue(name, out var command))
            {
                var suggestion = _commands.Keys
                    .Where(k => k.StartsWith(name.Substring(0, Math.Min(name.Length, 3)), StringComparison.OrdinalIgnoreCase))
                    .Distinct()
                    .Take(5)
                    .ToList();
                return "Unknown command: " + name +
                       (suggestion.Count > 0 ? " (did you mean: " + string.Join(", ", suggestion) + "?)" : string.Empty);
            }

            var context = new CommandContext(mod, line, command.Name, parts.Skip(1).ToArray());
            try
            {
                return command.Handler(context) ?? string.Empty;
            }
            catch (Exception ex)
            {
                return "Error: " + ex.Message;
            }
        }

        public string Help(string commandName = null)
        {
            if (!string.IsNullOrWhiteSpace(commandName) &&
                _commands.TryGetValue(commandName, out var foundCommand))
            {
                return foundCommand.Usage + "\n" + foundCommand.Description;
            }

            var lines = new List<string> { "Commands:" };
            foreach (var command in All)
            {
                lines.Add("  " + command.Usage.PadRight(42) + command.Description);
            }

            return string.Join("\n", lines);
        }
    }
}
