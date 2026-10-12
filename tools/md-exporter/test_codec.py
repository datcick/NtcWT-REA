import unittest
from collections import Counter
from md_codec import FormatError, decode_file, decode_payload, encode_file, encode_payload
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
        for width in [1, 3, 4, 255, 256, 65535]:
            cells = bytes([7]) * width
            self.assertEqual(decode_payload(encode_payload(cells, width), width), cells)

    def test_reject_truncation_overflow_and_wrong_length(self):
        for payload, expected in [(b'\x1e\x01', 256), (b'\x1c\x02\x01', 4),
                                  (b'\x1b\x20\x09', 1), (b'\x01', 2), (b'', 0)]:
            with self.subTest(payload=payload), self.assertRaises(FormatError):
                decode_payload(payload, expected)

    @unittest.skipUnless((LEGACY_DIR / 'USER' / '12C.MD').is_file(), 'Local legacy fixture is unavailable')
    def test_small_original_fixture_coordinates(self):
        raster = decode_file((LEGACY_DIR / 'USER' / '12C.MD').read_bytes())
        self.assertEqual((raster.width, raster.height), (256, 21))
        self.assertEqual(raster.cells[256:260], bytes([9, 7, 9, 7]))
        self.assertEqual(raster.cells[9 * 256:9 * 256 + 4], bytes([1]) * 4)
        self.assertEqual(Counter(raster.cells), {9: 5352, 7: 8, 1: 8, 2: 8})

    @unittest.skipUnless(LEGACY_DIR.is_dir(), 'Local legacy corpus is unavailable')
    def test_original_corpus_expansion_and_reencoding(self):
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
