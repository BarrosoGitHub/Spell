using System;
using System.Collections.Generic;

internal static class ItemIds
{
    public static bool IsValid(string id)
    {
        return !string.IsNullOrWhiteSpace(id) && id == id.Trim();
    }

    public static IReadOnlyList<string> ReadUnique(IEnumerable<string> items, string field)
    {
        if (items == null)
            throw new InvalidOperationException($"Missing {field}.");

        var ids = new List<string>();
        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in items)
        {
            if (!IsValid(id) || !unique.Add(id))
                throw new InvalidOperationException($"Invalid or duplicate ID in {field}.");

            ids.Add(id);
        }

        return ids.AsReadOnly();
    }
}
