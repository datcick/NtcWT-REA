# MD / WAC layout observations and proven binary grammar

Date: 2026-10-22. Method: read-only Python standard-library byte inspection combined with REA/Ghidra decompilation of `NTCDLLM.DLL` and `NtcMach.exe`.

## Proven structural & encoder/decoder rules

- `PCX/ts01-01a.MD` and `.wac` are byte-identical (SHA-256 `88d59ca4cd31fb7b4bc874fcdc9d53a02f421815213af10be3431d3415f63d22`). `ts10-002.MD` and `.wac` are also byte-identical (`1251c29aba833d73e9b69a3e6ae5c7389c45f196c598debb41ad207e8b565c54`). Extension alone does not distinguish these sample formats.
- All 12 distinct inspected sample MD files have a 1024-byte prefix and a compressed stream starting at offset `0x400`.
- The little-endian uint16 at `0x34` is the expanded stream width (`((active_width + 255) >> 8) << 8`). The little-endian uint16 at `0x36`, plus one, is the expanded stream height.
- Header offset `0x32` contains little-endian uint16 128 (`0x80 0x00`) in all USER/WAC `@SUBPTKF` samples, and zero in the KnitArt `@HDR  3J` PCX samples.
- USER/WAC samples have `@SUBPTKF` at offset `0x100` followed by a 14-byte copy of `0x08..0x15` (`>H` needle count + 12-byte pattern name).
- Header prefix `m %d\n\0 SC` in Mode 1 files is produced by `FUN_1000a200` line 131 calling `wsprintfA(&DAT_10024d80, "m %d\n", feeders - 1)` after setting `@HDR  SC` at line 95. In `FUN_1000ac90` (Mode 2/3), `wsprintfA` happens before setting `@HDR  SC`, leaving `@HDR  SC`.

The decompressor (`FUN_10009100`, `ev_62fce0eda609789a56e2f5f86a50da5d0bb60550eede1b7a724dee77b9b61001`) and block-repeat compressor (`FUN_1000a200` / `FUN_1000ac90`) use five markers:

| Marker | Operation | Encoder trigger in `FUN_1000a200` / `FUN_1000ac90` |
|---|---|---|
| `1B n v` | Repeat one-byte value `v`, `n` times | Single-byte run `4 <= n <= 255`, or literal escape `1B 01 v` for `0x1B <= v <= 0x1F` |
| `1C n a b` | Repeat two-byte pattern `a b`, `n` times | Checked after 4- and 3-byte blocks when `run_len < 4` and repeated byte length `> 4` (`n >= 3`) |
| `1D n a b c` | Repeat three-byte pattern `a b c`, `n` times | Checked after 4-byte block when `run_len < 4` and repeated byte length `> 4` (`n >= 2`) |
| `1E hi lo v` | Repeat one-byte value `v`, `hi * 256 + lo` times | Single-byte run `n >= 256` (big-endian 16-bit count) |
| `1F n a b c d` | Repeat four-byte pattern `a b c d`, `n` times | Checked first when `run_len < 4` and repeated byte length `> 4` (`n >= 2`) |
| Other byte | Literal expanded byte | Emitted for single byte outside `0x1B..0x1F` when no run or block repeat triggers |

With this exact row-bounded encoder (`md_codec.encode_payload`), re-encoding the decoded cells of all 10 USER/WAC `@SUBPTKF` `.MD` samples reproduces the original files **100% byte-for-byte** (0 byte differences across header and payload).

## Complete expansion and byte-exact re-encoding checks

| Relative sample path inside PaiLung NtcWT | File bytes | Storage dimensions | Expanded bytes | Exact 100% byte-for-byte re-encode |
|---|---:|---:|---:|---|
| USER/12C.MD | 1,126 | 256 × 21 | 5,376 | yes (`1,126` bytes) |
| USER/13C.MD | 1,138 | 256 × 21 | 5,376 | yes (`1,138` bytes) |
| USER/2C.MD | 1,126 | 256 × 21 | 5,376 | yes (`1,126` bytes) |
| USER/BC.MD | 1,126 | 256 × 21 | 5,376 | yes (`1,126` bytes) |
| USER/A.MD | 1,568 | 256 × 34 | 8,704 | yes (`1,568` bytes) |
| USER/H-13A.MD | 6,714 | 256 × 120 | 30,720 | yes (`6,714` bytes) |
| USER/1C.MD | 10,830 | 256 × 441 | 112,896 | yes (`10,830` bytes) |
| USER/0.MD | 43,129 | 256 × 562 | 143,872 | yes (`43,129` bytes) |
| WAC/A.MD | 81,310 | 512 × 1,038 | 531,456 | yes (`81,310` bytes) |
| WAC/Test00.md | 50,409 | 2,048 × 2,462 | 5,042,176 | yes (`50,409` bytes) |
| PCX/ts01-01a.MD | 831,333 | 2,816 × 720 | 2,027,520 | cell-exact (`@HDR  3J` variant) |
| PCX/ts10-002.MD | 390,566 | 2,816 × 288 | 811,008 | cell-exact (`@HDR  3J` variant) |

## Logical dimensions and Mode 1 / 2 / 3 semantics

Logical dimensions occur as little-endian uint16 at `0x1B2`/`0x1B4`, repeated at `0x1B8`/`0x1BA`:

| Sample | Header machine label | Logical size (`0x1B2` × `0x1B4`) | Storage size | Mode (`0x1B1`) | Notes |
|---|---|---:|---:|---:|---|
| 12C / 2C / BC / 13C | 14G, 1480N, 3C | 4 × 7 | 256 × 21 | 1 | 3 feeders (`7 × 3 = 21`), `knit_tran = 2` (rib border repeat) |
| USER/1C | 14G, 1480N, 3C | 144 × 147 | 256 × 441 | 1 | 3 feeders (`147 × 3 = 441`), `knit_tran = 2` |
| WAC/A | 0G, 0N, 3C | 423 × 346 | 512 × 1,038 | 1 | 3 feeders (`346 × 3 = 1038`), `knit_tran = 1` (0 diffs on Mode 1 round-trip) |
| USER/0 | 0G, 0N, 2C | 234 × 281 | 256 × 562 | 1 | 2 feeders (`281 × 2 = 562`), `knit_tran = 1` (0 diffs on Mode 1 round-trip) |
| USER/A | 20G, 1920N, 1C | 14 × 34 | 256 × 34 | 3 | Mode 3 with SLV = 70 (`0xFFCD, 70, 0`) + 14 logical + 2 control = 86 cols |
| USER/H-13A | 20G, 1920N, 2C | 100 × 120 | 256 × 120 | 2 | Mode 2 work-canvas storage (60 design rows × 2 feeders = 120 rows) |
| WAC/Test00 | 28G, 2640N, 1C | 1893 × 2462 (`0x1BA` = 2384) | 2048 × 2462 | 3 | Mode 3 with SLV = 54; 78 non-advancing rows (`2462 - 78 = 2384` logical rows) |
