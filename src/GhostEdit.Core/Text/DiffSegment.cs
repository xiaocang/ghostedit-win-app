namespace GhostEdit.Core.Text;

public enum DiffKind { Equal, Insertion, Deletion }

public sealed record DiffSegment(DiffKind Kind, string Text);

public static class TextDiff
{
    private const long MaximumMatrixCells = 1_000_000;

    /// <summary>Creates a character diff over Unicode text elements, keeping surrogate pairs and combining marks intact.</summary>
    public static IReadOnlyList<DiffSegment> Create(string original, string corrected)
    {
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(corrected);
        var left = TextElements(original);
        var right = TextElements(corrected);
        if ((long)(left.Length + 1) * (right.Length + 1) > MaximumMatrixCells)
            return Fallback(original, corrected);

        var lcs = new int[left.Length + 1, right.Length + 1];
        for (var i = left.Length - 1; i >= 0; i--)
        for (var j = right.Length - 1; j >= 0; j--)
            lcs[i, j] = left[i] == right[j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);

        var segments = new List<DiffSegment>();
        var equal = new System.Text.StringBuilder();
        var deleted = new System.Text.StringBuilder();
        var inserted = new System.Text.StringBuilder();
        void FlushChanges()
        {
            if (deleted.Length > 0) { segments.Add(new DiffSegment(DiffKind.Deletion, deleted.ToString())); deleted.Clear(); }
            if (inserted.Length > 0) { segments.Add(new DiffSegment(DiffKind.Insertion, inserted.ToString())); inserted.Clear(); }
        }
        void FlushEqual()
        {
            if (equal.Length > 0) { segments.Add(new DiffSegment(DiffKind.Equal, equal.ToString())); equal.Clear(); }
        }

        var x = 0;
        var y = 0;
        while (x < left.Length || y < right.Length)
        {
            if (x < left.Length && y < right.Length && left[x] == right[y])
            {
                FlushChanges();
                equal.Append(left[x++]);
                y++;
            }
            else
            {
                FlushEqual();
                if (x < left.Length && (y == right.Length || lcs[x + 1, y] >= lcs[x, y + 1]))
                    deleted.Append(left[x++]);
                else if (y < right.Length)
                    inserted.Append(right[y++]);
            }
        }
        FlushChanges();
        FlushEqual();
        return segments;
    }

    private static string[] TextElements(string text)
    {
        var values = new List<string>();
        var enumerator = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext()) values.Add((string)enumerator.Current!);
        return values.ToArray();
    }

    private static IReadOnlyList<DiffSegment> Fallback(string original, string corrected)
    {
        var result = new List<DiffSegment>(2);
        if (original.Length > 0) result.Add(new DiffSegment(DiffKind.Deletion, original));
        if (corrected.Length > 0) result.Add(new DiffSegment(DiffKind.Insertion, corrected));
        return result;
    }
}
