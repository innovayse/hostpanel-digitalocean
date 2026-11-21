namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Tests.Support;

/// <summary>
/// One droplet the fake DigitalOcean holds.
/// </summary>
internal sealed class FakeDroplet
{
    /// <summary>
    /// Gets or sets the numeric id.
    /// </summary>
    public long Id { get; set; }

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the status word, such as <c>active</c> or <c>off</c>.
    /// </summary>
    public string Status { get; set; } = "active";

    /// <summary>
    /// Gets or sets the slug of the size.
    /// </summary>
    public string SizeSlug { get; set; } = "s-1vcpu-2gb";

    /// <summary>
    /// Gets or sets the size of the disk in gigabytes.
    /// </summary>
    public int DiskGigabytes { get; set; } = 50;

    /// <summary>
    /// Gets or sets the memory in megabytes.
    /// </summary>
    public int MemoryMegabytes { get; set; } = 2048;

    /// <summary>
    /// Gets or sets the tags.
    /// </summary>
    public List<string> Tags { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether another action holds the droplet, so every change answers 422.
    /// </summary>
    public bool Locked { get; set; }

    /// <summary>
    /// Gets or sets how many more reads of the droplet it takes to turn from being created to active; zero leaves the
    /// status as it is.
    /// </summary>
    public int ReadsUntilActive { get; set; }

    /// <summary>
    /// Gets or sets the user data the droplet was created with, or <see langword="null"/>.
    /// </summary>
    public string? UserData { get; set; }

    /// <summary>
    /// Gets or sets the slug of the image the droplet runs, or <see langword="null"/>.
    /// </summary>
    public string? Image { get; set; }

    /// <summary>
    /// Gets or sets the slug of the region the droplet was created in, or <see langword="null"/>.
    /// </summary>
    public string? Region { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the droplet was created with an IPv6 address.
    /// </summary>
    public bool Ipv6 { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the droplet was created with the monitoring agent.
    /// </summary>
    public bool Monitoring { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the droplet was created with automatic backups.
    /// </summary>
    public bool Backups { get; set; }

    /// <summary>
    /// Gets or sets the id of the private network the droplet was created in, or <see langword="null"/>.
    /// </summary>
    public string? VpcUuid { get; set; }

    /// <summary>
    /// Gets or sets the public traffic the size includes, in terabytes.
    /// </summary>
    public double TransferTerabytes { get; set; } = 2.0;

    /// <summary>
    /// Gets or sets the images in the list of the snapshots of the droplet.
    /// </summary>
    public List<FakeSnapshot> Snapshots { get; set; } = [];

    /// <summary>
    /// Gets or sets the id of the snapshot the last rebuild replaced the disk by, or <see langword="null"/> for none.
    /// </summary>
    public long? RebuiltFrom { get; set; }
}
