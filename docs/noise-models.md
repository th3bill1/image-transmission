# Channel Noise Models

Implementation: `src/ImageTransmission.Core/Noise/ChannelNoise.cs`.
Tests: `tests/ImageTransmission.Core.Tests/Noise/ChannelNoiseTests.cs`.

## Common rules

- Noise is applied **only to the encoded pixel bitstream**. Image width, height and the
  original data length are kept outside the stream and never corrupted.
- Noise flips bits in place; the stream length is never changed.
- `Apply` returns the flipped positions in ascending order, which is useful for metrics and
  for checking which blocks were actually corrupted (as opposed to detected).
- The same model and parameters are available for every codec, including `uncoded`.

## Independent bit errors (`independent`)

A binary symmetric channel. Each transmitted bit is inverted independently with
probability `p ∈ [0, 1]`. For `n` bits the number of errors follows `Binomial(n, p)`, with
mean `n·p`.

Every bit consumes exactly one random number, so the result depends only on the seed and
the stream length.

## Burst errors (`burst`)

`BurstCount` bursts, each inverting `BurstLength` consecutive bits.

- The start of each burst is uniform over all positions where the burst fits:
  `0 … n − BurstLength`.
- Overlapping bursts are **merged**: a bit covered by two bursts is inverted once. Without
  this, overlaps would cancel and silently repair bits.
- A burst longer than the stream is clamped to the whole stream.
- `BurstLength = 0`, `BurstCount = 0` or an empty stream produce no errors.

Effect on block codes: a burst longer than 1 bit that falls inside one codeword already
exceeds the correction capability of both Hamming codes. Bursts therefore hurt Hamming far
more than independent errors with the same total number of flipped bits. Interleaving
codewords before transmission would spread a burst over many codewords; it is not
implemented and is noted as a possible extension.

## Reproducibility

`SimulationRandom.Create(seed)` returns a `Random` and the seed actually used:

- With an explicit seed, the same seed always produces the same errors.
- Without a seed, a fresh one is drawn and returned, so it can be stored with the results
  and the run can be repeated.

`new Random(int)` uses .NET's legacy seeded algorithm, whose sequence is stable across .NET
versions. Results are reproducible for the same seed, model, parameters **and codec**:
different codecs produce streams of different lengths, so their error positions differ.
