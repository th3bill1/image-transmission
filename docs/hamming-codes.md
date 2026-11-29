# Hamming (7,4) and Extended Hamming (8,4)

This document fixes the bit conventions used by the codecs and the tests in
`tests/ImageTransmission.Core.Tests/Coding`. The codec interface is a **proposal**
(`src/ImageTransmission.Core/Coding/IErrorCorrectingCode.cs`) to be agreed with the
codec implementer.

## 1. Bit ordering

| Level | Order |
| --- | --- |
| Pixel → bits | 8-bit grayscale value, **most significant bit first** |
| Pixel → messages | high nibble first, then low nibble |
| Message bits | `d1 d2 d3 d4` = message index `0 1 2 3` |
| Codeword bits | index `0` is transmitted first |

Example from the project description: pixel `150 = 1001 0110` gives messages `1001`
and `0110`, encoded as `0011001` and `1100110` (14 transmitted bits).

## 2. Hamming (7,4)

### 2.1 Parity-bit placement

Parity bits sit at the power-of-two positions (1-based) 1, 2 and 4:

| Index | 0 | 1 | 2 | 3 | 4 | 5 | 6 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Position | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
| Bit | p1 | p2 | d1 | p3 | d2 | d3 | d4 |

Each parity bit makes the XOR of the positions it covers equal to zero. Parity bit `p`
at position `2^j` covers every position whose binary representation has bit `j` set:

```
p1 = d1 ⊕ d2 ⊕ d4      (positions 1, 3, 5, 7)
p2 = d1 ⊕ d3 ⊕ d4      (positions 2, 3, 6, 7)
p3 = d2 ⊕ d3 ⊕ d4      (positions 4, 5, 6, 7)
```

Generator matrix (rows = codewords of `1000`, `0100`, `0010`, `0001`):

```
G = 1 1 1 0 0 0 0
    1 0 0 1 1 0 0
    0 1 0 1 0 1 0
    1 1 0 1 0 0 1
```

### 2.2 Syndrome decoding

Parity-check matrix: column `i` is the binary representation of position `i`.

```
         pos: 1 2 3 4 5 6 7
H =  s1:      1 0 1 0 1 0 1
     s2:      0 1 1 0 0 1 1
     s3:      0 0 0 1 1 1 1
```

For a received word `r`, the syndrome is `s = H·rᵀ` and its value
`S = s1 + 2·s2 + 4·s3` is read as a number:

| S | Meaning | Decoder action | Status |
| --- | --- | --- | --- |
| 0 | `r` is a codeword | accept | `NoErrorDetected` |
| 1–7 | assume a single error at position `S` | flip index `S − 1` | `Corrected` |

The message is then read from indexes `2, 4, 5, 6` (d1–d4).

### 2.3 Guarantees and limits

- Minimum distance `d = 3`: corrects any **1** error per codeword, detection-only mode would detect 2.
- With 2 errors the syndrome equals the XOR of two positions, a non-zero value pointing at
  a **third** bit. The decoder flips it and returns a different, wrong message reported as
  `Corrected`. Every one of the 16 × 21 double-error cases behaves this way (see tests).
- Redundancy: 3 parity bits per 4 data bits, overhead **75%** (`7/4` of the original size).

## 3. Extended Hamming (8,4) — SECDED

### 3.1 Layout

The Hamming (7,4) codeword followed by the overall parity bit:

| Index | 0–6 | 7 |
| --- | --- | --- |
| Bit | Hamming (7,4) codeword | p0 = XOR of indexes 0–6 |

Every codeword therefore has even weight, and the minimum distance grows to `d = 4`.

### 3.2 Decoding

Compute the Hamming syndrome `S` over indexes 0–6 and the overall parity
`q = XOR of all 8 bits`:

| S | q | Interpretation | Action | Status |
| --- | --- | --- | --- | --- |
| 0 | 0 | no error | accept | `NoErrorDetected` |
| 0 | 1 | single error in p0 | flip index 7 | `Corrected` |
| ≠0 | 1 | single error at position `S` | flip index `S − 1` | `Corrected` |
| ≠0 | 0 | double error | do not change | `DetectedUncorrectable` |

### 3.3 Guarantees and limits

- Corrects every single error, **including** an error in p0 (16 × 8 tested cases).
- Detects every double error (16 × 28 tested cases), but cannot say which bits were wrong.
- It does **not** detect three or more errors in general. With 3 errors `q = 1`, so the
  decoder assumes a single error and returns a wrong message marked `Corrected`
  (all 16 × 56 cases). Four errors can turn one codeword into another and go fully unnoticed.
- Redundancy: 4 extra bits per 4 data bits, overhead **100%**.

## 4. Mapping to the API

| `BlockDecodeStatus` | API status | Shown in error overlay |
| --- | --- | --- |
| `NoErrorDetected` | — | no |
| `Corrected` | `corrected` | optional, separate colour |
| `DetectedUncorrectable` | `uncorrectable` | **yes** |

An `undetected` status can only be computed by comparing with the original image;
the decoder itself never knows a block was decoded wrongly. The UI must therefore not
imply that the overlay shows every corrupted region.

## 5. Probability of correct decoding (independent errors)

For bit-error probability `p`, a block decodes correctly when at most one bit is flipped:

```
P_ok(7,4) = (1 − p)^7 + 7·p·(1 − p)^6
P_ok(8,4) = (1 − p)^8 + 8·p·(1 − p)^7
```

A pixel (two blocks) survives with probability `P_ok²`; uncoded it survives with
`(1 − p)^8`. These values are useful reference points for the experiment results.
