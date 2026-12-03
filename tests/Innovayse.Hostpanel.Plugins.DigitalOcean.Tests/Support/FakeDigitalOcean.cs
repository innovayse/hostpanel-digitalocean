using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

/// <summary>
/// A small DigitalOcean API written from its documentation: droplets, sizes, images, metrics and actions, kept in
/// memory, with the token check and the error shapes the plugin depends on. It records every request. A test can
/// force any answer through <see cref="Override"/>. A change takes effect at once and answers an action that needs
/// <see cref="ActionPolls"/> reads before it reports that it completed.
/// </summary>
internal sealed class FakeDigitalOcean : HttpMessageHandler
{
    /// <summary>
    /// The account token the fake accepts; synthetic.
    /// </summary>
    public const string Token = "dop_v1_SAMPLE0123456789abcdef";

    /// <summary>
    /// The path prefix of the API.
    /// </summary>
    private const string Prefix = "/v2/";

    /// <summary>
    /// The sizes the fake offers: slug, processors, memory in megabytes, disk in gigabytes and if it can be ordered.
    /// </summary>
    private static readonly (string Slug, int Vcpus, int Memory, int Disk, bool Available)[] SizeTable =
    [
        ("s-1vcpu-1gb", 1, 1024, 25, true),
        ("s-1vcpu-2gb", 1, 2048, 50, true),
        ("s-2vcpu-4gb", 2, 4096, 80, true),
        ("s-4vcpu-8gb", 4, 8192, 160, true),
        ("s-legacy-1gb", 1, 1024, 20, false),
    ];

    /// <summary>
    /// The regions <c>GET /v2/regions</c> lists: the two of the fake, one listed twice and one that takes no new droplets.
    /// </summary>
    private static readonly (string Slug, string Name, bool Available)[] RegionTable =
    [
        ("fra1", "Frankfurt 1", true),
        ("nyc3", "New York 3", true),
        ("fra1", "Frankfurt 1", true),
        ("sfo1", "San Francisco 1", false),
    ];

    /// <summary>
    /// Describes a region as <c>GET /v2/regions</c> lists it.
    /// </summary>
    /// <param name="region">The region.</param>
    /// <returns>The region's members.</returns>
    private static Dictionary<string, object?> RegionJson((string Slug, string Name, bool Available) region)
    {
        return new Dictionary<string, object?>
        {
            ["slug"] = region.Slug,
            ["name"] = region.Name,
            ["available"] = region.Available,
            ["features"] = new[] { "backups", "ipv6" },
            ["sizes"] = SizeTable.Select(size => size.Slug).ToArray(),
        };
    }

    /// <summary>
    /// The regions each size is offered in; a size not listed here is offered in both of the regions of the fake.
    /// </summary>
    private static readonly Dictionary<string, string[]> SizeRegions = new() { ["s-4vcpu-8gb"] = ["nyc3"] };

    /// <summary>
    /// The regions of the fake.
    /// </summary>
    private static readonly string[] AllRegions = ["fra1", "nyc3"];

    /// <summary>
    /// The actions by id: how many reads they still need before they report that they completed.
    /// </summary>
    private readonly Dictionary<long, int> _pendingReads = [];

    /// <summary>
    /// The actions by id: whether they end in an error once they are over.
    /// </summary>
    private readonly Dictionary<long, bool> _failing = [];

    /// <summary>
    /// The id the next droplet gets.
    /// </summary>
    private long _nextDropletId = 3000;

    /// <summary>
    /// The id the next action gets.
    /// </summary>
    private long _nextActionId = 7000;

    /// <summary>
    /// The id the next snapshot gets.
    /// </summary>
    private long _nextSnapshotId = 5000;

    /// <summary>
    /// The snapshot actions by id: the droplet and the name of the snapshot that appears when the action completes.
    /// </summary>
    private readonly Dictionary<long, (FakeDroplet Droplet, string Name)> _snapshotActions = [];

    /// <summary>
    /// The actions posted to a droplet, in order: the id, the droplet, the type word and the moment they started.
    /// </summary>
    private readonly List<(long Id, long DropletId, string Type, DateTimeOffset StartedAt)> _posted = [];

    /// <summary>
    /// The clock that dates the actions.
    /// </summary>
    private readonly TimeProvider _clock;

    /// <summary>
    /// Initializes the fake with an empty account.
    /// </summary>
    /// <param name="clock">The clock that dates the actions.</param>
    public FakeDigitalOcean(TimeProvider clock)
    {
        _clock = clock;
    }

    /// <summary>
    /// Gets the droplets by id.
    /// </summary>
    public Dictionary<long, FakeDroplet> Droplets { get; } = [];

    /// <summary>
    /// Gets the cloud firewalls by id.
    /// </summary>
    public Dictionary<string, FakeFirewall> Firewalls { get; } = [];

    /// <summary>
    /// Gets every request, in order.
    /// </summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>
    /// Gets or sets how many reads an action needs before it reports that it completed; zero reports it at once.
    /// </summary>
    public int ActionPolls { get; set; } = 1;

    /// <summary>
    /// Gets or sets a value indicating whether every action that starts from now on ends in an error.
    /// </summary>
    public bool ActionsFail { get; set; }

    /// <summary>
    /// Gets or sets a function that may answer a request in place of the fake, or return <see langword="null"/> to let
    /// it through.
    /// </summary>
    public Func<RecordedRequest, HttpResponseMessage?>? Override { get; set; }

    /// <summary>
    /// Gets or sets a function that tells which requests the fake accepts and never answers, until the caller gives up:
    /// the way a hung endpoint behaves. <see langword="null"/> stalls none.
    /// </summary>
    public Func<RecordedRequest, bool>? Stalls { get; set; }

    /// <summary>
    /// Gets or sets a function that tells which requests the fake carries out and then fails to answer, as a
    /// connection that breaks after the platform accepted the change does. <see langword="null"/> loses none.
    /// </summary>
    public Func<RecordedRequest, bool>? LosesAnswerTo { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a shutdown action ends in an error and leaves the droplet running.
    /// </summary>
    public bool ShutdownFails { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a shutdown action never ends and leaves the droplet running.
    /// </summary>
    public bool ShutdownHangs { get; set; }

    /// <summary>
    /// Gets the processor time counters the fake reports, by mode: the first and the last value of the window.
    /// </summary>
    public Dictionary<string, (double First, double Last)> CpuModes { get; } = new()
    {
        ["idle"] = (100, 160),
        ["user"] = (10, 25),
        ["system"] = (5, 15),
    };

    /// <summary>
    /// Gets or sets the total memory the fake reports, in bytes, or <see langword="null"/> for none.
    /// </summary>
    public double? MemoryTotalBytes { get; set; } = 2_000_000_000;

    /// <summary>
    /// Gets or sets the available memory the fake reports, in bytes, or <see langword="null"/> for none.
    /// </summary>
    public double? MemoryAvailableBytes { get; set; } = 500_000_000;

    /// <summary>
    /// Gets or sets the token the fake accepts.
    /// </summary>
    public string AcceptedToken { get; set; } = Token;

    /// <summary>
    /// Builds an error answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="id">The error id.</param>
    /// <param name="message">The message; a test puts caller text in it to prove the plugin never reads it.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Error(HttpStatusCode status, string id, string message = "synthetic message")
    {
        return Json(status, new Dictionary<string, object?> { ["id"] = id, ["message"] = message });
    }

    /// <summary>
    /// Builds a JSON answer.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="value">The body.</param>
    /// <returns>The answer.</returns>
    public static HttpResponseMessage Json(HttpStatusCode status, object value)
    {
        return new HttpResponseMessage(status)
        {
            Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>
    /// Adds a droplet.
    /// </summary>
    /// <param name="name">The droplet name.</param>
    /// <param name="status">The status word.</param>
    /// <param name="serviceId">The service the droplet is tagged for, or <see langword="null"/> for none.</param>
    /// <param name="sizeSlug">The slug of the size.</param>
    /// <returns>The droplet.</returns>
    public FakeDroplet AddDroplet(
        string name,
        string status = "active",
        int? serviceId = 42,
        string sizeSlug = "s-1vcpu-2gb")
    {
        var size = SizeTable.First(entry => entry.Slug == sizeSlug);
        var droplet = new FakeDroplet
        {
            Id = _nextDropletId++,
            Name = name,
            Status = status,
            SizeSlug = sizeSlug,
            DiskGigabytes = size.Disk,
            MemoryMegabytes = size.Memory,
        };
        if (serviceId is { } id)
        {
            var tag = "hostpanel-service-" + id.ToString(CultureInfo.InvariantCulture);
            droplet.Tags.Add(tag);
        }

        Droplets[droplet.Id] = droplet;
        return droplet;
    }

    /// <summary>
    /// Finds the first droplet that holds a name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The droplet, or <see langword="null"/>.</returns>
    public FakeDroplet? Find(string name)
    {
        return Droplets.Values.FirstOrDefault(droplet => droplet.Name == name);
    }

    /// <summary>
    /// Counts the requests with a method and a path.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <returns>How many were sent.</returns>
    public int Count(HttpMethod method, string path)
    {
        return Requests.Count(request => request.Method == method && request.Path == Prefix + path);
    }

    /// <summary>
    /// Lists the action types posted to a droplet, in order.
    /// </summary>
    /// <param name="id">The droplet id.</param>
    /// <returns>The <c>type</c> member of every action body.</returns>
    public string[] ActionTypesPosted(long id)
    {
        return Requests
            .Where(request => request.Method == HttpMethod.Post && request.Path == $"{Prefix}droplets/{id}/actions")
            .Select(request => ActionType(request.Body))
            .ToArray();
    }

    /// <summary>
    /// Reads the type of an action from the body that posted it.
    /// </summary>
    /// <param name="body">The JSON body.</param>
    /// <returns>The <c>type</c> member.</returns>
    private static string ActionType(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.GetProperty("type").GetString() ?? string.Empty;
    }

    /// <summary>
    /// Answers a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer.</returns>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var answer = await RespondAsync(request, cancellationToken);

        // The real handler sets it to the request the answer finally came from, after any redirect; a test that
        // simulates a redirect sets its own.
        answer.RequestMessage ??= request;
        return answer;
    }

    /// <summary>
    /// Answers a request.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The answer.</returns>
    private async Task<HttpResponseMessage> RespondAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var uri = request.RequestUri ?? throw new InvalidOperationException("The request has no address.");
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var recorded = new RecordedRequest(
            request.Method,
            uri.Scheme,
            uri.Host,
            uri.Port,
            uri.AbsolutePath,
            uri.Query,
            ParseQuery(uri.Query),
            body,
            request.Headers.Authorization?.ToString() ?? string.Empty);
        Requests.Add(recorded);
        if (Stalls?.Invoke(recorded) == true)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        if (Override?.Invoke(recorded) is { } forced)
        {
            return forced;
        }

        if (recorded.Authorization != "Bearer " + AcceptedToken)
        {
            return Error(HttpStatusCode.Unauthorized, "unauthorized");
        }

        var answer = Route(recorded);
        if (LosesAnswerTo?.Invoke(recorded) == true)
        {
            throw new HttpRequestException("The connection broke before the answer arrived.");
        }

        return answer;
    }

    /// <summary>
    /// Reads a query string.
    /// </summary>
    /// <param name="query">The query, with its leading question mark.</param>
    /// <returns>The arguments, decoded.</returns>
    private static Dictionary<string, string> ParseQuery(string query)
    {
        return query.TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(
                parts => Uri.UnescapeDataString(parts[0]),
                parts => parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : string.Empty);
    }

    /// <summary>
    /// Describes a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="status">The status to report.</param>
    /// <param name="withNetworks">Whether the droplet already has its addresses.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> DropletJson(
        FakeDroplet droplet,
        string? status = null,
        bool withNetworks = true)
    {
        var v4 = new List<Dictionary<string, object?>>();
        var v6 = new List<Dictionary<string, object?>>();
        if (withNetworks)
        {
            v4.Add(Address("10.0.0.5", "private"));
            v4.Add(Address("192.0.2." + (droplet.Id % 200), "public"));
            v6.Add(Address($"2001:db8::{droplet.Id:x}", "public"));
        }

        return new Dictionary<string, object?>
        {
            ["id"] = droplet.Id,
            ["name"] = droplet.Name,
            ["status"] = status ?? droplet.Status,
            ["size_slug"] = droplet.SizeSlug,
            ["tags"] = droplet.Tags,
            ["locked"] = droplet.Locked,
            ["memory"] = droplet.MemoryMegabytes,
            ["disk"] = droplet.DiskGigabytes,
            ["networks"] = new Dictionary<string, object?> { ["v4"] = v4, ["v6"] = v6 },
            ["size"] = new Dictionary<string, object?> { ["transfer"] = droplet.TransferTerabytes },
        };
    }

    /// <summary>
    /// Describes one network address of a droplet.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="type">The kind of network, <c>public</c> or <c>private</c>.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> Address(string address, string type)
    {
        return new Dictionary<string, object?> { ["ip_address"] = address, ["type"] = type };
    }

    /// <summary>
    /// Describes a size.
    /// </summary>
    /// <param name="size">The entry of the size table.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> SizeJson(
        (string Slug, int Vcpus, int Memory, int Disk, bool Available) size)
    {
        return new Dictionary<string, object?>
        {
            ["slug"] = size.Slug,
            ["vcpus"] = size.Vcpus,
            ["memory"] = size.Memory,
            ["disk"] = size.Disk,
            ["available"] = size.Available,
            ["transfer"] = 2.0,
            ["regions"] = SizeRegions.GetValueOrDefault(size.Slug, AllRegions),
        };
    }

    /// <summary>
    /// Describes an image.
    /// </summary>
    /// <param name="slug">The slug, or <see langword="null"/> for a private image.</param>
    /// <param name="distribution">The distribution name.</param>
    /// <param name="name">The version name.</param>
    /// <param name="isPublic">Whether the image is public.</param>
    /// <param name="status">The status word.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> ImageJson(
        string? slug,
        string distribution,
        string name,
        bool isPublic,
        string status)
    {
        return new Dictionary<string, object?>
        {
            ["slug"] = slug,
            ["distribution"] = distribution,
            ["name"] = name,
            ["public"] = isPublic,
            ["status"] = status,
            ["type"] = "base",
        };
    }

    /// <summary>
    /// Lists every image the fake knows: two that can be installed, one of them twice, a retired one and a private one.
    /// </summary>
    /// <returns>The images.</returns>
    private static List<Dictionary<string, object?>> AllImages()
    {
        return
        [
            ImageJson("ubuntu-24-04-x64", "Ubuntu", "24.04 (LTS) x64", true, "available"),
            ImageJson("ubuntu-24-04-x64", "Ubuntu", "24.04 (LTS) x64", true, "available"),
            ImageJson("debian-12-x64", "Debian", "12 x64", true, "available"),
            ImageJson("ubuntu-18-04-x64", "Ubuntu", "18.04 (LTS) x64", true, "retired"),
            ImageJson(null, "Custom", "private snapshot", false, "available"),
        ];
    }

    /// <summary>
    /// Builds a list answer.
    /// </summary>
    /// <param name="key">The name of the list member.</param>
    /// <param name="all">Every item.</param>
    /// <param name="query">The request's arguments.</param>
    /// <returns>The answer, holding the requested page.</returns>
    private static HttpResponseMessage Page(
        string key,
        List<Dictionary<string, object?>> all,
        IReadOnlyDictionary<string, string> query)
    {
        var page = query.TryGetValue("page", out var p) ? int.Parse(p, CultureInfo.InvariantCulture) : 1;
        var size = query.TryGetValue("per_page", out var s) ? int.Parse(s, CultureInfo.InvariantCulture) : 20;
        var items = all.Skip((page - 1) * size).Take(size).ToList();
        var last = page * size >= all.Count;
        var links = new Dictionary<string, object?>();
        if (!last)
        {
            var next = $"https://api.example.test/v2/{key}?page={page + 1}";
            links["pages"] = new Dictionary<string, object?> { ["next"] = next };
        }

        return Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?>
            {
                [key] = items,
                ["links"] = links,
                ["meta"] = new Dictionary<string, object?> { ["total"] = all.Count },
            });
    }

    /// <summary>
    /// Answers a request by its method and path.
    /// </summary>
    /// <param name="request">The request, already recorded and authorized.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage Route(RecordedRequest request)
    {
        var path = request.Path[Prefix.Length..].Split('/');
        return (request.Method.Method, path) switch
        {
            ("GET", ["droplets"]) => ListDroplets(request),
            ("POST", ["droplets"]) => CreateDroplet(request),
            ("GET", ["droplets", var id]) => WithDroplet(id, ReadDroplet),
            ("DELETE", ["droplets", var id]) => WithDroplet(id, DeleteDroplet),
            ("POST", ["droplets", var id, "actions"]) => WithDroplet(id, droplet => RunAction(droplet, request)),
            ("GET", ["droplets", var id, "actions"]) => WithDroplet(id, droplet => ListActions(droplet, request)),
            ("GET", ["droplets", var id, "snapshots"]) => WithDroplet(id, droplet => ListSnapshots(droplet, request)),
            ("DELETE", ["snapshots", var id]) => DeleteSnapshot(id),
            ("GET", ["firewalls"]) => ListFirewalls(request),
            ("POST", ["firewalls"]) => SaveFirewall(null, request),
            ("PUT", ["firewalls", var id]) => SaveFirewall(id, request),
            ("DELETE", ["firewalls", var id]) => DeleteFirewall(id),
            ("GET", ["actions", var id]) => ReadAction(id),
            ("GET", ["sizes"]) => Page("sizes", SizeTable.Select(SizeJson).ToList(), request.Query),
            ("GET", ["regions"]) => Page("regions", RegionTable.Select(RegionJson).ToList(), request.Query),
            ("GET", ["images"]) => Page("images", AllImages(), request.Query),
            ("GET", ["images", var slug]) => ReadImage(slug),
            ("GET", ["monitoring", "metrics", "droplet", var metric]) => ReadMetric(metric, request),
            _ => Error(HttpStatusCode.NotFound, "not_found"),
        };
    }

    /// <summary>
    /// Runs a function on the droplet an id names, or answers not found.
    /// </summary>
    /// <param name="id">The id as text.</param>
    /// <param name="run">The function.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage WithDroplet(string id, Func<FakeDroplet, HttpResponseMessage> run)
    {
        return long.TryParse(id, out var number) && Droplets.TryGetValue(number, out var droplet)
            ? run(droplet)
            : Error(HttpStatusCode.NotFound, "not_found");
    }

    /// <summary>
    /// Describes one droplet. A droplet that is still being created becomes active at the read that ends its wait.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage ReadDroplet(FakeDroplet droplet)
    {
        if (droplet.ReadsUntilActive > 0)
        {
            droplet.ReadsUntilActive--;
            droplet.Status = droplet.ReadsUntilActive == 0 ? "active" : droplet.Status;
        }

        return Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["droplet"] = DropletJson(droplet) });
    }

    /// <summary>
    /// Lists droplets, filtered by tag when asked.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ListDroplets(RecordedRequest request)
    {
        var all = Droplets.Values
            .OrderBy(droplet => droplet.Id)
            .Where(droplet => !request.Query.TryGetValue("tag_name", out var tag) || droplet.Tags.Contains(tag));
        return Page("droplets", all.Select(droplet => DropletJson(droplet)).ToList(), request.Query);
    }

    /// <summary>
    /// Answers a metrics request for one metric, with the figures the test set.
    /// </summary>
    /// <param name="metric">The last segment of the path, such as <c>cpu</c> or <c>memory_total</c>.</param>
    /// <param name="request">The request, which names the droplet by <c>host_id</c>.</param>
    /// <returns>The answer, or not found for a metric the fake does not have.</returns>
    private HttpResponseMessage ReadMetric(string metric, RecordedRequest request)
    {
        var host = request.Query.GetValueOrDefault("host_id", string.Empty);
        var series = metric switch
        {
            "cpu" => CpuModes
                .Select(mode => MetricSeries(host, "mode", mode.Key, mode.Value.First, mode.Value.Last))
                .ToList(),
            "memory_total" => MemorySeries(host, MemoryTotalBytes),
            "memory_available" => MemorySeries(host, MemoryAvailableBytes),
            _ => null,
        };
        return series is null
            ? Error(HttpStatusCode.NotFound, "not_found")
            : Json(
                HttpStatusCode.OK,
                new Dictionary<string, object?>
                {
                    ["status"] = "success",
                    ["data"] = new Dictionary<string, object?> { ["resultType"] = "matrix", ["result"] = series },
                });
    }

    /// <summary>
    /// Describes the series of a memory metric.
    /// </summary>
    /// <param name="host">The droplet id.</param>
    /// <param name="value">The value in bytes, or <see langword="null"/> for a droplet that reports none.</param>
    /// <returns>No series, or one with two samples.</returns>
    private static List<Dictionary<string, object?>> MemorySeries(string host, double? value)
    {
        return value is { } bytes ? [MetricSeries(host, null, null, bytes, bytes)] : [];
    }

    /// <summary>
    /// Describes one series of a metrics answer.
    /// </summary>
    /// <param name="host">The droplet id.</param>
    /// <param name="label">The name of the extra label, or <see langword="null"/> for none.</param>
    /// <param name="labelValue">The value of the extra label.</param>
    /// <param name="first">The first value of the window.</param>
    /// <param name="last">The last value of the window.</param>
    /// <returns>The series with two samples, the values written as text as the platform writes them.</returns>
    private static Dictionary<string, object?> MetricSeries(
        string host,
        string? label,
        string? labelValue,
        double first,
        double last)
    {
        var labels = new Dictionary<string, object?> { ["host_id"] = host };
        if (label is not null)
        {
            labels[label] = labelValue;
        }

        return new Dictionary<string, object?>
        {
            ["metric"] = labels,
            ["values"] = new[]
            {
                new object[] { 1_700_000_000, first.ToString("R", CultureInfo.InvariantCulture) },
                new object[] { 1_700_000_300, last.ToString("R", CultureInfo.InvariantCulture) },
            },
        };
    }

    /// <summary>
    /// Describes one image by its slug, retired ones included.
    /// </summary>
    /// <param name="slug">The slug.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage ReadImage(string slug)
    {
        var found = AllImages().FirstOrDefault(image => (string?)image["slug"] == slug);
        return found is null
            ? Error(HttpStatusCode.NotFound, "not_found")
            : Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["image"] = found });
    }

    /// <summary>
    /// Creates a droplet from the body of a create call.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage CreateDroplet(RecordedRequest request)
    {
        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        var size = root.GetProperty("size").GetString() ?? string.Empty;
        var image = root.GetProperty("image").GetString() ?? string.Empty;
        if (!SizeTable.Any(entry => entry.Slug == size && entry.Available)
            || !AllImages().Any(entry => (string?)entry["slug"] == image))
        {
            return Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity");
        }

        var droplet = AddDroplet(root.GetProperty("name").GetString() ?? string.Empty, "active", null, size);
        droplet.Image = image;
        droplet.Region = root.GetProperty("region").GetString();
        droplet.UserData = root.TryGetProperty("user_data", out var userData) ? userData.GetString() : null;
        droplet.Ipv6 = root.GetProperty("ipv6").GetBoolean();
        droplet.Monitoring = root.GetProperty("monitoring").GetBoolean();
        droplet.Backups = root.GetProperty("backups").GetBoolean();
        droplet.VpcUuid = root.TryGetProperty("vpc_uuid", out var vpc) ? vpc.GetString() : null;
        foreach (var tag in root.GetProperty("tags").EnumerateArray())
        {
            var name = tag.GetString() ?? string.Empty;
            droplet.Tags.Add(name);
        }

        return Json(
            HttpStatusCode.Accepted,
            new Dictionary<string, object?>
            {
                ["droplet"] = DropletJson(droplet, "new", false),
                ["links"] = new Dictionary<string, object?>
                {
                    ["actions"] = new[]
                    {
                        new Dictionary<string, object?> { ["id"] = NewAction(), ["rel"] = "create" },
                    },
                },
            });
    }

    /// <summary>
    /// Deletes a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <returns>The answer, which has no body.</returns>
    private HttpResponseMessage DeleteDroplet(FakeDroplet droplet)
    {
        Droplets.Remove(droplet.Id);
        return new HttpResponseMessage(HttpStatusCode.NoContent);
    }

    /// <summary>
    /// Starts an action and gives its id.
    /// </summary>
    /// <param name="type">The type word of the action, or <see langword="null"/> for the action of a create.</param>
    /// <returns>The id of the action.</returns>
    private long NewAction(string? type = null)
    {
        var id = _nextActionId++;
        var shutdown = type == "shutdown";
        _pendingReads[id] = shutdown && ShutdownHangs ? int.MaxValue : ActionPolls;
        _failing[id] = ActionsFail || (shutdown && ShutdownFails);
        return id;
    }

    /// <summary>
    /// Describes an action in its current state.
    /// </summary>
    /// <param name="id">The action id.</param>
    /// <returns>The description as the API gives it.</returns>
    private Dictionary<string, object?> ActionJson(long id)
    {
        var running = _pendingReads[id] > 0;
        var status = running ? "in-progress" : _failing[id] ? "errored" : "completed";
        return new Dictionary<string, object?> { ["id"] = id, ["status"] = status };
    }

    /// <summary>
    /// Lists the actions posted to a droplet, the newest first.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="request">The request.</param>
    /// <returns>The answer, holding the requested page.</returns>
    private HttpResponseMessage ListActions(FakeDroplet droplet, RecordedRequest request)
    {
        var actions = _posted
            .Where(action => action.DropletId == droplet.Id)
            .OrderByDescending(action => action.Id)
            .Select(action => new Dictionary<string, object?>
            {
                ["id"] = action.Id,
                ["status"] = ActionJson(action.Id)["status"],
                ["type"] = action.Type,
                ["started_at"] = action.StartedAt.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            })
            .ToList();
        return Page("actions", actions, request.Query);
    }

    /// <summary>
    /// Runs one action on a droplet.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage RunAction(FakeDroplet droplet, RecordedRequest request)
    {
        if (droplet.Locked)
        {
            return Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity");
        }

        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        string? snapshotName = null;
        switch (root.GetProperty("type").GetString())
        {
            case "snapshot":
                snapshotName = root.GetProperty("name").GetString() ?? string.Empty;
                break;
            case "rebuild":
                var image = root.GetProperty("image").GetInt64();
                if (!droplet.Snapshots.Any(snapshot => snapshot.Id == image))
                {
                    return Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity");
                }

                droplet.RebuiltFrom = image;
                break;
            case "power_on":
            case "reboot":
                droplet.Status = "active";
                break;
            case "power_off":
                droplet.Status = "off";
                break;
            case "shutdown":
                droplet.Status = ShutdownFails || ShutdownHangs ? droplet.Status : "off";
                break;
            case "resize":
                var size = SizeTable.FirstOrDefault(entry => entry.Slug == root.GetProperty("size").GetString());
                if (droplet.Status != "off" || size.Slug is null)
                {
                    return Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity");
                }

                droplet.SizeSlug = size.Slug;
                droplet.MemoryMegabytes = size.Memory;
                droplet.DiskGigabytes = root.GetProperty("disk").GetBoolean()
                    ? Math.Max(droplet.DiskGigabytes, size.Disk)
                    : droplet.DiskGigabytes;
                break;
            default:
                return Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity");
        }

        var type = root.GetProperty("type").GetString() ?? string.Empty;
        var actionId = NewAction(type);
        _posted.Add((actionId, droplet.Id, type, _clock.GetUtcNow()));
        if (snapshotName is not null)
        {
            _snapshotActions[actionId] = (droplet, snapshotName);
        }

        return Json(
            HttpStatusCode.Created,
            new Dictionary<string, object?> { ["action"] = ActionJson(actionId) });
    }

    /// <summary>
    /// Describes a cloud firewall.
    /// </summary>
    /// <param name="firewall">The firewall.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> FirewallJson(FakeFirewall firewall)
    {
        return new Dictionary<string, object?>
        {
            ["id"] = firewall.Id,
            ["name"] = firewall.Name,
            ["droplet_ids"] = firewall.DropletIds,
            ["inbound_rules"] = firewall.InboundRules,
            ["outbound_rules"] = firewall.OutboundRules,
            ["status"] = "succeeded",
        };
    }

    /// <summary>
    /// Lists the cloud firewalls.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <returns>The answer, holding the requested page.</returns>
    private HttpResponseMessage ListFirewalls(RecordedRequest request)
    {
        return Page("firewalls", Firewalls.Values.Select(FirewallJson).ToList(), request.Query);
    }

    /// <summary>
    /// Creates a cloud firewall, or replaces the description of one, from the body of the call. A firewall with no
    /// rule at all is refused, as the platform does.
    /// </summary>
    /// <param name="id">The id of the firewall to replace, or <see langword="null"/> to create one.</param>
    /// <param name="request">The request.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage SaveFirewall(string? id, RecordedRequest request)
    {
        if (id is not null && !Firewalls.ContainsKey(id))
        {
            return Error(HttpStatusCode.NotFound, "not_found");
        }

        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        var inbound = root.GetProperty("inbound_rules").EnumerateArray().Select(rule => rule.Clone()).ToList();
        var outbound = root.GetProperty("outbound_rules").EnumerateArray().Select(rule => rule.Clone()).ToList();
        if (inbound.Count + outbound.Count == 0)
        {
            return Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity");
        }

        var firewall = id is null ? new FakeFirewall { Id = Guid.NewGuid().ToString("D") } : Firewalls[id];
        firewall.Name = root.GetProperty("name").GetString() ?? string.Empty;
        var droplets = root.GetProperty("droplet_ids").EnumerateArray();
        firewall.DropletIds = droplets.Select(item => item.GetInt64()).ToList();
        firewall.InboundRules = inbound;
        firewall.OutboundRules = outbound;
        Firewalls[firewall.Id] = firewall;
        return Json(
            id is null ? HttpStatusCode.Accepted : HttpStatusCode.OK,
            new Dictionary<string, object?> { ["firewall"] = FirewallJson(firewall) });
    }

    /// <summary>
    /// Deletes a cloud firewall.
    /// </summary>
    /// <param name="id">The id of the firewall.</param>
    /// <returns>The answer, which has no body, or not found.</returns>
    private HttpResponseMessage DeleteFirewall(string id)
    {
        return Firewalls.Remove(id)
            ? new HttpResponseMessage(HttpStatusCode.NoContent)
            : Error(HttpStatusCode.NotFound, "not_found");
    }

    /// <summary>
    /// Lists the images of a droplet, its snapshots and its backups together as the platform does.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="request">The request.</param>
    /// <returns>The answer, holding the requested page.</returns>
    private static HttpResponseMessage ListSnapshots(FakeDroplet droplet, RecordedRequest request)
    {
        var images = droplet.Snapshots
            .Select(snapshot => new Dictionary<string, object?>
            {
                ["id"] = snapshot.Id,
                ["name"] = snapshot.Name,
                ["created_at"] = "2026-11-10T08:00:00Z",
                ["min_disk_size"] = 25,
                ["regions"] = AllRegions,
                ["size_gigabytes"] = snapshot.SizeGigabytes,
                ["type"] = snapshot.Type,
            })
            .ToList();
        return Page("snapshots", images, request.Query);
    }

    /// <summary>
    /// Deletes a snapshot of any droplet.
    /// </summary>
    /// <param name="id">The id as text.</param>
    /// <returns>The answer, which has no body, or not found.</returns>
    private HttpResponseMessage DeleteSnapshot(string id)
    {
        if (!long.TryParse(id, out var number))
        {
            return Error(HttpStatusCode.NotFound, "not_found");
        }

        foreach (var droplet in Droplets.Values)
        {
            if (droplet.Snapshots.RemoveAll(snapshot => snapshot.Id == number) > 0)
            {
                return new HttpResponseMessage(HttpStatusCode.NoContent);
            }
        }

        return Error(HttpStatusCode.NotFound, "not_found");
    }

    /// <summary>
    /// Reads an action, moving it one step towards its end.
    /// </summary>
    /// <param name="id">The id as text.</param>
    /// <returns>The answer.</returns>
    private HttpResponseMessage ReadAction(string id)
    {
        if (!long.TryParse(id, out var number) || !_pendingReads.ContainsKey(number))
        {
            return Error(HttpStatusCode.NotFound, "not_found");
        }

        _pendingReads[number] = Math.Max(0, _pendingReads[number] - 1);
        if (_pendingReads[number] == 0 && !_failing[number] && _snapshotActions.Remove(number, out var snapshot))
        {
            snapshot.Droplet.Snapshots.Add(
                new FakeSnapshot { Id = _nextSnapshotId++, Name = snapshot.Name });
        }

        return Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["action"] = ActionJson(number) });
    }
}
