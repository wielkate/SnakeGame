namespace SnakeGame;

/// <summary>The command line is wrong. The message says how, and the player gets the exit code 2.</summary>
internal sealed class UsageException(string message) : Exception(message);

/// <summary>A command line split into words, <c>--name value</c> options, and <c>--flag</c>s.</summary>
internal sealed class Args
{
    private Args(List<string> positionals, Dictionary<string, string> options, HashSet<string> flags)
    {
        Positionals = positionals;
        Options = options;
        Flags = flags;
    }

    internal IReadOnlyList<string> Positionals { get; }

    /// <summary>Options with a value, by lower-case name without the dashes. The last one given wins.</summary>
    internal IReadOnlyDictionary<string, string> Options { get; }

    internal IReadOnlySet<string> Flags { get; }

    /// <param name="flagNames">The names that take no value, such as "ai". Every other --name takes the next word (or --name=value).</param>
    internal static Args Parse(IEnumerable<string> args, IReadOnlySet<string> flagNames)
    {
        var positionals = new List<string>();
        var options = new Dictionary<string, string>();
        var flags = new HashSet<string>();
        var words = args.ToList();

        for (var i = 0; i < words.Count; i++)
        {
            var word = words[i];
            if (word == "-h")
            {
                flags.Add("help");
            }
            else if (word.StartsWith("--") && word.Length > 2)
            {
                var name = word[2..].ToLowerInvariant();
                var equals = name.IndexOf('=');
                if (equals >= 0)
                {
                    options[name[..equals]] = word[(3 + equals)..];
                }
                else if (flagNames.Contains(name))
                {
                    flags.Add(name);
                }
                else if (i + 1 < words.Count)
                {
                    options[name] = words[++i];
                }
                else
                {
                    throw new UsageException($"--{name} needs a value.");
                }
            }
            else
            {
                positionals.Add(word);
            }
        }

        return new Args(positionals, options, flags);
    }
}
