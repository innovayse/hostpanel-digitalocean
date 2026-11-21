namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Infrastructure;

/// <summary>
/// One call to the API, described before it is sent.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Operation">
/// The label of the call, one of <c>DigitalOceanOperations</c>, used in log lines and exception messages.
/// </param>
/// <param name="Path">The path below the version segment.</param>
/// <param name="Query">The query arguments in clear text.</param>
/// <param name="Body">The object sent as the JSON body, or <see langword="null"/> for none.</param>
/// <param name="InvalidInputIsFinal">
/// Whether HTTP 422 ends the call for good (see <c>DigitalOceanErrors.Classify</c>).
/// </param>
internal sealed record DigitalOceanCall(
    HttpMethod Method,
    string Operation,
    string Path,
    IReadOnlyList<KeyValuePair<string, string>> Query,
    object? Body,
    bool InvalidInputIsFinal)
{
    /// <summary>
    /// Describes a read.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="query">The query arguments.</param>
    /// <returns>The call.</returns>
    public static DigitalOceanCall Get(string operation, string path, IReadOnlyList<KeyValuePair<string, string>> query)
    {
        return new DigitalOceanCall(HttpMethod.Get, operation, path, query, null, false);
    }

    /// <summary>
    /// Describes a read of something that may legitimately not be there for this droplet, such as metrics of a droplet
    /// without the monitoring agent. An answer that says the input cannot be processed is final for it.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="query">The query arguments.</param>
    /// <returns>The call.</returns>
    public static DigitalOceanCall Probe(
        string operation,
        string path,
        IReadOnlyList<KeyValuePair<string, string>> query)
    {
        return new DigitalOceanCall(HttpMethod.Get, operation, path, query, null, true);
    }

    /// <summary>
    /// Describes a call that changes something that exists. An answer that says the input cannot be processed is not
    /// final for it: it also covers a droplet that is busy for a moment.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="body">The JSON body.</param>
    /// <returns>The call.</returns>
    public static DigitalOceanCall Post(string operation, string path, object body)
    {
        return new DigitalOceanCall(HttpMethod.Post, operation, path, [], body, false);
    }

    /// <summary>
    /// Describes a call that places an order the plugin pre-checked, such as a create. An answer that says the input
    /// cannot be processed is final for it.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="body">The JSON body.</param>
    /// <returns>The call.</returns>
    public static DigitalOceanCall Order(string operation, string path, object body)
    {
        return new DigitalOceanCall(HttpMethod.Post, operation, path, [], body, true);
    }

    /// <summary>
    /// Describes a call that replaces something the plugin pre-checked, such as the rules of a firewall. An answer that
    /// says the input cannot be processed is final for it.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="body">The JSON body.</param>
    /// <returns>The call.</returns>
    public static DigitalOceanCall Replace(string operation, string path, object body)
    {
        return new DigitalOceanCall(HttpMethod.Put, operation, path, [], body, true);
    }

    /// <summary>
    /// Describes a call that deletes something.
    /// </summary>
    /// <param name="operation">The label of the call.</param>
    /// <param name="path">The path below the version segment.</param>
    /// <param name="body">The JSON body, or <see langword="null"/> for none.</param>
    /// <returns>The call.</returns>
    public static DigitalOceanCall Delete(string operation, string path, object? body)
    {
        return new DigitalOceanCall(HttpMethod.Delete, operation, path, [], body, false);
    }
}
