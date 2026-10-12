"""Experimental NTC MD storage codec, reconstructed from shipped files and REA.

This handles stored code bytes, not all mode/feeder conversion rules.
Header bytes are preserved. See README.md for scope and evidence.
"""
from dataclasses import dataclass
import struct

HEADER_SIZE = 0x400
MAX_CELLS = 16 * 1024 * 1024
BLOCK_MARKERS = {0x1C: 2, 0x1D: 3, 0x1F: 4}


class FormatError(ValueError):
    pass


@dataclass(frozen=True)
class Raster:
    header: bytes
    width: int
    height: int
    cells: bytes

    @property
    def logical_width(self):
        return struct.unpack_from('<H', self.header, 0x1B2)[0]

    @property
    def mode(self):
        return self.header[0x1B1]

    @property
    def feeder_count(self):
        text = self.header[0x28:0x32].split(b'C', 1)[0].strip()
        return int(text) if text.isdigit() and int(text) else 1


def decode_payload(payload, expected_cells):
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


def decode_file(data):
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


def encode_payload(cells, row_width):
    """Emit only literal, 1B and 1E tokens understood by the original loader.

    Runs never cross row boundaries, matching the original writer's loop.
    Block repeat optimization is unnecessary for compatibility.
    """
    if row_width <= 0 or not cells or len(cells) % row_width:
        raise FormatError('Cells must contain complete nonempty rows')
    output = bytearray()
    for start in range(0, len(cells), row_width):
        row = cells[start:start + row_width]
        position = 0
        while position < len(row):
            value = row[position]
            end = position + 1
            while end < len(row) and row[end] == value and end - position < 65535:
                end += 1
            count = end - position
            if count >= 256:
                output.extend([0x1E, count >> 8, count & 255, value])
            elif count >= 4:
                output.extend([0x1B, count, value])
            else:
                for _ in range(count):
                    if 0x1B <= value <= 0x1F:
                        output.extend([0x1B, 1, value])
                    else:
                        output.append(value)
            position = end
    return bytes(output)


def encode_file(raster, cells=None):
    cells = raster.cells if cells is None else bytes(cells)
    if len(raster.header) != HEADER_SIZE or len(cells) != raster.width * raster.height:
        raise FormatError('Header and raster size must match')
    width, last_row = struct.unpack_from('<HH', raster.header, 0x34)
    if (width, last_row + 1) != (raster.width, raster.height):
        raise FormatError('Changing dimensions requires additional header reconstruction')
    return raster.header + encode_payload(cells, raster.width)
