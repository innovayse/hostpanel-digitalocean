using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// How DigitalOcean answered a call that returns a value: the value, or a clear, final refusal.
/// </summary>
/// <typeparam name="T">The kind of value a successful answer carries.</typeparam>
internal sealed class DigitalOceanResult<T>
    where T : class
{
    /// <summary>
    /// The value of a successful answer, or <see langword="null"/> for a refusal.
    /// </summary>
    private readonly T? _value;

    /// <summary>
    /// Initializes the result.
    /// </summary>
    /// <param name="value">The value, or <see langword="null"/> for a refusal.</param>
    /// <param name="failure">The failure, or <see langword="null"/> for a successful answer.</param>
    private DigitalOceanResult(T? value, DigitalOceanFailure? failure)
    {
        _value = value;
        Failure = failure;
    }

    /// <summary>
    /// Gets why the platform refused, or <see langword="null"/> when it answered with a value.
    /// </summary>
    public DigitalOceanFailure? Failure { get; }

    /// <summary>
    /// Gets the value of a successful answer.
    /// </summary>
    /// <exception cref="InvalidOperationException">The answer is a refusal and has no value.</exception>
    public T Value => _value ?? throw new InvalidOperationException("A refused answer has no value.");

    /// <summary>
    /// Builds the answer for a value the platform gave.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>A successful result.</returns>
    public static DigitalOceanResult<T> Accept(T value)
    {
        return new DigitalOceanResult<T>(value, null);
    }

    /// <summary>
    /// Builds the answer for a refusal.
    /// </summary>
    /// <param name="failure">Why the platform refused.</param>
    /// <returns>A refused result.</returns>
    public static DigitalOceanResult<T> Fail(DigitalOceanFailure failure)
    {
        return new DigitalOceanResult<T>(null, failure);
    }
}
