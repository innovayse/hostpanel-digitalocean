using System.Text;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Enums;
using Innovayse.Hostpanel.Plugins.DigitalOcean.Domain.Exceptions;

namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;

/// <summary>
/// Reads the body of an answer without ever holding more than a limit: an answer that declares more, or turns out to
/// hold more, is thrown, so a faulty or hostile endpoint cannot make a worker buffer without end.
/// </summary>
internal static class DigitalOceanBodyReader
{
    /// <summary>
    /// The bytes read from the network at a time.
    /// </summary>
    private const int ChunkBytes = 8192;

    /// <summary>
    /// Reads the body as UTF-8 text.
    /// </summary>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <param name="operation">The label of the call, for the exception.</param>
    /// <param name="status">The HTTP status, for the exception.</param>
    /// <param name="maxBytes">The most bytes the body may have.</param>
    /// <param name="ct">Cancellation token; the deadline of the call is part of it.</param>
    /// <returns>The text of the body.</returns>
    /// <exception cref="DigitalOceanApiException">The body is larger than <paramref name="maxBytes"/>.</exception>
    public static async Task<string> ReadAsync(
        HttpResponseMessage response,
        string operation,
        int status,
        int maxBytes,
        CancellationToken ct)
    {
        if (response.Content.Headers.ContentLength > maxBytes)
        {
            throw TooLarge(operation, status);
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[ChunkBytes];
        while (true)
        {
            var read = await stream.ReadAsync(chunk, ct);
            if (read == 0)
            {
                return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
            }

            if (buffer.Length + read > maxBytes)
            {
                throw TooLarge(operation, status);
            }

            buffer.Write(chunk, 0, read);
        }
    }

    /// <summary>
    /// Builds the exception for a body that is too large.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="status">The HTTP status.</param>
    /// <returns>The exception.</returns>
    private static DigitalOceanApiException TooLarge(string operation, int status)
    {
        return new DigitalOceanApiException(
            DigitalOceanApiFailureKind.TooLarge,
            operation,
            status,
            "the answer is larger than the plugin reads");
    }
}
