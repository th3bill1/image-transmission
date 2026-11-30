namespace ImageTransmission.Core.Coding;

/// <summary>
/// Lossless conversion between 8-bit grayscale pixel values and a flat bit sequence.
/// Bit order: MSB first within each byte (bit 7 of pixel[0] is bits[0]).
/// </summary>
public static class PixelConverter
{
    public static bool[] ToBits(ReadOnlySpan<byte> pixels)
    {
        var bits = new bool[pixels.Length * 8];
        for (int i = 0; i < pixels.Length; i++)
            for (int b = 0; b < 8; b++)
                bits[i * 8 + b] = ((pixels[i] >> (7 - b)) & 1) == 1;
        return bits;
    }

    public static byte[] ToPixels(ReadOnlySpan<bool> bits, int pixelCount)
    {
        var pixels = new byte[pixelCount];
        for (int i = 0; i < pixelCount; i++)
        {
            byte val = 0;
            for (int b = 0; b < 8; b++)
            {
                int idx = i * 8 + b;
                if (idx < bits.Length && bits[idx])
                    val |= (byte)(1 << (7 - b));
            }
            pixels[i] = val;
        }
        return pixels;
    }
}
