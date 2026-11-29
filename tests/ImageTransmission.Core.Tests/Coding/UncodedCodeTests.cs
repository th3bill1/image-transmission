using ImageTransmission.Core.Coding;
using ImageTransmission.Core.Tests.TestSupport;

namespace ImageTransmission.Core.Tests.Coding;

public sealed class UncodedCodeTests
{
    private readonly UncodedCode codec = new();

    [Fact]
    public void HasNoRedundancy()
    {
        Assert.Equal(CodecIds.Uncoded, codec.Id);
        Assert.Equal(8, codec.MessageLength);
        Assert.Equal(8, codec.CodewordLength);
    }

    [Fact]
    public void EveryPixelValue_RoundTripsUnchanged()
    {
        for (var pixel = 0; pixel <= 255; pixel++)
        {
            var bits = Bits.FromInt(pixel, 8);

            var encoded = codec.Encode(bits);
            var decoded = codec.Decode(encoded);

            Assert.Equal(bits, encoded);
            Assert.Equal(bits, decoded.Message);
            Assert.Equal(BlockDecodeStatus.NoErrorDetected, decoded.Status);
        }
    }

    [Fact]
    public void FlippedBit_PassesThroughUndetected()
    {
        var received = Bits.Flip(Bits.FromInt(150, 8), 0);

        var decoded = codec.Decode(received);

        Assert.Equal("00010110", Bits.Format(decoded.Message));
        Assert.Equal(BlockDecodeStatus.NoErrorDetected, decoded.Status);
    }

    [Fact]
    public void Encode_DoesNotAliasInput()
    {
        var bits = Bits.FromInt(1, 8);

        var encoded = codec.Encode(bits);
        bits[7] = false;

        Assert.True(encoded[7]);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(9)]
    public void RejectsWrongBlockLength(int length)
    {
        Assert.Throws<ArgumentException>(() => codec.Encode(new bool[length]));
        Assert.Throws<ArgumentException>(() => codec.Decode(new bool[length]));
    }
}
