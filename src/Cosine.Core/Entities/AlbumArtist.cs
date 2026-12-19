namespace Cosine.Core.Entities;

/// <summary>
/// One artist credited on an album, in credit order. The album's primary artist is ordinal 0,
/// which matches <see cref="Album.ArtistId"/>; collaborations add further rows so the album
/// appears in every credited album artist's discography.
/// </summary>
public class AlbumArtist
{
    public Guid AlbumId { get; set; }
    public Guid ArtistId { get; set; }
    public int Ordinal { get; set; }
    public string CreditedAs { get; set; } = string.Empty;
    public string JoinPhrase { get; set; } = string.Empty;
    public string Source { get; set; } = AlbumArtistSource.Tag;

    public Album Album { get; set; } = null!;
    public Artist Artist { get; set; } = null!;
}

public static class AlbumArtistSource
{
    public const string Tag = "tag";
}
