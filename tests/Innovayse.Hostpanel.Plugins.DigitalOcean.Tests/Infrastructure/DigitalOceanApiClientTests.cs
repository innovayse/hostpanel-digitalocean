using System.Globalization;
using System.IO.Compression;
using System.Net;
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
    /// Gets the fake platform.
    /// </summary>
    private FakeDigitalOcean Cloud { get; } = new();

    /// <summary>
    /// Gets the logger the client writes to.
    /// </summary>
    private RecordingLogger<DigitalOceanApiClientTests> Log { get; } = new();

    /// <summary>
    /// Gets the clock, which counts the pauses.
    /// </summary>
    private ManualTimeProvider Clock { get; } = new(ProviderHarness.Now);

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
    /// Builds the client on the fake platform, or on another handler.
    /// </summary>
    /// <param name="token">The token to sign with.</param>
    /// <param name="limits">The limits of a call, or <see langword="null"/> for the plugin's own.</param>
    /// <param name="handler">The handler to talk to, or <see langword="null"/> for the fake platform.</param>
    /// <returns>The client.</returns>
    private DigitalOceanApiClient Client(
        string token = FakeDigitalOcean.Token,
        DigitalOceanRequestLimits? limits = null,
        HttpMessageHandler? handler = null)
    {
        var endpoint = DigitalOceanEndpoint.TryCreate(ProviderHarness.Server(token));
        return new DigitalOceanApiClient(
            new HttpClient(handler ?? Cloud, disposeHandler: false),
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
    /// A tag the account does not know is created first, and the droplet is tagged with a JSON body, never an address.
    /// </summary>
    [Fact]
    public async Task AddTag_UnknownTag_IsCreatedThenPutOnTheDroplet()
    {
        var droplet = Cloud.AddDroplet("web-0142");

        var result = await Client().AddTagAsync(droplet.Id, "hostpanel-suspended", CancellationToken.None);

        Assert.Null(result.Failure);
        Assert.Equal(
            ["GET /v2/tags/hostpanel-suspended", "POST /v2/tags", "POST /v2/tags/hostpanel-suspended/resources"],
            Cloud.Requests.Select(request => $"{request.Method} {request.Path}").ToArray());
        Assert.Equal("""{"name":"hostpanel-suspended"}""", Cloud.Requests[1].Body);
        Assert.Equal(
            $$"""{"resources":[{"resource_id":"{{droplet.Id}}","resource_type":"droplet"}]}""",
            Cloud.Requests[2].Body);
    }

    /// <summary>
    /// A tag is taken off with a DELETE that carries the same body.
    /// </summary>
    [Fact]
    public async Task RemoveTag_IsADeleteWithTheResourcesBody()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        droplet.Tags.Add("hostpanel-suspended");
        Cloud.KnownTags.Add("hostpanel-suspended");

        var result = await Client().RemoveTagAsync(droplet.Id, "hostpanel-suspended", CancellationToken.None);

        Assert.Null(result.Failure);
        var request = Cloud.Requests.Single();
        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Equal(
            $$"""{"resources":[{"resource_id":"{{droplet.Id}}","resource_type":"droplet"}]}""",
            request.Body);
        Assert.DoesNotContain("hostpanel-suspended", droplet.Tags);
    }

    /// <summary>
    /// A list that spans several pages is read to its end, one page at a time, for as long as the platform links a
    /// next page.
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

        await Assert.ThrowsAsync<DigitalOceanApiException>(() => Client().ListImagesAsync(CancellationToken.None));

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

        Assert.DoesNotContain("maintenance", thrown.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeDigitalOcean.Token, thrown.Message, StringComparison.Ordinal);
        Assert.All(Log.Lines, line => Assert.DoesNotContain(FakeDigitalOcean.Token, line, StringComparison.Ordinal));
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
    }

    /// <summary>
    /// An action that is still running after the last read is thrown, after exactly the allowed number of pauses.
    /// </summary>
    [Fact]
    public async Task PowerOff_ActionNeverEnds_ThrowsAfterTheBound()
    {
        var droplet = Cloud.AddDroplet("web-0142");
        Cloud.ActionPolls = int.MaxValue;

        var thrown = await PowerOffThrows(droplet);

        Assert.Equal("DigitalOcean get action: the action did not finish in time.", thrown.Message);
        Assert.Equal(DigitalOceanPolling.MaxAttempts, Clock.Pauses);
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
        var order = new DigitalOceanNewDroplet("web-0142", "fra1", "s-1vcpu-2gb", "ubuntu-24-04-x64", 42, "data");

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
        droplet.Tags.Add("hostpanel-suspended");

        var result = await Client().GetDropletAsync(droplet.Id, CancellationToken.None);

        var mapped = result.Value;
        Assert.Equal(DigitalOceanDropletStatus.Off, mapped.Status);
        Assert.Equal("s-2vcpu-4gb", mapped.SizeSlug);
        Assert.Equal(["hostpanel-service-42", "hostpanel-suspended"], mapped.Tags.ToArray());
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
    }

    /// <summary>
    /// An answer that does not say how long it is, and turns out to be larger than the limit, is cut off while it
    /// is read.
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
    /// A platform that never answers is given up on at the deadline, and the call throws instead of waiting for ever.
    /// </summary>
    [Fact]
    public async Task Call_PlatformNeverAnswers_ThrowsAtTheDeadline()
    {
        var limits = new DigitalOceanRequestLimits(1024, TimeSpan.FromMilliseconds(100));

        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Client(limits: limits, handler: new StallingPlatform()).GetDropletAsync(1, CancellationToken.None));

        Assert.Equal("DigitalOcean get droplet: the platform did not answer in time.", thrown.Message);
    }

    /// <summary>
    /// A caller that cancels is not told the platform was slow: the cancellation passes on.
    /// </summary>
    [Fact]
    public async Task Call_CancelledByTheCaller_PropagatesTheCancellation()
    {
        using var source = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Client(limits: OneKilobyte, handler: new StallingPlatform()).GetDropletAsync(1, source.Token));
    }
}
