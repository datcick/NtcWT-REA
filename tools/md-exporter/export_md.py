"""Generate diagnostic MD files for opening in the original NTC program."""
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

from md_codec import Raster, FormatError, decode_file, encode_file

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
        rectangle(width - 17, 3, 13, 5, 2)
        rectangle(width - 9, height - 12, 5, 8, 1)
    elif name == 'stripes':
        for index, code in enumerate(range(1, 8)):
            rectangle(4 + index * 13, 10, 10, 40, code)
    else:
        raise ValueError('Unknown diagnostic pattern')
    return bytes(cells)


def diagnostic_storage(raster, logical_cells, logical_height, flip_x=True):
    """Experimental two-feeder presentation; does not implement machine compilation."""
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
    return {'file': path.name, 'kind': kind, 'sha256': sha256(data).hexdigest(),
            'size': len(data), 'header_sha256': sha256(raster.header).hexdigest(),
            'storage_width': raster.width, 'storage_height': raster.height,
            'logical_width_hint': raster.logical_width, 'feeder_count_hint': raster.feeder_count,
            'codes': dict(sorted(Counter(raster.cells).items()))}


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
