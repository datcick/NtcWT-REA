"""Generate and inspect NTC `.MD` files with configurable machine settings."""
import argparse
from collections import Counter
from datetime import datetime, timezone, timedelta
from hashlib import sha256
from pathlib import Path
import json
import os
import struct
import sys
import zlib

from md_codec import (
    FormatError,
    MachineSettings,
    Raster,
    compile_mode1,
    compile_mode2,
    decode_file,
    encode_file,
)

PROJECT = Path(__file__).resolve().parents[2]


def legacy_directory():
    override = os.environ.get('NTC_LEGACY_DIR')
    if override:
        return Path(override).expanduser().resolve()
    candidates = [PROJECT / '.local' / 'legacy' / 'PaiLung NtcWT',
                  PROJECT / 'PaiLung NtcWT', PROJECT.parent / 'PaiLung NtcWT']
    return next((path for path in candidates if path.is_dir()), candidates[0])


LEGACY_DIR = legacy_directory()
DEFAULT_TEMPLATE = LEGACY_DIR / 'USER' / 'H-13A.MD'
TEMPLATE_SHA256 = 'b0ab26e8f75f50e6d9ddbb933ca7bcac7aa398583290074cf0a4ae6eb4a97a49'
PALETTE = [(35, 41, 50), (232, 73, 84), (39, 146, 230), (245, 187, 54),
           (70, 177, 120), (162, 107, 209), (42, 183, 194), (236, 132, 50),
           (130, 141, 153), (245, 246, 248)]


def write_png(path, cells, width, height, scale=6):
    """Small dependency-free PNG preview. Palette is diagnostic, not recovered RGB."""
    scanlines = bytearray()
    for y in range(height):
        line = bytearray([0])
        for x in range(width):
            value = cells[y * width + x]
            color = PALETTE[value] if value < len(PALETTE) else (235, 50, 205)
            line.extend(bytes(color) * scale)
        for _ in range(scale):
            scanlines.extend(line)
    def chunk(kind, body):
        return struct.pack('>I', len(body)) + kind + body + struct.pack('>I', zlib.crc32(kind + body) & 0xFFFFFFFF)
    image = b'\x89PNG\r\n\x1a\n'
    image += chunk(b'IHDR', struct.pack('>IIBBBBB', width * scale, height * scale, 8, 2, 0, 0, 0))
    image += chunk(b'IDAT', zlib.compress(scanlines)) + chunk(b'IEND', b'')
    path.write_bytes(image)


def test_pattern(name, width, height):
    cells = bytearray([9]) * (width * height)
    def rectangle(x, y, w, h, code):
        for row in range(y, min(y + h, height)):
            for column in range(x, min(x + w, width)):
                cells[row * width + column] = code
    if name == 'letter-l':
        rectangle(12, 9, 7, 40, 1)
        rectangle(12, 42, 42, 7, 1)
        rectangle(3, 3, 5, 5, 2)
        rectangle(max(0, width - 17), 3, 13, 5, 2)
        rectangle(max(0, width - 9), max(0, height - 12), 5, 8, 1)
    elif name == 'stripes':
        for index, code in enumerate(range(1, 8)):
            rectangle(4 + index * 13, 10, 10, max(1, height - 20), code)
    elif name == 'checker':
        for y in range(height):
            for x in range(width):
                cells[y * width + x] = ((x // 4 + y // 4) % 3) + 1
    else:
        raise ValueError(f'Unknown diagnostic pattern: {name}')
    return bytes(cells)


def diagnostic_storage(raster, logical_cells, logical_height, flip_x=True):
    """Two-feeder Mode 2 presentation matching `NTC_SaveWac` (`FUN_10008710`) + `save_wac` (`FUN_1000ac90`)."""
    logical_width = raster.logical_width
    feeder_count = raster.feeder_count
    if logical_height * feeder_count != raster.height:
        raise FormatError('Logical height must match the preserved feeder count')
    output = bytearray([9]) * (raster.width * raster.height)
    for y in range(logical_height):
        row = logical_cells[y * logical_width:(y + 1) * logical_width]
        if flip_x:
            row = row[::-1]
        for feeder in range(feeder_count):
            start = (y * feeder_count + feeder) * raster.width
            output[start:start + logical_width] = row
    return bytes(output)


def file_details(path, data, raster, kind):
    info = {
        'file': path.name,
        'kind': kind,
        'sha256': sha256(data).hexdigest(),
        'size': len(data),
        'header_sha256': sha256(raster.header).hexdigest(),
        'storage_width': raster.width,
        'storage_height': raster.height,
        'logical_width_hint': raster.logical_width,
        'logical_height_hint': raster.logical_height,
        'feeder_count_hint': raster.feeder_count,
        'mode': raster.mode,
        'codes': dict(sorted(Counter(raster.cells).items())),
    }
    settings = raster.settings
    if settings is not None:
        active_masks = [
            {'feeder': idx + 1, 'knit_mask': settings.knit_masks[idx], 'tuck_mask': settings.tuck_masks[idx]}
            for idx in range(settings.feeder_count)
        ]
        info['machine_settings'] = {
            'pattern_name': settings.pattern_name,
            'date_code': settings.date_code,
            'gauge': settings.gauge,
            'needles': settings.needles,
            'feeder_count': settings.feeder_count,
            'mode': settings.mode,
            'three_four_way': '4-way (4f)' if settings.three_four_way == 2 else '3-way (3f)',
            'knit_tran': settings.knit_tran,
            'slv_enabled': settings.table_slv_enabled,
            'slv_value': settings.table_slv_value,
            'feeder_masks': active_masks,
        }
    return info


def generate(args):
    template_data = args.template.read_bytes()
    if sha256(template_data).hexdigest() != TEMPLATE_SHA256:
        raise FormatError('This diagnostic generator supports only the original H-13A.MD template')
    raster = decode_file(template_data)
    if (raster.width, raster.height, raster.logical_width, raster.feeder_count, raster.mode) != (256, 120, 100, 2, 2):
        raise FormatError('Template dimensions or mode do not match the tested profile')
    output_dir = args.output_dir
    if output_dir is None:
        stamp = datetime.now(timezone(timedelta(hours=7))).strftime('%Y%m%d-%H%M%S')
        output_dir = PROJECT / 'output' / 'export-tests' / stamp
    if output_dir.exists() and any(output_dir.iterdir()):
        raise FormatError('Output directory must be new or empty; existing files are preserved')
    output_dir.mkdir(parents=True, exist_ok=True)
    logical_height = raster.height // raster.feeder_count
    records = []
    outputs = [('BASE.MD', template_data, 'unaltered original control'),
               ('SAME.MD', encode_file(raster), 'original cells re-encoded by our writer')]
    for filename, pattern in [('LTEST.MD', 'letter-l'), ('COLOR.MD', 'stripes')]:
        logical = test_pattern(pattern, raster.logical_width, logical_height)
        cells = diagnostic_storage(raster, logical, logical_height)
        outputs.append((filename, encode_file(raster, cells), 'new experimental diagnostic pattern'))
        write_png(output_dir / (Path(filename).stem + '-design.png'), logical, raster.logical_width, logical_height)
    # Compare alternative horizontal orientation while holding all other fields fixed.
    logical = test_pattern('letter-l', raster.logical_width, logical_height)
    outputs.append(('LFLIP.MD', encode_file(raster, diagnostic_storage(raster, logical, logical_height, False)),
                    'same L test with opposite horizontal storage direction'))
    for filename, data, kind in outputs:
        decoded = decode_file(data)
        if decoded.header != raster.header:
            raise AssertionError('Diagnostic generation changed template metadata')
        if filename == 'SAME.MD' and decoded.cells != raster.cells:
            raise AssertionError('Re-encoded original changed storage codes')
        path = output_dir / filename
        path.write_bytes(data)
        records.append(file_details(path, data, decoded, kind))
        cropped = b''.join(decoded.cells[y * raster.width:y * raster.width + raster.logical_width]
                           for y in range(raster.height))
        write_png(output_dir / (path.stem + '-storage.png'), cropped, raster.logical_width, raster.height, 4)
    report = {'status': 'generated; original-program acceptance pending',
              'template': str(args.template.resolve()), 'template_sha256': TEMPLATE_SHA256,
              'header_policy': 'all 1024 original header bytes preserved',
              'scope': 'diagnostic loader tests, not validated machine-ready output',
              'logical_preview': '100x60 inferred normal view; each design row repeated for 2 stored feeder rows',
              'palette': 'preview colors are arbitrary labels for numeric codes, not original-program RGB',
              'files': records}
    (output_dir / 'manifest.json').write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    (output_dir / 'OPEN-FIRST.txt').write_text(OPEN_FIRST, encoding='utf-8-sig')
    print(f'Generated files: {output_dir.resolve()}')
    print('Open BASE.MD, then SAME.MD, then LTEST.MD and COLOR.MD in the original program.')
    print('Actual application compatibility is awaiting your test; previews use diagnostic colors.')


OPEN_FIRST = '''ชุดไฟล์สำหรับเปิดทดสอบในโปรแกรม NTC เดิม

1. BASE.MD = สำเนา H-13A.MD เดิมทุกไบต์ ใช้ตรวจว่าขั้นตอนเปิดไฟล์ถูกต้อง
2. SAME.MD = ลายเดิม แต่บีบอัด/เขียนข้อมูลใหม่ด้วยเครื่องมือเรา
   ต้องได้ลายและขนาดเหมือน BASE.MD เมื่อใช้คำสั่งเปิดเดียวกัน
3. LTEST.MD = ลายใหม่รูปตัว L มีจุดมุมซ้ายบน แถบมุมขวาบน และจุดขวาล่าง
4. COLOR.MD = แถบแนวตั้ง 7 แถบ ใช้รหัส 1 ถึง 7 จากซ้ายไปขวาใน design preview
5. LFLIP.MD = ลายตัว L เดียวกันโดยกลับลำดับแนวนอน ใช้เทียบถ้า LTEST กลับด้าน

ให้ใช้คำสั่งเปิดไฟล์ .MD / โหลดลายเดิมที่เคยใช้ ไม่ใช่คำสั่งเปิด BMP
ถ้ามีตัวเลือกอ่านลายกับอ่าน M/C code ให้จดว่าทดสอบด้วยตัวเลือกใด
โหมดอ่าน M/C code อาจแสดงข้อมูล feeder เต็ม 100x120
ภาพออกแบบ 100x60 เป็นมุมมองคาดหมายของโหมดรวม feeder; ยังรอทดสอบจริง
ภาพ *-storage.png แสดงข้อมูล 100 คอลัมน์แรกก่อนรวม feeder (120 แถว)
ภาพ *-design.png แสดงลายที่ตั้งใจสร้าง สี preview เป็นตัวแทนรหัส ไม่รับรอง RGB เดิม
ชื่อภายใน header ยังคง H-13A เพื่อให้การทดลองเปลี่ยนเฉพาะ payload

หลังเปิด ให้บอกชื่อไฟล์ คำสั่ง/โหมดที่ใช้ ขนาดที่โปรแกรมแสดง ลายที่เห็น และข้อความ error
ถ้า SAME ไม่เหมือน BASE ให้หยุดตีความไฟล์ลายใหม่แล้วรายงานความต่างก่อน
ไฟล์เหล่านี้เป็นการทดสอบเปิดในโปรแกรม ยังไม่ได้ยืนยันว่าใช้กับเครื่องถักได้
'''


def _nearest_ntc_code(r, g, b):
    best_code = 9
    best_dist = 1 << 30
    for code, (pr, pg, pb) in enumerate(PALETTE):
        dist = (r - pr) ** 2 + (g - pg) ** 2 + (b - pb) ** 2
        if dist < best_dist:
            best_dist = dist
            best_code = code
    return best_code


def read_bmp_to_cells(path):
    """Read an uncompressed 8-bit, 24-bit, or 32-bit Windows .BMP into (width, height, cells)."""
    buf = Path(path).read_bytes()
    if len(buf) < 54 or buf[:2] != b'BM':
        raise FormatError('Invalid BMP file signature')
    data_offset = struct.unpack_from('<I', buf, 10)[0]
    header_size = struct.unpack_from('<I', buf, 14)[0]
    width, raw_height, planes, bpp, compression = struct.unpack_from('<iiHHI', buf, 18)
    if compression != 0:
        raise FormatError('Compressed BMP is not supported; save as uncompressed 8-bit or 24-bit BMP')
    top_down = raw_height < 0
    height = abs(raw_height)
    cells = bytearray(width * height)

    if bpp == 8:
        num_colors = struct.unpack_from('<I', buf, 46)[0] or 256
        pal_off = 14 + header_size
        code_map = bytearray(256)
        for i in range(min(256, num_colors)):
            b, g, r, _ = struct.unpack_from('<BBBB', buf, pal_off + i * 4)
            code_map[i] = i if (i < len(PALETTE) and (r, g, b) == PALETTE[i]) else _nearest_ntc_code(r, g, b)
        row_stride = (width + 3) & ~3
        for y in range(height):
            dst_y = y if top_down else (height - 1 - y)
            src_off = data_offset + y * row_stride
            dst_off = dst_y * width
            for x in range(width):
                cells[dst_off + x] = code_map[buf[src_off + x]]
    elif bpp in (24, 32):
        bytes_per_px = bpp // 8
        row_stride = (width * bytes_per_px + 3) & ~3
        for y in range(height):
            dst_y = y if top_down else (height - 1 - y)
            src_off = data_offset + y * row_stride
            dst_off = dst_y * width
            for x in range(width):
                p = src_off + x * bytes_per_px
                b, g, r = buf[p], buf[p + 1], buf[p + 2]
                cells[dst_off + x] = _nearest_ntc_code(r, g, b)
    else:
        raise FormatError(f'Unsupported BMP bit depth: {bpp}')
    return width, height, bytes(cells)


def write_bmp(path, cells, width, height):
    """Write pattern grid as a 24-bit Windows .BMP file."""
    row_stride = (width * 3 + 3) & ~3
    pixel_size = row_stride * height
    file_size = 54 + pixel_size
    out = bytearray(file_size)
    struct.pack_into('<2sIHHI', out, 0, b'BM', file_size, 0, 0, 54)
    struct.pack_into('<IiiHHIIiiII', out, 14, 40, width, height, 1, 24, 0, pixel_size, 2835, 2835, 0, 0)
    for y in range(height):
        src_row = (height - 1 - y) * width
        dst_row = 54 + y * row_stride
        for x in range(width):
            code = cells[src_row + x]
            r, g, b = PALETTE[code] if code < len(PALETTE) else (235, 50, 205)
            p = dst_row + x * 3
            out[p] = b
            out[p + 1] = g
            out[p + 2] = r
    Path(path).write_bytes(out)


def _parse_mask_list(raw_text):
    if not raw_text:
        return None
    return [int(item.strip(), 0) for item in raw_text.split(',') if item.strip()]


def build_custom(args):
    knit_masks = _parse_mask_list(args.knit_masks)
    tuck_masks = _parse_mask_list(args.tuck_masks)
    date_code = args.date or datetime.now(timezone(timedelta(hours=7))).strftime('%Y%m%d')

    if getattr(args, 'bmp', None) is not None:
        bmp_w, bmp_h, logical = read_bmp_to_cells(args.bmp)
        width, height = bmp_w, bmp_h
    else:
        width, height = args.width, args.height
        logical = test_pattern(args.pattern, width, height)

    settings = MachineSettings.create(
        pattern_name=args.name,
        date_code=date_code,
        mode=args.mode,
        gauge=args.gauge,
        needles=args.needles,
        feeder_count=args.feeders,
        logical_width=width,
        logical_height=height,
        knit_masks=knit_masks,
        tuck_masks=tuck_masks,
        knit_tran=args.knit_tran,
    )

    if args.mode == 1:
        raster = compile_mode1(width, height, logical, settings)
    elif args.mode == 2:
        raster = compile_mode2(width, height, logical, settings, expand_feeders=True)
    else:
        raise FormatError('Custom build currently supports Mode 1 and Mode 2')

    data = encode_file(raster)
    out_path = args.output.resolve()
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_bytes(data)

    if args.preview:
        write_png(out_path.with_name(out_path.stem + '-design.png'), logical, width, height)
        write_bmp(out_path.with_name(out_path.stem + '-design.bmp'), logical, width, height)
        cropped = b''.join(
            raster.cells[y * raster.width:y * raster.width + raster.logical_width]
            for y in range(raster.height)
        )
        write_png(out_path.with_name(out_path.stem + '-storage.png'), cropped, raster.logical_width, raster.height, 4)

    print(json.dumps(file_details(out_path, data, raster, f'compiled mode {args.mode} pattern'), indent=2))


def inspect(args):
    data = args.path.read_bytes()
    raster = decode_file(data)
    print(json.dumps(file_details(args.path, data, raster, 'inspected stored raster'), indent=2))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_subparsers(dest='command', required=True)
    gen = commands.add_parser('generate', help='Generate a new diagnostic test pack')
    gen.add_argument('--template', type=Path, default=DEFAULT_TEMPLATE)
    gen.add_argument('--output-dir', type=Path)
    gen.set_defaults(run=generate)

    bld = commands.add_parser('build', help='Compile a pattern or BMP file into an MD file with custom machine settings')
    bld.add_argument('--output', type=Path, required=True, help='Output .MD file path')
    bld.add_argument('--bmp', type=Path, default=None, help='Input .BMP file path to compile into .MD')
    bld.add_argument('--pattern', choices=['letter-l', 'stripes', 'checker'], default='letter-l')
    bld.add_argument('--name', default='CUSTOM', help='8-char pattern name stored in header')
    bld.add_argument('--date', default=None, help='8-char YYYYMMDD date string')
    bld.add_argument('--mode', type=int, choices=[1, 2], default=1, help='1 = Mode 1 (feeder masks), 2 = Mode 2')
    bld.add_argument('--gauge', type=int, default=20, help='Machine gauge (e.g. 16, 20, 22, 24, 28)')
    bld.add_argument('--needles', type=int, default=1656, help='Total cylinder needles (e.g. 1440, 1656, 1872)')
    bld.add_argument('--feeders', type=int, default=3, help='Number of active feeders (1..24)')
    bld.add_argument('--width', type=int, default=72, help='Logical design width in needles')
    bld.add_argument('--height', type=int, default=60, help='Logical design height in courses')
    bld.add_argument('--knit-masks', default=None, help='Comma-separated uint32 knit masks per feeder (e.g. 1,2,4)')
    bld.add_argument('--tuck-masks', default=None, help='Comma-separated uint32 tuck masks per feeder (e.g. 0,1,0)')
    bld.add_argument('--knit-tran', type=int, choices=[1, 2], default=1, help='1 = single pass, 2 = rib/transfer repeat')
    bld.add_argument('--preview', action='store_true', help='Also emit *-design.png and *-storage.png previews')
    bld.set_defaults(run=build_custom)

    info = commands.add_parser('inspect', help='Decode and summarize an existing MD file')
    info.add_argument('path', type=Path)
    info.set_defaults(run=inspect)
    args = parser.parse_args()
    try:
        args.run(args)
    except (OSError, FormatError) as error:
        print(f'Export failed: {error}', file=sys.stderr)
        return 1
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
