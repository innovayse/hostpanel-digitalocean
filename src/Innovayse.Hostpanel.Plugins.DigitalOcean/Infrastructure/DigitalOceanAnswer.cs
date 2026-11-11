using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;

/// <summary>
/// What came back for one call, before its body is read as a particular shape: a success with the text of its body,
/// or a clear, final refusal.
/// </summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Text">The body of a success; empty for a refusal and for a call that expects no body.</param>
/// <param name="Failure">Why the platform refused, or <see langword="null"/> for a success.</param>
internal sealed record DigitalOceanAnswer(int Status, string Text, DigitalOceanFailure? Failure);
