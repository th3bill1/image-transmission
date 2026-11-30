namespace ImageTransmission.Core.Coding;

/// <summary>
/// Extended Hamming (8,4) / SECDED: Hamming (7,4) codeword extended with an overall parity bit.
/// Codeword layout: index 0..6 = Hamming (7,4) codeword, index 7 = overall parity p0.
///
/// Decoding decision table (syndrome = Hamming syndrome on bits 0-6, P = XOR of all 8 bits):
///   syndrome = 0, P = 0  → no error
///   syndrome = 0, P = 1  → error in p0 (index 7), correctable
///   syndrome ≠ 0, P = 1  → single-bit error in positions 0-6, correctable
///   syndrome ≠ 0, P = 0  → double-bit error, detected but uncorrectable
/// </summary>
public sealed class ExtendedHammingCode84 : IErrorCorrectingCode
{
    private static readonly HammingCode74 Inner = new();

    public string Id => CodecIds.ExtendedHamming84;
    public int MessageLength => 4;
    public int CodewordLength => 8;

    public bool[] Encode(ReadOnlySpan<bool> message)
    {
        if (message.Length != MessageLength)
            throw new ArgumentException($"Expected {MessageLength} bits, got {message.Length}.", nameof(message));

        var hamming = Inner.Encode(message);
        bool p0 = hamming.Aggregate(false, (acc, b) => acc ^ b);
        return [..hamming, p0];
    }

    public BlockDecodeResult Decode(ReadOnlySpan<bool> received)
    {
        if (received.Length != CodewordLength)
            throw new ArgumentException($"Expected {CodewordLength} bits, got {received.Length}.", nameof(received));

        int s1 = Xor(received[0], received[2], received[4], received[6]) ? 1 : 0;
        int s2 = Xor(received[1], received[2], received[5], received[6]) ? 1 : 0;
        int s3 = Xor(received[3], received[4], received[5], received[6]) ? 1 : 0;
        int syndrome = s1 + 2 * s2 + 4 * s3;

        bool overallParity = false;
        for (int i = 0; i < CodewordLength; i++)
            overallParity ^= received[i];

        var corrected = received.ToArray();
        int[] correctedIndexes = [];
        BlockDecodeStatus status;

        if (syndrome == 0 && !overallParity)
        {
            status = BlockDecodeStatus.NoErrorDetected;
        }
        else if (syndrome == 0 && overallParity)
        {
            corrected[7] = !corrected[7];
            correctedIndexes = [7];
            status = BlockDecodeStatus.Corrected;
        }
        else if (syndrome != 0 && overallParity)
        {
            int errorIndex = syndrome - 1;
            corrected[errorIndex] = !corrected[errorIndex];
            correctedIndexes = [errorIndex];
            status = BlockDecodeStatus.Corrected;
        }
        else
        {
            // syndrome != 0, P = 0 → double-bit error detected
            status = BlockDecodeStatus.DetectedUncorrectable;
        }

        return new BlockDecodeResult(
            [corrected[2], corrected[4], corrected[5], corrected[6]],
            status,
            correctedIndexes);
    }

    private static bool Xor(bool a, bool b, bool c, bool d) => a ^ b ^ c ^ d;
}
