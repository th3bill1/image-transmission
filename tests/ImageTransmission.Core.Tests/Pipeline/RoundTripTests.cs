using ImageTransmission.Core.Coding;
using ImageTransmission.Core.Tests.TestSupport;

namespace ImageTransmission.Core.Tests.Pipeline;

/// <summary>
/// Verifies lossless image round-trips through the transmission pipeline with no channel noise.
/// </summary>
public sealed class RoundTripTests
{
    public static TheoryData<string> CodecIds =>
    [
        ImageTransmission.Core.Coding.CodecIds.Uncoded,
        ImageTransmission.Core.Coding.CodecIds.Hamming74,
    ];

    [Theory]
    [MemberData(nameof(CodecIds))]
    public void SinglePixel_RoundTrip_IsLossless(string codecId)
    {
        var codec = Codecs.Get(codecId);

        for (int value = 0; value <= 255; value++)
        {
            var pixels = new byte[] { (byte)value };
            var reconstructed = Roundtrip(pixels, codec);
            Assert.Equal(pixels, reconstructed);
        }
    }

    [Theory]
    [MemberData(nameof(CodecIds))]
    public void MultiplePixels_RoundTrip_IsLossless(string codecId)
    {
        var codec = Codecs.Get(codecId);
        var pixels = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();

        var reconstructed = Roundtrip(pixels, codec);

        Assert.Equal(pixels, reconstructed);
    }

    [Theory]
    [MemberData(nameof(CodecIds))]
    public void ImageLikeGrid_RoundTrip_IsLossless(string codecId)
    {
        var codec = Codecs.Get(codecId);

        // Simulate a 16x16 grayscale image with varying pixel values
        var pixels = Enumerable.Range(0, 256)
            .Select(i => (byte)((i * 37 + 13) % 256))
            .ToArray();

        var reconstructed = Roundtrip(pixels, codec);

        Assert.Equal(pixels, reconstructed);
    }

    [Fact]
    public void PixelConverter_ToBits_AndBack_IsLossless()
    {
        var pixels = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();

        var bits = PixelConverter.ToBits(pixels);
        var reconstructed = PixelConverter.ToPixels(bits, pixels.Length);

        Assert.Equal(pixels, reconstructed);
    }

    [Theory]
    [InlineData(0,   "00000000")]
    [InlineData(1,   "00000001")]
    [InlineData(128, "10000000")]
    [InlineData(150, "10010110")]
    [InlineData(255, "11111111")]
    public void PixelConverter_KnownValues_ProduceCorrectBits(byte pixel, string expectedBits)
    {
        var bits = PixelConverter.ToBits(new[] { pixel });
        var actual = string.Concat(bits.Select(b => b ? '1' : '0'));
        Assert.Equal(expectedBits, actual);
    }

    private static byte[] Roundtrip(byte[] pixels, IErrorCorrectingCode codec)
    {
        var bits = PixelConverter.ToBits(pixels);
        var encoded = TransmissionPipeline.Encode(bits, codec);
        var decoded = TransmissionPipeline.Decode(encoded, codec);
        return PixelConverter.ToPixels(decoded, pixels.Length);
    }
}
