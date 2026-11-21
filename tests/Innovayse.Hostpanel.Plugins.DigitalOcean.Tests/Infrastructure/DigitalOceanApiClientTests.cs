using System.Globalization;
using System.IO.Compression;
using System.Net;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Infrastructure;

/// <summary>
/// The API client, its sender and its action waiter: addresses, authentication, bodies, paging, waiting, the limits on
/// an answer and what a failure reveals.
/// </summary>
public sealed class DigitalOceanApiClientTests
{
    /// <summary>
    /// The limits the tests that cut an answer off work with: a kilobyte and a long deadline.
    /// </summary>
    private static readonly DigitalOceanRequestLimits OneKilobyte = new(1024, TimeSpan.FromSeconds(30));

    /// <summary>
    /// The word in the message of a transport fault that must never reach an exception or a log line.
    /// </summary>
    private const string FaultMarker = "marker-7731";

    /// <summary>
    /// The message of a transport fault: it names the host and the port, as a real one does.
    /// </summary>
    private const string FaultMessage = "connection refused by api.digitalocean.com:443 (" + FaultMarker + ")";

    /// <summary>
    /// Gets the fake platform.
    /// </summary>
    private FakeDigitalOcean Cloud { get; }

    /// <summary>
    /// Gets the logger the client writes to.
    /// </summary>
    private RecordingLogger<DigitalOceanApiClientTests> Log { get; } = new();

    /// <summary>
    /// Gets the clock, which counts the pauses.
    /// </summary>
    private ManualTimeProvider Clock { get; } = new(ProviderHarness.Now);

    /// <summary>
    /// Initializes the tests with a fake platform that dates its actions by the counted clock.
    /// </summary>
    public DigitalOceanApiClientTests()
    {
        Cloud = new FakeDigitalOcean(Clock);
    }

    /// <summary>
    /// Builds an answer that lists images, with a link to a next page when asked.
    /// </summary>
    /// <param name="page">The number of the page.</param>
    /// <param name="hasNext">Whether the answer links a next page.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage ImagePage(int page, bool hasNext)
    {
        var image = new Dictionary<string, object?>
        {
            ["slug"] = $"image-{page}",
            ["name"] = $"Image {page}",
            ["distribution"] = "Test",
            ["public"] = true,
            ["status"] = "available",
        };
        var links = new Dictionary<string, object?>();
        if (hasNext)
        {
            links["pages"] = new Dictionary<string, object?> { ["next"] = "https://x.test/?page=n" };
        }

        return FakeDigitalOcean.Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?> { ["images"] = new[] { image }, ["links"] = links });
    }

    /// <summary>
    /// Builds an answer that describes a droplet with the given networks.
    /// </summary>
    /// <param name="v4">The IPv4 addresses.</param>
    /// <param name="v6">The IPv6 addresses.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage DropletWithNetworks(
        Dictionary<string, object?>[] v4,
        Dictionary<string, object?>[] v6)
    {
        var droplet = new Dictionary<string, object?>
        {
            ["id"] = 5,
            ["name"] = "x",
            ["status"] = "active",
            ["size_slug"] = "s-1vcpu-1gb",
            ["networks"] = new Dictionary<string, object?> { ["v4"] = v4, ["v6"] = v6 },
        };
        return FakeDigitalOcean.Json(HttpStatusCode.OK, new Dictionary<string, object?> { ["droplet"] = droplet });
    }

    /// <summary>
    /// Describes one network address.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="type">The kind of network.</param>
    /// <returns>The description as the API gives it.</returns>
    private static Dictionary<string, object?> Address(string address, string type)
    {
        return new Dictionary<string, object?> { ["ip_address"] = address, ["type"] = type };
    }

    /// <summary>
    /// Builds an action answer with a status word.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <returns>The answer.</returns>
    private static HttpResponseMessage ActionAnswer(string status)
    {
        var action = new Dictionary<string, object?> { ["id"] = 1, ["status"] = status };
        return FakeDigitalOcean.Json(HttpStatusCode.Created, new Dictionary<string, object?> { ["action"] = action });
    }

    /// <summary>
    /// Compresses a text, so the stream that gives it back cannot tell its length in advance.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>A stream that decompresses the text as it is read.</returns>
    private static Stream Compressed(string text)
    {
        var packed = new MemoryStream();
        using (var writer = new GZipStream(packed, CompressionMode.Compress, leaveOpen: true))
        using (var source = new StreamWriter(writer))
        {
            source.Write(text);
        }

        packed.Position = 0;
        return new GZipStream(packed, CompressionMode.Decompress);
    }

    /// <summary>
    /// Builds a transport fault whose message and inner exception name the host and the port.
    /// </summary>
    /// <param name="kind">The kind of fault: <c>request</c>, <c>io</c> or <c>httpio</c>.</param>
    /// <returns>The fault.</returns>
    private static Exception TransportFault(string kind)
    {
        return kind switch
        {
            "request" => new HttpRequestException(FaultMessage, new IOException(FaultMessage)),
            "io" => new IOException(FaultMessage),
            _ => new HttpIOException(HttpRequestError.ResponseEnded, FaultMessage),
        };
    }

    /// <summary>
    /// Builds the client on the fake platform.
    /// </summary>
    /// <param name="token">The token to sign with.</param>
    /// <param name="limits">The limits of a call, or <see langword="null"/> for the plugin's own.</param>
    /// <returns>The client.</returns>
    private DigitalOceanApiClient Client(
        string token = FakeDigitalOcean.Token,
        DigitalOceanRequestLimits? limits = null)
    {
        var endpoint = DigitalOceanEndpoint.TryCreate(ProviderHarness.Server(token));
        return new DigitalOceanApiClient(
            new HttpClient(Cloud, disposeHandler: false),
            endpoint!,
            limits ?? DigitalOceanRequestLimits.Default,
            Clock,
            Log);
    }

    /// <summary>
    /// Reads a droplet and expects the read to throw.
    /// </summary>
    /// <param name="limits">The limits of the call, or <see langword="null"/> for the plugin's own.</param>
    /// <returns>The exception.</returns>
    private Task<DigitalOceanApiException> GetDropletThrows(DigitalOceanRequestLimits? limits = null)
    {
        return Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Client(limits: limits).GetDropletAsync(1, CancellationToken.None));
    }

    /// <summary>
    /// Powers a droplet off and expects the call to throw.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <returns>The exception.</returns>
    private Task<DigitalOceanApiException> PowerOffThrows(FakeDroplet droplet)
    {
        return Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Client().PowerOffAsync(droplet.Id, CancellationToken.None));
    }

    /// <summary>
    /// Every request goes to the saved host over HTTPS with the bearer token in the header only.
    /// </summary>
    [Fact]
    public async Task Requests_GoToTheSavedHostWithTheTokenInTheHeaderOnly()
    {
        var droplet = Cloud.AddDroplet("web-0142");

        await Client().GetDropletAsync(droplet.Id, CancellationToken.None);

        var request = Cloud.Requests.Single();
        Assert.Equal("https", request.Scheme);
        Assert.Equal(ProviderHarness.Host, request.Host);
        Assert.Equal(443, request.Port);
        Assert.Equal($"/v2/droplets/{droplet.Id}", request.Path);
        Assert.Equal("Bearer " + FakeDigitalOcean.Token, request.Authorization);
        var everywhereElse = request.RawQuery + request.Path + request.Body;
        Assert.DoesNotContain(FakeDigitalOcean.Token, everywhereElse, StringComparison.Ordinal);
    }

    /// <summary>
    /// A delete is a DELETE with no body, and the answer without a body is a success.
    /// </summary>
    [Fact]
    public async Task DeleteDroplet_IsADeleteWithoutABody()
    {
        var droplet = Cloud.AddDroplet("web-0142");

        var result = await Client().DeleteDropletAsync(droplet.Id, CancellationToken.None);

        Assert.Null(result.Failure);
        var request = Cloud.Requests.Single();
        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Equal(string.Empty, request.Body);
        Assert.Equal(string.Empty, request.RawQuery);
        Assert.Empty(Cloud.Droplets);
    }

    /// <summary>
    /// A droplet that is not there answers the platform's own 404, which is a failure and not an exception.
    /// </summary>
    [Fact]
    public async Task DeleteDroplet_Missing_IsNotFound()
    {
        var result = await Client().DeleteDropletAsync(31337, CancellationToken.None);

        Assert.Equal(DigitalOceanFailure.NotFound, result.Failure);
    }

    /// <summary>
    /// A delete the platform answers with anything but HTTP 204 is not the answer of a delete, so it is thrown and the
    /// droplet is not called gone.
    /// </summary>
    [Fact]
    public async Task DeleteDroplet_AnsweredOtherThan204_Throws()
    {
        Cloud.Override = _ => FakeDigitalOcean.Json(HttpStatusCode.OK, new Dictionary<string, object?>());

        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Client().DeleteDropletAsync(1, CancellationToken.None));

        Assert.Equal(DigitalOceanApiFailureKind.InvalidAnswer, thrown.Kind);
        Assert.Equal(200, thrown.HttpStatus);
    }

    /// <summary>
    /// The droplets of a service are asked for by the tag of the service, and only those whose own tags name the
    /// service are handed on.
    /// </summary>
    [Fact]
    public async Task ListServiceDroplets_SendsTheTagAndKeepsTheDropletsOfTheService()
    {
        Cloud.AddDroplet("web-0142", serviceId: 42);
        Cloud.AddDroplet("web-0143", serviceId: 42);
        Cloud.AddDroplet("web-0900", serviceId: 7);

        var result = await Client().ListServiceDropletsAsync(42, CancellationToken.None);

        Assert.Equal(["web-0142", "web-0143"], result.Value.Select(droplet => droplet.Name).ToArray());
        Assert.Equal("hostpanel-service-42", Assert.Single(Cloud.Requests).Query["tag_name"]);
    }

    /// <summary>
    /// A page of droplets is asked for with the page size the caller names.
    /// </summary>
    [Fact]
    public async Task ListDroplets_SendsThePageSizeOfTheCaller()
    {
        Cloud.AddDroplet("web-0142");
        Cloud.AddDroplet("web-0143");

        var result = await Client().ListDropletsAsync(2, 1, CancellationToken.None);

        var request = Assert.Single(Cloud.Requests);
        Assert.Equal(("2", "1"), (request.Query["page"], request.Query["per_page"]));
        Assert.Equal("web-0143", Assert.Single(result.Value.Items).Name);
        Assert.Equal(2, result.Value.Total);
    }

    /// <summary>
    /// The readings of a droplet are worked out of three metrics answers: the load from the growth of the processor
    /// counters and the memory from the latest values.
    /// </summary>
    [Fact]
    public async Task ReadReadings_MetricsAnswers_AreWorkedOutIntoFigures()
    {
        var droplet = Cloud.AddDroplet("web-0142");

        var result = await Client().ReadReadingsAsync(droplet.Id, CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.Equal(29.41, result.Value.CpuPercent);
        Assert.Equal(2_000_000_000L, result.Value.MemoryTotalBytes);
        Assert.Equal(500_000_000L, result.Value.MemoryAvailableBytes);
        Assert.Equal(1_500_000_000L, result.Value.MemoryUsedBytes);
        Assert.All(Cloud.Requests, request => Assert.Equal(HttpMethod.Get, request.Method));
    }

    /// <summary>
    /// A sample that is not a number written as text is not read, so its figure is absent instead of wrong.
    /// </summary>
    [Fact]
    public async Task ReadReadings_UnreadableSamples_LeaveTheFiguresOut()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.Override = request => request.Path.Contains("/monitoring/", StringComparison.Ordinal)
            ? FakeDigitalOcean.Json(
                HttpStatusCode.OK,
                new Dictionary<string, object?>
                {
                    ["data"] = new Dictionary<string, object?>
                    {
                        ["result"] = new[]
                        {
                            new Dictionary<string, object?>
                            {
                                ["metric"] = new Dictionary<string, object?> { ["mode"] = "idle" },
                                ["values"] = new[]
                                {
                                    new object[] { 1, 5 },
                                    new object[] { 2, "x" },
                                    new object[] { 3 },
                                },
                            },
                        },
                    },
                })
            : null;

        var result = await Client().ReadReadingsAsync(droplet.Id, CancellationToken.None);

        Assert.Null(result.Value.CpuPercent);
        Assert.Null(result.Value.MemoryTotalBytes);
        Assert.Null(result.Value.MemoryAvailableBytes);
    }

    /// <summary>
    /// Sizes are listed with the region they must be offered in: a size that does not name the region, or names no
    /// regions at all, is left out.
    /// </summary>
    [Fact]
    public async Task ListPlans_WithARegion_KeepsOnlyTheSizesThatRegionOffers()
    {
        var all = await Client().ListPlansAsync(null, CancellationToken.None);
        var frankfurt = await Client().ListPlansAsync("fra1", CancellationToken.None);
        var unknown = await Client().ListPlansAsync("xyz9", CancellationToken.None);

        Assert.Equal(4, all.Value.Count);
        Assert.Equal(
            ["s-1vcpu-1gb", "s-1vcpu-2gb", "s-2vcpu-4gb"],
            frankfurt.Value.Select(plan => plan.Name).ToArray());
        Assert.Empty(unknown.Value);
    }

    /// <summary>
    /// Finding a plan honours the region too, so a size the region does not offer is not found.
    /// </summary>
    [Fact]
    public async Task FindPlan_SizeNotOfferedInTheRegion_IsNotFound()
    {
        var offered = await Client().FindPlanAsync("s-4vcpu-8gb", "nyc3", CancellationToken.None);
        var missing = await Client().FindPlanAsync("s-4vcpu-8gb", "fra1", CancellationToken.None);

        Assert.Equal("s-4vcpu-8gb", offered.Value.Name);
        Assert.Equal(DigitalOceanFailure.NotFound, missing.Failure);
    }

    /// <summary>
    /// A resize carries the choice of the operator about the disk in its body.
    /// </summary>
    /// <param name="growDisk">Whether the disk grows.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Resize_Body_CarriesTheDiskChoice(bool growDisk)
    {
        var droplet = Cloud.AddDroplet("web-0142", "off");

        await Client().ResizeAsync(droplet.Id, "s-2vcpu-4gb", growDisk, CancellationToken.None);

        var body = Cloud.Requests.Single(request => request.Method == HttpMethod.Post).Body;
        Assert.Equal(
            $$"""{"type":"resize","size":"s-2vcpu-4gb","disk":{{(growDisk ? "true" : "false")}}}""",
            body);
    }

    /// <summary>
    /// A list that spans several pages is read to its end, one page at a time, while the platform links a next page.
    /// </summary>
    [Fact]
    public async Task ListImages_ManyPages_AreReadToTheEnd()
    {
        Cloud.Override = request =>
        {
            var page = int.Parse(request.Query["page"], CultureInfo.InvariantCulture);
            return ImagePage(page, page < 3);
        };

        var result = await Client().ListImagesAsync(CancellationToken.None);

        Assert.Equal(["image-1", "image-2", "image-3"], result.Value.Select(image => image.Id).ToArray());
        Assert.Equal(["1", "2", "3"], Cloud.Requests.Select(request => request.Query["page"]).ToArray());
    }

    /// <summary>
    /// A list that never ends is cut off after the page limit, and throws.
    /// </summary>
    [Fact]
    public async Task ListImages_EndlessList_Throws()
    {
        Cloud.Override = request => ImagePage(int.Parse(request.Query["page"], CultureInfo.InvariantCulture), true);

        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Client().ListImagesAsync(CancellationToken.None));

        Assert.Equal(DigitalOceanApiFailureKind.InvalidAnswer, thrown.Kind);
        Assert.Equal(DigitalOceanPaging.MaxPages, Cloud.Requests.Count);
    }

    /// <summary>
    /// An answer that is not JSON, or lacks what the plugin needs, is thrown, and the exception names neither the body
    /// nor the token.
    /// </summary>
    /// <param name="body">The body of a 200 answer.</param>
    [Theory]
    [InlineData("<html>maintenance token dop_v1_SAMPLE0123456789abcdef</html>")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{\"droplet\":{\"id\":0,\"name\":\"x\",\"size_slug\":\"s-1vcpu-1gb\"}}")]
    [InlineData("{}")]
    public async Task GetDroplet_UnusableAnswer_ThrowsWithoutTheBody(string body)
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };

        var thrown = await GetDropletThrows();

        Assert.Equal(DigitalOceanApiFailureKind.InvalidAnswer, thrown.Kind);
        Assert.DoesNotContain("maintenance", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeDigitalOcean.Token, thrown.Message, StringComparison.Ordinal);
        Assert.All(Log.Lines, line => Assert.DoesNotContain(FakeDigitalOcean.Token, line, StringComparison.Ordinal));
    }

    /// <summary>
    /// A member is read by exactly the name the platform documents: an <c>ID</c> in capitals is not the <c>id</c> the
    /// plugin asks for, and neither is a number written as text, so the answer is thrown instead of read leniently.
    /// </summary>
    /// <param name="body">The body of a 200 answer.</param>
    [Theory]
    [InlineData("{\"droplet\":{\"ID\":1,\"name\":\"x\",\"status\":\"active\",\"size_slug\":\"s-1vcpu-1gb\"}}")]
    [InlineData("{\"DROPLET\":{\"id\":1,\"name\":\"x\",\"status\":\"active\",\"size_slug\":\"s-1vcpu-1gb\"}}")]
    [InlineData("{\"droplet\":{\"id\":\"1\",\"name\":\"x\",\"status\":\"active\",\"size_slug\":\"s-1vcpu-1gb\"}}")]
    public async Task GetDroplet_MemberInAnotherLetterCaseOrType_IsNotRead(string body)
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };

        var thrown = await GetDropletThrows();

        Assert.Equal(DigitalOceanApiFailureKind.InvalidAnswer, thrown.Kind);
    }

    /// <summary>
    /// An answer to a request that was redirected to another host, or down to plain HTTP, is thrown: it did not come
    /// from DigitalOcean, whatever it says.
    /// </summary>
    /// <param name="address">The address the request was finally answered from.</param>
    [Theory]
    [InlineData("https://redirected.example.test/v2/droplets/1")]
    [InlineData("http://api.digitalocean.com/v2/droplets/1")]
    [InlineData("https://api.digitalocean.com:8443/v2/droplets/1")]
    public async Task Answer_FromAnotherAddress_Throws(string address)
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.Override = _ =>
        {
            var answer = FakeDigitalOcean.Json(
                HttpStatusCode.OK,
                new Dictionary<string, object?> { ["droplet"] = new Dictionary<string, object?>() });
            answer.RequestMessage = new HttpRequestMessage(HttpMethod.Get, address);
            return answer;
        };

        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Client().GetDropletAsync(droplet.Id, CancellationToken.None));

        Assert.Equal(DigitalOceanApiFailureKind.InvalidAnswer, thrown.Kind);
        Assert.Equal(
            "DigitalOcean get droplet failed with HTTP 200: the answer came from another address.",
            thrown.Message);
    }

    /// <summary>
    /// The same address written in other letter case, or with the port spelled out, is still DigitalOcean.
    /// </summary>
    [Fact]
    public async Task Answer_FromTheSameAddressWrittenDifferently_IsRead()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.Override = request =>
        {
            var answer = FakeDigitalOcean.Json(
                HttpStatusCode.OK,
                new Dictionary<string, object?>
                {
                    ["droplet"] = new Dictionary<string, object?>
                    {
                        ["id"] = droplet.Id,
                        ["name"] = "web-0142",
                        ["status"] = "active",
                        ["size_slug"] = "s-1vcpu-2gb",
                    },
                });
            answer.RequestMessage = new HttpRequestMessage(
                HttpMethod.Get,
                $"https://API.DigitalOcean.com:443/v2/droplets/{droplet.Id}");
            return answer;
        };

        var result = await Client().GetDropletAsync(droplet.Id, CancellationToken.None);

        Assert.Equal("web-0142", result.Value.Name);
    }

    /// <summary>
    /// The exception of an unexpected answer carries the error id only when it is a plain identifier.
    /// </summary>
    [Fact]
    public async Task UnexpectedAnswer_ExceptionCarriesOnlyAPlainId()
    {
        Cloud.Override = _ => FakeDigitalOcean.Error(HttpStatusCode.TooManyRequests, "too_many_requests");
        var plain = await GetDropletThrows();
        Cloud.Override = _ => FakeDigitalOcean.Error(HttpStatusCode.TooManyRequests, "Droplet web-0142 is slow");
        var odd = await GetDropletThrows();

        Assert.Equal(
            "DigitalOcean get droplet failed with HTTP 429: unexpected answer (too_many_requests).",
            plain.Message);
        Assert.Equal(DigitalOceanApiFailureKind.RateLimited, plain.Kind);
        Assert.Equal(429, plain.HttpStatus);
        Assert.Equal("DigitalOcean get droplet failed with HTTP 429: unexpected answer.", odd.Message);
    }

    /// <summary>
    /// An action is read until it completes, pausing between the reads.
    /// </summary>
    [Fact]
    public async Task PowerOff_ActionNeedsSeveralReads_WaitsForIt()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.ActionPolls = 3;

        var result = await Client().PowerOffAsync(droplet.Id, CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.Equal(3, Clock.Pauses);
        Assert.Equal(
            3,
            Cloud.Requests.Count(
                request => request.Method == HttpMethod.Get
                    && request.Path.StartsWith("/v2/actions/", StringComparison.Ordinal)));
    }

    /// <summary>
    /// An action that completed at once is not read again.
    /// </summary>
    [Fact]
    public async Task PowerOff_ActionCompletedAtOnce_IsNotReadAgain()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.ActionPolls = 0;

        await Client().PowerOffAsync(droplet.Id, CancellationToken.None);

        Assert.Equal(0, Clock.Pauses);
        Assert.Single(Cloud.Requests, request => request.Method == HttpMethod.Post);
    }

    /// <summary>
    /// An action that ends in an error is thrown, naming the call and nothing else.
    /// </summary>
    [Fact]
    public async Task PowerOff_ActionErrored_Throws()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.ActionsFail = true;

        var thrown = await PowerOffThrows(droplet);

        Assert.Equal("DigitalOcean get action: the action failed.", thrown.Message);
        Assert.Equal(DigitalOceanApiFailureKind.ActionFailed, thrown.Kind);
        Assert.Null(thrown.HttpStatus);
    }

    /// <summary>
    /// An action that is still running when the overall deadline on the injected clock has passed is thrown, after
    /// exactly the pauses the deadline allows.
    /// </summary>
    [Fact]
    public async Task Reboot_ActionNeverEnds_ThrowsAtTheDeadline()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.ActionPolls = int.MaxValue;

        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Client().RebootAsync(droplet.Id, CancellationToken.None));

        Assert.Equal("DigitalOcean get action: the wait did not end in time.", thrown.Message);
        Assert.Equal(DigitalOceanApiFailureKind.ActionTimedOut, thrown.Kind);
        Assert.Equal(DigitalOceanPolling.DeadlineSeconds / DigitalOceanPolling.IntervalSeconds, Clock.Pauses);
        Assert.Equal(ProviderHarness.Now + DigitalOceanPolling.Deadline, Clock.GetUtcNow());
    }

    /// <summary>
    /// A power off whose shutdown never ends gives up on it at its own, shorter deadline, cuts the power, and throws
    /// only when that does not end either.
    /// </summary>
    [Fact]
    public async Task PowerOff_NeitherActionEnds_ThrowsAfterBothDeadlines()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.ActionPolls = int.MaxValue;
        Cloud.ShutdownHangs = true;

        var thrown = await PowerOffThrows(droplet);

        Assert.Equal(DigitalOceanApiFailureKind.ActionTimedOut, thrown.Kind);
        Assert.Equal(["shutdown", "power_off"], Cloud.ActionTypesPosted(droplet.Id));
        var allowed = DigitalOceanPolling.ShutdownSeconds + DigitalOceanPolling.DeadlineSeconds;
        Assert.Equal(allowed / DigitalOceanPolling.IntervalSeconds, Clock.Pauses);
    }

    /// <summary>
    /// An action whose status the plugin does not know is thrown, not read as success.
    /// </summary>
    [Fact]
    public async Task PowerOff_UnknownActionStatus_Throws()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.Override = request => request.Method == HttpMethod.Post ? ActionAnswer("paused") : null;

        var thrown = await PowerOffThrows(droplet);

        Assert.Contains("does not know", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// A call that starts an action but answers none is thrown.
    /// </summary>
    [Fact]
    public async Task PowerOff_AnswerWithoutAnAction_Throws()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.Override = request => request.Method == HttpMethod.Post
            ? FakeDigitalOcean.Json(HttpStatusCode.Created, new Dictionary<string, object?>())
            : null;

        await PowerOffThrows(droplet);
    }

    /// <summary>
    /// A create that answers no droplet, or no action to wait for, is thrown.
    /// </summary>
    [Fact]
    public async Task CreateDroplet_AnswerWithoutDropletOrAction_Throws()
    {
        Cloud.Override = request => request.Method == HttpMethod.Post
            ? FakeDigitalOcean.Json(HttpStatusCode.Accepted, new Dictionary<string, object?>())
            : null;
        var order = new DigitalOceanNewDroplet(
            "web-0142",
            "fra1",
            "s-1vcpu-2gb",
            "ubuntu-24-04-x64",
            42,
            "data",
            new DigitalOceanDropletOptions(true, true, false, null));

        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Client().CreateDropletAsync(order, CancellationToken.None));
    }

    /// <summary>
    /// A droplet is mapped completely: status, size, tags, lock, public addresses and sizes in bytes.
    /// </summary>
    [Fact]
    public async Task GetDroplet_MapsTheDroplet()
    {
        var droplet = Cloud.AddDroplet("web-0142", "off", 42, "s-2vcpu-4gb");
        droplet.Locked = true;
        droplet.Tags.Add("owner-team");

        var result = await Client().GetDropletAsync(droplet.Id, CancellationToken.None);

        var mapped = result.Value;
        Assert.Equal(DigitalOceanDropletStatus.Off, mapped.Status);
        Assert.Equal("s-2vcpu-4gb", mapped.SizeSlug);
        Assert.Equal(["hostpanel-service-42", "owner-team"], mapped.Tags.ToArray());
        Assert.Equal(2L * 1_099_511_627_776, mapped.TransferBytes);
        Assert.True(mapped.Locked);
        Assert.Equal(80L * 1_073_741_824, mapped.DiskBytes);
        Assert.Equal(4096L * 1_048_576, mapped.MemoryBytes);
        Assert.Equal("192.0.2." + (droplet.Id % 200), mapped.Ipv4Address);
        Assert.Equal($"2001:db8::{droplet.Id:x}", mapped.Ipv6Address);
    }

    /// <summary>
    /// Only a public address that parses is handed on: a private address, an address of the other family and a
    /// malformed one are not.
    /// </summary>
    [Fact]
    public async Task GetDroplet_PrivateOrMalformedAddresses_AreNotHandedOn()
    {
        Cloud.Override = _ => DropletWithNetworks(
            [Address("10.0.0.5", "private")],
            [Address("192.0.2.1", "public")]);

        var result = await Client().GetDropletAsync(5, CancellationToken.None);

        Assert.Null(result.Value.Ipv4Address);
        Assert.Null(result.Value.Ipv6Address);
        Assert.Empty(result.Value.Tags);
        Assert.False(result.Value.Locked);
    }

    /// <summary>
    /// A droplet answered without its size is thrown instead of being guessed.
    /// </summary>
    [Fact]
    public async Task GetDroplet_WithoutSize_Throws()
    {
        var droplet = new Dictionary<string, object?> { ["id"] = 5, ["name"] = "x", ["status"] = "active" };
        Cloud.Override = _ => FakeDigitalOcean.Json(
            HttpStatusCode.OK,
            new Dictionary<string, object?> { ["droplet"] = droplet });

        await GetDropletThrows();
    }

    /// <summary>
    /// The platform's own refusals come back as failures, not exceptions, and the log names the status.
    /// </summary>
    [Fact]
    public async Task GetDroplet_MissingDropletIsNotFoundAndWrongTokenIsAccessDenied()
    {
        var missing = await Client().GetDropletAsync(31337, CancellationToken.None);
        var denied = await Client("wrong-token").GetDropletAsync(31337, CancellationToken.None);

        Assert.Equal(DigitalOceanFailure.NotFound, missing.Failure);
        Assert.Equal(DigitalOceanFailure.AccessDenied, denied.Failure);
        Assert.Equal(
            ["DigitalOcean get droplet was refused (HTTP 404).", "DigitalOcean get droplet was refused (HTTP 401)."],
            Log.Warnings.ToArray());
    }

    /// <summary>
    /// An error answer's message is never kept: neither the exception nor the log holds it.
    /// </summary>
    [Fact]
    public async Task ErrorMessage_IsNeverKept()
    {
        Cloud.Override = _ => FakeDigitalOcean.Error(HttpStatusCode.Forbidden, "forbidden", "ECHOED-MESSAGE-TEXT");

        var result = await Client().GetDropletAsync(1, CancellationToken.None);

        Assert.Equal(DigitalOceanFailure.AccessDenied, result.Failure);
        Assert.All(Log.Lines, line => Assert.DoesNotContain("ECHOED-MESSAGE-TEXT", line, StringComparison.Ordinal));
    }

    /// <summary>
    /// An answer that declares more bytes than the limit is thrown without being read.
    /// </summary>
    [Fact]
    public async Task Answer_DeclaredLargerThanTheLimit_Throws()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(new string('a', 4096)),
        };

        var thrown = await GetDropletThrows(OneKilobyte);

        Assert.Equal(
            "DigitalOcean get droplet failed with HTTP 200: the answer is larger than the plugin reads.",
            thrown.Message);
        Assert.Equal(DigitalOceanApiFailureKind.TooLarge, thrown.Kind);
    }

    /// <summary>
    /// An answer that does not say how long it is, and proves larger than the limit, is cut off while it is read.
    /// </summary>
    [Fact]
    public async Task Answer_OfUnknownLengthLargerThanTheLimit_Throws()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(Compressed(new string('a', 4096))),
        };

        var thrown = await GetDropletThrows(OneKilobyte);

        Assert.Contains("larger than the plugin reads", thrown.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// An error answer that is larger than the limit is thrown too.
    /// </summary>
    [Fact]
    public async Task ErrorAnswer_LargerThanTheLimit_Throws()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        {
            Content = new StringContent(new string('a', 4096)),
        };

        await GetDropletThrows(OneKilobyte);
    }


    /// <summary>
    /// An answer whose length is not announced and that never ends is cut off at the limit while it is read, so a
    /// hostile endpoint cannot make a worker buffer without end.
    /// </summary>
    [Fact]
    public async Task Answer_OfUnknownLengthThatNeverEnds_ThrowsAtTheLimit()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new GeneratedContent(GeneratedBody.Endless),
        };

        var thrown = await GetDropletThrows(OneKilobyte);

        Assert.Equal(DigitalOceanApiFailureKind.TooLarge, thrown.Kind);
        Assert.Equal(
            "DigitalOcean get droplet failed with HTTP 200: the answer is larger than the plugin reads.",
            thrown.Message);
    }

    /// <summary>
    /// A platform that never answers is given up on when the injected clock reaches the deadline, and the call throws
    /// instead of waiting for ever. The deadline is measured on the clock the plugin was given, so the test waits for
    /// nothing.
    /// </summary>
    [Fact]
    public async Task Call_PlatformNeverAnswers_ThrowsWhenTheClockReachesTheDeadline()
    {
        Cloud.Stalls = _ => true;
        var call = Client().GetDropletAsync(1, CancellationToken.None);

        Clock.Advance(DigitalOceanRequestLimits.Default.Timeout - TimeSpan.FromSeconds(1));
        Assert.False(call.IsCompleted);
        Clock.Advance(TimeSpan.FromSeconds(1));
        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(() => call);

        Assert.Equal("DigitalOcean get droplet: the platform did not answer in time.", thrown.Message);
        Assert.Equal(DigitalOceanApiFailureKind.TimedOut, thrown.Kind);
    }

    /// <summary>
    /// An answer whose body stops coming is given up on when the clock reaches the deadline, and thrown.
    /// </summary>
    [Fact]
    public async Task Call_BodyThatStalls_ThrowsWhenTheClockReachesTheDeadline()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new GeneratedContent(GeneratedBody.Stalls),
        };
        var call = Client().GetDropletAsync(1, CancellationToken.None);

        Clock.Advance(DigitalOceanRequestLimits.Default.Timeout);
        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(() => call);

        Assert.Equal(DigitalOceanApiFailureKind.TimedOut, thrown.Kind);
    }

    /// <summary>
    /// A caller that cancels is not told the platform was slow: the cancellation passes on.
    /// </summary>
    [Fact]
    public async Task Call_CancelledByTheCaller_PropagatesTheCancellation()
    {
        Cloud.Stalls = _ => true;
        using var cancelled = new CancellationTokenSource();
        var call = Client().GetDropletAsync(1, cancelled.Token);

        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }

    /// <summary>
    /// A transport fault, whatever type it has, is thrown as the plugin's own exception of the unreachable kind, with
    /// no inner exception and nothing of the fault's text, so the host and the port it names appear nowhere, and only
    /// the type of the fault is logged.
    /// </summary>
    /// <param name="fault">The kind of fault.</param>
    [Theory]
    [InlineData("request")]
    [InlineData("io")]
    [InlineData("httpio")]
    public async Task Call_TransportFault_IsUnreachableAndRevealsNothingOfTheFault(string fault)
    {
        Cloud.Override = _ => throw TransportFault(fault);

        var thrown = await GetDropletThrows();

        Assert.Equal(DigitalOceanApiFailureKind.Unreachable, thrown.Kind);
        Assert.Equal("DigitalOcean get droplet: the platform could not be reached.", thrown.Message);
        Assert.Null(thrown.InnerException);
        Assert.Null(thrown.HttpStatus);
        Assert.DoesNotContain(FaultMarker, thrown.ToString(), StringComparison.Ordinal);
        Assert.All(Log.Lines, line => Assert.DoesNotContain(FaultMarker, line, StringComparison.Ordinal));
        Assert.Contains(Log.Warnings, line => line.Contains("get droplet", StringComparison.Ordinal));
    }

    /// <summary>
    /// A connection that breaks while the body is read is the same unreachable fault.
    /// </summary>
    [Fact]
    public async Task Call_ConnectionBreaksWhileTheBodyIsRead_IsUnreachable()
    {
        Cloud.Override = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new GeneratedContent(GeneratedBody.Breaks),
        };

        var thrown = await GetDropletThrows();

        Assert.Equal(DigitalOceanApiFailureKind.Unreachable, thrown.Kind);
        Assert.Null(thrown.InnerException);
        Assert.DoesNotContain("api.digitalocean.com", thrown.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    /// A shutdown the platform answers with an action it will not show says nothing about how the shutdown ended: the
    /// outcome is unknown and is thrown, and the power is not cut.
    /// </summary>
    [Fact]
    public async Task PowerOff_ShutdownActionCannotBeRead_ThrowsWithoutCuttingThePower()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.Override = request => request.Path.StartsWith("/v2/actions/", StringComparison.Ordinal)
            ? FakeDigitalOcean.Error(HttpStatusCode.NotFound, "not_found")
            : null;

        var thrown = await PowerOffThrows(droplet);

        Assert.Equal(DigitalOceanApiFailureKind.InvalidAnswer, thrown.Kind);
        Assert.Equal(["shutdown"], Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A shutdown call that cannot reach the platform leaves the outcome unknown: it is thrown, and the power is not
    /// cut.
    /// </summary>
    [Fact]
    public async Task PowerOff_ShutdownCallCannotReachThePlatform_ThrowsWithoutCuttingThePower()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.Override = request =>
        {
            if (request.Body.Contains("shutdown", StringComparison.Ordinal))
            {
                throw TransportFault("request");
            }

            return null;
        };

        var thrown = await PowerOffThrows(droplet);

        Assert.Equal(DigitalOceanApiFailureKind.Unreachable, thrown.Kind);
        Assert.Equal(["shutdown"], Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// A shutdown call that does not answer within the deadline of a call leaves the outcome unknown: it is thrown, and
    /// the power is not cut. Only the shutdown action itself running past the shutdown limit cuts the power.
    /// </summary>
    [Fact]
    public async Task PowerOff_ShutdownCallTimesOut_ThrowsWithoutCuttingThePower()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.Stalls = request => request.Body.Contains("shutdown", StringComparison.Ordinal);
        var call = Client().PowerOffAsync(droplet.Id, CancellationToken.None);

        Clock.Advance(DigitalOceanRequestLimits.Default.Timeout);
        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(() => call);

        Assert.Equal(DigitalOceanApiFailureKind.TimedOut, thrown.Kind);
        Assert.DoesNotContain("power_off", Cloud.ActionTypesPosted(droplet.Id));
    }

    /// <summary>
    /// The plugin reads a 3xx answer as it is and never follows it, so it relies on a client that does not follow
    /// redirects; the SDK contract proves that the kind of client a host hands out returns the redirect untouched.
    /// </summary>
    /// <returns>A task that finishes when the check has run.</returns>
    [Fact]
    public async Task Transport_Client_DoesNotFollowARedirect()
    {
        await PluginHttpContract.AssertRedirectIsNotFollowedAsync(
            () => new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }));
    }
}
