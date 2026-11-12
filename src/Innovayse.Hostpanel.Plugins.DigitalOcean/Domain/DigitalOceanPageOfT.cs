namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// One page of a DigitalOcean list.
/// </summary>
/// <typeparam name="T">The kind of item on the page.</typeparam>
/// <param name="Items">The items on this page; empty for an empty list.</param>
/// <param name="NextPage">The number of the next page, or <see langword="null"/> on the last page.</param>
/// <param name="Total">
/// How many items the whole list holds when the platform says, otherwise <see langword="null"/>.
/// </param>
internal sealed record DigitalOceanPage<T>(IReadOnlyList<T> Items, int? NextPage, int? Total);
