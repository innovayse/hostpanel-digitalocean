using System.Globalization;
using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Hostpanel.Sdk.Plugins.VirtualServers;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Application;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Application;

/// <summary>
/// What happens when the outcome is unknown: the operations throw so the host retries, a cancellation passes through,
/// an invalid token is a refusal, and no secret is in what is thrown, returned or logged.
/// </summary>
public sealed class DigitalOceanFailureTests
{
    /// <summary>
    /// A message that echoes caller text; a plugin that read it could be made to refuse or accept by choosing a name.
    /// </summary>
    private const string EchoedMessage = "droplet web-0142 already exists, image not found, droplet limit reached";

    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// Reduces the answer of an operation that returns no value to its outcome and reason.
    /// </summary>
    /// <param name="result">The answer.</param>
    /// <returns>The outcome and the reason.</returns>
    private static (PanelOperationOutcome Outcome, PanelRefusalReason? Reason) Answer(PanelActionResult result)
    {
        return (result.Outcome, result.Reason);
    }

    /// <summary>
    /// Reduces the answer of an operation that returns a value to its outcome and reason.
    /// </summary>
    /// <typeparam name="T">The kind of value.</typeparam>
    /// <param name="result">The answer.</param>
    /// <returns>The outcome and the reason.</returns>
    private static (PanelOperationOutcome Outcome, PanelRefusalReason? Reason) Answer<T>(
        ValueResult<T, PanelRefusalReason> result)
        where T : class
    {
        return (result.Outcome, result.Reason);
    }

    /// <summary>
    /// Builds every operation that reads or changes a droplet, each as a call the test can run. The console, the
    /// rebuild and the root password reset are left out: they are not supported and send nothing.
    /// </summary>
    /// <param name="droplet">The droplet.</param>
    /// <param name="ct">The token every call is given.</param>
    /// <returns>The operations by name.</returns>
    private (string Name, Func<Task<(PanelOperationOutcome Outcome, PanelRefusalReason? Reason)>> Call)[] Operations(
        FakeDroplet droplet,
        CancellationToken ct)
    {
        var context = ProviderHarness.On(droplet);
        var catalogue = new VirtualServerCatalogContext(context.Server);
        return
        [
            ("create", async () => Answer(await Harness.Provider.CreateServerAsync(
                ProviderHarness.Create(name: "web-0999"),
                ct))),
            ("start", async () => Answer(await Harness.Provider.StartServerAsync(context, ct))),
            ("stop", async () => Answer(await Harness.Provider.StopServerAsync(context, ct))),
            ("reboot", async () => Answer(await Harness.Provider.RebootServerAsync(context, ct))),
            ("suspend", async () => Answer(await Harness.Provider.SuspendServerAsync(
                new PanelSuspendContext(context.Server, context.Service, "overdue"),
                ct))),
            ("unsuspend", async () => Answer(await Harness.Provider.UnsuspendServerAsync(context, ct))),
            ("terminate", async () => Answer(await Harness.Provider.TerminateServerAsync(
                new PanelTerminateContext(context.Server, context.Service, "cancelled"),
                ct))),
            ("change plan", async () => Answer(await Harness.Provider.ChangePlanAsync(
                new PanelChangePackageContext(context.Server, context.Service, new PanelPackage("s-2vcpu-4gb")),
                ct))),
            ("usage", async () => Answer(await Harness.Provider.GetServerUsageAsync(context, ct))),
            ("plans", async () => Answer(await Harness.Provider.ListPlansAsync(catalogue, ct))),
            ("images", async () => Answer(await Harness.Provider.ListImagesAsync(catalogue, ct))),
            ("list servers", async () =>
            {
                var listing = new PanelListAccountsContext(context.Server, null);
                var page = await Harness.Provider.ListServersAsync(listing, ct);
                return (page.Outcome, page.Reason);
            }),
        ];
    }

    /// <summary>
    /// Transient and unknown answers leave the outcome unknown for every operation: each throws instead of answering,
    /// the exception says which kind of answer it was and carries the HTTP status, and what it throws names neither the
    /// droplet, nor the token, nor the platform's text. The kind is passed by name, because it is internal to the
    /// plugin and a public test method cannot take it as a parameter.
    /// </summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="id">The error id.</param>
    /// <param name="kindName">
    /// The name of the <see cref="DigitalOceanApiFailureKind"/> the exception must carry.
    /// </param>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, "too_many_requests", nameof(DigitalOceanApiFailureKind.RateLimited))]
    [InlineData(HttpStatusCode.InternalServerError, "server_error", nameof(DigitalOceanApiFailureKind.ServerError))]
    [InlineData(HttpStatusCode.BadGateway, "bad_gateway", nameof(DigitalOceanApiFailureKind.ServerError))]
    [InlineData(
        HttpStatusCode.ServiceUnavailable,
        "service_unavailable",
        nameof(DigitalOceanApiFailureKind.ServerError))]
    [InlineData(HttpStatusCode.Conflict, "conflict", nameof(DigitalOceanApiFailureKind.InvalidAnswer))]
    [InlineData(HttpStatusCode.BadRequest, "bad_request", nameof(DigitalOceanApiFailureKind.InvalidAnswer))]
    [InlineData(HttpStatusCode.NotFound, "route_not_found", nameof(DigitalOceanApiFailureKind.InvalidAnswer))]
    public async Task EveryOperation_TransientOrUnknownAnswer_Throws(
        HttpStatusCode status,
        string id,
        string kindName)
    {
        var kind = Enum.Parse<DigitalOceanApiFailureKind>(kindName);
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = _ => FakeDigitalOcean.Error(status, id, EchoedMessage);

        foreach (var (name, call) in Operations(droplet, CancellationToken.None))
        {
            var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(() => call());
            Assert.Equal(kind, thrown.Kind);
            Assert.Equal((int)status, thrown.HttpStatus);
            Assert.DoesNotContain("web-0142", thrown.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(FakeDigitalOcean.Token, thrown.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("limit", thrown.Message, StringComparison.Ordinal);
            var code = ((int)status).ToString(CultureInfo.InvariantCulture);
            Assert.Contains(code, thrown.Message, StringComparison.Ordinal);
            Assert.True(thrown.Message.Length > 0, name);
        }
    }

    /// <summary>
    /// An unprocessable answer to a change of an existing droplet throws, because the same answer also covers a droplet
    /// that is busy for a moment.
    /// </summary>
    [Fact]
    public async Task Change_AnsweredUnprocessable_Throws()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post
            ? FakeDigitalOcean.Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity", EchoedMessage)
            : null;
        var context = ProviderHarness.On(droplet);

        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.StopServerAsync(context, CancellationToken.None));
        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.RebootServerAsync(context, CancellationToken.None));
        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.SuspendServerAsync(
                new PanelSuspendContext(context.Server, context.Service, "overdue"),
                CancellationToken.None));
        Assert.Equal("active", droplet.Status);
    }

    /// <summary>
    /// A message that echoes what a caller sent is never read: whatever a refused create says, the reason is the same.
    /// </summary>
    /// <param name="message">The message of the refusal.</param>
    [Theory]
    [InlineData(EchoedMessage)]
    [InlineData("you have reached your droplet limit")]
    [InlineData("image ubuntu-24-04-x64 is not available")]
    [InlineData("")]
    public async Task Create_RefusalText_IsNeverRead(string message)
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post && request.Path == "/v2/droplets"
            ? FakeDigitalOcean.Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity", message)
            : null;

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
    }

    /// <summary>
    /// A token the platform rejects, or that may not do the call, is a refusal with AccessDenied for every operation,
    /// and nothing is changed.
    /// </summary>
    [Fact]
    public async Task EveryOperation_RejectedToken_IsRefusedWithAccessDenied()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        Harness.Cloud.AcceptedToken = "another-token";

        foreach (var (name, call) in Operations(droplet, CancellationToken.None))
        {
            var (outcome, reason) = await call();
            Assert.True(outcome == PanelOperationOutcome.Refused && reason == PanelRefusalReason.AccessDenied, name);
        }

        Assert.Single(Harness.Cloud.Droplets);
        Assert.Equal("active", droplet.Status);
        Assert.False(await Harness.State.IsSuspendedAsync(ProviderHarness.ServiceId, CancellationToken.None));
    }

    /// <summary>
    /// A cancelled call passes the cancellation on for every operation, instead of turning it into an answer.
    /// </summary>
    [Fact]
    public async Task EveryOperation_Cancelled_PropagatesTheCancellation()
    {
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        foreach (var (_, call) in Operations(droplet, cancelled.Token))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call());
        }
    }

    /// <summary>
    /// A platform that cannot be reached throws for every operation that sends a request, so the host retries. What is
    /// thrown is the plugin's own exception of the unreachable kind, with no inner exception, and nothing of the fault:
    /// the host and the port it names are in no message, no printed form and no log line.
    /// </summary>
    [Fact]
    public async Task EveryOperation_UnreachablePlatform_ThrowsAnUnreachableFailureThatRevealsNothingOfTheFault()
    {
        var provider = new DigitalOceanProvisioningProvider(
            ProviderHarness.Settings(ProviderHarness.Region),
            Harness.Log,
            new FakePanelTransport(new UnreachablePlatform()),
            Harness.Store,
            Harness.Clock);
        var context = new PanelAccountContext(ProviderHarness.Server(), ProviderHarness.Service("3042"));

        var thrown = new[]
        {
            await Assert.ThrowsAsync<DigitalOceanApiException>(
                () => provider.StartServerAsync(context, CancellationToken.None)),
            await Assert.ThrowsAsync<DigitalOceanApiException>(
                () => provider.TerminateServerAsync(
                    new PanelTerminateContext(context.Server, context.Service, "cancelled"),
                    CancellationToken.None)),
            await Assert.ThrowsAsync<DigitalOceanApiException>(
                () => provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None)),
        };

        Assert.All(thrown, exception => Assert.Equal(DigitalOceanApiFailureKind.Unreachable, exception.Kind));
        Assert.All(thrown, exception => Assert.Null(exception.InnerException));
        Assert.All(thrown, exception => Assert.DoesNotContain("api.digitalocean.com", exception.ToString()));
        Assert.All(Harness.Log.Lines, line => Assert.DoesNotContain("connection refused", line));
    }

    /// <summary>
    /// A server record that cannot be called, because it has no SSL, no token, or names a host or a port other than
    /// DigitalOcean's, is refused with AccessDenied and nothing is sent.
    /// </summary>
    /// <param name="useSsl">The SSL setting of the record.</param>
    /// <param name="token">The token of the record, or <see langword="null"/> for none.</param>
    /// <param name="host">The host name of the record.</param>
    /// <param name="port">The port of the record, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(false, FakeDigitalOcean.Token, ProviderHarness.Host, null)]
    [InlineData(true, null, ProviderHarness.Host, null)]
    [InlineData(true, "two words", ProviderHarness.Host, null)]
    [InlineData(true, FakeDigitalOcean.Token, "api.digitalocean.example.test", null)]
    [InlineData(true, FakeDigitalOcean.Token, ProviderHarness.Host, 8443)]
    public async Task EveryOperation_UnusableServerRecord_IsRefusedWithoutARequest(
        bool useSsl,
        string? token,
        string host,
        int? port)
    {
        var server = ProviderHarness.Server(token, useSsl, host, port);
        var context = new PanelAccountContext(server, ProviderHarness.Service("3042"));

        var start = await Harness.Provider.StartServerAsync(context, CancellationToken.None);
        var list = await Harness.Provider.ListServersAsync(
            new PanelListAccountsContext(server, null),
            CancellationToken.None);
        var test = await Harness.Provider.TestServerConnectionAsync(
            new PanelTestConnectionContext(server),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.AccessDenied, start.Reason);
        Assert.Equal(PanelRefusalReason.AccessDenied, list.Reason);
        Assert.Equal(PanelConnectionOutcome.NotConfigured, test.Outcome);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// After operations that succeed, are refused and fail, the log holds none of the secrets and none of the names.
    /// </summary>
    [Fact]
    public async Task Operations_NeverLogASecret()
    {
        var secrets = new[] { FakeDigitalOcean.Token, ProviderHarness.SamplePassword };
        var droplet = Harness.Cloud.AddDroplet("web-0142");
        var context = ProviderHarness.On(droplet);
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(name: "web-0999"), CancellationToken.None);
        await Harness.Provider.RebootServerAsync(context, CancellationToken.None);
        await Harness.Provider.StopServerAsync(
            new PanelAccountContext(ProviderHarness.Server("wrong-token"), context.Service),
            CancellationToken.None);
        Harness.Cloud.Override = _ =>
            FakeDigitalOcean.Error(HttpStatusCode.InternalServerError, "server_error", EchoedMessage);
        await Assert.ThrowsAnyAsync<Exception>(
            () => Harness.Provider.StartServerAsync(context, CancellationToken.None));

        Assert.NotEmpty(Harness.Log.Lines);
        foreach (var line in Harness.Log.Lines)
        {
            foreach (var secret in secrets)
            {
                Assert.DoesNotContain(secret, line, StringComparison.Ordinal);
            }

            Assert.DoesNotContain("web-0142", line, StringComparison.Ordinal);
            Assert.DoesNotContain("web-0999", line, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A refusal is logged as a warning that names the call and the HTTP status, and nothing the platform said.
    /// </summary>
    [Fact]
    public async Task Refusals_AreLoggedAsWarningsWithTheCallAndTheStatusOnly()
    {
        Harness.Cloud.Override = request => request.Path.StartsWith("/v2/droplets/", StringComparison.Ordinal)
            ? FakeDigitalOcean.Error(HttpStatusCode.NotFound, "not_found", EchoedMessage)
            : null;

        await Harness.Provider.GetServerUsageAsync(ProviderHarness.OnUnknown(), CancellationToken.None);
        Harness.Cloud.Override = null;
        Harness.Cloud.AcceptedToken = "another-token";
        await Harness.Provider.ListPlansAsync(
            new VirtualServerCatalogContext(ProviderHarness.Server()),
            CancellationToken.None);

        Assert.Equal(
            ["DigitalOcean get droplet was refused (HTTP 404).", "DigitalOcean list sizes was refused (HTTP 401)."],
            Harness.Log.Warnings.ToArray());
    }

    /// <summary>
    /// The results the host receives, and the contexts it sends, print without the root password or the token.
    /// </summary>
    [Fact]
    public async Task Results_PrintWithoutSecrets()
    {
        var created = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(name: "web-0999"),
            CancellationToken.None);

        VirtualServerContract.AssertHidesSecrets(created, ProviderHarness.SamplePassword, FakeDigitalOcean.Token);
        VirtualServerContract.AssertHidesSecrets(
            ProviderHarness.Create(),
            ProviderHarness.SamplePassword,
            FakeDigitalOcean.Token);
        VirtualServerContract.AssertHidesSecrets(ProviderHarness.Server(), FakeDigitalOcean.Token);
    }
}
