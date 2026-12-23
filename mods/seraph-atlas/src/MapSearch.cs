using System.Globalization;

namespace SeraphAtlas;

internal readonly record struct Destination(int X, int Z);
internal readonly record struct Place(string? Title, double X, double Z);

internal sealed class MapSearch(int originX, int originZ, int width, int depth)
{
    private string previous = "";
    private int next;

    public Destination? Find(string query, IEnumerable<Place> places)
    {
        query = query.Trim();
        if (!query.Equals(previous, StringComparison.OrdinalIgnoreCase)) next = 0;
        previous = query;
        if (query.Length == 0) return null;

        string[] parts = query.Contains(',')
            ? query.Split(',', StringSplitOptions.TrimEntries)
            : query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is 2 or 3 && Number(parts[0], out int x) &&
            Number(parts[^1], out int z) && (parts.Length == 2 || Number(parts[1], out _)))
            return Locate((long)originX + x, (long)originZ + z);

        List<Destination> matches = [];
        bool exact = false;
        foreach (var place in places)
        {
            if (place.Title is not { } title || !title.Contains(query, StringComparison.OrdinalIgnoreCase)
                || Locate(place.X, place.Z) is not { } target) continue;
            bool same = title.Equals(query, StringComparison.OrdinalIgnoreCase);
            if (same && !exact)
            {
                matches.Clear();
                exact = true;
            }
            if (same == exact) matches.Add(target);
        }
        if (matches.Count == 0) return null;
        next %= matches.Count;
        return matches[next++];
    }

    private Destination? Locate(double x, double z) =>
        x >= 0 && x < width && z >= 0 && z < depth ? new((int)x, (int)z) : null;

    private static bool Number(string part, out int value) =>
        int.TryParse(part, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
}
