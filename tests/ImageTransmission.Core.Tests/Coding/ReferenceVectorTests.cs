using ImageTransmission.Core.Coding;
using ImageTransmission.Core.Tests.TestSupport;

namespace ImageTransmission.Core.Tests.Coding;

public sealed class ReferenceVectorTests
{
    private static readonly int[] DataIndexes = [2, 4, 5, 6];

    private static readonly Lazy<Dictionary<string, Dictionary<string, string>>> Codebooks = new(BuildCodebooks);

    public static TheoryData<string, string> AllMessages
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var codecId in new[] { CodecIds.Hamming74, CodecIds.ExtendedHamming84 })
                for (var message = 0; message < 16; message++)
                    data.Add(codecId, Bits.Format(Bits.FromInt(message, 4)));
            return data;
        }
    }

    public static TheoryData<string, string> AllReceivedWords
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var (codecId, n) in new[] { (CodecIds.Hamming74, 7), (CodecIds.ExtendedHamming84, 8) })
                for (var word = 0; word < 1 << n; word++)
                    data.Add(codecId, Bits.Format(Bits.FromInt(word, n)));
            return data;
        }
    }

    [Fact]
    public void Reference_HasSixteenCodewordsPerCode()
    {
        Assert.Equal(16, Codebooks.Value[CodecIds.Hamming74].Count);
        Assert.Equal(16, Codebooks.Value[CodecIds.ExtendedHamming84].Count);
    }

    [Theory]
    [MemberData(nameof(AllMessages))]
    public void Encode_MatchesReferenceCodeword(string codecId, string message)
    {
        var codec = Codecs.Get(codecId);

        Assert.Equal(Codebooks.Value[codecId][message], Bits.Format(codec.Encode(Bits.Parse(message))));
    }

    [Theory]
    [MemberData(nameof(AllReceivedWords))]
    public void Decode_EveryReceivedWord_MatchesNearestCodeword(string codecId, string received)
    {
        var codec = Codecs.Get(codecId);
        var expected = NearestCodewordDecode(Codebooks.Value[codecId], received);

        var decoded = codec.Decode(Bits.Parse(received));

        Assert.Equal(expected.Status, decoded.Status);
        Assert.Equal(expected.Message, Bits.Format(decoded.Message));
        Assert.Equal(expected.Corrected, decoded.CorrectedBitIndexes.ToArray());
    }

    private static Dictionary<string, Dictionary<string, string>> BuildCodebooks()
    {
        // Column i of H (position i+1) is the binary form of i+1, least significant bit in row 0.
        var kernel = Enumerable.Range(0, 1 << 7)
            .Select(value => Bits.FromInt(value, 7))
            .Where(word => Enumerable.Range(0, 3).All(row =>
                Enumerable.Range(0, 7).Count(i => word[i] && (((i + 1) >> row) & 1) == 1) % 2 == 0))
            .ToArray();

        var hamming74 = kernel.ToDictionary(
            word => Bits.Format(DataIndexes.Select(i => word[i])),
            word => Bits.Format(word));

        var extended84 = hamming74.ToDictionary(
            pair => pair.Key,
            pair => pair.Value + (pair.Value.Count(c => c == '1') % 2));

        return new()
        {
            [CodecIds.Hamming74] = hamming74,
            [CodecIds.ExtendedHamming84] = extended84,
        };
    }

    private static (BlockDecodeStatus Status, string Message, int[] Corrected) NearestCodewordDecode(
        Dictionary<string, string> codebook, string received)
    {
        var ranked = codebook
            .Select(pair => (Message: pair.Key, Codeword: pair.Value,
                Distance: pair.Value.Zip(received).Count(bits => bits.First != bits.Second)))
            .OrderBy(entry => entry.Distance)
            .ToArray();

        var best = ranked.Where(entry => entry.Distance == ranked[0].Distance).ToArray();

        if (best[0].Distance == 0)
            return (BlockDecodeStatus.NoErrorDetected, best[0].Message, []);

        if (best.Length == 1)
        {
            var flipped = Enumerable.Range(0, received.Length)
                .Where(i => received[i] != best[0].Codeword[i])
                .ToArray();
            return (BlockDecodeStatus.Corrected, best[0].Message, flipped);
        }


        return (BlockDecodeStatus.DetectedUncorrectable,
            string.Concat(DataIndexes.Select(i => received[i])), []);
    }
}
