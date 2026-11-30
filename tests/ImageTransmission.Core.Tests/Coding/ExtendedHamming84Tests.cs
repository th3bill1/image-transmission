using ImageTransmission.Core.Coding;
using ImageTransmission.Core.Tests.TestSupport;

namespace ImageTransmission.Core.Tests.Coding;

/// <summary>
/// Exhaustive verification of extended Hamming (8,4) / SECDED. Codeword layout
/// (docs/hamming-codes.md): index 0..6 = Hamming (7,4) codeword, index 7 = overall parity p0.
/// </summary>
public sealed class ExtendedHamming84Tests
{
    private const int OverallParityIndex = 7;

    private static IErrorCorrectingCode Codec => Codecs.Get(CodecIds.ExtendedHamming84);

    public static TheoryData<int, int[]> SingleErrors => Codecs.MessagesWithErrors(8, 1);

    public static TheoryData<int, int[]> DoubleErrors => Codecs.MessagesWithErrors(8, 2);

    public static TheoryData<int, int[]> TripleErrors => Codecs.MessagesWithErrors(8, 3);

    [Fact]
    public void HasBlockSizes_4_And_8()
    {
        Assert.Equal(4, Codec.MessageLength);
        Assert.Equal(8, Codec.CodewordLength);
    }

    [Theory]
    [InlineData("0000", "00000000")]
    [InlineData("0001", "11010010")]
    [InlineData("0010", "01010101")]
    [InlineData("0011", "10000111")]
    [InlineData("0100", "10011001")]
    [InlineData("0101", "01001011")]
    [InlineData("0110", "11001100")]
    [InlineData("0111", "00011110")]
    [InlineData("1000", "11100001")]
    [InlineData("1001", "00110011")]
    [InlineData("1010", "10110100")]
    [InlineData("1011", "01100110")]
    [InlineData("1100", "01111000")]
    [InlineData("1101", "10101010")]
    [InlineData("1110", "00101101")]
    [InlineData("1111", "11111111")]
    public void AllSixteenMessages_EncodeToReferenceCodeword_AndDecodeWithoutError(string message, string codeword)
    {
        var encoded = Codec.Encode(Bits.Parse(message));
        Assert.Equal(codeword, Bits.Format(encoded));
        Assert.True(encoded.Count(bit => bit) % 2 == 0, "Every codeword must have even weight.");

        var decoded = Codec.Decode(encoded);
        Assert.Equal(message, Bits.Format(decoded.Message));
        Assert.Equal(BlockDecodeStatus.NoErrorDetected, decoded.Status);
        Assert.Empty(decoded.CorrectedBitIndexes);
    }

    [Theory]
    [MemberData(nameof(SingleErrors))]
    public void EverySingleBitError_IncludingOverallParity_IsCorrected(int message, int[] errors)
    {
        var original = Bits.FromInt(message, 4);
        var received = Bits.Flip(Codec.Encode(original), errors);

        var decoded = Codec.Decode(received);

        Assert.Equal(Bits.Format(original), Bits.Format(decoded.Message));
        Assert.Equal(BlockDecodeStatus.Corrected, decoded.Status);
        Assert.Equal(errors, decoded.CorrectedBitIndexes.ToArray());
    }

    [Fact]
    public void ErrorInOverallParityBit_IsReportedAtIndexSeven()
    {
        var original = Bits.Parse("1011");
        var received = Bits.Flip(Codec.Encode(original), OverallParityIndex);

        var decoded = Codec.Decode(received);

        Assert.Equal("1011", Bits.Format(decoded.Message));
        Assert.Equal(new[] { OverallParityIndex }, decoded.CorrectedBitIndexes.ToArray());
    }

    [Theory]
    [MemberData(nameof(DoubleErrors))]
    public void EveryDoubleBitError_IsDetected_AndNotCorrected(int message, int[] errors)
    {
        var received = Bits.Flip(Codec.Encode(Bits.FromInt(message, 4)), errors);

        var decoded = Codec.Decode(received);

        Assert.Equal(BlockDecodeStatus.DetectedUncorrectable, decoded.Status);
        Assert.Empty(decoded.CorrectedBitIndexes);
        Assert.Equal(4, decoded.Message.Length);
    }

    /// <summary>
    /// Limitation: SECDED does not detect triple errors. Overall parity is odd, so the
    /// decoder treats the block as a single error and returns a wrong message labelled
    /// "corrected". The UI must not present such blocks as detected.
    /// </summary>
    [Theory]
    [MemberData(nameof(TripleErrors))]
    public void EveryTripleBitError_IsMiscorrected_NotDetected(int message, int[] errors)
    {
        var original = Bits.FromInt(message, 4);
        var received = Bits.Flip(Codec.Encode(original), errors);

        var decoded = Codec.Decode(received);

        Assert.Equal(BlockDecodeStatus.Corrected, decoded.Status);
        Assert.NotEqual(Bits.Format(original), Bits.Format(decoded.Message));
    }

    [Fact]
    public void MinimumDistance_IsFour()
    {
        var codewords = Enumerable.Range(0, 16)
            .Select(message => Codec.Encode(Bits.FromInt(message, 4)))
            .ToArray();

        var minimum = Codecs.Combinations(16, 2)
            .Min(pair => Bits.Distance(codewords[pair[0]], codewords[pair[1]]));

        Assert.Equal(4, minimum);
    }

    [Fact]
    public void FirstSevenBits_AreTheHamming74Codeword()
    {
        var hamming74 = Codecs.Get(CodecIds.Hamming74);

        for (var message = 0; message < 16; message++)
        {
            var bits = Bits.FromInt(message, 4);
            Assert.Equal(
                Bits.Format(hamming74.Encode(bits)),
                Bits.Format(Codec.Encode(bits).Take(7)));
        }
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    public void Encode_RejectsWrongMessageLength(int length)
    {
        Assert.ThrowsAny<ArgumentException>(() => Codec.Encode(new bool[length]));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(9)]
    public void Decode_RejectsWrongCodewordLength(int length)
    {
        Assert.ThrowsAny<ArgumentException>(() => Codec.Decode(new bool[length]));
    }
}
