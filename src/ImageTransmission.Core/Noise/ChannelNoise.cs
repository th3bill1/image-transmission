namespace ImageTransmission.Core.Noise;

/// <summary>
/// A noisy channel applied in place to an encoded bitstream. Implementations never change
/// the stream length, so image dimensions and the original data length stay intact.
/// </summary>
public interface IChannelNoise
{
    /// <summary>Noise model identifier, one of <see cref="NoiseModelIds"/>.</summary>
    string Id { get; }

    /// <summary>
    /// Flips bits of <paramref name="bits"/> in place using <paramref name="random"/>
    /// and returns the flipped positions in ascending order.
    /// </summary>
    int[] Apply(Span<bool> bits, Random random);
}

/// <summary>
/// Binary symmetric channel: every bit is inverted independently with probability p.
/// </summary>
public sealed class IndependentBitFlipNoise : IChannelNoise
{
    public IndependentBitFlipNoise(double errorProbability)
    {
        if (double.IsNaN(errorProbability) || errorProbability is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(errorProbability),
                errorProbability,
                "Error probability must be in the range [0, 1].");
        }

        ErrorProbability = errorProbability;
    }

    public string Id => NoiseModelIds.Independent;

    public double ErrorProbability { get; }

    public int[] Apply(Span<bool> bits, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);

        var flipped = new List<int>();
        for (var i = 0; i < bits.Length; i++)
        {
            // One random draw per bit, so results depend only on the seed and stream length.
            if (random.NextDouble() < ErrorProbability)
            {
                bits[i] = !bits[i];
                flipped.Add(i);
            }
        }

        return flipped.ToArray();
    }
}

/// <summary>
/// Burst channel: <see cref="BurstCount"/> bursts, each inverting <see cref="BurstLength"/>
/// consecutive bits starting at a uniformly random position. Overlapping bursts are merged
/// (a bit covered by two bursts is inverted once, not restored), and a burst longer than
/// the stream is clamped to the stream length.
/// </summary>
public sealed class BurstNoise : IChannelNoise
{
    public BurstNoise(int burstLength, int burstCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(burstLength);
        ArgumentOutOfRangeException.ThrowIfNegative(burstCount);

        BurstLength = burstLength;
        BurstCount = burstCount;
    }

    public string Id => NoiseModelIds.Burst;

    public int BurstLength { get; }

    public int BurstCount { get; }

    public int[] Apply(Span<bool> bits, Random random)
    {
        ArgumentNullException.ThrowIfNull(random);

        var length = Math.Min(BurstLength, bits.Length);
        if (length == 0 || BurstCount == 0)
        {
            return [];
        }

        var hit = new bool[bits.Length];
        for (var burst = 0; burst < BurstCount; burst++)
        {
            var start = random.Next(0, bits.Length - length + 1);
            Array.Fill(hit, true, start, length);
        }

        var flipped = new List<int>();
        for (var i = 0; i < hit.Length; i++)
        {
            if (hit[i])
            {
                bits[i] = !bits[i];
                flipped.Add(i);
            }
        }

        return flipped.ToArray();
    }
}

/// <summary>Noise model identifiers; values match the API noise model ids used by the frontend.</summary>
public static class NoiseModelIds
{
    public const string Independent = "independent";
    public const string Burst = "burst";
}

public static class ChannelNoise
{
    /// <summary>Creates the noise model selected by the user; unused parameters are ignored.</summary>
    public static IChannelNoise Create(
        string noiseModel,
        double errorProbability,
        int burstLength,
        int burstCount) =>
        noiseModel switch
        {
            NoiseModelIds.Independent => new IndependentBitFlipNoise(errorProbability),
            NoiseModelIds.Burst => new BurstNoise(burstLength, burstCount),
            _ => throw new ArgumentException(
                $"Unsupported noise model '{noiseModel}'.",
                nameof(noiseModel))
        };
}

/// <summary>
/// Deterministic random source for simulations. A missing seed is replaced by a freshly
/// drawn one that is returned to the caller, so every run can be reproduced afterwards.
/// </summary>
public static class SimulationRandom
{
    public static (Random Random, int Seed) Create(int? seed)
    {
        var effectiveSeed = seed ?? Random.Shared.Next();

        // new Random(int) uses the legacy seeded algorithm, whose sequence is stable
        // across .NET versions, unlike the unseeded default implementation.
        return (new Random(effectiveSeed), effectiveSeed);
    }
}
