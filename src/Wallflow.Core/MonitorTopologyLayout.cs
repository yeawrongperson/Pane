namespace Wallflow.Core;

public sealed record MonitorTopologyItem(
    string Key,
    double DesktopX,
    double DesktopY,
    double DisplayWidth,
    double DisplayHeight,
    MonitorVisualDescriptor Descriptor,
    bool IsConnected = true);

public sealed record MonitorTopologyPlacement(
    string Key,
    double X,
    double Y,
    double Width,
    double Height,
    double Scale,
    bool IsConnected);

public sealed record MonitorTopologyResult(
    IReadOnlyList<MonitorTopologyPlacement> Placements,
    double ContentWidth,
    double ContentHeight,
    double Scale);

/// <summary>Pure, deterministic desktop-topology projection shared by all Pane renderers.</summary>
public static class MonitorTopologyLayout
{
    public const double FallbackLandscapeWidth = 1920;
    public const double FallbackLandscapeHeight = 1080;
    public static readonly double ReferenceVisualDiagonal = Math.Sqrt(
        FallbackLandscapeWidth * FallbackLandscapeWidth +
        FallbackLandscapeHeight * FallbackLandscapeHeight);
    public const double TrustedDiagonalBaselineInches = 24;
    public const double MinimumTrustedSizeFactor = 0.80;
    public const double MaximumTrustedSizeFactor = 1.60;
    public const double AlignmentToleranceRatio = 0.10;
    public static readonly double UncompressedDesktopGap = ReferenceVisualDiagonal / 16;
    public static readonly double MaximumSemanticDesktopGap = ReferenceVisualDiagonal / 4;

    public static MonitorTopologyResult Calculate(
        IEnumerable<MonitorTopologyItem> items,
        double viewportWidth,
        double viewportHeight,
        double padding,
        double gapX,
        double gapY)
    {
        var safeWidth = FinitePositive(viewportWidth, 1);
        var safeHeight = FinitePositive(viewportHeight, 1);
        var safePadding = ClampFinite(padding, 0, Math.Min(safeWidth, safeHeight) / 2);
        var safeGapX = ClampFinite(gapX, 0, double.MaxValue);
        var safeGapY = ClampFinite(gapY, 0, double.MaxValue);

        var normalized = items.Select(Normalize).ToArray();
        if (normalized.Length == 0) return new([], 0, 0, 1);

        var projectedX = ProjectAxis(normalized, horizontal: true, safeGapX);
        var projectedY = ProjectAxis(normalized, horizontal: false, safeGapY);

        var contentWidth = normalized.Max(item => projectedX[item.Index] + item.Width);
        var contentHeight = normalized.Max(item => projectedY[item.Index] + item.Height);
        var availableWidth = Math.Max(1, safeWidth - safePadding * 2);
        var availableHeight = Math.Max(1, safeHeight - safePadding * 2);
        var scale = Math.Min(availableWidth / Math.Max(1, contentWidth),
            availableHeight / Math.Max(1, contentHeight));
        if (!double.IsFinite(scale) || scale <= 0) scale = 1;
        var renderedWidth = contentWidth * scale;
        var renderedHeight = contentHeight * scale;
        var offsetX = safePadding + (availableWidth - renderedWidth) / 2;
        var offsetY = safePadding + (availableHeight - renderedHeight) / 2;
        var placements = new MonitorTopologyPlacement[normalized.Length];
        var originalItems = items.ToArray();
        for (var i = 0; i < normalized.Length; i++)
        {
            var item = normalized[i];
            placements[i] = new MonitorTopologyPlacement(
                originalItems[i].Key,
                offsetX + projectedX[item.Index] * scale,
                offsetY + projectedY[item.Index] * scale,
                Math.Max(double.Epsilon, item.Width * scale),
                Math.Max(double.Epsilon, item.Height * scale),
                scale,
                originalItems[i].IsConnected);
        }
        return new(placements, renderedWidth, renderedHeight, scale);
    }

    /// <summary>
    /// Preserves ordinary desktop gaps, then smoothly compresses larger gaps toward a finite visual cap.
    /// </summary>
    public static double CompressDesktopGap(double rawGap)
    {
        var gap = Math.Max(0, Finite(rawGap));
        if (gap <= UncompressedDesktopGap) return gap;
        var excess = gap - UncompressedDesktopGap;
        var compressionRange = MaximumSemanticDesktopGap - UncompressedDesktopGap;
        return UncompressedDesktopGap + compressionRange * (excess / (excess + compressionRange));
    }

    public static double PhysicalSizeFactor(MonitorVisualDescriptor descriptor)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        if (descriptor.PhysicalSizeConfidence != PhysicalSizeConfidence.EdidReported ||
            descriptor.PhysicalDiagonalInches is not > 0 ||
            !double.IsFinite(descriptor.PhysicalDiagonalInches.Value)) return 1;
        return Math.Clamp(
            Math.Sqrt(descriptor.PhysicalDiagonalInches.Value / TrustedDiagonalBaselineInches),
            MinimumTrustedSizeFactor,
            MaximumTrustedSizeFactor);
    }

    private static NormalizedItem Normalize(MonitorTopologyItem item, int index)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(item.Descriptor);
        var portrait = item.Descriptor.Orientation is DisplayOrientation.Portrait or DisplayOrientation.PortraitFlipped;
        var fallbackWidth = portrait ? FallbackLandscapeHeight : FallbackLandscapeWidth;
        var fallbackHeight = portrait ? FallbackLandscapeWidth : FallbackLandscapeHeight;
        var displayWidth = FinitePositive(item.DisplayWidth, fallbackWidth);
        var displayHeight = FinitePositive(item.DisplayHeight, fallbackHeight);
        var aspectRatio = displayWidth / displayHeight;
        var visualDiagonal = ReferenceVisualDiagonal * PhysicalSizeFactor(item.Descriptor);
        var visualHeight = visualDiagonal / Math.Sqrt(aspectRatio * aspectRatio + 1);
        var visualWidth = aspectRatio * visualHeight;
        return new(index, item.Key ?? string.Empty, Finite(item.DesktopX), Finite(item.DesktopY),
            displayWidth, displayHeight, visualWidth, visualHeight, item.Descriptor, item.IsConnected);
    }

    private static double[] ProjectAxis(IReadOnlyList<NormalizedItem> items, bool horizontal, double visualGap)
    {
        var positions = new double[items.Count];
        var forest = new DisjointSet(items.Count);

        ApplyStrongAlignments(items, positions, forest, horizontal);
        EnforceEdgeSeparation(items, positions, forest, horizontal, visualGap);

        var minimum = positions.Length > 0 ? positions.Min() : 0;
        for (var i = 0; i < positions.Length; i++) positions[i] -= minimum;
        return positions;
    }

    private static void ApplyStrongAlignments(
        IReadOnlyList<NormalizedItem> items,
        double[] positions,
        DisjointSet forest,
        bool horizontal)
    {
        var candidates = new List<AlignmentConstraint>();
        for (var firstIndex = 0; firstIndex < items.Count; firstIndex++)
        for (var secondIndex = firstIndex + 1; secondIndex < items.Count; secondIndex++)
        {
            var first = items[firstIndex];
            var second = items[secondIndex];
            if (!SeparatedOnOtherAxis(first, second, horizontal)) continue;
            var constraint = ClosestAlignment(first, second, horizontal);
            if (constraint is not null) candidates.Add(constraint);
        }

        foreach (var candidate in candidates.OrderBy(candidate => candidate.Error).ThenBy(candidate => candidate.FirstIndex).ThenBy(candidate => candidate.SecondIndex))
        {
            var group1 = forest.Find(candidate.FirstIndex);
            var group2 = forest.Find(candidate.SecondIndex);
            if (group1 == group2) continue;

            // Check if unioning these groups would bring overlapping monitors into the same group
            var wouldCauseOverlap = false;
            for (var i = 0; i < items.Count; i++)
            {
                if (forest.Find(i) != group1) continue;
                for (var j = 0; j < items.Count; j++)
                {
                    if (forest.Find(j) != group2) continue;
                    if (!SeparatedOnOtherAxis(items[i], items[j], horizontal))
                    {
                        wouldCauseOverlap = true;
                        break;
                    }
                }
                if (wouldCauseOverlap) break;
            }
            if (wouldCauseOverlap) continue;

            var first = items[candidate.FirstIndex];
            var second = items[candidate.SecondIndex];
            var required = positions[first.Index] + candidate.SecondMinusFirst;
            var shift = required - positions[second.Index];

            for (var index = 0; index < positions.Length; index++)
                if (forest.Find(index) == group2)
                    positions[index] += shift;

            forest.Union(candidate.FirstIndex, candidate.SecondIndex);
        }
    }

    private static void EnforceEdgeSeparation(
        IReadOnlyList<NormalizedItem> items,
        double[] positions,
        DisjointSet forest,
        bool horizontal,
        double visualGap)
    {
        var ordered = items.OrderBy(item => horizontal ? item.RawX : item.RawY).ThenBy(item => item.Index).ToArray();
        var ranks = ordered.GroupBy(item => horizontal ? item.RawX : item.RawY).Select(group => group.ToArray()).ToArray();
        for (var pass = 0; pass < items.Count; pass++)
        {
            var changed = false;
            foreach (var item in ordered)
            foreach (var previous in ordered)
            {
                if (previous.Index == item.Index) break;
                if (!ShouldSeparateOnAxis(previous, item, horizontal)) continue;
                if (forest.Find(previous.Index) == forest.Find(item.Index)) continue;

                var start = horizontal ? item.RawX : item.RawY;
                var previousStart = horizontal ? previous.RawX : previous.RawY;
                var previousLength = horizontal ? previous.RawWidth : previous.RawHeight;
                var previousEnd = SafeEnd(previousStart, previousLength);

                var previousVisualLength = horizontal ? previous.Width : previous.Height;
                var required = positions[previous.Index] + previousVisualLength + visualGap +
                    CompressDesktopGap(PositiveDifference(start, previousEnd));

                var shift = required - positions[item.Index];
                if (shift <= 1e-9) continue;

                var itemGroup = forest.Find(item.Index);
                for (var index = 0; index < positions.Length; index++)
                    if (forest.Find(index) == itemGroup)
                        positions[index] += shift;
                changed = true;
            }
            for (var rankIndex = 1; rankIndex < ranks.Length; rankIndex++)
            {
                var previousRank = ranks[rankIndex - 1];
                foreach (var item in ranks[rankIndex])
                {
                    var group = forest.Find(item.Index);
                    var preceding = previousRank.Where(previous => forest.Find(previous.Index) != group).ToArray();
                    if (preceding.Length == 0) continue;
                    var required = preceding.Max(previous => positions[previous.Index]) + visualGap;
                    var shift = required - positions[item.Index];
                    if (shift <= 1e-9) continue;
                    for (var index = 0; index < positions.Length; index++)
                        if (forest.Find(index) == group)
                            positions[index] += shift;
                    changed = true;
                }
            }
            if (!changed) break;
        }
    }

    private static AlignmentConstraint? ClosestAlignment(
        NormalizedItem first,
        NormalizedItem second,
        bool horizontal)
    {
        var firstRawStart = horizontal ? first.RawX : first.RawY;
        var secondRawStart = horizontal ? second.RawX : second.RawY;
        var firstRawLength = horizontal ? first.RawWidth : first.RawHeight;
        var secondRawLength = horizontal ? second.RawWidth : second.RawHeight;
        var firstVisualLength = horizontal ? first.Width : first.Height;
        var secondVisualLength = horizontal ? second.Width : second.Height;
        var tolerance = Math.Min(firstRawLength, secondRawLength) * AlignmentToleranceRatio;
        var alignments = new[]
        {
            (Name: horizontal ? "Left" : "Top", Error: Math.Abs(firstRawStart - secondRawStart), Delta: 0d),
            (Name: horizontal ? "HorizontalCenter" : "VerticalCenter",
                Error: Math.Abs((firstRawStart + firstRawLength / 2) - (secondRawStart + secondRawLength / 2)),
                Delta: (firstVisualLength - secondVisualLength) / 2),
            (Name: horizontal ? "Right" : "Bottom",
                Error: Math.Abs(SafeEnd(firstRawStart, firstRawLength) - SafeEnd(secondRawStart, secondRawLength)),
                Delta: firstVisualLength - secondVisualLength)
        };
        var closest = alignments.OrderBy(alignment => alignment.Error).First();
        return closest.Error <= tolerance
            ? new(first.Index, second.Index, closest.Delta, closest.Error / Math.Max(1, tolerance), closest.Name)
            : null;
    }

    private static bool SeparatedOnOtherAxis(NormalizedItem first, NormalizedItem second, bool horizontal)
    {
        var firstStart = horizontal ? first.RawY : first.RawX;
        var firstLength = horizontal ? first.RawHeight : first.RawWidth;
        var secondStart = horizontal ? second.RawY : second.RawX;
        var secondLength = horizontal ? second.RawHeight : second.RawWidth;
        return SafeEnd(firstStart, firstLength) <= secondStart || SafeEnd(secondStart, secondLength) <= firstStart;
    }

    private static bool OverlapsOnOtherAxis(NormalizedItem first, NormalizedItem second, bool projectingHorizontally)
    {
        var firstStart = projectingHorizontally ? first.RawY : first.RawX;
        var firstLength = projectingHorizontally ? first.RawHeight : first.RawWidth;
        var secondStart = projectingHorizontally ? second.RawY : second.RawX;
        var secondLength = projectingHorizontally ? second.RawHeight : second.RawWidth;
        
        var overlap = Math.Min(SafeEnd(firstStart, firstLength), SafeEnd(secondStart, secondLength)) - Math.Max(firstStart, secondStart);
        return overlap > Math.Min(firstLength, secondLength) * 0.1;
    }

    private static bool ShouldSeparateOnAxis(NormalizedItem first, NormalizedItem second, bool horizontal)
    {
        var overlapsOnOther = OverlapsOnOtherAxis(first, second, horizontal);
        var overlapsOnThis = OverlapsOnOtherAxis(first, second, !horizontal);
        
        if (overlapsOnOther && !overlapsOnThis) return true;
        if (!overlapsOnOther && overlapsOnThis) return false;

        var axisGap = EdgeGap(first, second, horizontal);
        var otherAxisGap = EdgeGap(first, second, !horizontal);
        return axisGap <= otherAxisGap;
    }

    private static double EdgeGap(NormalizedItem first, NormalizedItem second, bool horizontal)
    {
        var firstStart = horizontal ? first.RawX : first.RawY;
        var firstLength = horizontal ? first.RawWidth : first.RawHeight;
        var secondStart = horizontal ? second.RawX : second.RawY;
        var secondLength = horizontal ? second.RawWidth : second.RawHeight;
        return Math.Max(0, Math.Max(firstStart, secondStart) - Math.Min(
            SafeEnd(firstStart, firstLength), SafeEnd(secondStart, secondLength)));
    }

    private static double PositiveDifference(double greater, double lesser)
    {
        var difference = greater - lesser;
        if (double.IsFinite(difference)) return Math.Max(0, difference);
        return greater > lesser ? double.MaxValue : 0;
    }

    private static double SafeEnd(double start, double length)
    {
        var end = start + length;
        return double.IsFinite(end) ? end : double.MaxValue;
    }

    private sealed record NormalizedItem(
        int Index,
        string Key,
        double RawX,
        double RawY,
        double RawWidth,
        double RawHeight,
        double Width,
        double Height,
        MonitorVisualDescriptor Descriptor,
        bool Connected);

    private sealed record AlignmentConstraint(
        int FirstIndex,
        int SecondIndex,
        double SecondMinusFirst,
        double Error,
        string Relationship);

    private sealed class DisjointSet(int count)
    {
        private readonly int[] _parents = Enumerable.Range(0, count).ToArray();

        public bool Union(int first, int second)
        {
            var firstRoot = Find(first);
            var secondRoot = Find(second);
            if (firstRoot == secondRoot) return false;
            _parents[secondRoot] = firstRoot;
            return true;
        }

        public int Find(int item)
        {
            while (_parents[item] != item)
            {
                _parents[item] = _parents[_parents[item]];
                item = _parents[item];
            }
            return item;
        }
    }

    private static double Finite(double value) => double.IsFinite(value) ? value : 0;
    private static double FinitePositive(double value, double fallback) => double.IsFinite(value) && value > 0 ? value : fallback;
    private static double ClampFinite(double value, double minimum, double maximum)
        => Math.Clamp(double.IsFinite(value) ? value : minimum, minimum, maximum);
}

public static class SavedMonitorVisualResolver
{
    public static MonitorVisualDescriptor Resolve(
        MonitorWallpaperProfile profile,
        IEnumerable<MonitorVisualPreference> preferences)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(preferences);
        var all = preferences.ToArray();
        var preference = all.FirstOrDefault(candidate =>
            string.Equals(candidate.MonitorId, profile.MonitorId, StringComparison.OrdinalIgnoreCase));
        if (preference is null && !string.IsNullOrWhiteSpace(profile.MonitorDevicePath))
        {
            var matches = all.Where(candidate => !string.IsNullOrWhiteSpace(candidate.MonitorDevicePath) &&
                string.Equals(candidate.MonitorDevicePath, profile.MonitorDevicePath, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length == 1) preference = matches[0];
        }

        var width = preference?.LastKnownWidth > 0 ? preference.LastKnownWidth : profile.DisplayWidth;
        var height = preference?.LastKnownHeight > 0 ? preference.LastKnownHeight : profile.DisplayHeight;
        if (width <= 0 || height <= 0)
        {
            width = (int)MonitorTopologyLayout.FallbackLandscapeWidth;
            height = (int)MonitorTopologyLayout.FallbackLandscapeHeight;
        }
        if (preference is null)
        {
            var orientation = height > width ? DisplayOrientation.Portrait : DisplayOrientation.Landscape;
            return new(DisplayShellStyle.StandardFlat, orientation,
                DisplayStyleClassifier.CalculateAspectRatio(width, height), null,
                PhysicalSizeConfidence.Unavailable, DisplayStyleSource.SafeFallback, null, null);
        }

        var monitor = new MonitorInfo(profile.MonitorId, profile.MonitorDevicePath ?? profile.MonitorId,
            preference.LastKnownModelName ?? "Saved display", profile.DisplayX, profile.DisplayY, width, height, false,
            ReportedOrientation: preference.LastKnownOrientation,
            ModelName: preference.LastKnownModelName,
            PhysicalWidthMillimeters: preference.LastKnownPhysicalWidthMillimeters,
            PhysicalHeightMillimeters: preference.LastKnownPhysicalHeightMillimeters,
            PhysicalSizeSource: preference.LastKnownPhysicalSizeSource,
            IsInternal: preference.LastKnownIsInternal);
        return MonitorVisualResolver.Resolve(monitor, preference);
    }
}
