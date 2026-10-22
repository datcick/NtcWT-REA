"""NTC `.MD` storage & machine compilation codec, reconstructed via REA/Ghidra.

Proven against `NTCDLLM.DLL`, `NtcMach.exe`, `PaiLung NtcWT/data/Wt_dvc.dat`,
and all shipped `.MD` sample files:
- Header layout & reconstruction (`FUN_1000a200`, `FUN_1000ac90`, `FUN_00432790`)
- Block-repeat & RLE payload codec (`1B`, `1C`, `1D`, `1E`, `1F` tokens)
- Color <-> Knit code tables (`FUN_00420ee0`, `dbc734` / `dbc738` from `Wt_dvc.dat`)
- Mode 1 Feeder / KNIT / TUCK mask compilation & compositing (`FUN_1000a200`, `put_wac`)
- Mode 2 / Mode 3 storage compilation (`FUN_10008710`, `FUN_1000ac90`, `put_wac3`)
"""
from dataclasses import dataclass, field, replace
import struct
from typing import Optional, Sequence, Tuple

HEADER_SIZE = 0x400
MAX_CELLS = 16 * 1024 * 1024
BLOCK_MARKERS = {0x1C: 2, 0x1D: 3, 0x1F: 4}

# Proven via NtcMach.exe FUN_00420ee0 (0x00420ee0) and Wt_dvc.dat CFG[52..83]
# across all 7 machine profiles (DVC 2..8: WAC-3800, Pai Lung Striper 3C/4C/6C, etc.):
# dbc734: Knit code (0..255) -> Canvas color index (0..255)
COLOR_TABLE: bytes = bytes(
    [0, 8, 4, 12, 9, 7, 14, 3, 5, 2, 1, 6, 10, 11, 13, 15] + list(range(16, 256))
)
# dbc738: Canvas color index (0..255) -> Knit code (0..255)
RECOLOR_TABLE: bytes = bytes(
    [0, 10, 9, 7, 2, 8, 11, 5, 1, 4, 12, 13, 3, 14, 6, 15] + list(range(16, 256))
)

DEFAULT_CTABLE: Tuple[int, ...] = (
    8, 4, 12, 9, 7, 14, 3, 1,
    0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
    0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
    0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF,
)


class FormatError(ValueError):
    pass


def calc_storage_width(active_width: int) -> int:
    """Round active width up to a 256-needle storage boundary (`((w + 255) >> 8) << 8`)."""
    if active_width <= 0:
        raise FormatError('Active width must be positive')
    return ((active_width + 255) >> 8) << 8


def build_pattern_table_0x200(
    mode: int,
    storage_height: int,
    logical_width: int,
    knit_tran: int = 1,
    three_four_way: int = 1,
    slv_enabled: bool = False,
    slv_value: int = 0,
    width_ffe6: Optional[int] = None,
) -> bytes:
    """Build the 30-entry (180-byte) pattern control table at header `0x200..0x2B3`.

    Matches `NtcMach.exe` `FUN_00432790` (`0x00432790`, `init` handler `fun 816`).
    """
    out = bytearray(180)
    if width_ffe6 is None:
        width_ffe6 = logical_width

    if mode == 1 and (knit_tran & 2) != 0:
        f_grp = 4 if (three_four_way & 2) != 0 else 3
        s10 = f_grp * 3
        struct.pack_into('<HHH', out, 0, s10, 0, s10 - 1)
        i_var9 = storage_height - 1
        body_len = i_var9 - s10 + 1
        rep_val = 30000 - (30000 % body_len) if body_len > 0 else 30000
        for idx in range(1, 27):
            struct.pack_into('<HHH', out, idx * 6, rep_val, s10, i_var9)
        struct.pack_into('<HHH', out, 27 * 6, 0xFFE6, width_ffe6, 0)
        struct.pack_into('<HHH', out, 28 * 6, 0xFFFF, 0xFFFF, 0xFFFF)
    else:
        idx = 0
        struct.pack_into('<HHH', out, idx * 6, storage_height, 0, storage_height - 1)
        idx += 1
        if mode == 3 and slv_enabled:
            struct.pack_into('<HHH', out, idx * 6, 0xFFCD, slv_value, 0)
            idx += 1
        struct.pack_into('<HHH', out, idx * 6, 0xFFE6, width_ffe6, 0)
        idx += 1
        struct.pack_into('<HHH', out, idx * 6, 0xFFFF, 0xFFFF, 0xFFFF)
    return bytes(out)


@dataclass(frozen=True)
class MachineSettings:
    """Structured representation of the 1024-byte NTC `.MD` header (`0x000..0x3FF`)."""
    pattern_name: str = 'PATTERN.MD'
    date_code: str = '20261022'
    gauge: int = 20
    needles: int = 1920
    feeder_count: int = 2
    header_c_field: int = 2
    mode: int = 2  # 1 = Mode 1 (feeder/mask compile), 2 = Mode 2 (direct/expanded), 3 = Mode 3 (SLV/striper)
    logical_width: int = 100
    logical_height: int = 60
    storage_height: int = 120
    storage_width: int = 256
    knit_masks: Tuple[int, ...] = field(default_factory=lambda: (0,) * 24)
    tuck_masks: Tuple[int, ...] = field(default_factory=lambda: (0,) * 24)
    c_table: Tuple[int, ...] = DEFAULT_CTABLE
    three_four_way: int = 1  # 1 = 3-way (3f), 2 = 4-way (4f)
    knit_tran: int = 1  # 1 = normal single pass, 2 = rib/transfer repeat
    table_knit_tran: int = 1
    table_three_four: int = 1
    table_slv_enabled: bool = False
    table_slv_value: int = 0
    width_ffe6: int = 100
    logical_height_2: int = 60
    magic_prefix: Optional[bytes] = None
    raw_date_8: Optional[bytes] = None
    raw_roll_80: bytes = field(default_factory=lambda: bytes(80))

    @classmethod
    def create(
        cls,
        *,
        pattern_name: str = 'PATTERN',
        date_code: str = '20261022',
        mode: int = 1,
        gauge: int = 20,
        needles: int = 1656,
        feeder_count: int = 3,
        logical_width: int = 72,
        logical_height: int = 64,
        knit_masks: Optional[Sequence[int]] = None,
        tuck_masks: Optional[Sequence[int]] = None,
        c_table: Optional[Sequence[int]] = None,
        three_four_way: Optional[int] = None,
        knit_tran: int = 1,
        slv_enabled: bool = False,
        slv_value: int = 54,
    ) -> 'MachineSettings':
        """Create a complete, consistent `MachineSettings` configuration."""
        if mode not in (1, 2, 3):
            raise FormatError(f'Unsupported mode: {mode} (expected 1, 2, or 3)')
        if feeder_count < 1 or feeder_count > 24:
            raise FormatError('feeder_count must be between 1 and 24')
        if logical_width <= 0 or logical_height <= 0:
            raise FormatError('logical_width and logical_height must be positive')

        if knit_masks is None:
            if mode == 1:
                masks = [1 << f if f < feeder_count else 0 for f in range(24)]
            else:
                masks = [1 if f == 0 else 0 for f in range(24)]
            knit_masks_tuple = tuple(masks)
        else:
            padded = list(knit_masks)[:24] + [0] * max(0, 24 - len(knit_masks))
            knit_masks_tuple = tuple(int(x) & 0xFFFFFFFF for x in padded)

        if tuck_masks is None:
            tuck_masks_tuple = (0,) * 24
        else:
            padded = list(tuck_masks)[:24] + [0] * max(0, 24 - len(tuck_masks))
            tuck_masks_tuple = tuple(int(x) & 0xFFFFFFFF for x in padded)

        if c_table is None:
            c_table_tuple = DEFAULT_CTABLE
        else:
            padded_c = list(c_table)[:32] + [0xFF] * max(0, 32 - len(c_table))
            c_table_tuple = tuple(int(x) & 0xFF for x in padded_c)

        if mode == 1:
            last_f = 0
            for idx in range(24):
                if knit_masks_tuple[idx] != 0 or tuck_masks_tuple[idx] != 0:
                    last_f = idx
            active_feeders = max(feeder_count, last_f + 1)
            storage_height = logical_height * active_feeders
            storage_width = calc_storage_width(logical_width)
            header_c_field = active_feeders
        elif mode == 2:
            active_feeders = feeder_count
            storage_height = logical_height
            storage_width = calc_storage_width(logical_width)
            header_c_field = active_feeders
        else:
            active_feeders = feeder_count
            storage_height = logical_height
            active_w = (logical_width + slv_value + 2) if slv_enabled else logical_width
            storage_width = calc_storage_width(active_w)
            header_c_field = active_feeders

        if three_four_way is None:
            three_four_way = 2 if active_feeders == 4 else 1

        return cls(
            pattern_name=pattern_name[:11],
            date_code=date_code[:8],
            gauge=gauge,
            needles=needles,
            feeder_count=active_feeders,
            header_c_field=header_c_field,
            mode=mode,
            logical_width=logical_width,
            logical_height=logical_height,
            storage_height=storage_height,
            storage_width=storage_width,
            knit_masks=knit_masks_tuple,
            tuck_masks=tuck_masks_tuple,
            c_table=c_table_tuple,
            three_four_way=three_four_way,
            knit_tran=knit_tran,
            table_knit_tran=knit_tran,
            table_three_four=three_four_way,
            table_slv_enabled=slv_enabled,
            table_slv_value=slv_value if slv_enabled else 0,
            width_ffe6=logical_width,
            logical_height_2=logical_height,
            magic_prefix=None,
            raw_date_8=None,
            raw_roll_80=bytes(80),
        )


def parse_header_settings(header: bytes) -> MachineSettings:
    """Parse a 1024-byte `.MD` header into structured `MachineSettings`."""
    if len(header) != HEADER_SIZE:
        raise FormatError(f'Header must be {HEADER_SIZE} bytes, got {len(header)}')
    if header[0x100:0x108] != b'@SUBPTKF':
        raise FormatError('parse_header_settings requires standard @SUBPTKF header')

    magic_prefix = bytes(header[0x00:0x08])
    needles = struct.unpack_from('>H', header, 0x08)[0]
    pattern_name = header[0x0A:0x15].decode('ascii', errors='replace').rstrip(' ')
    raw_date_8 = bytes(header[0x16:0x1E])
    yy_mm_d = header[0x17:0x1C].decode('ascii', errors='replace')
    date_code = f'20{yy_mm_d}0'
    gauge = int(header[0x1E:0x26].split(b'G', 1)[0].strip() or 0)
    header_c_field = int(header[0x26:0x32].split(b'C', 1)[0].strip() or 1)
    storage_width, h_minus_1 = struct.unpack_from('<HH', header, 0x34)
    storage_height = h_minus_1 + 1

    knit_masks = []
    tuck_masks = []
    last_nonzero_f = -1
    for f_idx in range(24):
        km, tm = struct.unpack_from('<II', header, 0x40 + f_idx * 8)
        knit_masks.append(km)
        tuck_masks.append(tm)
        if km != 0 or tm != 0:
            last_nonzero_f = f_idx

    c_table = tuple(header[0x140:0x160])
    raw_roll_80 = bytes(header[0x160:0x1B0])
    mode = header[0x1B1]
    logical_width, logical_height, _ = struct.unpack_from('<HHH', header, 0x1B2)
    logical_height_2 = struct.unpack_from('<H', header, 0x1BA)[0]

    if mode == 1 and last_nonzero_f >= 0:
        feeder_count = last_nonzero_f + 1
    else:
        feeder_count = header_c_field

    rec0_a, _, _ = struct.unpack_from('<HHH', header, 0x200)
    rec1_a, rec1_b, _ = struct.unpack_from('<HHH', header, 0x206)
    table_knit_tran = 1
    table_three_four = 2 if feeder_count == 4 else 1
    table_slv_enabled = False
    table_slv_value = 0
    width_ffe6 = logical_width

    if mode == 1 and rec0_a in (9, 12) and rec0_a != storage_height:
        table_knit_tran = 2
        table_three_four = 2 if rec0_a == 12 else 1
        _, width_ffe6, _ = struct.unpack_from('<HHH', header, 0x200 + 27 * 6)
    elif rec1_a == 0xFFCD:
        table_slv_enabled = True
        table_slv_value = rec1_b
        _, width_ffe6, _ = struct.unpack_from('<HHH', header, 0x20C)
    elif rec1_a == 0xFFE6:
        width_ffe6 = rec1_b

    return MachineSettings(
        pattern_name=pattern_name,
        date_code=date_code,
        gauge=gauge,
        needles=needles,
        feeder_count=feeder_count,
        header_c_field=header_c_field,
        mode=mode,
        logical_width=logical_width,
        logical_height=logical_height,
        storage_height=storage_height,
        storage_width=storage_width,
        knit_masks=tuple(knit_masks),
        tuck_masks=tuple(tuck_masks),
        c_table=c_table,
        three_four_way=table_three_four,
        knit_tran=table_knit_tran,
        table_knit_tran=table_knit_tran,
        table_three_four=table_three_four,
        table_slv_enabled=table_slv_enabled,
        table_slv_value=table_slv_value,
        width_ffe6=width_ffe6,
        logical_height_2=logical_height_2,
        magic_prefix=magic_prefix,
        raw_date_8=raw_date_8,
        raw_roll_80=raw_roll_80,
    )


def build_header(settings: MachineSettings) -> bytes:
    """Build a 1024-byte `.MD` header from `MachineSettings`.

    Matches `FUN_1000a200` (Mode 1) and `FUN_1000ac90` (Mode 2/3) in `NTCDLLM.DLL`.
    """
    hdr = bytearray(HEADER_SIZE)

    if settings.magic_prefix is not None:
        if len(settings.magic_prefix) != 8:
            raise FormatError('magic_prefix must be 8 bytes when specified')
        hdr[0x00:0x08] = settings.magic_prefix
    else:
        hdr[0x00:0x08] = b'@HDR  SC'
        if settings.mode == 1:
            # FUN_1000a200 line 131 overwrites bytes 0..4 with wsprintfA("m %d\n", feeders - 1)
            prefix = f'm {settings.feeder_count - 1}\n'.encode('ascii') + b'\x00'
            hdr[0x00:len(prefix)] = prefix

    # 0x08..0x09: big-endian 16-bit needle count (DAT_100251a8)
    struct.pack_into('>H', hdr, 0x08, settings.needles & 0xFFFF)
    # 0x0A..0x15: 11-byte space-padded pattern name + NUL at 0x15
    hdr[0x0A:0x15] = f'{settings.pattern_name:<11.11s}'.encode('ascii')
    hdr[0x15] = 0x00

    # 0x16..0x1D: '1' + YYMMD + 0xC0 0x08
    if settings.raw_date_8 is not None:
        if len(settings.raw_date_8) != 8:
            raise FormatError('raw_date_8 must be 8 bytes when specified')
        hdr[0x16:0x1E] = settings.raw_date_8
    else:
        dc = f'{settings.date_code:<8.8s}'
        yymmd = (dc[2:7] if len(dc) >= 7 else '26102').encode('ascii')[:5].ljust(5, b'0')
        hdr[0x16:0x1E] = b'1' + yymmd + b'\xc0\x08'

    # 0x1E..0x25: "%dG" padded with spaces to 8 bytes
    hdr[0x1E:0x26] = f'{settings.gauge}G'.ljust(8).encode('ascii')[:8]
    # 0x26..0x31: "  %dC" padded with spaces to 12 bytes
    c_val = settings.header_c_field if settings.header_c_field > 0 else settings.feeder_count
    hdr[0x26:0x32] = f'  {c_val}C'.ljust(12).encode('ascii')[:12]
    # 0x32..0x33: 0x80 0x00
    hdr[0x32:0x34] = b'\x80\x00'

    # 0x34..0x37: <HH (storage_width, storage_height - 1)
    struct.pack_into('<HH', hdr, 0x34, settings.storage_width, settings.storage_height - 1)

    # 0x40..0xFF: 24 feeder pairs of <II (knit_mask, tuck_mask)
    for f_idx in range(24):
        km = settings.knit_masks[f_idx] if f_idx < len(settings.knit_masks) else 0
        tm = settings.tuck_masks[f_idx] if f_idx < len(settings.tuck_masks) else 0
        struct.pack_into('<II', hdr, 0x40 + f_idx * 8, km & 0xFFFFFFFF, tm & 0xFFFFFFFF)

    # 0x100..0x107: "@SUBPTKF", 0x108..0x115: 14-byte copy of 0x08..0x15
    hdr[0x100:0x108] = b'@SUBPTKF'
    hdr[0x108:0x116] = hdr[0x08:0x16]

    # 0x140..0x15F: 32-byte c_table
    for idx in range(32):
        hdr[0x140 + idx] = settings.c_table[idx] if idx < len(settings.c_table) else 0xFF

    # 0x160..0x1AF: 80-byte roll/WPI table
    if len(settings.raw_roll_80) != 80:
        raise FormatError('raw_roll_80 must be 80 bytes')
    hdr[0x160:0x1B0] = settings.raw_roll_80

    # 0x1B0..0x1BB: pattern dimensions & mode
    hdr[0x1B0:0x1B2] = bytes([0x00, settings.mode])
    struct.pack_into(
        '<HHHHH',
        hdr,
        0x1B2,
        settings.logical_width,
        settings.logical_height,
        0,
        settings.logical_width,
        settings.logical_height_2,
    )

    # 0x200..0x2B3: 30-record pattern control table
    hdr[0x200:0x2B4] = build_pattern_table_0x200(
        mode=settings.mode,
        storage_height=settings.storage_height,
        logical_width=settings.logical_width,
        knit_tran=settings.table_knit_tran,
        three_four_way=settings.table_three_four,
        slv_enabled=settings.table_slv_enabled,
        slv_value=settings.table_slv_value,
        width_ffe6=settings.width_ffe6,
    )
    return bytes(hdr)


@dataclass(frozen=True)
class Raster:
    header: bytes
    width: int
    height: int
    cells: bytes

    @property
    def logical_width(self) -> int:
        return struct.unpack_from('<H', self.header, 0x1B2)[0]

    @property
    def logical_height(self) -> int:
        return struct.unpack_from('<H', self.header, 0x1B4)[0]

    @property
    def mode(self) -> int:
        return self.header[0x1B1]

    @property
    def feeder_count(self) -> int:
        if self.mode == 1 and self.header[0x100:0x108] == b'@SUBPTKF':
            last_f = -1
            for f_idx in range(24):
                km, tm = struct.unpack_from('<II', self.header, 0x40 + f_idx * 8)
                if km != 0 or tm != 0:
                    last_f = f_idx
            if last_f >= 0:
                return last_f + 1
        text = self.header[0x26:0x32].split(b'C', 1)[0].strip()
        return int(text) if text.isdigit() and int(text) else 1

    @property
    def settings(self) -> Optional[MachineSettings]:
        if self.header[0x100:0x108] == b'@SUBPTKF':
            return parse_header_settings(self.header)
        return None


def decode_payload(payload: bytes, expected_cells: int) -> bytes:
    if not 0 < expected_cells <= MAX_CELLS:
        raise FormatError('Unsupported decoded raster size')
    output = bytearray()
    position = 0
    while position < len(payload):
        marker = payload[position]
        position += 1
        if marker == 0x1E:
            size = 3
            if position + size > len(payload):
                raise FormatError('Truncated long-run token')
            count = int.from_bytes(payload[position:position + 2], 'big')
            block = payload[position + 2:position + 3]
        elif marker == 0x1B or marker in BLOCK_MARKERS:
            block_size = BLOCK_MARKERS.get(marker, 1)
            size = 1 + block_size
            if position + size > len(payload):
                raise FormatError('Truncated repeat token')
            count = payload[position]
            block = payload[position + 1:position + size]
        else:
            size, count, block = 0, 1, bytes([marker])
        if len(output) + len(block) * count > expected_cells:
            raise FormatError('Payload expands beyond header dimensions')
        output.extend(block * count)
        position += size
    if len(output) != expected_cells:
        raise FormatError(f'Expected {expected_cells} cells; decoded {len(output)}')
    return bytes(output)


def decode_file(data: bytes) -> Raster:
    if len(data) < HEADER_SIZE:
        raise FormatError('File is shorter than the 1024-byte header')
    header = bytes(data[:HEADER_SIZE])
    sub_header = header[0x100:0x108]
    if not (sub_header == b'@SUBPTKF' or
            (header[:8] == b'@HDR  3J' and sub_header == bytes(8))):
        raise FormatError('Unsupported header variant')
    width, height_minus_one = struct.unpack_from('<HH', header, 0x34)
    height = height_minus_one + 1
    cells = decode_payload(data[HEADER_SIZE:], width * height)
    return Raster(header, width, height, cells)


def encode_payload(cells: bytes, row_width: int) -> bytes:
    """Exact NTC payload encoder (`FUN_1000a200` / `FUN_1000ac90` in `NTCDLLM.DLL`).

    Emits `1E` (run >= 256), `1B` (run 4..255 or escaped `0x1B..0x1F`),
    and `1F`/`1D`/`1C` (4/3/2-byte block repeats with total repeated length > 4).
    """
    if row_width <= 0 or not cells or len(cells) % row_width:
        raise FormatError('Cells must contain complete nonempty rows')
    output = bytearray()
    for start in range(0, len(cells), row_width):
        row = cells[start:start + row_width]
        pos = 0
        while pos < row_width:
            value = row[pos]
            end = pos + 1
            while end < row_width and row[end] == value and end - pos < 65535:
                end += 1
            run_len = end - pos
            if run_len >= 256:
                output.extend([0x1E, (run_len >> 8) & 0xFF, run_len & 0xFF, value])
                pos += run_len
            elif run_len >= 4:
                output.extend([0x1B, run_len, value])
                pos += run_len
            else:
                matched_block = False
                for bsize in (4, 3, 2):
                    scan = pos + bsize
                    while (
                        scan + bsize <= row_width
                        and row[scan:scan + bsize] == row[pos:pos + bsize]
                    ):
                        scan += bsize
                    total_bytes = scan - pos
                    if total_bytes > 4:
                        rep = total_bytes // bsize
                        marker = (3 >> (4 - bsize)) | 0x1C
                        pattern = row[pos:pos + bsize]
                        while rep > 0:
                            chunk = 255 if rep > 255 else rep
                            output.extend([marker, chunk])
                            output.extend(pattern)
                            rep -= chunk
                        pos = scan
                        matched_block = True
                        break
                if not matched_block:
                    if 0x1B <= value <= 0x1F:
                        output.extend([0x1B, 1, value])
                    else:
                        output.append(value)
                    pos += 1
    return bytes(output)


def encode_file(raster: Raster, cells: Optional[bytes] = None) -> bytes:
    cells = raster.cells if cells is None else bytes(cells)
    if len(raster.header) != HEADER_SIZE or len(cells) != raster.width * raster.height:
        raise FormatError('Header and raster size must match')
    width, last_row = struct.unpack_from('<HH', raster.header, 0x34)
    if (width, last_row + 1) != (raster.width, raster.height):
        raise FormatError('Changing dimensions requires additional header reconstruction')
    return raster.header + encode_payload(cells, raster.width)


def load_logical_mode1(raster: Raster) -> Tuple[int, int, bytes, bytes]:
    """Reconstruct the logical design grid from a Mode 1 `Raster` (`put_wac` at `0x10008eb0`).

    Returns `(logical_width, logical_height, logical_codes, logical_canvas_colors)`:
    - `logical_codes`: knit codes (`1..7`, or `9` if all feeders are MISS/TUCK) in left-to-right design order
    - `logical_canvas_colors`: canvas color indices via `COLOR_TABLE` (`dbc734`)
    """
    lw = raster.logical_width
    lh = raster.logical_height
    f_cnt = raster.feeder_count
    if lw <= 0 or lh <= 0 or lw > raster.width:
        raise FormatError('Invalid Mode 1 logical dimensions')

    # Default background in canvas is color 2 (which maps to code 9 / MISS)
    logical_colors = bytearray([COLOR_TABLE[9]]) * (lw * lh)
    for sy in range(min(raster.height, lh * f_cnt)):
        ly = sy // f_cnt
        srow = raster.cells[sy * raster.width:(sy + 1) * raster.width]
        for sx in range(lw):
            code = srow[sx]
            if code < 8 or code > 14:
                lx = (lw - 1) - sx
                logical_colors[ly * lw + lx] = COLOR_TABLE[code]

    logical_codes = bytes(RECOLOR_TABLE[c] for c in logical_colors)
    return lw, lh, logical_codes, bytes(logical_colors)


def compile_mode1(
    logical_width: int,
    logical_height: int,
    design_grid: bytes,
    settings: Optional[MachineSettings] = None,
    *,
    input_is_canvas_color: bool = False,
) -> Raster:
    """Compile a logical design grid into a Mode 1 `Raster` (`FUN_1000a200` at `0x1000a200`).

    - `design_grid`: `logical_width * logical_height` bytes in left-to-right, top-to-bottom order.
      By default (`input_is_canvas_color=False`), values are knit codes (`1..7` for colors, `8` tuck, `9` miss).
      If `input_is_canvas_color=True`, values are canvas color indices mapped through `RECOLOR_TABLE`.
    """
    if len(design_grid) != logical_width * logical_height:
        raise FormatError('design_grid length must equal logical_width * logical_height')

    if settings is None:
        settings = MachineSettings.create(
            mode=1,
            logical_width=logical_width,
            logical_height=logical_height,
        )

    last_f = 0
    for idx in range(24):
        if settings.knit_masks[idx] != 0 or settings.tuck_masks[idx] != 0:
            last_f = idx
    feeder_count = last_f + 1
    storage_width = calc_storage_width(logical_width)
    storage_height = logical_height * feeder_count

    if (
        settings.mode != 1
        or settings.logical_width != logical_width
        or settings.logical_height != logical_height
        or settings.feeder_count != feeder_count
        or settings.storage_width != storage_width
        or settings.storage_height != storage_height
    ):
        settings = replace(
            settings,
            mode=1,
            feeder_count=feeder_count,
            header_c_field=feeder_count,
            logical_width=logical_width,
            logical_height=logical_height,
            logical_height_2=logical_height,
            width_ffe6=logical_width,
            storage_width=storage_width,
            storage_height=storage_height,
            magic_prefix=None,
        )

    c_table_codes = [
        RECOLOR_TABLE[c] if c != 0xFF else -1
        for c in settings.c_table
    ]

    cells = bytearray([9]) * (storage_width * storage_height)
    out_row = 0
    for ly in range(logical_height):
        row_slice = design_grid[ly * logical_width:(ly + 1) * logical_width]
        for f_idx in range(feeder_count):
            km = settings.knit_masks[f_idx]
            tm = settings.tuck_masks[f_idx]
            row_start = out_row * storage_width
            for lx in range(logical_width):
                raw_val = row_slice[lx]
                code = RECOLOR_TABLE[raw_val] if input_is_canvas_color else raw_val
                bit_idx = 0
                while bit_idx < 32:
                    if c_table_codes[bit_idx] == code:
                        break
                    bit_idx += 1
                bit = (1 << bit_idx) if bit_idx < 32 else 0
                if (km & bit) == 0:
                    if (tm & bit) == 0:
                        code = 9
                    elif code < 8 or code > 14:
                        code = 8
                sx = (logical_width - 1) - lx
                cells[row_start + sx] = code
            out_row += 1

    header = build_header(settings)
    return Raster(header, storage_width, storage_height, bytes(cells))


def compile_mode2(
    logical_width: int,
    height: int,
    grid: bytes,
    settings: Optional[MachineSettings] = None,
    *,
    expand_feeders: bool = False,
    flip_x: bool = True,
    input_is_canvas_color: bool = False,
) -> Raster:
    """Compile a Mode 2 design or work-canvas grid into a `Raster` (`FUN_10008710` + `FUN_1000ac90`).

    - When `expand_feeders=True`, `grid` has `height` logical design rows and each row is repeated
      `settings.feeder_count` times (`storage_height = height * feeder_count`).
    - When `expand_feeders=False`, `grid` already contains `height` feeder rows (`storage_height = height`).
    """
    if len(grid) != logical_width * height:
        raise FormatError('grid length must equal logical_width * height')

    if settings is None:
        feeder_count = 2
        logical_height = height if expand_feeders else max(1, height // feeder_count)
        settings = MachineSettings.create(
            mode=2,
            feeder_count=feeder_count,
            logical_width=logical_width,
            logical_height=logical_height,
        )

    feeder_count = settings.feeder_count
    storage_width = calc_storage_width(logical_width)
    storage_height = height * feeder_count if expand_feeders else height
    logical_height = storage_height

    if (
        settings.mode != 2
        or settings.logical_width != logical_width
        or settings.logical_height != logical_height
        or settings.storage_width != storage_width
        or settings.storage_height != storage_height
    ):
        settings = replace(
            settings,
            mode=2,
            logical_width=logical_width,
            logical_height=logical_height,
            logical_height_2=logical_height,
            width_ffe6=logical_width,
            storage_width=storage_width,
            storage_height=storage_height,
            magic_prefix=None,
        )

    cells = bytearray([9]) * (storage_width * storage_height)
    out_row = 0
    for y in range(height):
        raw_row = grid[y * logical_width:(y + 1) * logical_width]
        codes = bytes(RECOLOR_TABLE[b] for b in raw_row) if input_is_canvas_color else bytes(raw_row)
        if flip_x:
            codes = codes[::-1]
        repeats = feeder_count if expand_feeders else 1
        for _ in range(repeats):
            start = out_row * storage_width
            cells[start:start + logical_width] = codes
            out_row += 1

    header = build_header(settings)
    return Raster(header, storage_width, storage_height, bytes(cells))
