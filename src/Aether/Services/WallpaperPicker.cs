using System;
using System.Collections.Generic;
using System.Linq;

namespace Aether.Services;

/// Pure selection logic (unit-testable). Input = candidate paths from ENABLED FOLDERS ONLY.
public static class WallpaperPicker
{
    public static string? Pick(IReadOnlyList<string> candidates, IReadOnlyList<string> recent, string? last, bool random, int avoidRecent, Random? rng = null)
    {
        if (candidates.Count == 0) return null;
        var sorted = candidates.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        if (sorted.Count == 1) return sorted[0];

        if (!random)
        {
            if (last == null) return sorted[0];
            int i = sorted.FindIndex(p => string.Equals(p, last, StringComparison.OrdinalIgnoreCase));
            return sorted[(i + 1) % sorted.Count];          // i == -1 -> first
        }
        rng ??= Random.Shared;
        // Never exclude so many that nothing is left.
        int n = Math.Min(avoidRecent, sorted.Count - 1);
        var avoid = new HashSet<string>(recent.Take(n), StringComparer.OrdinalIgnoreCase);
        if (last != null) avoid.Add(last);
        var pool = sorted.Where(p => !avoid.Contains(p)).ToList();
        if (pool.Count == 0) pool = sorted.Where(p => !string.Equals(p, last, StringComparison.OrdinalIgnoreCase)).ToList();
        return pool[rng.Next(pool.Count)];
    }
}
