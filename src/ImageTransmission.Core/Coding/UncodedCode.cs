namespace ImageTransmission.Core.Coding;

/// <summary>
/// Baseline "code" without redundancy: one 8-bit pixel per block, transmitted unchanged.
/// It can neither detect nor correct errors, so every block is reported as
/// <see cref="BlockDecodeStatus.NoErrorDetected"/> even when bits were flipped.
/// </summary>
public sealed class UncodedCode : IErrorCorrectingCode
{
    public const int BlockLength = 8;

    public string Id => CodecIds.Uncoded;

    public int MessageLength => BlockLength;

    public int CodewordLength => BlockLength;

    public bool[] Encode(ReadOnlySpan<bool> message)
    {
        EnsureLength(message, nameof(message));
        return message.ToArray();
    }

    public BlockDecodeResult Decode(ReadOnlySpan<bool> received)
    {
        EnsureLength(received, nameof(received));
        return new BlockDecodeResult(received.ToArray(), BlockDecodeStatus.NoErrorDetected, []);
    }

    private static void EnsureLength(ReadOnlySpan<bool> bits, string parameterName)
    {
        if (bits.Length != BlockLength)
        {
            throw new ArgumentException(
                $"Expected {BlockLength} bits, got {bits.Length}.",
                parameterName);
        }
    }
}
