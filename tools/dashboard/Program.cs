using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using TankGame.Dashboard;

// Local web page for docs/features.json.
//   dotnet run --project tools/dashboard                    the project's list
//   dotnet run --project tools/dashboard -- some/copy.json  another file, for testing
const int port = 5080;
string[] hosts = [$"127.0.0.1:{port}", $"localhost:{port}"];

// The build output is inside the project, so the root is found from there, not from the current folder.
var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root is not null && !File.Exists(Path.Combine(root.FullName, "TankGame.csproj")))
    root = root.Parent;
if (root is null)
{
    Console.Error.WriteLine("Could not find TankGame.csproj above the dashboard program.");
    return 1;
}

var dataFile = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.Combine(root.FullName, "docs", "features.json");
var store = new FeatureStore(dataFile, FindOwners(Path.Combine(root.FullName, ".claude", "agents")));

var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
{
    ContentRootPath = Path.Combine(root.FullName, "tools", "dashboard"),
    WebRootPath = "wwwroot",
});
builder.Logging.SetMinimumLevel(LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.Extensions.Hosting", LogLevel.None); // startup errors are reported below
builder.WebHost.ConfigureKestrel(kestrel =>
{
    kestrel.Listen(IPAddress.Loopback, port);
    kestrel.Limits.MaxRequestBodySize = 64 * 1024;
});
var app = builder.Build();

app.Use(async (context, next) =>
{
    var (request, response) = (context.Request, context.Response);
    response.Headers.CacheControl = "no-store";
    response.Headers.XContentTypeOptions = "nosniff";
    response.Headers.ContentSecurityPolicy =
        "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; img-src data:; " +
        "base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
    try
    {
        // Other web pages must not reach the file: the Host check stops DNS rebinding,
        // the Origin and content type checks stop cross-site writes.
        if (!hosts.Contains(request.Host.Value, StringComparer.OrdinalIgnoreCase))
            throw new RequestError(403, "This address is not allowed.");
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
        {
            if (!string.Equals(request.Headers.Origin, $"http://{request.Host.Value}", StringComparison.OrdinalIgnoreCase))
                throw new RequestError(403, "Changes are only accepted from the dashboard page.");
            if (!string.Equals(request.ContentType?.Split(';')[0].Trim(), "application/json", StringComparison.OrdinalIgnoreCase))
                throw new RequestError(415, "Changes must be sent as application/json.");
        }
        await next();
    }
    catch (RequestError error)
    {
        response.StatusCode = error.Status;
        await response.WriteAsJsonAsync(new { error = error.Message });
    }
    catch (BadHttpRequestException error)
    {
        response.StatusCode = error.StatusCode;
        await response.WriteAsJsonAsync(new { error = "The request is too large or malformed." });
    }
});
app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/features", () => store.Read());
app.MapPost("/api/features", async (HttpRequest request) =>
{
    var body = await ReadBody(request);
    return store.Add(Version(body), body["feature"] as JsonObject);
});
app.MapPut("/api/features/{id}", async (string id, HttpRequest request) =>
{
    var body = await ReadBody(request);
    return store.Edit(Version(body), id, body["changes"] as JsonObject);
});
app.MapDelete("/api/features/{id}", async (string id, HttpRequest request) =>
    store.Delete(Version(await ReadBody(request)), id));
app.MapPost("/api/features/{id}/move", async (string id, HttpRequest request) =>
{
    var body = await ReadBody(request);
    return store.Move(Version(body), id, RequestText(body, "before"), RequestText(body, "after"));
});

try
{
    await app.StartAsync();
}
catch (IOException)
{
    Console.Error.WriteLine($"Port {port} is already in use. The dashboard may already be running at http://127.0.0.1:{port}");
    return 1;
}
Console.WriteLine($"Dashboard: http://127.0.0.1:{port}");
Console.WriteLine($"List file: {dataFile}");
Console.WriteLine("Press Ctrl+C to stop.");
await app.WaitForShutdownAsync();
return 0;

static async Task<JsonObject> ReadBody(HttpRequest request)
{
    try
    {
        var options = new JsonDocumentOptions { AllowDuplicateProperties = false };
        if (await JsonNode.ParseAsync(request.Body, documentOptions: options) is JsonObject body)
            return body;
    }
    catch (JsonException) { }
    throw new RequestError(400, "The request is not a valid JSON object.");
}

static string? RequestText(JsonObject body, string name)
{
    try
    {
        return body[name] is null ? null : FeatureStore.Text(body, name);
    }
    catch (FormatException error)
    {
        throw new RequestError(400, error.Message);
    }
}

static string Version(JsonObject body) =>
    RequestText(body, "version") ?? throw new RequestError(400, "The request must say which version of the list it changes.");

static string[] FindOwners(string agentsFolder)
{
    string[] files = Directory.Exists(agentsFolder) ? Directory.GetFiles(agentsFolder, "*.md") : [];
    var agents = files
        .Select(file => File.ReadLines(file).FirstOrDefault(line => line.StartsWith("name:"))?[5..].Trim())
        .OfType<string>().Order();
    return [.. agents, "main session", "Andy"];
}
