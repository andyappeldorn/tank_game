using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace TankGame.Dashboard;

/// <summary>A refused request: the HTTP status and a message the page can show.</summary>
public sealed class RequestError(int status, string message) : Exception(message)
{
    public int Status => status;
}

/// <summary>
/// Reads and changes the feature list. Agents edit the same file, so it is read again for every
/// request, and a change is refused when the file is not the version the page was showing.
/// </summary>
public sealed partial class FeatureStore(string path, string[] owners)
{
    private static readonly string[] Statuses = ["idea", "planned", "in_progress", "testing", "blocked", "done"];
    private static readonly string[] Fields = ["title", "milestone", "status", "owner", "needs", "notes"];
    private const int MaxFeatures = 1000;

    private readonly Lock _gate = new();

    private sealed record Document(string Version, JsonObject Root, JsonArray Features, string NewLine);

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex KebabCase();

    [GeneratedRegex(@"(?<!\\)((?:\\\\)*)\\u(D[89AB]..)\\u(D[C-F]..)")]
    private static partial Regex EscapedPair();

    public JsonObject Read()
    {
        lock (_gate)
            return View(Load());
    }

    public JsonObject Add(string version, JsonObject? feature) => Change(version, features =>
    {
        if (feature is null)
            throw new RequestError(400, "The feature is missing.");
        if (features.Count >= MaxFeatures)
            throw new RequestError(400, $"The list is limited to {MaxFeatures} features.");

        var ids = features.Select(item => Text(item!.AsObject(), "id")).ToHashSet();
        var id = Text(feature, "id");
        if (id == "")
            id = NewId(Text(feature, "title"), ids);
        else if (id.Length > 80 || !KebabCase().IsMatch(id))
            throw new RequestError(400, "The id must be lower-case words joined by hyphens, at most 80 characters.");
        else if (ids.Contains(id))
            throw new RequestError(400, $"The id \"{id}\" is already used.");

        var item = new JsonObject
        {
            ["id"] = id, ["title"] = "", ["milestone"] = "", ["status"] = "idea",
            ["owner"] = "", ["needs"] = new JsonArray(), ["notes"] = "",
        };
        features.Add(item);
        Apply(item, feature.Where(field => field.Key != "id"), features);
    });

    public JsonObject Edit(string version, string id, JsonObject? changes) => Change(version, features =>
    {
        if (changes is null)
            throw new RequestError(400, "The changes are missing.");
        Apply(Find(features, id), changes, features);
    });

    public JsonObject Delete(string version, string id) => Change(version, features =>
    {
        var item = Find(features, id);
        var dependents = features.Select(other => other!.AsObject())
            .Where(other => other != item && Needs(other).Contains(id))
            .Select(other => $"\"{Text(other, "title")}\"").ToList();
        if (dependents.Count > 0)
            throw new RequestError(400, $"Other features need this one: {string.Join(", ", dependents)}. Remove it from their needs first.");
        features.Remove(item);
    });

    /// <summary>Puts a feature directly before or after another one. All others keep their order.</summary>
    public JsonObject Move(string version, string id, string? before, string? after) => Change(version, features =>
    {
        if (before is null == after is null || (before ?? after) == id)
            throw new RequestError(400, "Say which other feature to place it before or after.");
        var item = Find(features, id);
        var target = Find(features, before ?? after!);
        features.Remove(item);
        features.Insert(features.IndexOf(target) + (after is null ? 0 : 1), item);
    });

    /// <summary>The text of a property, or "" when it is missing. Throws FormatException for other types.</summary>
    public static string Text(JsonObject item, string name) => item[name] is { } value ? Text(value, name) : "";

    private static string Text(JsonNode? value, string name)
    {
        if (value?.GetValueKind() != JsonValueKind.String)
            throw new FormatException($"\"{name}\" must be text.");
        try
        {
            return value.GetValue<string>();
        }
        catch (InvalidOperationException)
        {
            throw new FormatException($"\"{name}\" contains characters that are not valid text.");
        }
    }

    private static List<string> Needs(JsonObject item) => item["needs"] switch
    {
        null => [],
        JsonArray needs => [.. needs.Select(need => Text(need, "needs"))],
        _ => throw new FormatException("\"needs\" must be a list of ids."),
    };

    private static JsonObject Find(JsonArray features, string id) =>
        features.Select(item => item!.AsObject()).FirstOrDefault(item => Text(item, "id") == id)
        ?? throw new RequestError(404, $"The feature \"{id}\" is not in the list.");

    private static void Apply(JsonObject item, IEnumerable<KeyValuePair<string, JsonNode?>> changes, JsonArray features)
    {
        foreach (var (name, value) in changes)
        {
            if (!Fields.Contains(name))
                throw new RequestError(400, $"\"{name}\" cannot be changed.");
            if (name != "needs")
                item[name] = Text(value, name).Trim();
            else if (value is JsonArray needs)
                item[name] = new JsonArray([.. needs.Select(need => Text(need, name)).Distinct().Select(need => JsonValue.Create(need))]);
            else
                throw new RequestError(400, "\"needs\" must be a list of ids.");
        }
        if (FindProblem(item, features) is { } problem)
            throw new RequestError(400, problem);
    }

    private static string? FindProblem(JsonObject item, JsonArray features)
    {
        if (Text(item, "title").Trim() == "")
            return "The title is required.";
        foreach (var (name, limit) in new[] { ("title", 200), ("milestone", 20), ("owner", 60), ("notes", 4000) })
        {
            var text = Text(item, name);
            if (text.Length > limit)
                return $"The {name} is too long. The limit is {limit} characters.";
            if (text.Any(c => char.IsControl(c) && !(name == "notes" && c is '\n' or '\r' or '\t')))
                return $"The {name} contains characters that are not allowed.";
        }
        if (!Statuses.Contains(Text(item, "status")))
            return $"\"{Text(item, "status")}\" is not a known status. Use one of: {string.Join(", ", Statuses)}.";

        var id = Text(item, "id");
        var byId = features.Select(other => other!.AsObject()).ToDictionary(other => Text(other, "id"));
        if (Needs(item).Find(need => !byId.ContainsKey(need)) is { } missing)
            return $"It needs \"{missing}\", which is not in the list.";

        // A feature that needs itself, directly or through others, could never start.
        var visited = new HashSet<string>();
        var pending = new Stack<string>(Needs(item));
        while (pending.TryPop(out var need))
        {
            if (need == id)
                return "It needs itself, directly or through another feature.";
            if (visited.Add(need) && byId.TryGetValue(need, out var other))
                Needs(other).ForEach(pending.Push);
        }
        return null;
    }

    private static string NewId(string title, HashSet<string> used)
    {
        var words = Regex.Replace(title.ToLowerInvariant(), "[^a-z0-9]+", "-");
        var id = words[..Math.Min(words.Length, 50)].Trim('-');
        if (id == "")
            id = "feature";
        var unique = id;
        for (var number = 2; used.Contains(unique); number++)
            unique = $"{id}-{number}";
        return unique;
    }

    private JsonObject Change(string version, Action<JsonArray> change)
    {
        lock (_gate)
        {
            var document = Load();
            if (version != document.Version)
                throw Conflict();
            try
            {
                change(document.Features);
            }
            catch (FormatException error)
            {
                throw new RequestError(400, error.Message);
            }
            return View(Save(document));
        }
    }

    private static RequestError Conflict() => new(409, "The list was changed in the meantime.");

    private JsonObject View(Document document)
    {
        var items = document.Features.Select(item => item!.AsObject()).ToList();
        var problems = items.Select(item => (Id: Text(item, "id"), Problem: FindProblem(item, document.Features)))
            .Where(found => found.Problem is not null)
            .Select(found => JsonValue.Create($"{found.Id}: {found.Problem}"));
        var features = items.Select(item => new JsonObject
        {
            ["id"] = Text(item, "id"),
            ["title"] = Text(item, "title"),
            ["milestone"] = Text(item, "milestone"),
            ["status"] = Text(item, "status"),
            ["owner"] = Text(item, "owner"),
            ["needs"] = new JsonArray([.. Needs(item).Select(need => JsonValue.Create(need))]),
            ["notes"] = Text(item, "notes"),
        });
        return new JsonObject
        {
            ["version"] = document.Version,
            ["modified"] = File.GetLastWriteTimeUtc(path),
            ["owners"] = new JsonArray([.. owners.Select(owner => JsonValue.Create(owner))]),
            ["problems"] = new JsonArray([.. problems]),
            ["features"] = new JsonArray([.. features]),
        };
    }

    // An agent may be halfway through writing, so a failed read is tried again before it is reported.
    private Document Load()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return Parse(ReadBytes(path));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException
                or FormatException or DecoderFallbackException)
            {
                if (attempt == 3)
                    throw new RequestError(503, error switch
                    {
                        FileNotFoundException or DirectoryNotFoundException => $"The list file is missing: {path}",
                        IOException or UnauthorizedAccessException => "The list file cannot be read right now.",
                        JsonException json => $"The list file is not valid JSON at the moment{(json.LineNumber is { } line ? $" (near line {line + 1})" : "")}.",
                        _ => $"The list file has a mistake in it: {error.Message}",
                    });
                Thread.Sleep(80);
            }
        }
    }

    private static byte[] ReadBytes(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    private static Document Parse(byte[] bytes)
    {
        var text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('\uFEFF');
        var options = new JsonDocumentOptions { AllowDuplicateProperties = false };
        if (JsonNode.Parse(text, documentOptions: options) is not JsonObject root || root["features"] is not JsonArray features)
            throw new FormatException("it must be an object with a \"features\" list.");

        var ids = new HashSet<string>();
        foreach (var node in features)
        {
            if (node is not JsonObject item || Text(item, "id") is not { Length: > 0 } id)
                throw new FormatException("every feature must be an object with an \"id\".");
            if (!ids.Add(id))
                throw new FormatException($"the id \"{id}\" is used twice.");
            try
            {
                foreach (var name in Fields)
                    _ = name == "needs" ? Needs(item).Count : Text(item, name).Length;
            }
            catch (FormatException error)
            {
                throw new FormatException($"in \"{id}\", {error.Message}");
            }
        }
        return new Document(Hash(bytes), root, features, text.Contains("\r\n") ? "\r\n" : "\n");
    }

    private Document Save(Document document)
    {
        var json = document.Root.ToJsonString(new JsonSerializerOptions
        {
            WriteIndented = true,
            NewLine = document.NewLine,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        });
        // The serializer always escapes emoji and other rare characters; write them as they are.
        json = EscapedPair().Replace(json, pair => pair.Groups[1].Value
            + (char)Convert.ToInt32(pair.Groups[2].Value, 16) + (char)Convert.ToInt32(pair.Groups[3].Value, 16));
        var bytes = Encoding.UTF8.GetBytes(json + document.NewLine);
        var saved = Parse(bytes);
        if (saved.Version == document.Version)
            return saved;

        var temp = $"{path}.{Environment.ProcessId}.tmp";
        var replaced = $"{path}.{Environment.ProcessId}.old";
        try
        {
            File.WriteAllBytes(temp, bytes);
            Replace(temp, replaced);

            // If an agent saved between our read and the replace, put its version back.
            if (Hash(ReadBytes(replaced)) != document.Version)
            {
                File.Move(replaced, path, overwrite: true);
                throw Conflict();
            }
            File.Delete(replaced);
            return saved;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw new RequestError(503, "The list file is in use by another program.");
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private void Replace(string temp, string replaced)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Replace(temp, path, replaced, ignoreMetadataErrors: true);
                return;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // Windows can fail after moving the old file aside.
                if (!File.Exists(path) && File.Exists(replaced))
                    File.Move(replaced, path);
                if (attempt == 5)
                    throw;
                Thread.Sleep(60);
            }
        }
    }
}
