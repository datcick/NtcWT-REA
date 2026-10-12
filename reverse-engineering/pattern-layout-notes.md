# MD / WAC layout observations

Date: 2026-10-12. Method: read-only Python standard-library byte inspection of shipped files. These are local sample observations, not retained REA Evidence IDs. No legacy executable was run and no source MD/WAC file was changed.

## Strong structural observations

- `PCX/ts01-01a.MD` and `.wac` are byte-identical (SHA-256 `88d59ca4cd31fb7b4bc874fcdc9d53a02f421815213af10be3431d3415f63d22`). `ts10-002.MD` and `.wac` are also byte-identical (`1251c29aba833d73e9b69a3e6ae5c7389c45f196c598debb41ad207e8b565c54`). Extension alone does not distinguish these sample formats.
- All 12 distinct inspected sample MD files have a 1024-byte prefix and a compressed stream starting at offset `0x400`.
- The little-endian uint16 at `0x34` is the expanded stream width. The little-endian uint16 at `0x36`, plus one, is the expanded stream height. These are **storage dimensions**, not yet proven UI pixel dimensions.
- Header offset `0x32` contains little-endian uint16 128 in all USER/WAC samples, but zero in the KnitArt PCX samples; this is not the physical payload offset.
- USER/WAC samples have `@SUBPTKF` at offset `0x100`; PCX samples have zeros there. Header prefixes also vary (`@HDR  SC`, `m 2\n\0 SC`, `@HDR  3J`); do not impose one universal magic signature without checking loader code.

The following candidate decompressor consumed every byte to EOF and produced exactly `width * height` bytes for all 12 distinct samples:

| Marker | Candidate operation |
|---|---|
| `1B n v` | Repeat one-byte value `v`, `n` times |
| `1C n a b` | Repeat two-byte pattern `a b`, `n` times |
| `1D n a b c` | Repeat three-byte pattern `a b c`, `n` times |
| `1E hi lo v` | Repeat one-byte value `v`, `hi * 256 + lo` times |
| `1F n a b c d` | Repeat four-byte pattern `a b c d`, `n` times |
| Other byte | Literal expanded byte |

`1E` count is **big-endian**, despite little-endian header fields. The evidence is strong across all sample sizes and all five markers; static loader analysis is still needed to establish full grammar, error handling, and zero-count behavior. A literal control value 27..31 would need escaping, probably `1B 01 value`; this escape has not independently been verified by a legacy program. Initial test designs can avoid these values altogether.

## Complete expansion checks

| Relative sample path inside PaiLung NtcWT | File bytes | Storage dimensions | Expanded bytes | EOF consumed |
|---|---:|---:|---:|---|
| USER/12C.MD | 1,126 | 256 × 21 | 5,376 | yes |
| USER/13C.MD | 1,138 | 256 × 21 | 5,376 | yes |
| USER/2C.MD | 1,126 | 256 × 21 | 5,376 | yes |
| USER/BC.MD | 1,126 | 256 × 21 | 5,376 | yes |
| USER/A.MD | 1,568 | 256 × 34 | 8,704 | yes |
| USER/H-13A.MD | 6,714 | 256 × 120 | 30,720 | yes |
| USER/1C.MD | 10,830 | 256 × 441 | 112,896 | yes |
| USER/0.MD | 43,129 | 256 × 562 | 143,872 | yes |
| WAC/A.MD | 81,310 | 512 × 1,038 | 531,456 | yes |
| WAC/Test00.md | 50,409 | 2,048 × 2,462 | 5,042,176 | yes |
| PCX/ts01-01a.MD | 831,333 | 2,816 × 720 | 2,027,520 | yes |
| PCX/ts10-002.MD | 390,566 | 2,816 × 288 | 811,008 | yes |

There is no unconsumed footer/checksum after these streams using the candidate grammar. This does not rule out checksums or length fields inside the prefix.

## Smallest clean templates and reproducible offsets

`USER/12C.MD` and `USER/2C.MD` use only `1B` and `1E` compression. Both expand into 5,376 bytes using 25 commands, consuming the full 102-byte payload. Their expanded bytes use code 9 as dominant background.

- `12C` histogram: 9 × 5,352; 7 × 8; 1 × 8; 2 × 8.
- `2C` histogram: 9 × 5,352; 7 × 8; 2 × 8; 5 × 8.
- In `12C`, payload `0x400: 1E 01 00 09` expands into a full 256-byte row of code 9.
- At `0x404`, `09 07 09 07 1B FC 09` expands to 256 bytes: codes 7 at columns 1 and 3, then padding/background through column 255.
- Row indices here are zero-based storage order, not confirmed top-to-bottom UI orientation. `12C` has code 7 at (1,1), (3,1), (1,2), (3,2), (0,4), (2,4), (0,5), (2,5). Code 1 fills columns 0..3 in rows 9 and 15; code 2 fills columns 0..3 in rows 13 and 19.

The last bytes of `12C` are `1B 04 02 1B FC 09 1E 01 00 09`: four code-2 bytes, 252 code-9 bytes, and a final all-code-9 row. No trailing bytes remain.

## Logical dimensions and semantics remain important

Candidate logical dimensions occur as little-endian uint16 at `0x1B2`/`0x1B4`, repeated at `0x1B8`/`0x1BA`:

| Sample | Header machine label | Candidate logical size | Storage size | Byte at 0x1B1 |
|---|---|---:|---:|---:|
| 12C / 2C / BC / 13C | 14G, 3C | 4 × 7 | 256 × 21 | 1 |
| USER/1C | 14G, 3C | 144 × 147 | 256 × 441 | 1 |
| WAC/A | 0G, 3C | 423 × 346 | 512 × 1,038 | 1 |
| USER/0 | 0G, 2C | 234 × 281 | 256 × 562 | 1 |
| USER/A | 20G, 1C | 14 × 34 | 256 × 34 | 3 |
| USER/H-13A | 20G, 2C | 100 × 120 | 256 × 120 | 2 |

Mode likely affects feeder/layer expansion; label `2C` does not universally mean twice the logical rows. Exact meanings need loader/decompiler confirmation. `Test00` first size pair is 1,893 × 2,462 and second pair is 1,893 × 2,384, so the two pairs are not universally duplicate fields.

`USER/A` looks attractive as a 1C template, but its first row expands into 70 alternating 9/0 bytes, 16 code-2 bytes, literals 0/4, and 168 code-9 bytes. Its logical width is 14. The 70-byte span also appears in its control table at `0x208`. This suggests portions of expanded rows may be machine/control segments rather than a simple one-code-per-visible-pixel image. Treat expanded stream bytes as storage codes until that mapping is known.

The logs give an independent clue: `save_wac.txt` reports box width 36, work width 256, box height 64, and `<rs.0x34> 36 <rs.0x36> 63`; `load_wac.txt` reports header/work width 256 but resulting work width 36. Those logs concern `D:\04.MD`, absent from this sample set. They support padding and height-minus-one conventions but do not prove which actual file fields store visible width.

## Controlled exporter experiment

1. Keep all 1,024 prefix bytes from a selected template intact initially. Keep identical storage width/height and input codes in the proven 0..26 range.
2. Produce an exact re-encoded baseline stream and verify it decompresses byte-for-byte to the original expanded stream. This checks our codec internally; the user must open it to verify legacy acceptance.
3. Produce a new pattern using the same prefix, dimensions, and restricted codes. For the 12C family keep edits in the known first-four-column region and observe the effect of three storage rows per logical row; for a larger design first establish the logical width fields and mode conversion.
4. A literal-only stream of exactly `width * height` bytes is a grammar candidate; a short-run encoder using `1B`/`1E` produces a smaller file. Opening both lets us determine whether uncompressed byte sequences and recompressed streams are accepted independently.
5. Have the user compare displayed size, orientation, code/color mapping, and rows with the known expected preview. Opening successfully alone proves parser acceptance; matching the visible design establishes the next level of compatibility. Saving the accepted file again in the legacy app supplies a highly useful differential sample.

The exporter should describe the exact chosen mode/template and experimental scope. Neither successful byte expansion nor a correct preview generated by our own decoder proves correct knitting behavior.

## H-13A focused prototype check

`USER/H-13A.MD` is a useful larger template: the first 100 bytes of each of its 120 storage rows contain data, and **all** 18,720 bytes in columns 100..255 are code 9, with no exceptions. Within columns 0..99, the histogram is 9 × 4,508; 1 × 4,093; 2 × 1,907; 8 × 1,492. This bounds the initial experimental palette to four existing codes; code names/colors still require loader semantics.

An in-memory baseline re-encoder using only one-byte runs (`1B`) and long one-byte runs (`1E`) produced 8,148 payload bytes (original payload 5,690). Decoding that generated buffer reproduced all 30,720 original expanded bytes exactly. No generated MD file was written by this inspection.

Actual consecutive storage-row pairs are not duplicates: 0 of 60 pairs are identical, and the first ten pairs each differ at all 100 data columns. Row 0 is 100 code-1 bytes then 156 code-9 padding bytes. Row 1 repeats `8 9 9 9` across the 100 data columns then has code-9 padding. This is consistent with distinct feeder-row data. Duplicating a visible design into both rows of each pair can be an empirical display test, but should not be represented as a proven 2C conversion. A baseline and a raw 100 × 120 diagnostic preview remain essential for comparing legacy results.
