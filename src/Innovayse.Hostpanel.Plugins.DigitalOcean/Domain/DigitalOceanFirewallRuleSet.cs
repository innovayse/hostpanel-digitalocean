namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The rules of a DigitalOcean cloud firewall, in the two directions.
/// </summary>
/// <param name="Inbound">The rules for traffic that arrives at the droplet.</param>
/// <param name="Outbound">The rules for traffic that leaves the droplet.</param>
internal sealed record DigitalOceanFirewallRuleSet(
    IReadOnlyList<DigitalOceanFirewallRule> Inbound,
    IReadOnlyList<DigitalOceanFirewallRule> Outbound)
{
    /// <summary>
    /// Tells whether the set holds no rule at all.
    /// </summary>
    public bool IsEmpty => Inbound.Count == 0 && Outbound.Count == 0;

    /// <summary>
    /// Tells whether another set holds the same rules in the same order in each direction.
    /// </summary>
    /// <param name="other">The other set.</param>
    /// <returns><see langword="true"/> when the two sets allow the same traffic in the same words.</returns>
    public bool IsSameAs(DigitalOceanFirewallRuleSet other)
    {
        return Same(Inbound, other.Inbound) && Same(Outbound, other.Outbound);
    }

    /// <summary>
    /// Compares two lists of rules.
    /// </summary>
    /// <param name="left">The first list.</param>
    /// <param name="right">The second list.</param>
    /// <returns><see langword="true"/> when both hold the same rules in the same order.</returns>
    private static bool Same(
        IReadOnlyList<DigitalOceanFirewallRule> left,
        IReadOnlyList<DigitalOceanFirewallRule> right)
    {
        return left.Count == right.Count && left.Zip(right).All(pair => pair.First.IsSameAs(pair.Second));
    }
}
