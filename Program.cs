using System.Collections;
using System.Text;
using System.Text.Json;

namespace App;

/// <summary>Dependency entry: either unversioned name or (name, version) pin.</summary>
public sealed record Dep(string Name, string Version = null)
{
    public object ToJsonValue() => Version is null ? Name : new object[] { Name, Version };
}

public sealed class PackageMeta
{
    public string Name { get; init; }
    public string Version { get; init; }
    public List<Dep> Deps { get; init; } = new();
    public Dictionary<string, string> Files { get; init; } = new();
}

public sealed class InstalledMeta
{
    public string Version { get; init; }
    public List<Dep> Deps { get; init; } = new();
}

/// <summary>Minimal insertion-ordered dictionary matching Python dict semantics.</summary>
public sealed class OrderedMap<TKey, TValue> where TKey : notnull
{
    private readonly List<TKey> _keys = new();
    private readonly Dictionary<TKey, TValue> _map = new();

    public IEnumerable<TKey> Keys => _keys;
    public IEnumerable<KeyValuePair<TKey, TValue>> Items =>
        _keys.Select(k => new KeyValuePair<TKey, TValue>(k, _map[k]));

    public int Count => _keys.Count;
    public bool ContainsKey(TKey key) => _map.ContainsKey(key);

    public TValue this[TKey key]
    {
        get => _map[key];
        set
        {
            if (!_map.ContainsKey(key))
            {
                _keys.Add(key);
            }
            _map[key] = value;
        }
    }

    public bool Remove(TKey key)
    {
        if (!_map.Remove(key))
        {
            return false;
        }
        _keys.Remove(key);
        return true;
    }
}

/// <summary>Tiny package manager: registry, install/remove, dependency resolution, local DB.</summary>
public sealed class PackageManager
{
    private readonly string _dbPath;
    private readonly string _pkgDir;
    private readonly Dictionary<(string Name, string Version), PackageMeta> _registry = new();
    private readonly OrderedMap<string, InstalledMeta> _installed;

    public PackageManager(string root)
    {
        _dbPath = Path.Combine(root, "db.json");
        _pkgDir = Path.Combine(root, "packages");
        Directory.CreateDirectory(_pkgDir);
        _installed = Load();
    }

    private OrderedMap<string, InstalledMeta> Load()
    {
        var result = new OrderedMap<string, InstalledMeta>();
        if (!File.Exists(_dbPath))
        {
            return result;
        }

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(_dbPath));
        foreach (JsonProperty prop in doc.RootElement.EnumerateObject())
        {
            string name = prop.Name;
            string version = prop.Value.GetProperty("version").GetString();
            var deps = new List<Dep>();
            foreach (JsonElement d in prop.Value.GetProperty("deps").EnumerateArray())
            {
                if (d.ValueKind == JsonValueKind.String)
                {
                    deps.Add(new Dep(d.GetString()));
                }
                else
                {
                    deps.Add(new Dep(d[0].GetString(), d[1].GetString()));
                }
            }
            result[name] = new InstalledMeta { Version = version, Deps = deps };
        }
        return result;
    }

    private Dictionary<string, object> ToJsonDict()
    {
        var root = new Dictionary<string, object>();
        foreach ((string name, InstalledMeta meta) in _installed.Items)
        {
            root[name] = new Dictionary<string, object>
            {
                ["version"] = meta.Version,
                ["deps"] = meta.Deps.Select(d => d.ToJsonValue()).ToList(),
            };
        }
        return root;
    }

    private void Save()
    {
        string json = MiniJson.Stringify(ToJsonDict(), sortKeys: true);
        File.WriteAllText(_dbPath, json, new UTF8Encoding(false));
    }

    public void AddRegistry(string name, string version, List<Dep> deps = null, Dictionary<string, string> files = null)
    {
        deps ??= new List<Dep>();
        files ??= new Dictionary<string, string> { [$"{name}.txt"] = $"{name} {version}\n" };
        _registry[(name, version)] = new PackageMeta
        {
            Name = name,
            Version = version,
            Deps = deps,
            Files = files,
        };
    }

    public List<(string Name, string Version)> Resolve(string name, string version = null)
    {
        var candidates = _registry.Keys.Where(k => k.Name == name).ToList();
        if (candidates.Count == 0)
        {
            throw new KeyNotFoundException($"package not found: {name}");
        }

        (string Name, string Version) chosen;
        if (version != null)
        {
            if (!_registry.ContainsKey((name, version)))
            {
                throw new KeyNotFoundException($"{name}=={version} not found");
            }
            chosen = (name, version);
        }
        else
        {
            // Naive "latest" by lexicographic string ordering (matches reference).
            chosen = candidates
                .OrderBy(c => c.Name, StringComparer.Ordinal)
                .ThenBy(c => c.Version, StringComparer.Ordinal)
                .Last();
        }

        var plan = new List<(string Name, string Version)>();
        foreach (Dep dep in _registry[chosen].Deps)
        {
            plan.AddRange(Resolve(dep.Name, dep.Version));
        }
        plan.Add(chosen);

        // Deduplicate preserving order.
        var seen = new HashSet<(string Name, string Version)>();
        var output = new List<(string Name, string Version)>();
        foreach (var item in plan)
        {
            if (seen.Add(item))
            {
                output.Add(item);
            }
        }
        return output;
    }

    public List<string> Install(string name, string version = null)
    {
        var plan = Resolve(name, version);
        var actions = new List<string>();

        foreach ((string n, string v) in plan)
        {
            if (_installed.ContainsKey(n) && _installed[n].Version == v)
            {
                actions.Add($"already {n}=={v}");
                continue;
            }

            PackageMeta meta = _registry[(n, v)];
            string dest = Path.Combine(_pkgDir, n);
            Directory.CreateDirectory(dest);
            foreach ((string fn, string content) in meta.Files)
            {
                File.WriteAllText(Path.Combine(dest, fn), content);
            }

            _installed[n] = new InstalledMeta
            {
                Version = v,
                Deps = new List<Dep>(meta.Deps),
            };
            actions.Add($"installed {n}=={v}");
        }

        Save();
        return actions;
    }

    public string Remove(string name)
    {
        if (!_installed.ContainsKey(name))
        {
            return $"{name} not installed";
        }

        var dependents = _installed.Items
            .Where(kv => kv.Value.Deps.Any(d => d.Name == name))
            .Select(kv => kv.Key)
            .ToList();
        if (dependents.Count > 0)
        {
            string listRepr = "[" + string.Join(", ", dependents.Select(d => $"'{d}'")) + "]";
            return $"cannot remove {name}, required by {listRepr}";
        }

        string dir = Path.Combine(_pkgDir, name);
        if (Directory.Exists(dir))
        {
            Directory.Delete(dir, true);
        }
        _installed.Remove(name);
        Save();
        return $"removed {name}";
    }

    public string ListJson() => MiniJson.Stringify(ToJsonDict(), sortKeys: false);
}

/// <summary>Deterministic JSON serializer with Python json.dumps(indent=2) formatting.</summary>
public static class MiniJson
{
    public static string Stringify(object value, bool sortKeys = false)
    {
        var sb = new StringBuilder();
        WriteValue(sb, value, 0, sortKeys);
        return sb.ToString();
    }

    private static void WriteValue(StringBuilder sb, object value, int indentLevel, bool sortKeys)
    {
        switch (value)
        {
            case null:
                sb.Append("null");
                return;
            case string s:
                WriteString(sb, s);
                return;
            case bool b:
                sb.Append(b ? "true" : "false");
                return;
            case IDictionary<string, object> dict:
            {
                var keys = dict.Keys.ToList();
                if (sortKeys)
                {
                    keys.Sort(StringComparer.Ordinal);
                }
                if (keys.Count == 0)
                {
                    sb.Append("{}");
                    return;
                }
                sb.Append("{\n");
                for (int i = 0; i < keys.Count; i++)
                {
                    sb.Append(new string(' ', (indentLevel + 1) * 2));
                    WriteString(sb, keys[i]);
                    sb.Append(": ");
                    WriteValue(sb, dict[keys[i]], indentLevel + 1, sortKeys);
                    sb.Append(i < keys.Count - 1 ? ",\n" : "\n");
                }
                sb.Append(new string(' ', indentLevel * 2));
                sb.Append('}');
                return;
            }
            case IEnumerable enumerable:
            {
                var items = enumerable.Cast<object>().ToList();
                if (items.Count == 0)
                {
                    sb.Append("[]");
                    return;
                }
                sb.Append("[\n");
                for (int i = 0; i < items.Count; i++)
                {
                    sb.Append(new string(' ', (indentLevel + 1) * 2));
                    WriteValue(sb, items[i], indentLevel + 1, sortKeys);
                    sb.Append(i < items.Count - 1 ? ",\n" : "\n");
                }
                sb.Append(new string(' ', indentLevel * 2));
                sb.Append(']');
                return;
            }
            default:
                sb.Append(value.ToString());
                return;
        }
    }

    private static void WriteString(StringBuilder sb, string s)
    {
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 0x20)
                    {
                        sb.Append($"\\u{(int)c:x4}");
                    }
                    else
                    {
                        sb.Append(c);
                    }
                    break;
            }
        }
        sb.Append('"');
    }
}

public static class Program
{
    public static int Main()
    {
        string root = "/tmp/opencode/toypkg";
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }

        var pm = new PackageManager(root);
        pm.AddRegistry("libc", "1.0", new List<Dep>());
        pm.AddRegistry("libmath", "1.0", new List<Dep> { new("libc") });
        pm.AddRegistry("hello", "1.0", new List<Dep> { new("libmath") });
        pm.AddRegistry("goodbye", "1.0", new List<Dep> { new("libc") });

        Console.WriteLine("== install hello ==");
        foreach (string a in pm.Install("hello"))
        {
            Console.WriteLine("  " + a);
        }

        Console.WriteLine("== installed ==");
        Console.WriteLine(pm.ListJson());

        Console.WriteLine("== install goodbye ==");
        foreach (string a in pm.Install("goodbye"))
        {
            Console.WriteLine("  " + a);
        }

        Console.WriteLine("== remove libc (should fail) ==");
        Console.WriteLine("  " + pm.Remove("libc"));

        Console.WriteLine("== remove hello ==");
        Console.WriteLine("  " + pm.Remove("hello"));

        Console.WriteLine("== remove libmath ==");
        Console.WriteLine("  " + pm.Remove("libmath"));

        Console.WriteLine("== remove libc ==");
        Console.WriteLine("  " + pm.Remove("libc"));

        Console.WriteLine("== final ==");
        Console.WriteLine(pm.ListJson());

        Console.WriteLine("Package manager demo OK.");
        return 0;
    }
}
