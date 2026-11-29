using System.Collections.Concurrent;
using ImageTransmission.Application;
using ImageTransmission.Core;
using ImageTransmission.Core.Coding;
using ImageTransmission.Core.Noise;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace ImageTransmission.Infrastructure;

public sealed class SimulationService : ISimulationService
{
    private readonly ConcurrentDictionary<Guid, SimulationResult> results = new();
    private readonly ConcurrentDictionary<Guid, IReadOnlyDictionary<string, byte[]>> images = new();

    private static readonly IReadOnlyDictionary<string, IErrorCorrectingCode> Codecs =
        new Dictionary<string, IErrorCorrectingCode>
        {
            [CodecIds.Uncoded] = new UncodedCode(),
            [CodecIds.Hamming74] = new HammingCode74(),
        };

    public async Task<SimulationResult> RunAsync(
        SimulationRequest request,
        Stream image,
        CancellationToken cancellationToken = default)
    {
        var result = await CreateResultAsync(request, image, cancellationToken);
        results[result.Id] = result;
        return result;
    }

    public Task<SimulationResult?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(results.TryGetValue(id, out var result) ? result : null);

    public Task<(byte[] Content, string ContentType)?> GetImageAsync(
        Guid id,
        string variant,
        CancellationToken cancellationToken = default)
    {
        if (!images.TryGetValue(id, out var artifacts) || !artifacts.TryGetValue(variant, out var content))
            return Task.FromResult<(byte[] Content, string ContentType)?>(null);
        return Task.FromResult<(byte[] Content, string ContentType)?>((content, "image/png"));
    }

    private async Task<SimulationResult> CreateResultAsync(
        SimulationRequest request,
        Stream source,
        CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid();
        var config = request.Configuration;

        using var img = await Image.LoadAsync<Rgba32>(source, cancellationToken);
        img.Mutate(ctx => ctx.Grayscale());
        int width = img.Width, height = img.Height;
        var pixels = ExtractGrayscaleBytes(img);

        var codec = Codecs.GetValueOrDefault(config.Codec) ?? Codecs[CodecIds.Uncoded];
        var noise = ChannelNoise.Create(config.NoiseModel, config.ErrorProbability, config.BurstLength, config.BurstCount);

        var originalBits = PixelsToBits(pixels);

        // Uncorrected: raw pixel bits through noise, no encoding
        var (rawRandom, _) = SimulationRandom.Create(config.RandomSeed);
        var rawNoisy = (bool[])originalBits.Clone();
        noise.Apply(rawNoisy, rawRandom);
        var uncorrectedPixels = BitsToPixels(rawNoisy, pixels.Length);

        // Decoded: encode → noise → decode with error correction
        var encoded = EncodeAll(originalBits, codec);
        var (codecRandom, _) = SimulationRandom.Create(config.RandomSeed);
        var noisy = (bool[])encoded.Clone();
        noise.Apply(noisy, codecRandom);
        var (decodedBits, regions, corrected, uncorrectable) = DecodeAll(noisy, codec, width);
        var decodedPixels = BitsToPixels(decodedBits, pixels.Length);

        int redundantBits = encoded.Length - originalBits.Length;
        double incorrectPct = pixels.Zip(decodedPixels).Count(p => p.First != p.Second) * 100.0 / pixels.Length;
        double mae = pixels.Zip(decodedPixels).Average(p => Math.Abs((double)p.First - p.Second));

        var artifactImages = new Dictionary<string, byte[]>
        {
            ["original"] = await BuildPngAsync(pixels, width, height, cancellationToken),
            ["uncorrected"] = await BuildPngAsync(uncorrectedPixels, width, height, cancellationToken),
            ["decoded"] = await BuildPngAsync(decodedPixels, width, height, cancellationToken),
        };
        images[id] = artifactImages;

        return new SimulationResult(
            id,
            "completed",
            $"/api/simulations/{id}/images/original",
            $"/api/simulations/{id}/images/uncorrected",
            $"/api/simulations/{id}/images/decoded",
            new SimulationMetrics(
                OriginalBitCount: originalBits.Length,
                TransmittedBitCount: encoded.Length,
                RedundantBitCount: redundantBits,
                IncorrectPixelPercentage: incorrectPct,
                MeanAbsoluteBrightnessError: mae,
                CodingOverheadPercentage: originalBits.Length == 0 ? 0 : redundantBits * 100.0 / originalBits.Length,
                CorrectedBlockCount: corrected,
                UncorrectableBlockCount: uncorrectable),
            regions.Where(r => r.Status == ErrorStatuses.Uncorrectable).Select(r => r.BlockIndex).ToArray(),
            regions);
    }

    private static byte[] ExtractGrayscaleBytes(Image<Rgba32> image)
    {
        var pixels = new byte[image.Width * image.Height];
        image.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (int x = 0; x < row.Length; x++)
                    pixels[y * image.Width + x] = row[x].R;
            }
        });
        return pixels;
    }

    private static bool[] PixelsToBits(byte[] pixels)
    {
        var bits = new bool[pixels.Length * 8];
        for (int i = 0; i < pixels.Length; i++)
            for (int b = 0; b < 8; b++)
                bits[i * 8 + b] = ((pixels[i] >> (7 - b)) & 1) == 1;
        return bits;
    }

    private static byte[] BitsToPixels(bool[] bits, int pixelCount)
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

    private static bool[] EncodeAll(bool[] bits, IErrorCorrectingCode codec)
    {
        int k = codec.MessageLength;
        int blocks = (bits.Length + k - 1) / k;
        var padded = new bool[blocks * k];
        bits.CopyTo(padded, 0);

        var encoded = new bool[blocks * codec.CodewordLength];
        for (int i = 0; i < blocks; i++)
            codec.Encode(padded.AsSpan(i * k, k)).CopyTo(encoded, i * codec.CodewordLength);

        return encoded;
    }

    private static (bool[] Bits, IReadOnlyList<ErrorRegion> Regions, int Corrected, int Uncorrectable) DecodeAll(
        bool[] encoded, IErrorCorrectingCode codec, int imageWidth)
    {
        int n = codec.CodewordLength, k = codec.MessageLength;
        int blocks = encoded.Length / n;
        var decoded = new bool[blocks * k];
        var regions = new List<ErrorRegion>();
        int corrected = 0, uncorrectable = 0;

        for (int i = 0; i < blocks; i++)
        {
            var result = codec.Decode(encoded.AsSpan(i * n, n));
            result.Message.CopyTo(decoded, i * k);

            if (result.Status == BlockDecodeStatus.Corrected)
            {
                corrected++;
                var (x, y) = BlockToPixelCoord(i, k, imageWidth);
                regions.Add(new ErrorRegion(i, x, y, 1, 1, ErrorStatuses.Corrected));
            }
            else if (result.Status == BlockDecodeStatus.DetectedUncorrectable)
            {
                uncorrectable++;
                var (x, y) = BlockToPixelCoord(i, k, imageWidth);
                regions.Add(new ErrorRegion(i, x, y, 1, 1, ErrorStatuses.Uncorrectable));
            }
        }

        return (decoded, regions, corrected, uncorrectable);
    }

    private static (int X, int Y) BlockToPixelCoord(int blockIndex, int messageLength, int imageWidth)
    {
        int pixelIndex = blockIndex * messageLength / 8;
        return imageWidth > 0
            ? (pixelIndex % imageWidth, pixelIndex / imageWidth)
            : (0, 0);
    }

    private static async Task<byte[]> BuildPngAsync(byte[] pixels, int width, int height, CancellationToken cancellationToken)
    {
        using var image = new Image<L8>(width, height);
        image.ProcessPixelRows(accessor =>
        {
            for (int y = 0; y < height; y++)
            {
                var row = accessor.GetRowSpan(y);
                for (int x = 0; x < width; x++)
                    row[x] = new L8(pixels[y * width + x]);
            }
        });
        await using var output = new MemoryStream();
        await image.SaveAsync(output, new PngEncoder(), cancellationToken);
        return output.ToArray();
    }
}
