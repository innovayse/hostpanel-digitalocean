namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// One series of a metrics answer, reduced to what the usage figures need.
/// </summary>
/// <param name="Label">The label that tells the series from its siblings (for processor time, the mode).</param>
/// <param name="First">The first value of the window.</param>
/// <param name="Last">The last value of the window.</param>
internal sealed record DigitalOceanMetricSeries(string? Label, double First, double Last);
