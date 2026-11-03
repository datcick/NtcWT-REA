/**
 * Automated Test Suite for LibreSprite & Aseprite NTC Extension
 * Tests 100% Byte-for-Byte Parity, Encoder/Decoder Tokens, Pre-Flight Validation, and Sidecars.
 */
const fs = require('fs');
const path = require('path');
const assert = require('assert');
const NtcCore = require('../core/ntc_codec_core.js');

let totalTests = 0;
let passedTests = 0;

function runTest(name, fn) {
  totalTests++;
  try {
    fn();
    passedTests++;
    console.log(`  ✓ ${name}`);
  } catch (err) {
    console.error(`  ✗ ${name}`);
    console.error(`    ${err.message}`);
    if (err.stack) console.error(err.stack.split('\n').slice(1, 4).join('\n'));
    process.exitCode = 1;
  }
}

console.log('=== Running NTC Extension Parity & Codec Tests ===\n');

// 1. Bijective Color Table Test
runTest('Color and Recolor Tables are bijective', () => {
  assert.strictEqual(NtcCore.COLOR_TABLE.length, 256);
  assert.strictEqual(NtcCore.RECOLOR_TABLE.length, 256);
  for (let i = 0; i < 256; i++) {
    const col = NtcCore.COLOR_TABLE[i];
    assert.strictEqual(NtcCore.RECOLOR_TABLE[col], i);
  }
  // Verify key Wt_dvc.dat mappings
  assert.strictEqual(NtcCore.COLOR_TABLE[1], 8); // KNIT C1
  assert.strictEqual(NtcCore.COLOR_TABLE[2], 4); // KNIT C2
  assert.strictEqual(NtcCore.COLOR_TABLE[3], 12); // KNIT C3
  assert.strictEqual(NtcCore.COLOR_TABLE[4], 9); // KNIT C4
  assert.strictEqual(NtcCore.COLOR_TABLE[5], 7); // KNIT C5
  assert.strictEqual(NtcCore.COLOR_TABLE[6], 14); // KNIT C6
  assert.strictEqual(NtcCore.COLOR_TABLE[7], 3); // KNIT C7
  assert.strictEqual(NtcCore.COLOR_TABLE[8], 5); // TUCK
  assert.strictEqual(NtcCore.COLOR_TABLE[9], 2); // MISS
  assert.strictEqual(NtcCore.COLOR_TABLE[10], 1); // KNIT C8
});

// 2. Token Encoders & Decoders
runTest('Known RLE tokens (1B, 1C, 1D, 1E, 1F) decode exactly', () => {
  // 1b 04 02 (repeat 2 four times)
  // 1c 03 01 09 (repeat [1, 9] three times)
  // 1d 02 03 04 05 (repeat [3, 4, 5] two times)
  // 1f 02 06 07 08 09 (repeat [6, 7, 8, 9] two times)
  // 1e 01 00 09 (repeat 9 256 times)
  const hex = '1b04021c0301091d020304051f02060708091e010009';
  const payload = Buffer.from(hex, 'hex');
  const expected = Buffer.concat([
    Buffer.alloc(4, 2),
    Buffer.from([1, 9, 1, 9, 1, 9]),
    Buffer.from([3, 4, 5, 3, 4, 5]),
    Buffer.from([6, 7, 8, 9, 6, 7, 8, 9]),
    Buffer.alloc(256, 9)
  ]);
  const decoded = NtcCore.decodePayload(new Uint8Array(payload), expected.length);
  assert.deepStrictEqual(Buffer.from(decoded.cells), expected);
});

runTest('Writer boundaries and literal control escapes (0x1B..0x1F)', () => {
  const cells = new Uint8Array(256);
  for (let i = 0; i < 256; i++) cells[i] = i;
  const { payload } = NtcCore.encodePayload(cells, 256);
  // Escaped 0x1E: [0x1B, 0x01, 0x1E]
  const buf = Buffer.from(payload);
  assert.ok(buf.includes(Buffer.from([0x1B, 0x01, 0x1E])));
  const decoded = NtcCore.decodePayload(payload, 256);
  assert.deepStrictEqual(Buffer.from(decoded.cells), Buffer.from(cells));
});

// 3. Synthetic Mode 1 Compilation & Round-Trip
runTest('Synthetic Mode 1 multi-feeder compile and loadLogicalDesign', () => {
  const settings = {
    patternName: 'TESTM1.MD',
    dateCode: '20261028',
    mode: 1,
    gauge: 24,
    needles: 1872,
    feederCount: 3,
    logicalWidth: 4,
    logicalHeight: 2,
    knitMasks: [0b001, 0b010, 0b100],
    tuckMasks: [0b010, 0b000, 0b001],
    knitTran: 2,
    threeFourWay: 1
  };
  const hdr = NtcCore.buildHeader(settings);
  const parsed = NtcCore.parseHeaderSettings(hdr);
  assert.strictEqual(parsed.gauge, 24);
  assert.strictEqual(parsed.needles, 1872);
  assert.strictEqual(parsed.feederCount, 3);
  assert.strictEqual(parsed.knitTran, 2);

  // Row 0: [1, 2, 3, 9], Row 1: [3, 1, 2, 1]
  const design = new Uint8Array([1, 2, 3, 9, 3, 1, 2, 1]);
  const compiled = NtcCore.compilePattern(4, 2, design, settings);
  assert.strictEqual(compiled.width, 256);
  assert.strictEqual(compiled.height, 6); // 2 rows * 3 feeders = 6

  // Check reversed columns: lx = [0,1,2,3] -> sx = [3,2,1,0]
  // Row 0, feeder 0: [1, 2, 3, 9] -> feeder 0: [1, 8, 9, 9] -> rev: [9, 9, 8, 1]
  assert.deepStrictEqual(Array.from(compiled.cells.slice(0, 4)), [9, 9, 8, 1]);
  // Row 0, feeder 1: [1, 2, 3, 9] -> feeder 1: [9, 2, 9, 9] -> rev: [9, 9, 2, 9]
  assert.deepStrictEqual(Array.from(compiled.cells.slice(256, 260)), [9, 9, 2, 9]);

  // Round-trip back via loadLogicalDesign
  const loaded = NtcCore.loadLogicalDesign(compiled);
  assert.strictEqual(loaded.width, 4);
  assert.strictEqual(loaded.height, 2);
  assert.deepStrictEqual(Array.from(loaded.cells), Array.from(design));
});

// 4. Pre-Flight Validation Rules
runTest('Pre-Flight Validator catches width exceeding cylinder needles', () => {
  const settings = { needles: 100, mode: 1, feederCount: 2 };
  const design = new Uint8Array(120 * 10);
  const val = NtcCore.validatePatternBeforeCompile(design, 120, 10, settings);
  assert.strictEqual(val.isValid, false);
  assert.ok(val.issues.some(e => e.code === 'ERR_WIDTH_EXCEEDS_NEEDLES'));
});

runTest('Pre-Flight Validator catches invalid / unmapped pixels', () => {
  const settings = { needles: 1872, mode: 1, feederCount: 2 };
  const design = new Uint8Array([1, 2, 99, 9]); // 99 is invalid!
  const val = NtcCore.validatePatternBeforeCompile(design, 4, 1, settings);
  assert.strictEqual(val.isValid, false);
  const issue = val.issues.find(e => e.code === 'ERR_INVALID_PIXEL');
  assert.ok(issue);
  assert.strictEqual(issue.x, 2);
  assert.strictEqual(issue.y, 0);
  assert.strictEqual(issue.value, 99);
});

runTest('Pre-Flight Validator warns on orphan yarn colors without feeder masks', () => {
  const settings = {
    needles: 1872,
    mode: 1,
    feederCount: 2,
    knitMasks: [0x01, 0x02], // Feeder 1 knits C1, Feeder 2 knits C2
    tuckMasks: [0x00, 0x00]
  };
  // Pattern uses color C4 (code 4, bit 3)
  const design = new Uint8Array([1, 2, 4, 9]);
  const val = NtcCore.validatePatternBeforeCompile(design, 4, 1, settings);
  assert.strictEqual(val.isValid, true); // Still valid but with warnings
  assert.ok(val.warnings.some(w => w.code === 'WARN_ORPHAN_COLOR'));
});

runTest('Pre-Flight Validator warns on dead feeders and long yarn float runs', () => {
  const settings = {
    needles: 1872,
    mode: 1,
    feederCount: 3,
    knitMasks: [0x01, 0x02, 0x00], // Feeder 3 has 0 KNIT and 0 TUCK
    tuckMasks: [0x00, 0x00, 0x00]
  };
  // Row has float of 20 needles
  const row = new Uint8Array(25);
  row.fill(9);
  row[0] = 1;
  row[24] = 1;
  const val = NtcCore.validatePatternBeforeCompile(row, 25, 1, settings, { maxFloat: 16 });
  assert.ok(val.warnings.some(w => w.code === 'WARN_DEAD_FEEDER'));
  assert.ok(val.warnings.some(w => w.code === 'WARN_LONG_FLOAT'));
});

// 5. BMP 24-bit and 8-bit Round-Trip
runTest('BMP 24-bit encode and decode matches exact pattern cells', () => {
  const width = 12;
  const height = 8;
  const cells = new Uint8Array(width * height);
  for (let i = 0; i < cells.length; i++) cells[i] = i % 11; // codes 0..10
  const bmpBytes = NtcCore.encodeBmp24(width, height, cells);
  assert.strictEqual(bmpBytes[0], 0x42);
  assert.strictEqual(bmpBytes[1], 0x4d);
  const decoded = NtcCore.decodeBmp(bmpBytes);
  assert.strictEqual(decoded.width, width);
  assert.strictEqual(decoded.height, height);
  assert.deepStrictEqual(Array.from(decoded.cells), Array.from(cells));
});

// 6. Sidecar Metadata (.ntc.json) Round-Trip
runTest('Sidecar metadata serialization and deserialization', () => {
  const settings = {
    patternName: 'DEMO.MD',
    mode: 1,
    gauge: 28,
    needles: 2640,
    feederCount: 4,
    headerCField: 4,
    dateCode: '20261028',
    knitTran: 2,
    threeFourWay: 2,
    slvEnabled: false,
    slvValue: 0,
    logicalWidth: 144,
    logicalHeight: 147,
    storageWidth: 256,
    storageHeight: 588,
    knitMasks: [0x01, 0x02, 0x04, 0x08],
    tuckMasks: [0x00, 0x00, 0x00, 0x00],
    cTable: Array.from(NtcCore.DEFAULT_CTABLE)
  };
  const jsonStr = NtcCore.generateSidecarJson(settings, { designer: 'NtcWT Extension' });
  const restored = NtcCore.parseSidecarJson(jsonStr);
  assert.strictEqual(restored.patternName, 'DEMO.MD');
  assert.strictEqual(restored.mode, 1);
  assert.strictEqual(restored.gauge, 28);
  assert.strictEqual(restored.needles, 2640);
  assert.strictEqual(restored.feederCount, 4);
  assert.deepStrictEqual(restored.knitMasks, [1, 2, 4, 8]);
  assert.strictEqual(restored.extra.designer, 'NtcWT Extension');
});

// 7. Byte-for-Byte Real Sample Verification
// Same lookup order as legacy_directory() in tools/md-exporter/export_md.py
const projectDir = path.resolve(__dirname, '..', '..', '..');
const candidatePaths = [
  process.env.NTC_LEGACY_DIR,
  path.join(projectDir, '.local', 'legacy', 'PaiLung NtcWT'),
  path.join(projectDir, 'PaiLung NtcWT'),
  path.join(projectDir, '..', 'PaiLung NtcWT')
].filter(Boolean);

let legacyDir = candidatePaths.find(p => fs.existsSync(p));

if (legacyDir) {
  console.log(`\nFound legacy corpus directory: ${legacyDir}`);
  const fixtures = [
    { sub: 'WAC/A.MD', mode: 1 },
    { sub: 'WAC/Test00.md', mode: 3 },
    { sub: 'USER/A.MD', mode: 3 }
  ];

  fixtures.forEach(({ sub }) => {
    const fullPath = path.join(legacyDir, sub);
    if (fs.existsSync(fullPath)) {
      runTest(`100% Byte-for-Byte exact re-encoding on ${sub}`, () => {
        const originalBytes = fs.readFileSync(fullPath);
        const decoded = NtcCore.decodeFile(new Uint8Array(originalBytes));
        const reencoded = NtcCore.encodeFile(decoded);
        assert.strictEqual(
          Buffer.from(reencoded.fileBytes).toString('hex'),
          originalBytes.toString('hex'),
          `Zero-diff byte-for-byte mismatch on ${sub}`
        );
      });
    } else {
      console.log(`  - ${sub} not found at path, skipping.`);
    }
  });

  // Mode 2 rows alternate knit and tuck passes; loading must keep all of them so the file compiles back unchanged.
  const h13 = path.join(legacyDir, 'USER/H-13A.MD');
  if (fs.existsSync(h13)) {
    runTest('Mode 2 USER/H-13A.MD: load design and compile back byte-for-byte (core and webapp codecs)', () => {
      const original = fs.readFileSync(h13);
      const WebCodec = require('../../../webapp/md_codec.js');
      [NtcCore, WebCodec].forEach((codec) => {
        const raster = codec.decodeFile(new Uint8Array(original));
        const design = codec.loadLogicalDesign(raster);
        assert.strictEqual(design.height, raster.height, 'every storage row is kept');
        const compiled = codec.compilePattern(design.width, design.height, design.cells, raster.settings, { skipValidation: true });
        assert.strictEqual(Buffer.from(compiled.fileBytes).toString('hex'), original.toString('hex'));
      });
    });
  }
} else {
  console.log('\n(Legacy directory not found; skipping corpus byte-for-byte test)');
}

console.log(`\n=== Summary: ${passedTests}/${totalTests} tests passed ===`);
if (passedTests !== totalTests) process.exit(1);
