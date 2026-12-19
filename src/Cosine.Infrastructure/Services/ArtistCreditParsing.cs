using System.Text;
using System.Text.RegularExpressions;

namespace Cosine.Infrastructure.Services;

/// <summary>One artist in a track's credit, in credit order.</summary>
/// <param name="Name">The credited name.</param>
/// <param name="JoinPhrase">
/// Literal text between this credit and the next - empty on the last. Kept verbatim so
/// re-rendering the credit reproduces what the tag actually said.
/// </param>
public readonly record struct ParsedCredit(string Name, string JoinPhrase);

/// <summary>
/// Recovers a multi-artist credit from what a file's tags actually carry. This is the offline
/// half of multi-artist support: it costs nothing and needs no network, but it can only find
/// what the tagger wrote down. Libraries managed by Lidarr have the credit stripped before
/// Cosine ever sees the file - every track's ARTIST frame holds the *release* artist - so for
/// those the accurate source is <see cref="MusicBrainzCreditService"/>, not this.
/// <para>
/// Deliberately conservative. Every rule here has to hold for artists whose names contain the
/// very characters a naive splitter keys on - "AC/DC", "Simon &amp; Garfunkel", "Tyler, The
/// Creator", "Earth, Wind &amp; Fire" - so this never splits on "/", on "&amp;", or on a bare
/// comma. A comma list is only a credit boundary when it has at least three names and no
/// ampersand - "A, B and C" or "A, B, C" - which leaves one-comma names and ampersand groups
/// alone. Featuring markers only separate when surrounded by whitespace. Under-reading a credit
/// leaves today's behaviour; over-reading invents artists that do not exist.
/// </para>
/// </summary>
public static partial class ArtistCreditParsing
{
    /// <summary>
    /// A featuring marker used as an inline separator: " feat. ", " ft ", " featuring ".
    /// Leading whitespace is required, so an artist called "Ft. Lauderdale Sound" is not a
    /// match. The trailing side also accepts end-of-string, which is how a dangling
    /// "Skrillex feat." is recognised as a marker with no guest rather than part of the name.
    /// </summary>
    [GeneratedRegex(@"\s+(?:feat\.?|ft\.?|featuring)(?:\s+|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FeatureSeparator();

    /// <summary>
    /// A trailing "(feat. X)" / "[featuring X]" / "(with X)" on a title. Anchored to the end and
    /// required to be bracketed - an unbracketed "with" appears in ordinary titles ("Grooving
    /// With a Pict") and is not a credit.
    /// </summary>
    [GeneratedRegex(@"[\(\[]\s*(?:feat\.?|ft\.?|featuring|with)\s+(?<names>[^\)\]]+?)\s*[\)\]]\s*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TitleFeatureSuffix();

    /// <summary>
    /// Separators inside one featuring clause: " &amp; " and " and ". A bare comma cannot be
    /// used on its own because "Tyler, The Creator" is one artist; a clear three-or-more name
    /// comma/and list is handled by <see cref="SplitArtistList"/> instead.
    /// </summary>
    [GeneratedRegex(@"\s+(?:&|and)\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex GuestSeparator();

    /// <summary>
    /// A comma or "and" between names in a plain artist list: "A, B and C" or "A, B, and C".
    /// Matched delimiters include their surrounding whitespace so rendering back reproduces the
    /// original string exactly. Nothing is split until the whole string clears the guard in
    /// <see cref="SplitArtistList"/>.
    /// </summary>
    [GeneratedRegex(@"(?:\s*,\s*(?:and\s+)?|\s+and\s+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ListSeparator();

    /// <summary>Separators between values of a multi-valued ARTISTS tag.</summary>
    private static readonly char[] ListSeparators = ['\0', ';'];

    /// <summary>
    /// A semicolon inside an ARTIST string. ATL joins the values of a multi-valued ARTIST tag
    /// with one - Lidarr writes a collaboration as two ARTIST comments, which reach the scanner
    /// as "FirstArtist;SecondArtist" - so it has to be treated as a credit boundary, not part
    /// of the name. Captures surrounding whitespace so the join phrase renders back verbatim.
    /// </summary>
    [GeneratedRegex(@"\s*;\s*", RegexOptions.CultureInvariant)]
    private static partial Regex SemicolonSeparator();

    /// <summary>
    /// The credit for one track. <paramref name="artistName"/> is the ARTIST tag (always the
    /// first credit), <paramref name="artistsTag"/> the optional multi-valued ARTISTS tag, and
    /// <paramref name="title"/> the track title, mined for a trailing "(feat. …)".
    /// <para>
    /// Always returns at least one credit, so a single-artist track still produces a row and the
    /// join table is never partially populated.
    /// </para>
    /// </summary>
    public static IReadOnlyList<ParsedCredit> Parse(string artistName, string? artistsTag = null, string? title = null)
    {
        var primary = artistName.Trim();
        if (primary.Length == 0)
            return [];

        // An explicit ARTISTS list is the tagger stating the credit outright, so it wins. The
        // ARTIST string is still consulted for the join phrases, which ARTISTS does not carry.
        var listed = SplitList(artistsTag);
        var credits = listed.Count > 1
            ? AlignToDisplay(primary, listed)
            : SplitOnFeatureMarkers(primary);

        // A title suffix names guests that the artist fields may not. Appended rather than
        // merged: the ARTIST string is the authority on who comes first.
        foreach (var guest in FeaturedFromTitle(title))
        {
            if (credits.Any(c => string.Equals(c.Name, guest, StringComparison.OrdinalIgnoreCase)))
                continue;

            // The credit before it stops being last, so it needs a join phrase.
            credits[^1] = credits[^1] with { JoinPhrase = credits.Count == 1 ? " feat. " : ", " };
            credits.Add(new ParsedCredit(guest, string.Empty));
        }

        return credits;
    }

    /// <summary>
    /// Renders a credit back to its display string - "Pouya &amp; Fat Nick". The inverse of
    /// <see cref="Parse"/> for anything it parsed out of a single ARTIST tag.
    /// </summary>
    public static string Render(IEnumerable<ParsedCredit> credits)
    {
        var sb = new StringBuilder();
        foreach (var credit in credits)
            sb.Append(credit.Name).Append(credit.JoinPhrase);
        return sb.ToString();
    }

    /// <summary>
    /// Renders a stored credit for display - "Pouya &amp; Fat Nick". Shared by every surface that
    /// shows an artist line (the Subsonic mapping, the remote playback queue) so a track cannot
    /// read one way in the browser and another on a speaker.
    /// <para>
    /// A join phrase missing from a non-final credit becomes ", ": MusicBrainz always supplies
    /// one, but a hand-written or migrated row might not, and running two names together is
    /// worse than guessing the separator.
    /// </para>
    /// </summary>
    /// <param name="fallback">Used when there is no credit at all - the primary artist's name.</param>
    public static string Display(IReadOnlyList<(string CreditedAs, string JoinPhrase)> credits, string fallback)
    {
        if (credits.Count == 0)
            return fallback;

        var sb = new StringBuilder();
        for (var i = 0; i < credits.Count; i++)
        {
            sb.Append(credits[i].CreditedAs);
            if (i == credits.Count - 1)
                continue;

            sb.Append(credits[i].JoinPhrase is { Length: > 0 } join ? join : ", ");
        }

        return sb.ToString();
    }

    /// <summary>
    /// Values of a multi-valued tag, in order, empties dropped. A single value that is itself a
    /// clear list ("Wildstylez, Headhunterz and Noisecontrollers") is split into its names too.
    /// </summary>
    private static List<string> SplitList(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return [];

        var names = new List<string>();
        foreach (var part in value.Split(
            ListSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Length == 0)
                continue;

            names.AddRange(SplitArtistList(part).Select(c => c.Name));
        }

        return names;
    }

    /// <summary>
    /// Splits an ARTIST string on semicolon-separated values and then on featuring markers,
    /// keeping each separator as the join phrase so <see cref="Render"/> reproduces the
    /// original exactly. A string with no separator comes back as a single credit.
    /// </summary>
    private static List<ParsedCredit> SplitOnFeatureMarkers(string display)
    {
        var credits = new List<ParsedCredit>();
        foreach (var (segment, separator) in SplitOnSemicolons(display))
        {
            var segmentCredits = SplitSegmentOnFeatureMarkers(segment);
            segmentCredits[^1] = segmentCredits[^1] with { JoinPhrase = separator };
            credits.AddRange(segmentCredits);
        }

        // No usable segment: the whole ARTIST string is one name. Note what does *not* happen
        // here - it is not split on "&", because "Simon & Garfunkel" is a single artist.
        if (credits.Count == 0)
            return [new ParsedCredit(display.Trim(), string.Empty)];

        return credits;
    }

    /// <summary>Non-empty semicolon-delimited parts of a display string, with the separator that follows each.</summary>
    private static List<(string Text, string Separator)> SplitOnSemicolons(string display)
    {
        var parts = new List<(string Text, string Separator)>();
        var cursor = 0;

        foreach (Match match in SemicolonSeparator().Matches(display))
        {
            var part = display[cursor..match.Index].Trim();
            if (part.Length > 0)
                parts.Add((part, match.Value));
            cursor = match.Index + match.Length;
        }

        var tail = display[cursor..].Trim();
        if (tail.Length > 0)
            parts.Add((tail, string.Empty));
        else if (parts.Count > 0)
            // A trailing semicolon is not a join phrase - there is no credit after it.
            parts[^1] = (parts[^1].Text, string.Empty);

        return parts;
    }

    private static List<ParsedCredit> SplitSegmentOnFeatureMarkers(string display)
    {
        var credits = new List<ParsedCredit>();
        var cursor = 0;

        foreach (Match match in FeatureSeparator().Matches(display))
        {
            var name = display[cursor..match.Index].Trim();
            // A marker at the very start, or two in a row, leaves nothing to credit.
            if (name.Length == 0)
                continue;

            // The names ahead of a marker can themselves be a list:
            // "A, B and C feat. D". Only the last name carries the featuring marker.
            var namedCredits = SplitArtistList(name);
            namedCredits[^1] = namedCredits[^1] with { JoinPhrase = match.Value };
            credits.AddRange(namedCredits);
            cursor = match.Index + match.Length;
        }

        // No usable marker: the whole segment is a name, or a comma/and list of names.
        if (credits.Count == 0)
            return SplitArtistList(display);

        // Guests behind a marker may themselves be a list: "feat. A & B" or "feat. A, B and C".
        // Splitting on "&" is safe on this side of a marker, where the clause is already known
        // to be a guest list.
        credits.AddRange(SplitGuestClause(display[cursor..]));

        // Either a dangling marker ("Skrillex feat.") or the real end of the list.
        credits[^1] = credits[^1] with { JoinPhrase = string.Empty };
        return credits;
    }

    /// <summary>
    /// Splits a plain credit into names when it is unambiguously a list of at least three
    /// artists: "A, B and C", "A, B, and C" or "A, B, C". Returns the string as one credit
    /// otherwise.
    /// <para>
    /// The three-name floor and excluding "&amp;" are deliberate: "Tyler, The Creator" has one
    /// comma, and "Earth, Wind &amp; Fire" / "Emerson, Lake &amp; Palmer" are ampersand group
    /// names, so none of them may be split. A bare "and" without a comma is never a separator
    /// for the same reason ("Simon and Garfunkel").
    /// </para>
    /// </summary>
    private static List<ParsedCredit> SplitArtistList(string display)
    {
        var trimmed = display.Trim();
        if (trimmed.Length == 0)
            return [];

        // Ampersands are how group names are written; leave them to the ARTISTS tag or
        // MusicBrainz rather than risk splitting a band name apart.
        if (trimmed.Contains('&'))
            return [new ParsedCredit(trimmed, string.Empty)];

        var parts = new List<(string Name, string Separator)>();
        var cursor = 0;
        foreach (Match match in ListSeparator().Matches(trimmed))
        {
            var name = trimmed[cursor..match.Index].Trim();
            if (name.Length == 0)
                return [new ParsedCredit(trimmed, string.Empty)];

            parts.Add((name, match.Value));
            cursor = match.Index + match.Length;
        }

        var tail = trimmed[cursor..].Trim();
        if (tail.Length > 0)
            parts.Add((tail, string.Empty));
        else if (parts.Count > 0)
            // Trailing separator: ignore it rather than treating it as a join phrase.
            parts[^1] = (parts[^1].Name, string.Empty);

        // Fewer than three names is ambiguous ("Tyler, The Creator"), and a pure "A and B and C"
        // has no comma to anchor it. Both stay a single credit.
        if (parts.Count < 3 || !parts.Take(parts.Count - 1).Any(p => p.Separator.Contains(',')))
            return [new ParsedCredit(trimmed, string.Empty)];

        return parts
            .Select((p, i) => new ParsedCredit(p.Name, i == parts.Count - 1 ? string.Empty : p.Separator))
            .ToList();
    }

    /// <summary>
    /// A featuring clause's guest list, preserving the exact separators so a credit still
    /// renders as it was tagged. A clear comma/and list is split by <see cref="SplitArtistList"/>,
    /// otherwise "&amp;" and " and " separate guests - unambiguous inside a featuring clause.
    /// </summary>
    private static List<ParsedCredit> SplitGuestClause(string clause)
    {
        var trimmed = clause.Trim();
        if (trimmed.Length == 0)
            return [];

        var listed = SplitArtistList(trimmed);
        if (listed.Count > 1)
            return listed;

        var credits = new List<ParsedCredit>();
        var cursor = 0;
        foreach (Match match in GuestSeparator().Matches(trimmed))
        {
            var name = trimmed[cursor..match.Index].Trim();
            if (name.Length > 0)
                credits.Add(new ParsedCredit(name, match.Value));

            cursor = match.Index + match.Length;
        }

        var tail = trimmed[cursor..].Trim();
        if (tail.Length > 0)
            credits.Add(new ParsedCredit(tail, string.Empty));

        if (credits.Count == 0)
            return [new ParsedCredit(trimmed, string.Empty)];

        credits[^1] = credits[^1] with { JoinPhrase = string.Empty };
        return credits;
    }

    /// <summary>
    /// Turns an ordered name list into a credit, recovering each join phrase from the display
    /// string when every name occurs in it in order. That is the case for anything Picard wrote
    /// (ARTIST is the rendered form of ARTISTS), and it preserves " &amp; " vs " feat. " exactly.
    /// Falls back to " &amp; " when the display string does not line up - a retagged ARTIST, say.
    /// </summary>
    private static List<ParsedCredit> AlignToDisplay(string display, List<string> names)
    {
        var credits = new List<ParsedCredit>(names.Count);
        var cursor = 0;
        var aligned = true;

        for (var i = 0; i < names.Count && aligned; i++)
        {
            var at = display.IndexOf(names[i], cursor, StringComparison.OrdinalIgnoreCase);
            if (at < 0)
            {
                aligned = false;
                break;
            }

            var end = at + names[i].Length;
            if (i > 0)
                // The text between the previous name and this one is that name's join phrase.
                credits[^1] = credits[^1] with { JoinPhrase = display[cursor..at] };

            credits.Add(new ParsedCredit(names[i], string.Empty));
            cursor = end;
        }

        if (aligned && credits.Count == names.Count)
            return credits;

        return names
            .Select((name, i) => new ParsedCredit(name, i == names.Count - 1 ? string.Empty : " & "))
            .ToList();
    }

    /// <summary>Guest names from a trailing "(feat. …)" on the title, or nothing.</summary>
    private static List<string> FeaturedFromTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
            return [];

        var match = TitleFeatureSuffix().Match(title);
        return match.Success ? SplitGuests(match.Groups["names"].Value) : [];
    }

    private static List<string> SplitGuests(string clause)
        => SplitGuestClause(clause).Select(c => c.Name).ToList();
}
