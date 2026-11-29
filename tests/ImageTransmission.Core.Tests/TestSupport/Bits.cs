namespace ImageTransmission.Core.Tests.TestSupport;

internal static class Bits
{
    /// <summary>Parses "0110" into bits; the first character is index 0.</summary>
    public static bool[] Parse(string bits) =>
        bits.Select(c => c switch
        {
            '0' => false,
            '1' => true,
            _ => throw new ArgumentException($"Invalid bit '{c}'.", nameof(bits))
        }).ToArray();

    /// <summary>Most significant bit first, e.g. FromInt(9, 4) = 1001.</summary>
    public static bool[] FromInt(int value, int width) =>
        Enumerable.Range(0, width)
            .Select(i => ((value >> (width - 1 - i)) & 1) == 1)
            .ToArray();

    public static string Format(IEnumerable<bool> bits) =>
        string.Concat(bits.Select(b => b ? '1' : '0'));

    public static bool[] Flip(bool[] bits, params int[] positions)
    {
        var copy = (bool[])bits.Clone();
        foreach (var position in positions)
        {
            copy[position] = !copy[position];
        }

        return copy;
    }

    public static int Distance(bool[] a, bool[] b) =>
        a.Zip(b).Count(pair => pair.First != pair.Second);
}
