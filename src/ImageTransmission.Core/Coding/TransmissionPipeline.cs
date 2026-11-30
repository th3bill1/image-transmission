namespace ImageTransmission.Core.Coding;

/// <summary>
/// Encodes and decodes a flat bit sequence block by block using an error-correcting code.
/// Pads the input to a multiple of MessageLength before encoding; the caller must trim
/// the decoded output to the original bit count.
/// </summary>
public static class TransmissionPipeline
{
    public static bool[] Encode(ReadOnlySpan<bool> bits, IErrorCorrectingCode codec)
    {
        int k = codec.MessageLength;
        int blocks = (bits.Length + k - 1) / k;
        var padded = new bool[blocks * k];
        bits.CopyTo(padded);

        var encoded = new bool[blocks * codec.CodewordLength];
        for (int i = 0; i < blocks; i++)
            codec.Encode(padded.AsSpan(i * k, k)).CopyTo(encoded, i * codec.CodewordLength);

        return encoded;
    }

    public static bool[] Decode(ReadOnlySpan<bool> encoded, IErrorCorrectingCode codec)
    {
        int n = codec.CodewordLength, k = codec.MessageLength;
        int blocks = encoded.Length / n;
        var decoded = new bool[blocks * k];

        for (int i = 0; i < blocks; i++)
        {
            var result = codec.Decode(encoded.Slice(i * n, n));
            result.Message.CopyTo(decoded, i * k);
        }

        return decoded;
    }
}
