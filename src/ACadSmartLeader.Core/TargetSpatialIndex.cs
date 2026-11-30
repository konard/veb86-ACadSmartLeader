using System;
using System.Collections.Generic;
using System.Linq;

namespace ACadSmartLeader.Core;

public readonly struct TargetBounds
{
    public Point3 Min { get; }
    public Point3 Max { get; }
    public TargetBounds(Point3 min, Point3 max) { Min = min; Max = max; }

    internal TargetBounds Union(TargetBounds other) => new TargetBounds(
        new Point3(Math.Min(Min.X, other.Min.X), Math.Min(Min.Y, other.Min.Y), Math.Min(Min.Z, other.Min.Z)),
        new Point3(Math.Max(Max.X, other.Max.X), Math.Max(Max.Y, other.Max.Y), Math.Max(Max.Z, other.Max.Z)));

    internal bool Crosses(TargetBounds window) => Max.X >= window.Min.X && Min.X <= window.Max.X &&
        Max.Y >= window.Min.Y && Min.Y <= window.Max.Y && Max.Z >= window.Min.Z && Min.Z <= window.Max.Z;
}

/// <summary>Immutable layout extents for crossing-window queries, independent of the active view.</summary>
public sealed class TargetSpatialIndex<T>
{
    private readonly (TargetBounds Bounds, T Item)[] entries;
    private readonly TargetBounds[] subtreeBounds;

    public TargetSpatialIndex(IEnumerable<(TargetBounds Bounds, T Item)> source)
    {
        entries = source.ToArray();
        subtreeBounds = new TargetBounds[entries.Length];
        if (entries.Length == 0) return;

        var layout = entries[0].Bounds;
        foreach (var entry in entries) layout = layout.Union(entry.Bounds);
        var width = layout.Max.X - layout.Min.X;
        var height = layout.Max.Y - layout.Min.Y;
        var depth = layout.Max.Z - layout.Min.Z;
        if (depth > Math.Max(width, height)) Sort(point => point.Z);
        else if (height > width) Sort(point => point.Y);
        else Sort(point => point.X);
        Build(0, entries.Length);
    }

    public IReadOnlyList<T> Crossing(Point3 center, double tolerance)
    {
        var window = new TargetBounds(new Point3(center.X - tolerance, center.Y - tolerance, center.Z - tolerance),
            new Point3(center.X + tolerance, center.Y + tolerance, center.Z + tolerance));
        var matches = new List<T>();
        Query(0, entries.Length, window, matches);
        return matches;
    }

    private void Sort(Func<Point3, double> coordinate) => Array.Sort(entries, Comparer<(TargetBounds Bounds, T Item)>.Create(
        (a, b) => coordinate(a.Bounds.Min).CompareTo(coordinate(b.Bounds.Min))));

    // A node is the midpoint of its range. Its cached bounds can reject the whole range at once.
    private TargetBounds Build(int from, int until)
    {
        var middle = from + (until - from) / 2;
        var bounds = entries[middle].Bounds;
        if (from < middle) bounds = bounds.Union(Build(from, middle));
        if (middle + 1 < until) bounds = bounds.Union(Build(middle + 1, until));
        return subtreeBounds[middle] = bounds;
    }

    private void Query(int from, int until, TargetBounds window, List<T> matches)
    {
        if (from == until) return;
        var middle = from + (until - from) / 2;
        if (!subtreeBounds[middle].Crosses(window)) return;
        var entry = entries[middle];
        if (entry.Bounds.Crosses(window)) matches.Add(entry.Item);
        Query(from, middle, window, matches);
        Query(middle + 1, until, window, matches);
    }
}
