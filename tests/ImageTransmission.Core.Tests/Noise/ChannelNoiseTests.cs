using ImageTransmission.Core.Noise;
using ImageTransmission.Core.Tests.TestSupport;

namespace ImageTransmission.Core.Tests.Noise;

public sealed class IndependentBitFlipNoiseTests
{
    [Fact]
    public void ZeroProbability_ChangesNothing()
    {
        var bits = RandomBits(1_000, seed: 1);
        var original = (bool[])bits.Clone();

        var flipped = new IndependentBitFlipNoise(0).Apply(bits, new Random(7));

        Assert.Empty(flipped);
        Assert.Equal(original, bits);
    }

    [Fact]
    public void ProbabilityOne_FlipsEveryBit()
    {
        var bits = RandomBits(1_000, seed: 1);
        var original = (bool[])bits.Clone();

        var flipped = new IndependentBitFlipNoise(1).Apply(bits, new Random(7));

        Assert.Equal(Enumerable.Range(0, bits.Length), flipped);
        Assert.Equal(bits.Length, Bits.Distance(original, bits));
    }

    [Fact]
    public void ReturnedPositions_MatchActualChanges()
    {
        var bits = RandomBits(5_000, seed: 2);
        var original = (bool[])bits.Clone();

        var flipped = new IndependentBitFlipNoise(0.05).Apply(bits, new Random(3));

        var changed = Enumerable.Range(0, bits.Length).Where(i => bits[i] != original[i]);
        Assert.Equal(changed, flipped);
    }

    [Fact]
    public void SameSeed_GivesSameErrors()
    {
        var first = new IndependentBitFlipNoise(0.1).Apply(new bool[10_000], new Random(42));
        var second = new IndependentBitFlipNoise(0.1).Apply(new bool[10_000], new Random(42));

        Assert.Equal(first, second);
    }

    [Fact]
    public void DifferentSeeds_GiveDifferentErrors()
    {
        var first = new IndependentBitFlipNoise(0.1).Apply(new bool[10_000], new Random(1));
        var second = new IndependentBitFlipNoise(0.1).Apply(new bool[10_000], new Random(2));

        Assert.NotEqual(first, second);
    }

    [Theory]
    [InlineData(0.01)]
    [InlineData(0.1)]
    [InlineData(0.5)]
    public void ObservedErrorRate_IsCloseToProbability(double probability)
    {
        const int length = 200_000;

        var flipped = new IndependentBitFlipNoise(probability).Apply(new bool[length], new Random(123));

        // Binomial: allow 6 standard deviations so the test is effectively never flaky.
        var expected = length * probability;
        var tolerance = 6 * Math.Sqrt(length * probability * (1 - probability));
        Assert.InRange(flipped.Length, expected - tolerance, expected + tolerance);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    public void RejectsInvalidProbability(double probability)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new IndependentBitFlipNoise(probability));
    }

    internal static bool[] RandomBits(int length, int seed)
    {
        var random = new Random(seed);
        return Enumerable.Range(0, length).Select(_ => random.Next(2) == 1).ToArray();
    }
}

public sealed class BurstNoiseTests
{
    [Fact]
    public void SingleBurst_FlipsExactlyBurstLengthConsecutiveBits()
    {
        var bits = new bool[1_000];

        var flipped = new BurstNoise(burstLength: 16, burstCount: 1).Apply(bits, new Random(5));

        Assert.Equal(16, flipped.Length);
        Assert.Equal(Enumerable.Range(flipped[0], 16), flipped);
        Assert.Equal(16, bits.Count(bit => bit));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(8, 10)]
    [InlineData(32, 50)]
    public void EveryCorruptedRun_IsAtLeastOneBurstLong(int burstLength, int burstCount)
    {
        var flipped = new BurstNoise(burstLength, burstCount).Apply(new bool[2_000], new Random(9));

        Assert.InRange(flipped.Length, burstLength, burstLength * burstCount);
        foreach (var run in Runs(flipped))
        {
            Assert.True(run >= burstLength, $"Run of {run} bits is shorter than burst length {burstLength}.");
        }
    }

    [Fact]
    public void OverlappingBursts_DoNotCancelOut()
    {
        // Stream as long as the burst: every burst covers every bit.
        var bits = new bool[10];

        var flipped = new BurstNoise(burstLength: 10, burstCount: 2).Apply(bits, new Random(1));

        Assert.Equal(10, flipped.Length);
        Assert.All(bits, bit => Assert.True(bit));
    }

    [Fact]
    public void BurstLongerThanStream_IsClampedToWholeStream()
    {
        var bits = new bool[5];

        var flipped = new BurstNoise(burstLength: 100, burstCount: 1).Apply(bits, new Random(1));

        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, flipped);
    }

    [Theory]
    [InlineData(0, 5, 100)]
    [InlineData(5, 0, 100)]
    [InlineData(5, 5, 0)]
    public void NothingToCorrupt_ChangesNothing(int burstLength, int burstCount, int streamLength)
    {
        var bits = new bool[streamLength];

        var flipped = new BurstNoise(burstLength, burstCount).Apply(bits, new Random(1));

        Assert.Empty(flipped);
        Assert.DoesNotContain(true, bits);
    }

    [Fact]
    public void SameSeed_GivesSameBursts()
    {
        var first = new BurstNoise(12, 20).Apply(new bool[5_000], new Random(42));
        var second = new BurstNoise(12, 20).Apply(new bool[5_000], new Random(42));

        Assert.Equal(first, second);
    }

    [Fact]
    public void BurstsCanReachBothEndsOfStream()
    {
        var starts = new HashSet<int>();
        var random = new Random(0);
        for (var i = 0; i < 2_000; i++)
        {
            starts.Add(new BurstNoise(4, 1).Apply(new bool[10], random)[0]);
        }

        // Valid starts for length 4 in a 10-bit stream are 0..6.
        Assert.Equal(Enumerable.Range(0, 7), starts.Order());
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(1, -1)]
    public void RejectsNegativeParameters(int burstLength, int burstCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new BurstNoise(burstLength, burstCount));
    }

    private static IEnumerable<int> Runs(int[] sortedPositions)
    {
        var length = 0;
        for (var i = 0; i < sortedPositions.Length; i++)
        {
            length = i > 0 && sortedPositions[i] == sortedPositions[i - 1] + 1 ? length + 1 : 1;
            var runEnds = i == sortedPositions.Length - 1 || sortedPositions[i + 1] != sortedPositions[i] + 1;
            if (runEnds)
            {
                yield return length;
            }
        }
    }
}

public sealed class ChannelNoiseFactoryTests
{
    [Fact]
    public void CreatesIndependentNoise()
    {
        var noise = Create(NoiseModelIds.Independent);

        var independent = Assert.IsType<IndependentBitFlipNoise>(noise);
        Assert.Equal(0.02, independent.ErrorProbability);
    }

    [Fact]
    public void CreatesBurstNoise()
    {
        var noise = Create(NoiseModelIds.Burst);

        var burst = Assert.IsType<BurstNoise>(noise);
        Assert.Equal(16, burst.BurstLength);
        Assert.Equal(3, burst.BurstCount);
    }

    [Fact]
    public void RejectsUnknownModel()
    {
        Assert.Throws<ArgumentException>(() => Create("gaussian"));
    }

    [Fact]
    public void ExplicitSeed_IsKept_AndReproducible()
    {
        var (first, seed) = SimulationRandom.Create(1234);
        var (second, _) = SimulationRandom.Create(1234);

        Assert.Equal(1234, seed);
        Assert.Equal(first.Next(), second.Next());
    }

    [Fact]
    public void MissingSeed_IsGenerated_AndReproducible()
    {
        var (first, seed) = SimulationRandom.Create(null);
        var (replay, _) = SimulationRandom.Create(seed);

        var original = new IndependentBitFlipNoise(0.1).Apply(new bool[1_000], first);
        var replayed = new IndependentBitFlipNoise(0.1).Apply(new bool[1_000], replay);

        Assert.Equal(original, replayed);
    }

    private static IChannelNoise Create(string noiseModel) =>
        ChannelNoise.Create(noiseModel, errorProbability: 0.02, burstLength: 16, burstCount: 3);
}
