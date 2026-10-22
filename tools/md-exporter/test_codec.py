import unittest
from collections import Counter
from md_codec import (
    COLOR_TABLE,
    RECOLOR_TABLE,
    FormatError,
    MachineSettings,
    build_header,
    compile_mode1,
    compile_mode2,
    decode_file,
    decode_payload,
    encode_file,
    encode_payload,
    load_logical_mode1,
    parse_header_settings,
)
from export_md import DEFAULT_TEMPLATE, LEGACY_DIR, diagnostic_storage, test_pattern


class CodecTests(unittest.TestCase):
    def test_original_loader_token_examples(self):
        # Explicit expected bytes, independently derived from the REA loader branches.
        payload = bytes.fromhex('1b 04 02 1c 03 01 09 1d 02 03 04 05 1f 02 06 07 08 09 1e 01 00 09')
        expected = bytes([2]) * 4 + bytes([1, 9]) * 3 + bytes([3, 4, 5]) * 2
        expected += bytes([6, 7, 8, 9]) * 2 + bytes([9]) * 256
        self.assertEqual(decode_payload(payload, len(expected)), expected)

    def test_literal_control_values_are_escaped(self):
        cells = bytes(range(256))
        encoded = encode_payload(cells, 256)
        self.assertIn(bytes([0x1B, 1, 0x1E]), encoded)
        self.assertEqual(decode_payload(encoded, 256), cells)

    def test_writer_boundaries_match_known_tokens(self):
        self.assertEqual(encode_payload(bytes([9]) * 256, 256), bytes.fromhex('1e 01 00 09'))
        self.assertEqual(encode_payload(bytes([7]) * 255, 255), bytes.fromhex('1b ff 07'))
        self.assertEqual(encode_payload(bytes([2]) * 3, 3), bytes([2, 2, 2]))
        # Block repeat tokens 1C (2-byte), 1D (3-byte), 1F (4-byte) when total bytes > 4
        self.assertEqual(encode_payload(bytes([1, 9]) * 3, 6), bytes.fromhex('1c 03 01 09'))
        self.assertEqual(encode_payload(bytes([3, 4, 5]) * 2, 6), bytes.fromhex('1d 02 03 04 05'))
        self.assertEqual(encode_payload(bytes([6, 7, 8, 9]) * 2, 8), bytes.fromhex('1f 02 06 07 08 09'))
        for width in [1, 3, 4, 255, 256, 65535]:
            cells = bytes([7]) * width
            self.assertEqual(decode_payload(encode_payload(cells, width), width), cells)

    def test_reject_truncation_overflow_and_wrong_length(self):
        for payload, expected in [(b'\x1e\x01', 256), (b'\x1c\x02\x01', 4),
                                  (b'\x1b\x20\x09', 1), (b'\x01', 2), (b'', 0)]:
            with self.subTest(payload=payload), self.assertRaises(FormatError):
                decode_payload(payload, expected)

    def test_color_and_recolor_tables_are_bijective(self):
        self.assertEqual(len(COLOR_TABLE), 256)
        self.assertEqual(len(RECOLOR_TABLE), 256)
        for code in range(256):
            color = COLOR_TABLE[code]
            self.assertEqual(RECOLOR_TABLE[color], code)
        # Verify key Wt_dvc.dat mappings (Code 1..9 -> Color)
        self.assertEqual(COLOR_TABLE[1], 8)
        self.assertEqual(COLOR_TABLE[2], 4)
        self.assertEqual(COLOR_TABLE[3], 12)
        self.assertEqual(COLOR_TABLE[4], 9)
        self.assertEqual(COLOR_TABLE[5], 7)
        self.assertEqual(COLOR_TABLE[6], 14)
        self.assertEqual(COLOR_TABLE[7], 3)
        self.assertEqual(COLOR_TABLE[8], 5)  # TUCK
        self.assertEqual(COLOR_TABLE[9], 2)  # MISS

    def test_synthetic_header_and_mode1_mask_compilation(self):
        # 3 feeders:
        # Feeder 0 knits bit 0 (Code 1), tucks bit 1 (Code 2)
        # Feeder 1 knits bit 1 (Code 2), misses others
        # Feeder 2 knits bit 2 (Code 3), tucks bit 0 (Code 1)
        settings = MachineSettings.create(
            pattern_name='TESTM1',
            date_code='20261022',
            mode=1,
            gauge=24,
            needles=1872,
            feeder_count=3,
            logical_width=4,
            logical_height=2,
            knit_masks=[0b001, 0b010, 0b100],
            tuck_masks=[0b010, 0b000, 0b001],
            knit_tran=2,
        )
        hdr = build_header(settings)
        parsed = parse_header_settings(hdr)
        self.assertEqual(build_header(parsed), hdr)
        self.assertEqual(parsed.gauge, 24)
        self.assertEqual(parsed.needles, 1872)
        self.assertEqual(parsed.feeder_count, 3)
        self.assertEqual(parsed.table_knit_tran, 2)

        # Row 0 left-to-right codes: [1, 2, 3, 9]
        # Row 1 left-to-right codes: [3, 1, 2, 1]
        design = bytes([1, 2, 3, 9, 3, 1, 2, 1])
        raster = compile_mode1(4, 2, design, settings)
        self.assertEqual((raster.width, raster.height), (256, 6))

        # Storage columns 0..3 are reversed horizontally (sx = 3 - lx), so lx = [0,1,2,3] -> sx = [3,2,1,0]
        # Row 0 (ly=0, feeder 0): lx codes [1, 2, 3, 9] -> feeder 0 outputs [1 (knit), 8 (tuck), 9 (miss), 9 (miss)]
        # Reversed at sx 0..3: [9, 9, 8, 1]
        self.assertEqual(raster.cells[0:4], bytes([9, 9, 8, 1]))
        # Row 1 (ly=0, feeder 1): lx codes [1, 2, 3, 9] -> feeder 1 outputs [9, 2, 9, 9] -> reversed: [9, 9, 2, 9]
        self.assertEqual(raster.cells[256:260], bytes([9, 9, 2, 9]))
        # Row 2 (ly=0, feeder 2): lx codes [1, 2, 3, 9] -> feeder 2 outputs [8 (tuck), 9, 3 (knit), 9] -> reversed: [9, 3, 9, 8]
        self.assertEqual(raster.cells[512:516], bytes([9, 3, 9, 8]))

        # Round-trip back via load_logical_mode1 (put_wac compositing)
        lw, lh, roundtrip_codes, _ = load_logical_mode1(raster)
        self.assertEqual((lw, lh), (4, 2))
        self.assertEqual(roundtrip_codes, design)

    def test_synthetic_mode2_compilation(self):
        settings = MachineSettings.create(
            pattern_name='TESTM2',
            date_code='20261022',
            mode=2,
            gauge=20,
            needles=1656,
            feeder_count=2,
            logical_width=6,
            logical_height=3,
        )
        design = bytes([
            1, 2, 3, 4, 5, 6,
            6, 5, 4, 3, 2, 1,
            1, 1, 2, 2, 3, 3,
        ])
        raster = compile_mode2(6, 3, design, settings, expand_feeders=True)
        self.assertEqual((raster.width, raster.height), (256, 6))
        self.assertEqual(raster.cells[0:6], bytes([6, 5, 4, 3, 2, 1]))
        self.assertEqual(raster.cells[256:262], bytes([6, 5, 4, 3, 2, 1]))
        self.assertEqual(decode_file(encode_file(raster)).cells, raster.cells)

    @unittest.skipUnless((LEGACY_DIR / 'USER' / '12C.MD').is_file(), 'Local legacy fixture is unavailable')
    def test_small_original_fixture_coordinates(self):
        raster = decode_file((LEGACY_DIR / 'USER' / '12C.MD').read_bytes())
        self.assertEqual((raster.width, raster.height), (256, 21))
        self.assertEqual(raster.cells[256:260], bytes([9, 7, 9, 7]))
        self.assertEqual(raster.cells[9 * 256:9 * 256 + 4], bytes([1]) * 4)
        self.assertEqual(Counter(raster.cells), {9: 5352, 7: 8, 1: 8, 2: 8})

    @unittest.skipUnless(LEGACY_DIR.is_dir(), 'Local legacy corpus is unavailable')
    def test_original_corpus_expansion_and_exact_reencoding(self):
        dimensions = {
            'USER/12C.MD': (256, 21), 'USER/13C.MD': (256, 21),
            'USER/2C.MD': (256, 21), 'USER/BC.MD': (256, 21),
            'USER/A.MD': (256, 34), 'USER/H-13A.MD': (256, 120),
            'USER/1C.MD': (256, 441), 'USER/0.MD': (256, 562),
            'WAC/A.MD': (512, 1038), 'WAC/Test00.md': (2048, 2462),
            'PCX/ts01-01a.MD': (2816, 720), 'PCX/ts10-002.MD': (2816, 288),
        }
        for name, size in dimensions.items():
            with self.subTest(name=name):
                fixture = LEGACY_DIR / name
                if not fixture.is_file():
                    self.skipTest(f'Local legacy fixture is unavailable: {name}')
                original = fixture.read_bytes()
                raster = decode_file(original)
                self.assertEqual((raster.width, raster.height), size)
                encoded = encode_file(raster)
                self.assertEqual(encoded[:1024], original[:1024])
                self.assertEqual(decode_file(encoded).cells, raster.cells)
                # Standard @SUBPTKF NTC files must match 100% byte-for-byte on both header and payload
                if not name.startswith('PCX/'):
                    self.assertEqual(encoded, original)
                    settings = parse_header_settings(original[:1024])
                    self.assertEqual(build_header(settings), original[:1024])

    @unittest.skipUnless(LEGACY_DIR.is_dir(), 'Local legacy corpus is unavailable')
    def test_mode1_full_file_roundtrip_matches_original_bytes(self):
        for name in ('USER/0.MD', 'WAC/A.MD'):
            with self.subTest(name=name):
                fixture = LEGACY_DIR / name
                if not fixture.is_file():
                    self.skipTest(f'Local legacy fixture is unavailable: {name}')
                original = fixture.read_bytes()
                raster = decode_file(original)
                settings = parse_header_settings(raster.header)
                lw, lh, logical_codes, _ = load_logical_mode1(raster)
                compiled = compile_mode1(lw, lh, logical_codes, settings)
                self.assertEqual(compiled.header, raster.header)
                self.assertEqual(compiled.cells, raster.cells)
                self.assertEqual(encode_file(compiled), original)

    @unittest.skipUnless(DEFAULT_TEMPLATE.is_file(), 'Local H-13A template is unavailable')
    def test_h13_preserved_padding_and_diagnostic_placement(self):
        raster = decode_file(DEFAULT_TEMPLATE.read_bytes())
        self.assertEqual(raster.cells[:100], bytes([1]) * 100)
        for y in range(120):
            self.assertEqual(raster.cells[y * 256 + 100:(y + 1) * 256], bytes([9]) * 156)
        logical = test_pattern('letter-l', 100, 60)
        cells = diagnostic_storage(raster, logical, 60)
        for y in range(60):
            a, b = cells[y * 512:y * 512 + 256], cells[y * 512 + 256:y * 512 + 512]
            self.assertEqual(a, b)
            self.assertEqual(a[:100], logical[y * 100:(y + 1) * 100][::-1])
            self.assertEqual(a[100:], bytes([9]) * 156)
        self.assertEqual(decode_file(encode_file(raster, cells)).cells, cells)


if __name__ == '__main__':
    unittest.main()
