namespace Innovayse.Hostpanel.Plugins.DigitalOcean.Domain;

/// <summary>
/// The limits of the paged lists of DigitalOcean.
/// </summary>
public static class DigitalOceanPaging
{
    /// <summary>
    /// The number of the first page.
    /// </summary>
    public const int FirstPage = 1;

    /// <summary>
    /// The items asked for on one page; DigitalOcean allows 200 at most.
    /// </summary>
    public const int PageSize = 200;

    /// <summary>
    /// The most pages a list is followed for; a list that goes on longer is not trusted and is thrown.
    /// </summary>
    public const int MaxPages = 100;
}
