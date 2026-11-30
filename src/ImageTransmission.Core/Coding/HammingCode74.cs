namespace ImageTransmission.Core.Coding;

/// <summary>
/// Hamming (7,4): encodes 4 information bits into 7 transmitted bits.
/// Codeword layout: index 0..6 = p1 p2 d1 p3 d2 d3 d4.
/// Corrects any single-bit error; miscorrects double-bit errors.
/// </summary>
public sealed class HammingCode74 : IErrorCorrectingCode
{
    public string Id => CodecIds.Hamming74;
    public int MessageLength => 4;
    public int CodewordLength => 7;

    public bool[] Encode(ReadOnlySpan<bool> message)
    {
        if (message.Length != MessageLength)
            throw new ArgumentException($"Expected {MessageLength} bits, got {message.Length}.", nameof(message));

        bool d1 = message[0], d2 = message[1], d3 = message[2], d4 = message[3];

        // Each parity bit covers the positions whose 1-based index has that bit set:
        // p1 (bit 1): positions 1,3,5,7 → indices 0,2,4,6
        // p2 (bit 2): positions 2,3,6,7 → indices 1,2,5,6
        // p3 (bit 4): positions 4,5,6,7 → indices 3,4,5,6
        bool p1 = d1 ^ d2 ^ d4;
        bool p2 = d1 ^ d3 ^ d4;
        bool p3 = d2 ^ d3 ^ d4;

        return [p1, p2, d1, p3, d2, d3, d4];
    }

    public BlockDecodeResult Decode(ReadOnlySpan<bool> received)
    {
        if (received.Length != CodewordLength)
            throw new ArgumentException($"Expected {CodewordLength} bits, got {received.Length}.", nameof(received));

        // Syndrome: each bit is XOR of all positions it covers (including parity bit itself).
        // A non-zero syndrome gives the 1-based position of the error.
        int s1 = Xor(received[0], received[2], received[4], received[6]) ? 1 : 0;
        int s2 = Xor(received[1], received[2], received[5], received[6]) ? 1 : 0;
        int s3 = Xor(received[3], received[4], received[5], received[6]) ? 1 : 0;

        int syndrome = s1 + 2 * s2 + 4 * s3;

        var corrected = received.ToArray();
        int[] correctedIndexes = [];

        if (syndrome != 0)
        {
            int errorIndex = syndrome - 1;
            corrected[errorIndex] = !corrected[errorIndex];
            correctedIndexes = [errorIndex];
        }

        return new BlockDecodeResult(
            [corrected[2], corrected[4], corrected[5], corrected[6]],
            syndrome == 0 ? BlockDecodeStatus.NoErrorDetected : BlockDecodeStatus.Corrected,
            correctedIndexes);
    }

    private static bool Xor(bool a, bool b, bool c, bool d) => a ^ b ^ c ^ d;
}
