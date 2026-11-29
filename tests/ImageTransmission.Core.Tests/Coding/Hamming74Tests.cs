using ImageTransmission.Core.Coding;
using ImageTransmission.Core.Tests.TestSupport;

namespace ImageTransmission.Core.Tests.Coding;

/// <summary>
/// Exhaustive verification of Hamming (7,4). Codeword layout (docs/hamming-codes.md):
/// index 0..6 = positions 1..7 = p1 p2 d1 p3 d2 d3 d4.
/// </summary>
public sealed class Hamming74Tests
{
    private static IErrorCorrectingCode Codec => Codecs.Get(CodecIds.Hamming74);

    public static TheoryData<int, int[]> SingleErrors => Codecs.MessagesWithErrors(7, 1);

    public static TheoryData<int, int[]> DoubleErrors => Codecs.MessagesWithErrors(7, 2);

    [Fact]
    public void HasBlockSizes_4_And_7()
    {
        Assert.Equal(4, Codec.MessageLength);
        Assert.Equal(7, Codec.CodewordLength);
    }

    [Theory]
    [InlineData("0000", "0000000")]
    [InlineData("0001", "1101001")]
    [InlineData("0010", "0101010")]
    [InlineData("0011", "1000011")]
    [InlineData("0100", "1001100")]
    [InlineData("0101", "0100101")]
    [InlineData("0110", "1100110")]
    [InlineData("0111", "0001111")]
    [InlineData("1000", "1110000")]
    [InlineData("1001", "0011001")]
    [InlineData("1010", "1011010")]
    [InlineData("1011", "0110011")]
    [InlineData("1100", "0111100")]
    [InlineData("1101", "1010101")]
    [InlineData("1110", "0010110")]
    [InlineData("1111", "1111111")]
    public void AllSixteenMessages_EncodeToReferenceCodeword_AndDecodeWithoutError(string message, string codeword)
    {
        var encoded = Codec.Encode(Bits.Parse(message));
        Assert.Equal(codeword, Bits.Format(encoded));

        var decoded = Codec.Decode(encoded);
        Assert.Equal(message, Bits.Format(decoded.Message));
        Assert.Equal(BlockDecodeStatus.NoErrorDetected, decoded.Status);
        Assert.Empty(decoded.CorrectedBitIndexes);
    }

    [Theory]
    [MemberData(nameof(SingleErrors))]
    public void EverySingleBitError_InEveryMessage_IsCorrected(int message, int[] errors)
    {
        var original = Bits.FromInt(message, 4);
        var received = Bits.Flip(Codec.Encode(original), errors);

        var decoded = Codec.Decode(received);

        Assert.Equal(Bits.Format(original), Bits.Format(decoded.Message));
        Assert.Equal(BlockDecodeStatus.Corrected, decoded.Status);
        Assert.Equal(errors, decoded.CorrectedBitIndexes.ToArray());
    }

    /// <summary>
    /// Limitation: Hamming (7,4) cannot detect double errors. The syndrome points at a third
    /// bit, the decoder "corrects" it and returns a different, wrong message.
    /// </summary>
    [Theory]
    [MemberData(nameof(DoubleErrors))]
    public void EveryDoubleBitError_IsMiscorrected_ToWrongMessage(int message, int[] errors)
    {
        var original = Bits.FromInt(message, 4);
        var received = Bits.Flip(Codec.Encode(original), errors);

        var decoded = Codec.Decode(received);

        Assert.Equal(BlockDecodeStatus.Corrected, decoded.Status);
        Assert.NotEqual(Bits.Format(original), Bits.Format(decoded.Message));
    }

    [Fact]
    public void MinimumDistance_IsThree()
    {
        var codewords = Enumerable.Range(0, 16)
            .Select(message => Codec.Encode(Bits.FromInt(message, 4)))
            .ToArray();

        var minimum = Codecs.Combinations(16, 2)
            .Min(pair => Bits.Distance(codewords[pair[0]], codewords[pair[1]]));

        Assert.Equal(3, minimum);
    }

    [Fact]
    public void PixelFromProjectDescription_150_IsSplitIntoTwoCodewords()
    {
        // 150 = 1001 0110 -> high nibble first.
        Assert.Equal("0011001", Bits.Format(Codec.Encode(Bits.Parse("1001"))));
        Assert.Equal("1100110", Bits.Format(Codec.Encode(Bits.Parse("0110"))));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    public void Encode_RejectsWrongMessageLength(int length)
    {
        Assert.ThrowsAny<ArgumentException>(() => Codec.Encode(new bool[length]));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(8)]
    public void Decode_RejectsWrongCodewordLength(int length)
    {
        Assert.ThrowsAny<ArgumentException>(() => Codec.Decode(new bool[length]));
    }
}
