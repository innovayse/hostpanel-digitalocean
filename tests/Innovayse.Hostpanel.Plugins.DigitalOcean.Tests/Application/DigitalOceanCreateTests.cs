using System.Globalization;
using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Application;

/// <summary>
/// Creating a droplet: what is sent, what is answered, how a repeat is recognised and what is refused.
/// </summary>
public sealed class DigitalOceanCreateTests
{
    /// <summary>
    /// Gets the harness the test runs on.
    /// </summary>
    private ProviderHarness Harness { get; } = new();

    /// <summary>
    /// A create sends the name, the region, the size, the image and the service tag, waits for the action, reads the
    /// droplet again for its addresses and answers the reference.
    /// </summary>
    [Fact]
    public async Task Create_NewDroplet_IsCreatedAndAnswersTheReferenceAndAddresses()
    {
        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        var droplet = Assert.Single(Harness.Cloud.Droplets.Values);
        Assert.Equal(droplet.Id.ToString(CultureInfo.InvariantCulture), result.Value?.ProvisioningRef);
        Assert.StartsWith("192.0.2.", result.Value?.IpAddress, StringComparison.Ordinal);
        Assert.Equal($"2001:db8::{droplet.Id:x}", result.Value?.Ipv6Address);
        Assert.Null(result.Value?.GeneratedPassword);
        Assert.Equal("web-0142", droplet.Name);
        Assert.Equal("s-1vcpu-2gb", droplet.SizeSlug);
        Assert.Equal("ubuntu-24-04-x64", droplet.Image);
        Assert.Equal("fra1", droplet.Region);
        Assert.Contains("hostpanel-service-42", droplet.Tags);
        Assert.Equal(1, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A location the host chose replaces the region setting, and the size is looked up in that region.
    /// </summary>
    [Fact]
    public async Task Create_LocationChosenByTheHost_CreatesTheDropletInThatRegion()
    {
        var context = ProviderHarness.Create() with { LocationId = "nyc3", Plan = new PanelPackage("s-4vcpu-8gb") };

        var result = await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal("nyc3", Assert.Single(Harness.Cloud.Droplets.Values).Region);
    }

    /// <summary>
    /// A location that is not a slug is refused with <c>Other</c> before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_LocationThatIsNoSlug_IsRefusedBeforeAnyRequest()
    {
        var context = ProviderHarness.Create() with { LocationId = "../droplets" };

        var result = await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A size the chosen location does not offer is refused as unknown, and nothing is created.
    /// </summary>
    [Fact]
    public async Task Create_SizeNotOfferedInTheChosenLocation_IsPackageUnknown()
    {
        var context = ProviderHarness.Create() with { LocationId = "fra1", Plan = new PanelPackage("s-4vcpu-8gb") };

        var result = await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(Harness.Cloud.Droplets);
    }

    /// <summary>
    /// The create body asks for an IPv6 address and carries the service tag.
    /// </summary>
    [Fact]
    public async Task Create_Body_CarriesTheTagAndAsksForIpv6()
    {
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var order = Harness.Cloud.Requests.Single(
            request => request.Method == HttpMethod.Post && request.Path == "/v2/droplets");
        using var body = JsonDocument.Parse(order.Body);
        var tags = body.RootElement
            .GetProperty("tags")
            .EnumerateArray()
            .Select(tag => tag.GetString() ?? string.Empty)
            .ToArray();
        Assert.True(body.RootElement.GetProperty("ipv6").GetBoolean());
        Assert.Equal(["hostpanel-service-42"], tags);
    }

    /// <summary>
    /// The root password the host chose reaches the droplet through its first boot configuration, as one quoted value
    /// of the current <c>chpasswd</c> form, and appears nowhere in an address.
    /// </summary>
    [Fact]
    public async Task Create_Password_GoesToTheFirstBootConfigurationOnly()
    {
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var droplet = Assert.Single(Harness.Cloud.Droplets.Values);
        Assert.Contains(
            "      password: \"" + ProviderHarness.SamplePassword + "\"\n",
            droplet.UserData,
            StringComparison.Ordinal);
        Assert.DoesNotContain("list:", droplet.UserData, StringComparison.Ordinal);
        Assert.All(
            Harness.Cloud.Requests,
            request => Assert.DoesNotContain(
                ProviderHarness.SamplePassword,
                request.Path + request.RawQuery,
                StringComparison.Ordinal));
        Assert.All(
            Harness.Cloud.Requests.Where(request => !request.Path.EndsWith("/droplets", StringComparison.Ordinal)),
            request => Assert.DoesNotContain(ProviderHarness.SamplePassword, request.Body, StringComparison.Ordinal));
    }

    /// <summary>
    /// Without a key the password is how the client gets in, so SSH accepts it.
    /// </summary>
    [Fact]
    public async Task Create_WithoutSshKey_AllowsPasswordLogin()
    {
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var droplet = Assert.Single(Harness.Cloud.Droplets.Values);
        Assert.Contains("ssh_pwauth: true\n", droplet.UserData, StringComparison.Ordinal);
    }

    /// <summary>
    /// A droplet the same service tagged that holds the name is the earlier attempt: no second droplet is created.
    /// </summary>
    [Fact]
    public async Task Create_EarlierAttemptOfTheSameService_IsAlreadyApplied()
    {
        var earlier = Harness.Cloud.AddDroplet("web-0142", serviceId: 42);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal(earlier.Id.ToString(CultureInfo.InvariantCulture), result.Value?.ProvisioningRef);
        Assert.Null(result.Value?.GeneratedPassword);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "droplets"));
    }

    /// <summary>
    /// DigitalOcean keeps no name unique, so a droplet with the same name that another service tagged, or that carries
    /// no tag, is not the earlier attempt and does not stop the create.
    /// </summary>
    /// <param name="serviceId">The service tag of the other droplet, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData(43)]
    public async Task Create_SameNameWithoutTheServiceTag_CreatesAnotherDroplet(int? serviceId)
    {
        Harness.Cloud.AddDroplet("web-0142", serviceId: serviceId);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(2, Harness.Cloud.Droplets.Count);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, "droplets"));
    }

    /// <summary>
    /// A droplet the same service tagged under another name is another droplet of that service, not this create.
    /// </summary>
    [Fact]
    public async Task Create_SameServiceOtherName_CreatesAnotherDroplet()
    {
        Harness.Cloud.AddDroplet("other-name", serviceId: 42);

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(2, Harness.Cloud.Droplets.Count);
    }

    /// <summary>
    /// A name that is not a valid host name is refused before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_InvalidName_IsRefusedWithoutARequest()
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(name: "Web_0142"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.NameInvalid, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A plan the platform does not offer or no longer sells is refused with PackageUnknown and nothing is created.
    /// </summary>
    /// <param name="plan">The size slug.</param>
    [Theory]
    [InlineData("s-9vcpu-99gb")]
    [InlineData("s-legacy-1gb")]
    public async Task Create_UnknownPlan_IsRefusedWithPackageUnknown(string plan)
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(plan: plan),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "droplets"));
    }

    /// <summary>
    /// A plan that is not a slug is refused before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_PlanThatIsNotASlug_IsRefusedWithoutARequest()
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(plan: "S 1/2"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// An image the platform does not offer or has retired is refused with ImageUnknown and nothing is created.
    /// </summary>
    /// <param name="image">The image slug.</param>
    [Theory]
    [InlineData("nope-1")]
    [InlineData("ubuntu-18-04-x64")]
    public async Task Create_UnknownImage_IsRefusedWithImageUnknown(string image)
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(image: image),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.ImageUnknown, result.Reason);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "droplets"));
    }

    /// <summary>
    /// An image that is not a slug, which could change the path of the lookup, is refused before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_ImageThatIsNotASlug_IsRefusedWithoutARequest()
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(image: "ubuntu/../account"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.ImageUnknown, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A plugin whose region setting is missing, or is not a slug, refuses the create and sends nothing.
    /// </summary>
    /// <param name="region">The region setting, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("FRA 1")]
    [InlineData("")]
    public async Task Create_MissingOrBadRegionSetting_IsRefusedWithoutARequest(string? region)
    {
        var harness = new ProviderHarness(region);

        var result = await harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Cloud.Requests);
    }

    /// <summary>
    /// A root password that cannot be written into the first boot configuration is refused before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_PasswordWithALineBreak_IsRefusedWithoutARequest()
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(password: "two\nlines"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PasswordRejected, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// An SSH key is authorized for the root user through the first boot configuration, written as one quoted line.
    /// </summary>
    [Fact]
    public async Task Create_WithSshKey_AuthorizesItInTheFirstBootConfiguration()
    {
        await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(sshKey: "ssh-ed25519 AAAAC3Example user@example.test"),
            CancellationToken.None);

        var droplet = Assert.Single(Harness.Cloud.Droplets.Values);
        Assert.Contains("\"ssh-ed25519 AAAAC3Example user@example.test\"", droplet.UserData, StringComparison.Ordinal);
    }

    /// <summary>
    /// With a key, SSH accepts the key alone: password login is not switched on.
    /// </summary>
    [Fact]
    public async Task Create_WithSshKey_DoesNotAllowPasswordLogin()
    {
        await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(sshKey: "ssh-ed25519 AAAAC3Example user@example.test"),
            CancellationToken.None);

        var droplet = Assert.Single(Harness.Cloud.Droplets.Values);
        Assert.Contains("ssh_pwauth: false\n", droplet.UserData, StringComparison.Ordinal);
        Assert.DoesNotContain("ssh_pwauth: true", droplet.UserData, StringComparison.Ordinal);
    }

    /// <summary>
    /// The list of droplets is checked again on the client: a droplet that holds the name but carries the tag of
    /// another service is not the earlier attempt, even when the platform ignored the tag filter.
    /// </summary>
    [Fact]
    public async Task Create_ListIgnoresTheTagFilter_OnlyDropletsOfTheServiceCount()
    {
        var stranger = new Dictionary<string, object?>
        {
            ["id"] = 1,
            ["name"] = "web-0142",
            ["status"] = "active",
            ["size_slug"] = "s-1vcpu-2gb",
            ["tags"] = new[] { "hostpanel-service-7" },
        };
        Harness.Cloud.Override = request =>
            request.Method == HttpMethod.Get && request.Path == "/v2/droplets"
                ? FakeDigitalOcean.Json(
                    HttpStatusCode.OK,
                    new Dictionary<string, object?> { ["droplets"] = new[] { stranger } })
                : null;

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Succeeded, result.Outcome);
        Assert.Equal(1, Harness.Cloud.Count(HttpMethod.Post, "droplets"));
    }

    /// <summary>
    /// An earlier attempt whose droplet is still being created is not answered until the platform has finished, so the
    /// answer holds the addresses.
    /// </summary>
    [Fact]
    public async Task Create_EarlierAttemptStillBeingCreated_WaitsUntilItIsSettled()
    {
        var earlier = Harness.Cloud.AddDroplet("web-0142", "new", serviceId: 42);
        earlier.ReadsUntilActive = 2;

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, result.Outcome);
        Assert.Equal("active", earlier.Status);
        Assert.StartsWith("192.0.2.", result.Value?.IpAddress, StringComparison.Ordinal);
        Assert.Equal(1, Harness.Clock.Pauses);
        Assert.Equal(0, Harness.Cloud.Count(HttpMethod.Post, "droplets"));
    }

    /// <summary>
    /// An earlier attempt that never finishes being created throws at the overall deadline, so the host retries.
    /// </summary>
    [Fact]
    public async Task Create_EarlierAttemptNeverSettles_ThrowsAtTheDeadline()
    {
        var earlier = Harness.Cloud.AddDroplet("web-0142", "new", serviceId: 42);
        earlier.ReadsUntilActive = int.MaxValue;

        var thrown = await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(DigitalOceanApiFailureKind.ActionTimedOut, thrown.Kind);
        Assert.Equal(DigitalOceanPolling.DeadlineSeconds / DigitalOceanPolling.IntervalSeconds, Harness.Clock.Pauses);
    }

    /// <summary>
    /// A key that is not one line of an OpenSSH key is refused before any request is sent.
    /// </summary>
    [Fact]
    public async Task Create_MalformedSshKey_IsRefusedWithoutARequest()
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(sshKey: "ssh-ed25519 AAAA\nruncmd: [x]"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }

    /// <summary>
    /// A create the platform refuses as unprocessable is a final refusal, because the plugin checked every input first.
    /// </summary>
    [Fact]
    public async Task Create_RefusedAsUnprocessable_IsRefusedWithOther()
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post && request.Path == "/v2/droplets"
            ? FakeDigitalOcean.Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity", "limit web-0142")
            : null;

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
    }

    /// <summary>
    /// A create refused for quota or capacity (the account at its droplet limit, or a size the region has no capacity
    /// for) is a final refusal that creates nothing and never repeats the platform's sentence. The API reference
    /// (https://docs.digitalocean.com/reference/api/reference/droplets/, "Create a New Droplet") documents no error id
    /// for either case: the platform answers a 422 <c>unprocessable_entity</c> whose message alone tells them apart, and
    /// the plugin never reads the message, so it is <c>Other</c> and not <c>LimitReached</c>.
    /// </summary>
    /// <param name="message">A message in the style of the platform's limit and capacity refusals.</param>
    [Theory]
    [InlineData("creating this/these droplet(s) will exceed your droplet limit")]
    [InlineData("Size is not available in this region.")]
    public async Task Create_QuotaOrCapacityRefusal_IsRefusedWithOtherAndNothingIsCreated(string message)
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post && request.Path == "/v2/droplets"
            ? FakeDigitalOcean.Error(HttpStatusCode.UnprocessableEntity, "unprocessable_entity", message)
            : null;

        var result = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.Refused, result.Outcome);
        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Droplets);
        Assert.DoesNotContain(Harness.Log.Lines, line => line.Contains(message, StringComparison.Ordinal));
    }

    /// <summary>
    /// A 422 that does not carry the platform's own error id is not read as a refusal.
    /// </summary>
    [Fact]
    public async Task Create_UnprocessableWithAnotherId_Throws()
    {
        Harness.Cloud.Override = request => request.Method == HttpMethod.Post && request.Path == "/v2/droplets"
            ? FakeDigitalOcean.Error(HttpStatusCode.UnprocessableEntity, "invalid_input")
            : null;

        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));
    }

    /// <summary>
    /// A create whose action ends in an error throws, so the host retries; the retry finds the droplet by its tag.
    /// </summary>
    [Fact]
    public async Task Create_ActionFails_ThrowsAndTheRetryFindsTheDroplet()
    {
        Harness.Cloud.ActionsFail = true;
        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));
        Harness.Cloud.ActionsFail = false;

        var retry = await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelOperationOutcome.AlreadyApplied, retry.Outcome);
        Assert.Single(Harness.Cloud.Droplets);
    }

    /// <summary>
    /// An action that is still running after the last read throws instead of waiting for ever.
    /// </summary>
    [Fact]
    public async Task Create_ActionNeverFinishes_ThrowsAfterTheBoundedWait()
    {
        Harness.Cloud.ActionPolls = int.MaxValue;

        await Assert.ThrowsAsync<DigitalOceanApiException>(
            () => Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None));

        Assert.Equal(DigitalOceanPolling.DeadlineSeconds / DigitalOceanPolling.IntervalSeconds, Harness.Clock.Pauses);
    }

    /// <summary>
    /// With nothing saved but the region, a create asks for IPv6 and the monitoring agent, no backups and the default
    /// private network, which is left out of the body.
    /// </summary>
    [Fact]
    public async Task Create_DefaultOptions_AskForIpv6AndMonitoringOnly()
    {
        await Harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var order = Harness.Cloud.Requests.Single(
            request => request.Method == HttpMethod.Post && request.Path == "/v2/droplets");
        using var body = JsonDocument.Parse(order.Body);
        Assert.True(body.RootElement.GetProperty("ipv6").GetBoolean());
        Assert.True(body.RootElement.GetProperty("monitoring").GetBoolean());
        Assert.False(body.RootElement.GetProperty("backups").GetBoolean());
        Assert.False(body.RootElement.TryGetProperty("vpc_uuid", out _));
    }

    /// <summary>
    /// The operator's options reach the platform: IPv6 off, no monitoring agent, backups on and a private network.
    /// </summary>
    [Fact]
    public async Task Create_SavedOptions_AreSent()
    {
        var harness = new ProviderHarness(
            ProviderHarness.Region,
            new Dictionary<string, string?>
            {
                [DigitalOceanConfigKeys.Ipv6] = "false",
                [DigitalOceanConfigKeys.Monitoring] = "false",
                [DigitalOceanConfigKeys.Backups] = "true",
                [DigitalOceanConfigKeys.VpcUuid] = "0a1b2c3d-0000-4000-8000-00000000abcd",
            });

        await harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        var droplet = Assert.Single(harness.Cloud.Droplets.Values);
        Assert.False(droplet.Ipv6);
        Assert.False(droplet.Monitoring);
        Assert.True(droplet.Backups);
        Assert.Equal("0a1b2c3d-0000-4000-8000-00000000abcd", droplet.VpcUuid);
    }

    /// <summary>
    /// A setting that cannot be understood refuses the create and sends nothing, so a half understood configuration
    /// never creates a droplet that bills.
    /// </summary>
    /// <param name="key">The key of the setting.</param>
    /// <param name="value">The value that cannot be read.</param>
    [Theory]
    [InlineData("ipv6", "maybe")]
    [InlineData("monitoring", "1")]
    [InlineData("backups", "yes")]
    [InlineData("vpcUuid", "not-a-uuid")]
    [InlineData("resizeDisk", "no")]
    public async Task Create_UnusableSetting_IsRefusedWithoutARequest(string key, string value)
    {
        var harness = new ProviderHarness(
            ProviderHarness.Region,
            new Dictionary<string, string?> { [key] = value });

        var result = await harness.Provider.CreateServerAsync(ProviderHarness.Create(), CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(harness.Cloud.Requests);
    }

    /// <summary>
    /// A size the region of the plugin does not offer is refused as an unknown plan, before the platform would answer
    /// the create with a 422.
    /// </summary>
    [Fact]
    public async Task Create_PlanNotOfferedInTheRegion_IsRefusedAsUnknown()
    {
        var result = await Harness.Provider.CreateServerAsync(
            ProviderHarness.Create(plan: "s-4vcpu-8gb"),
            CancellationToken.None);

        Assert.Equal(PanelRefusalReason.PackageUnknown, result.Reason);
        Assert.Empty(Harness.Cloud.Droplets);
    }

    /// <summary>
    /// A choice the product makes wins over the setting of the same name, and a setting the product says nothing
    /// about stays.
    /// </summary>
    [Fact]
    public async Task Create_ProductOptions_WinOverTheSettings()
    {
        var context = ProviderHarness.Create() with
        {
            ProductOptions = new Dictionary<string, string>
            {
                [DigitalOceanConfigKeys.Ipv6] = "false",
                [DigitalOceanConfigKeys.Backups] = "true",
                [DigitalOceanConfigKeys.VpcUuid] = "0a1b2c3d-0000-4000-8000-00000000abcd",
            },
        };

        await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        var order = Harness.Cloud.Requests.Single(
            request => request.Method == HttpMethod.Post && request.Path == "/v2/droplets");
        using var body = JsonDocument.Parse(order.Body);
        Assert.False(body.RootElement.GetProperty("ipv6").GetBoolean());
        Assert.True(body.RootElement.GetProperty("monitoring").GetBoolean());
        Assert.True(body.RootElement.GetProperty("backups").GetBoolean());
        Assert.Equal(
            "0a1b2c3d-0000-4000-8000-00000000abcd",
            body.RootElement.GetProperty("vpc_uuid").GetString());
    }

    /// <summary>
    /// A choice of the product that cannot be understood refuses the create and sends nothing.
    /// </summary>
    /// <param name="key">The name of the choice.</param>
    /// <param name="value">The value that cannot be read.</param>
    [Theory]
    [InlineData("ipv6", "maybe")]
    [InlineData("monitoring", "1")]
    [InlineData("backups", "yes")]
    [InlineData("vpcUuid", "not-a-uuid")]
    public async Task Create_UnusableProductOption_IsRefusedWithoutARequest(string key, string value)
    {
        var context = ProviderHarness.Create() with
        {
            ProductOptions = new Dictionary<string, string> { [key] = value },
        };

        var result = await Harness.Provider.CreateServerAsync(context, CancellationToken.None);

        Assert.Equal(PanelRefusalReason.Other, result.Reason);
        Assert.Empty(Harness.Cloud.Requests);
    }
}
