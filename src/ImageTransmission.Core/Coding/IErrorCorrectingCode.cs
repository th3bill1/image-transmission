namespace ImageTransmission.Core.Coding;

// PROPOSAL — to be agreed with the codec owner (see docs/hamming-codes.md).
// Bits are represented as bool values; index 0 is the first transmitted bit.

/// <summary>
/// A block code that maps <see cref="MessageLength"/> information bits
/// to <see cref="CodewordLength"/> transmitted bits.
/// </summary>
public interface IErrorCorrectingCode
{
    /// <summary>Codec identifier, one of <see cref="CodecIds"/>.</summary>
    string Id { get; }

    /// <summary>Number of information bits per block (k).</summary>
    int MessageLength { get; }

    /// <summary>Number of transmitted bits per block (n).</summary>
    int CodewordLength { get; }

    /// <summary>Encodes exactly <see cref="MessageLength"/> bits into a codeword.</summary>
    bool[] Encode(ReadOnlySpan<bool> message);

    /// <summary>Decodes exactly <see cref="CodewordLength"/> received bits.</summary>
    BlockDecodeResult Decode(ReadOnlySpan<bool> received);
}

/// <summary>
/// What the decoder concluded about one block. The decoder can only report what it
/// observed: a block reported as <see cref="NoErrorDetected"/> or <see cref="Corrected"/>
/// may still decode to a wrong message when more errors occurred than the code handles.
/// </summary>
public enum BlockDecodeStatus
{
    /// <summary>Syndrome was zero; the received word was accepted as-is.</summary>
    NoErrorDetected,

    /// <summary>The decoder flipped one or more bits it believed to be wrong.</summary>
    Corrected,

    /// <summary>An error was detected but could not be corrected (e.g. a double error in SECDED).</summary>
    DetectedUncorrectable
}

/// <param name="Message">Decoded information bits (length = MessageLength).</param>
/// <param name="Status">Decoder verdict for this block.</param>
/// <param name="CorrectedBitIndexes">0-based codeword indexes flipped by the decoder; empty unless <see cref="BlockDecodeStatus.Corrected"/>.</param>
public sealed record BlockDecodeResult(
    bool[] Message,
    BlockDecodeStatus Status,
    IReadOnlyList<int> CorrectedBitIndexes);

/// <summary>Codec identifiers; values match the API codec ids used by the frontend.</summary>
public static class CodecIds
{
    public const string Uncoded = "uncoded";
    public const string Hamming74 = "hamming74";
    public const string ExtendedHamming84 = "extended-hamming84";
    public const string Bch = "bch";
}
