/**
 * NTC `.MD` / `.WAC` Core Codec & Machine Validator
 * Pure JavaScript (Node.js CommonJS / LibreSprite QuickJS / Browser ES/Global)
 * Reconstructed via REA/Ghidra from NTCDLLM.DLL, NtcMach.exe, and Wt_dvc.dat.
 */
(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    module.exports = factory();
  } else if (typeof define === 'function' && define.amd) {
    define([], factory);
  } else {
    root.NtcCodecCore = factory();
  }
})(typeof globalThis !== 'undefined' ? globalThis : this || {}, function () {
  'use strict';

  const HEADER_SIZE = 0x400; // 1,024 bytes
  const BLOCK_MARKERS = { 0x1c: 2, 0x1d: 3, 0x1f: 4 };

  // Proven via NtcMach.exe FUN_00420ee0 (0x00420ee0) and Wt_dvc.dat CFG[52..83]
  const COLOR_TABLE = new Uint8Array(256);
  const RECOLOR_TABLE = new Uint8Array(256);
  const baseColor = [0, 8, 4, 12, 9, 7, 14, 3, 5, 2, 1, 6, 10, 11, 13, 15];
  const baseRecolor = [0, 10, 9, 7, 2, 8, 11, 5, 1, 4, 12, 13, 3, 14, 6, 15];
  for (let i = 0; i < 256; i++) {
    COLOR_TABLE[i] = i < 16 ? baseColor[i] : i;
    RECOLOR_TABLE[i] = i < 16 ? baseRecolor[i] : i;
  }

  // Default c_table[0..31] at header 0x140
  const DEFAULT_CTABLE = new Uint8Array(32);
  DEFAULT_CTABLE.fill(0xff);
  [8, 4, 12, 9, 7, 14, 3, 1].forEach(function (v, i) {
    DEFAULT_CTABLE[i] = v;
  });

  // Standard PaiLung NTC 16-color palette (sRGB)
  const PALETTE_RGB = [
    [15, 23, 42],     // Index 0: CTRL 0 (#0F172A)
    [232, 73, 84],    // Index 1: KNIT C1 (#E84954)
    [39, 146, 230],   // Index 2: KNIT C2 (#2792E6)
    [245, 187, 54],   // Index 3: KNIT C3 (#F5BB36)
    [70, 177, 120],   // Index 4: KNIT C4 (#46B178)
    [162, 107, 209],  // Index 5: KNIT C5 (#A26BD1)
    [42, 183, 194],   // Index 6: KNIT C6 (#2AB7C2)
    [236, 132, 50],   // Index 7: KNIT C7 (#EC8432)
    [100, 116, 139],  // Index 8: TUCK (#64748B)
    [30, 41, 59],     // Index 9: MISS / WELT (#1E293B)
    [244, 63, 94],    // Index 10: KNIT C8 (#F43F5E)
    [51, 65, 85],     // Index 11: Reserve 11 (#334155)
    [71, 85, 105],    // Index 12: Reserve 12 (#475569)
    [148, 163, 184],  // Index 13: Reserve 13 (#94A3B8)
    [203, 213, 225],  // Index 14: Reserve 14 (#CBD5E1)
    [241, 245, 249]   // Index 15: Reserve 15 (#F1F5F9)
  ];

  const CODE_META = [
    { code: 1, name: 'Yarn 1 (KNIT C1)', short: 'C1', role: 'knit', bit: 0, hex: '#e84954', rgb: [232, 73, 84] },
    { code: 2, name: 'Yarn 2 (KNIT C2)', short: 'C2', role: 'knit', bit: 1, hex: '#2792e6', rgb: [39, 146, 230] },
    { code: 3, name: 'Yarn 3 (KNIT C3)', short: 'C3', role: 'knit', bit: 2, hex: '#f5bb36', rgb: [245, 187, 54] },
    { code: 4, name: 'Yarn 4 (KNIT C4)', short: 'C4', role: 'knit', bit: 3, hex: '#46b178', rgb: [70, 177, 120] },
    { code: 5, name: 'Yarn 5 (KNIT C5)', short: 'C5', role: 'knit', bit: 4, hex: '#a26bd1', rgb: [162, 107, 209] },
    { code: 6, name: 'Yarn 6 (KNIT C6)', short: 'C6', role: 'knit', bit: 5, hex: '#2ab7c2', rgb: [42, 183, 194] },
    { code: 7, name: 'Yarn 7 (KNIT C7)', short: 'C7', role: 'knit', bit: 6, hex: '#ec8432', rgb: [236, 132, 50] },
    { code: 8, name: 'TUCK (คล้องห่วง)', short: 'TK', role: 'tuck', bit: -1, hex: '#64748b', rgb: [100, 116, 139] },
    { code: 9, name: 'MISS / WELT (ลอยเข็ม)', short: 'MS', role: 'miss', bit: -1, hex: '#1e293b', rgb: [30, 41, 59] },
    { code: 10, name: 'Yarn 8 (KNIT C8)', short: 'C8', role: 'knit', bit: 7, hex: '#f43f5e', rgb: [244, 63, 94] },
    { code: 0, name: 'Control 0', short: 'C0', role: 'ctrl', bit: -1, hex: '#0f172a', rgb: [15, 23, 42] }
  ];

  // Presets for common machine setups
  const MACHINE_PRESETS = {
    'WAC_3C_JACQ': {
      id: 'WAC_3C_JACQ',
      label: 'WAC-3800 / PaiLung 3C Jacquard (Mode 1, 3 Feeders)',
      mode: 1,
      gauge: 24,
      needles: 1872,
      feederCount: 3,
      headerCField: 3,
      knitTran: 1,
      threeFourWay: 1,
      knitMasks: [0x01, 0x02, 0x04],
      tuckMasks: [0x00, 0x00, 0x00],
      slvEnabled: false,
      slvValue: 0
    },
    'WAC_4C_JACQ': {
      id: 'WAC_4C_JACQ',
      label: 'WAC-3800 / PaiLung 4C Jacquard (Mode 1, 4 Feeders)',
      mode: 1,
      gauge: 24,
      needles: 1872,
      feederCount: 4,
      headerCField: 4,
      knitTran: 1,
      threeFourWay: 2,
      knitMasks: [0x01, 0x02, 0x04, 0x08],
      tuckMasks: [0x00, 0x00, 0x00, 0x00],
      slvEnabled: false,
      slvValue: 0
    },
    'STRIPER_2C': {
      id: 'STRIPER_2C',
      label: 'PaiLung Striper / Direct 2C (Mode 2, 2 Feeders)',
      mode: 2,
      gauge: 20,
      needles: 1656,
      feederCount: 2,
      headerCField: 2,
      knitTran: 1,
      threeFourWay: 1,
      knitMasks: [0x00, 0x00],
      tuckMasks: [0x00, 0x00],
      slvEnabled: false,
      slvValue: 0
    },
    'MODE3_SLV': {
      id: 'MODE3_SLV',
      label: 'Mode 3 SLV Pattern (Mode 3, SLV = 70)',
      mode: 3,
      gauge: 20,
      needles: 1920,
      feederCount: 1,
      headerCField: 1,
      knitTran: 1,
      threeFourWay: 1,
      knitMasks: [0x00],
      tuckMasks: [0x00],
      slvEnabled: true,
      slvValue: 70
    }
  };

  function calcStorageWidth(activeWidth) {
    if (!activeWidth || activeWidth <= 0) throw new Error('Active width must be positive');
    return ((activeWidth + 255) >> 8) << 8;
  }

  function writeU16LE(buf, offset, val) {
    buf[offset] = val & 0xff;
    buf[offset + 1] = (val >>> 8) & 0xff;
  }

  function writeU16BE(buf, offset, val) {
    buf[offset] = (val >>> 8) & 0xff;
    buf[offset + 1] = val & 0xff;
  }

  function writeU32LE(buf, offset, val) {
    buf[offset] = val & 0xff;
    buf[offset + 1] = (val >>> 8) & 0xff;
    buf[offset + 2] = (val >>> 16) & 0xff;
    buf[offset + 3] = (val >>> 24) & 0xff;
  }

  function readU16LE(buf, offset) {
    return buf[offset] | (buf[offset + 1] << 8);
  }

  function readU16BE(buf, offset) {
    return (buf[offset] << 8) | buf[offset + 1];
  }

  function readU32LE(buf, offset) {
    return (
      (buf[offset] |
        (buf[offset + 1] << 8) |
        (buf[offset + 2] << 16) |
        (buf[offset + 3] << 24)) >>>
      0
    );
  }

  function asciiSlice(buf, start, end) {
    let s = '';
    for (let i = start; i < end; i++) {
      if (buf[i] === 0) break;
      s += String.fromCharCode(buf[i]);
    }
    return s;
  }

  function writeAscii(buf, offset, str, maxLen, padChar) {
    if (padChar === undefined) padChar = 0x20;
    for (let i = 0; i < maxLen; i++) {
      buf[offset + i] = i < str.length ? str.charCodeAt(i) & 0xff : padChar;
    }
  }

  function buildPatternTable0x200(params) {
    const mode = params.mode || 1;
    const storageHeight = params.storageHeight || 120;
    const logicalWidth = params.logicalWidth || 100;
    const knitTran = params.knitTran || 1;
    const threeFourWay = params.threeFourWay || 1;
    const slvEnabled = Boolean(params.slvEnabled);
    const slvValue = params.slvValue || 0;
    const wFfe6 = params.widthFfe6 != null ? params.widthFfe6 : logicalWidth;

    const out = new Uint8Array(180);
    if (mode === 1 && (knitTran & 2) !== 0) {
      const fGrp = (threeFourWay & 2) !== 0 ? 4 : 3;
      const s10 = fGrp * 3;
      writeU16LE(out, 0, s10);
      writeU16LE(out, 2, 0);
      writeU16LE(out, 4, s10 - 1);
      const iVar9 = storageHeight - 1;
      const bodyLen = iVar9 - s10 + 1;
      const repVal = bodyLen > 0 ? 30000 - (30000 % bodyLen) : 30000;
      for (let idx = 1; idx < 27; idx++) {
        writeU16LE(out, idx * 6, repVal);
        writeU16LE(out, idx * 6 + 2, s10);
        writeU16LE(out, idx * 6 + 4, iVar9);
      }
      writeU16LE(out, 27 * 6, 0xffe6);
      writeU16LE(out, 27 * 6 + 2, wFfe6);
      writeU16LE(out, 27 * 6 + 4, 0);
      writeU16LE(out, 28 * 6, 0xffff);
      writeU16LE(out, 28 * 6 + 2, 0xffff);
      writeU16LE(out, 28 * 6 + 4, 0xffff);
    } else {
      let idx = 0;
      writeU16LE(out, idx * 6, storageHeight);
      writeU16LE(out, idx * 6 + 2, 0);
      writeU16LE(out, idx * 6 + 4, storageHeight - 1);
      idx++;
      if (mode === 3 && slvEnabled) {
        writeU16LE(out, idx * 6, 0xffcd);
        writeU16LE(out, idx * 6 + 2, slvValue);
        writeU16LE(out, idx * 6 + 4, 0);
        idx++;
      }
      writeU16LE(out, idx * 6, 0xffe6);
      writeU16LE(out, idx * 6 + 2, wFfe6);
      writeU16LE(out, idx * 6 + 4, 0);
      idx++;
      writeU16LE(out, idx * 6, 0xffff);
      writeU16LE(out, idx * 6 + 2, 0xffff);
      writeU16LE(out, idx * 6 + 4, 0xffff);
    }
    return out;
  }

  function parseHeaderSettings(header) {
    if (header.length !== HEADER_SIZE) {
      throw new Error(`Header must be ${HEADER_SIZE} bytes`);
    }
    const needles = readU16BE(header, 0x08);
    const patternName = asciiSlice(header, 0x0a, 0x15).trimEnd();
    const yyMmD = asciiSlice(header, 0x17, 0x1c);
    const dateCode = `20${yyMmD}0`;
    const rawDate8 = Array.from(header.slice(0x16, 0x1e));
    const gaugeText = asciiSlice(header, 0x1e, 0x26).split('G')[0].trim();
    const gauge = parseInt(gaugeText, 10) || 0;
    const cFieldText = asciiSlice(header, 0x26, 0x32).split('C')[0].trim();
    const headerCField = parseInt(cFieldText, 10) || 1;
    const storageWidth = readU16LE(header, 0x34);
    const storageHeight = readU16LE(header, 0x36) + 1;

    const knitMasks = new Array(24).fill(0);
    const tuckMasks = new Array(24).fill(0);
    let lastNonzeroF = -1;
    for (let f = 0; f < 24; f++) {
      knitMasks[f] = readU32LE(header, 0x40 + f * 8);
      tuckMasks[f] = readU32LE(header, 0x44 + f * 8);
      if (knitMasks[f] !== 0 || tuckMasks[f] !== 0) lastNonzeroF = f;
    }

    const cTable = Array.from(header.slice(0x140, 0x160));
    const rawRoll80 = Array.from(header.slice(0x160, 0x1b0));
    const mode = header[0x1b1] || 1;
    const logicalWidth = readU16LE(header, 0x1b2);
    const logicalHeight = readU16LE(header, 0x1b4);
    const logicalHeight2 = readU16LE(header, 0x1ba);
    const feederCount = mode === 1 && lastNonzeroF >= 0 ? lastNonzeroF + 1 : headerCField;

    const rec0A = readU16LE(header, 0x200);
    const rec1A = readU16LE(header, 0x206);
    const rec1B = readU16LE(header, 0x208);

    let knitTran = 1;
    let threeFourWay = feederCount === 4 ? 2 : 1;
    let slvEnabled = false;
    let slvValue = 0;
    let widthFfe6 = logicalWidth;

    if (mode === 1 && (rec0A === 9 || rec0A === 12) && rec0A !== storageHeight) {
      knitTran = 2;
      threeFourWay = rec0A === 12 ? 2 : 1;
      widthFfe6 = readU16LE(header, 0x200 + 27 * 6 + 2);
    } else if (rec1A === 0xffcd) {
      slvEnabled = true;
      slvValue = rec1B;
      widthFfe6 = readU16LE(header, 0x20e);
    } else if (rec1A === 0xffe6) {
      widthFfe6 = rec1B;
    }

    return {
      patternName: patternName || 'PATTERN.MD',
      dateCode,
      rawDate8,
      rawRoll80,
      gauge,
      needles,
      feederCount,
      headerCField,
      mode,
      logicalWidth,
      logicalHeight,
      logicalHeight2,
      storageWidth,
      storageHeight,
      knitMasks,
      tuckMasks,
      cTable,
      knitTran,
      threeFourWay,
      slvEnabled,
      slvValue,
      widthFfe6,
    };
  }

  function buildHeader(settings) {
    const hdr = new Uint8Array(HEADER_SIZE);
    const mode = settings.mode || 1;
    const feederCount = settings.feederCount || 3;

    writeAscii(hdr, 0x00, '@HDR  SC', 8);
    if (mode === 1) {
      const prefix = `m ${feederCount - 1}\n`;
      for (let i = 0; i < prefix.length; i++) hdr[i] = prefix.charCodeAt(i);
      hdr[prefix.length] = 0x00;
    }

    writeU16BE(hdr, 0x08, (settings.needles || 0) & 0xffff);
    writeAscii(hdr, 0x0a, (settings.patternName || 'PATTERN.MD').slice(0, 11), 11, 0x20);
    hdr[0x15] = 0x00;

    if (settings.rawDate8 && settings.rawDate8.length === 8) {
      hdr.set(settings.rawDate8, 0x16);
    } else {
      const dc = (settings.dateCode || '20261022').padEnd(8, '0');
      const yymmd = dc.slice(2, 7);
      hdr[0x16] = 0x31; // '1'
      writeAscii(hdr, 0x17, yymmd, 5, 0x30);
      hdr[0x1c] = 0xc0;
      hdr[0x1d] = 0x08;
    }

    const gauge = settings.gauge !== undefined && settings.gauge !== null ? settings.gauge : 20;
    writeAscii(hdr, 0x1e, `${gauge}G`, 8, 0x20);
    const cVal = settings.headerCField || feederCount;
    writeAscii(hdr, 0x26, `  ${cVal}C`, 12, 0x20);
    hdr[0x32] = 0x80;
    hdr[0x33] = 0x00;

    const storageWidth = settings.storageWidth || calcStorageWidth(settings.logicalWidth || 100);
    const storageHeight =
      settings.storageHeight ||
      (mode === 1
        ? (settings.logicalHeight || 60) * feederCount
        : settings.logicalHeight || 60);

    writeU16LE(hdr, 0x34, storageWidth);
    writeU16LE(hdr, 0x36, storageHeight - 1);

    for (let f = 0; f < 24; f++) {
      const km = settings.knitMasks && f < settings.knitMasks.length ? settings.knitMasks[f] : 0;
      const tm = settings.tuckMasks && f < settings.tuckMasks.length ? settings.tuckMasks[f] : 0;
      writeU32LE(hdr, 0x40 + f * 8, km >>> 0);
      writeU32LE(hdr, 0x44 + f * 8, tm >>> 0);
    }

    writeAscii(hdr, 0x100, '@SUBPTKF', 8);
    hdr.set(hdr.slice(0x08, 0x16), 0x108);

    const cTable = settings.cTable || DEFAULT_CTABLE;
    for (let i = 0; i < 32; i++) {
      hdr[0x140 + i] = i < cTable.length ? cTable[i] & 0xff : 0xff;
    }

    if (settings.rawRoll80 && settings.rawRoll80.length === 80) {
      hdr.set(settings.rawRoll80, 0x160);
    }

    const logicalWidth = settings.logicalWidth || 100;
    const logicalHeightHeader =
      mode === 2 ? storageHeight : settings.logicalHeight || Math.floor(storageHeight / feederCount);
    const logicalHeight2 = settings.logicalHeight2 || logicalHeightHeader;

    hdr[0x1b0] = 0x00;
    hdr[0x1b1] = mode;
    writeU16LE(hdr, 0x1b2, logicalWidth);
    writeU16LE(hdr, 0x1b4, logicalHeightHeader);
    writeU16LE(hdr, 0x1b6, 0);
    writeU16LE(hdr, 0x1b8, logicalWidth);
    writeU16LE(hdr, 0x1ba, logicalHeight2);

    const tbl = buildPatternTable0x200({
      mode,
      storageHeight,
      logicalWidth,
      knitTran: settings.knitTran || 1,
      threeFourWay: settings.threeFourWay || (feederCount === 4 ? 2 : 1),
      slvEnabled: Boolean(settings.slvEnabled),
      slvValue: settings.slvValue || 0,
      widthFfe6: settings.widthFfe6 || logicalWidth,
    });
    hdr.set(tbl, 0x200);
    return hdr;
  }

  function decodePayload(payload, expectedCells) {
    const out = new Uint8Array(expectedCells);
    let outPos = 0;
    let pos = 0;
    const stats = { literal: 0, rle1B: 0, block1C: 0, block1D: 0, long1E: 0, block1F: 0 };

    while (pos < payload.length) {
      const marker = payload[pos++];
      let count = 1;
      let block = null;

      if (marker === 0x1e) {
        if (pos + 3 > payload.length) throw new Error('Truncated 1E token');
        count = (payload[pos] << 8) | payload[pos + 1];
        block = payload.subarray(pos + 2, pos + 3);
        pos += 3;
        stats.long1E++;
      } else if (marker === 0x1b || BLOCK_MARKERS[marker]) {
        const bsize = BLOCK_MARKERS[marker] || 1;
        if (pos + 1 + bsize > payload.length) throw new Error('Truncated repeat token');
        count = payload[pos];
        block = payload.subarray(pos + 1, pos + 1 + bsize);
        pos += 1 + bsize;
        if (marker === 0x1b) stats.rle1B++;
        else if (marker === 0x1c) stats.block1C++;
        else if (marker === 0x1d) stats.block1D++;
        else if (marker === 0x1f) stats.block1F++;
      } else {
        if (outPos + 1 > expectedCells) throw new Error('Payload overflow');
        out[outPos++] = marker;
        stats.literal++;
        continue;
      }

      if (outPos + block.length * count > expectedCells) {
        throw new Error('Payload expands beyond header dimensions');
      }
      for (let c = 0; c < count; c++) {
        out.set(block, outPos);
        outPos += block.length;
      }
    }
    if (outPos !== expectedCells) {
      throw new Error(`Expected ${expectedCells} cells, decoded ${outPos}`);
    }
    return { cells: out, stats };
  }

  function decodeFile(uint8Array) {
    if (uint8Array.length < HEADER_SIZE) {
      throw new Error('File is shorter than 1024-byte header');
    }
    const header = uint8Array.slice(0, HEADER_SIZE);
    const subHeader = asciiSlice(header, 0x100, 0x108);
    const hdrPrefix = asciiSlice(header, 0x00, 0x08);
    if (subHeader !== '@SUBPTKF' && hdrPrefix !== '@HDR  3J') {
      throw new Error('Unsupported MD header variant');
    }
    const width = readU16LE(header, 0x34);
    const height = readU16LE(header, 0x36) + 1;
    const { cells, stats } = decodePayload(uint8Array.subarray(HEADER_SIZE), width * height);
    const settings = subHeader === '@SUBPTKF' ? parseHeaderSettings(header) : null;
    return { header, width, height, cells, settings, stats };
  }

  function encodePayload(cells, rowWidth) {
    if (rowWidth <= 0 || !cells.length || cells.length % rowWidth !== 0) {
      throw new Error('Cells must contain complete non-empty rows');
    }
    const out = [];
    const stats = { literal: 0, rle1B: 0, block1C: 0, block1D: 0, long1E: 0, block1F: 0 };

    for (let start = 0; start < cells.length; start += rowWidth) {
      let pos = 0;
      while (pos < rowWidth) {
        const value = cells[start + pos];
        let end = pos + 1;
        while (end < rowWidth && cells[start + end] === value && end - pos < 65535) {
          end++;
        }
        const runLen = end - pos;
        if (runLen >= 256) {
          out.push(0x1e, (runLen >>> 8) & 0xff, runLen & 0xff, value);
          pos += runLen;
          stats.long1E++;
        } else if (runLen >= 4) {
          out.push(0x1b, runLen, value);
          pos += runLen;
          stats.rle1B++;
        } else {
          let matchedBlock = false;
          for (const bsize of [4, 3, 2]) {
            let scan = pos + bsize;
            while (scan + bsize <= rowWidth) {
              let same = true;
              for (let k = 0; k < bsize; k++) {
                if (cells[start + scan + k] !== cells[start + pos + k]) {
                  same = false;
                  break;
                }
              }
              if (!same) break;
              scan += bsize;
            }
            const totalBytes = scan - pos;
            if (totalBytes > 4) {
              let rep = Math.floor(totalBytes / bsize);
              const marker = (3 >> (4 - bsize)) | 0x1c;
              while (rep > 0) {
                const chunk = rep > 255 ? 255 : rep;
                out.push(marker, chunk);
                for (let k = 0; k < bsize; k++) out.push(cells[start + pos + k]);
                rep -= chunk;
                if (marker === 0x1c) stats.block1C++;
                else if (marker === 0x1d) stats.block1D++;
                else if (marker === 0x1f) stats.block1F++;
              }
              pos = scan;
              matchedBlock = true;
              break;
            }
          }
          if (!matchedBlock) {
            if (value >= 0x1b && value <= 0x1f) {
              out.push(0x1b, 1, value);
              stats.rle1B++;
            } else {
              out.push(value);
              stats.literal++;
            }
            pos += 1;
          }
        }
      }
    }
    return { payload: new Uint8Array(out), stats };
  }

  function encodeFile(rasterOrCells, width, height, settings) {
    let cells;
    let rowWidth;
    let header;
    if (rasterOrCells.cells && rasterOrCells.header) {
      cells = rasterOrCells.cells;
      rowWidth = rasterOrCells.width;
      header = rasterOrCells.header;
    } else {
      cells = rasterOrCells;
      rowWidth = width;
      header = buildHeader(settings);
    }
    const { payload, stats } = encodePayload(cells, rowWidth);
    const fileBytes = new Uint8Array(HEADER_SIZE + payload.length);
    fileBytes.set(header, 0);
    fileBytes.set(payload, HEADER_SIZE);
    return { fileBytes, header, payload, stats };
  }

  /**
   * Logical Design Loader (put_wac algorithm from NTCDLLM.DLL)
   */
  function loadLogicalDesign(raster) {
    const settings = raster.settings || parseHeaderSettings(raster.header);
    const lw = settings.logicalWidth || raster.width;
    const fCnt = Math.max(1, settings.feederCount || 1);
    const mode = settings.mode || 1;

    if (mode === 1) {
      const lh = settings.logicalHeight || Math.floor(raster.height / fCnt);
      const logicalCodes = new Uint8Array(lw * lh);
      logicalCodes.fill(9);
      for (let sy = 0; sy < Math.min(raster.height, lh * fCnt); sy++) {
        const ly = Math.floor(sy / fCnt);
        const rowOffset = sy * raster.width;
        for (let sx = 0; sx < lw; sx++) {
          const code = raster.cells[rowOffset + sx];
          if (code < 8 || code > 14) {
            const lx = lw - 1 - sx;
            logicalCodes[ly * lw + lx] = code;
          }
        }
      }
      return { width: lw, height: lh, cells: logicalCodes, settings };
    } else {
      // Every storage row is kept: Mode 2 rows are already one row per feeder pass (H-13A.MD alternates
      // knit and tuck rows), so taking every fCnt-th row would drop the tuck passes.
      const lh = raster.height;
      const logicalCodes = new Uint8Array(lw * lh);
      logicalCodes.fill(9);
      for (let ly = 0; ly < lh; ly++) {
        const rowOffset = ly * raster.width;
        for (let sx = 0; sx < Math.min(lw, raster.width); sx++) {
          const lx = lw - 1 - sx;
          logicalCodes[ly * lw + lx] = raster.cells[rowOffset + sx];
        }
      }
      return { width: lw, height: lh, cells: logicalCodes, settings };
    }
  }

  /**
   * Pre-Flight Validation & Industrial Safety Rules Check
   */
  function validatePatternBeforeCompile(designCells, designWidth, designHeight, settings, options) {
    const opts = options || {};
    const issues = [];
    const warnings = [];
    const mode = settings.mode || 1;
    const needles = settings.needles || 0;
    const feederCount = Math.max(1, settings.feederCount || 1);

    // Rule 1: Dimensions & Storage Boundary
    if (designWidth <= 0 || designHeight <= 0) {
      issues.push({ code: 'ERR_EMPTY_DIM', message: `Invalid dimensions: ${designWidth}x${designHeight}` });
    }
    if (needles > 0 && designWidth > needles) {
      issues.push({
        code: 'ERR_WIDTH_EXCEEDS_NEEDLES',
        message: `Design width (${designWidth}) exceeds cylinder needle count (${needles})! Machine will misknit.`
      });
    }
    if (needles > 0 && designWidth > 0 && needles % designWidth !== 0) {
      const remainder = needles % designWidth;
      warnings.push({
        code: 'WARN_SEAM_MISMATCH',
        message: `Design width (${designWidth}) does not divide cylinder needles (${needles}) evenly. Remainder ${remainder} needles may cause visible seam.`
      });
    }

    // Rule 2: Height & Multi-Feeder Calculation
    const storageHeight = mode === 1 ? designHeight * feederCount : designHeight;
    if (storageHeight > 65535) {
      issues.push({
        code: 'ERR_HEIGHT_OVERFLOW',
        message: `Storage height (${storageHeight} rows) exceeds 16-bit header limit (65535).`
      });
    }

    // Rule 3: Scan all pixels for out-of-range codes (0..15)
    const colorUsage = new Array(16).fill(0);
    let invalidPixelFound = false;
    for (let y = 0; y < designHeight; y++) {
      const rowOff = y * designWidth;
      for (let x = 0; x < designWidth; x++) {
        const code = designCells[rowOff + x];
        if (code < 0 || code > 15 || isNaN(code)) {
          if (!invalidPixelFound) {
            issues.push({
              code: 'ERR_INVALID_PIXEL',
              message: `Invalid pixel color value (${code}) at coordinate (${x}, ${y}). Allowed codes are 0..15.`,
              x, y, value: code
            });
            invalidPixelFound = true;
          }
        } else {
          colorUsage[code]++;
        }
      }
    }

    // Rule 4: Orphan Color vs Feeder Mask Check (Mode 1)
    if (mode === 1) {
      const cTable = settings.cTable || DEFAULT_CTABLE;
      const cTableCodes = Array.from(cTable).map((c) => (c !== 0xff ? RECOLOR_TABLE[c] : -1));

      // For yarn colors C1..C8 (codes 1..7, 10)
      const knitCodes = [1, 2, 3, 4, 5, 6, 7, 10];
      knitCodes.forEach((code) => {
        if (colorUsage[code] > 0) {
          // Find bit in cTable
          let bitIdx = -1;
          for (let b = 0; b < 32; b++) {
            if (cTableCodes[b] === code) {
              bitIdx = b;
              break;
            }
          }
          if (bitIdx === -1) {
            warnings.push({
              code: 'WARN_COLOR_NO_BIT',
              message: `Yarn color ${code} is present in pattern (${colorUsage[code]} pixels) but has no mapping in c_table.`
            });
          } else {
            const bit = 1 << bitIdx;
            let activeOnFeeder = false;
            for (let f = 0; f < feederCount; f++) {
              const km = (settings.knitMasks && settings.knitMasks[f]) || 0;
              const tm = (settings.tuckMasks && settings.tuckMasks[f]) || 0;
              if ((km & bit) !== 0 || (tm & bit) !== 0) {
                activeOnFeeder = true;
                break;
              }
            }
            if (!activeOnFeeder) {
              warnings.push({
                code: 'WARN_ORPHAN_COLOR',
                message: `Yarn color Code ${code} (${colorUsage[code]} pixels) has no KNIT or TUCK mask enabled on any of the ${feederCount} feeders. It will be converted entirely to MISS (9).`
              });
            }
          }
        }
      });

      // Dead Feeder Check
      for (let f = 0; f < feederCount; f++) {
        const km = (settings.knitMasks && settings.knitMasks[f]) || 0;
        const tm = (settings.tuckMasks && settings.tuckMasks[f]) || 0;
        if (km === 0 && tm === 0) {
          warnings.push({
            code: 'WARN_DEAD_FEEDER',
            message: `Feeder ${f + 1} has both KNIT and TUCK masks set to 0. It will output all MISS (empty).`
          });
        }
      }
    }

    // Rule 5: Long Yarn Float Warning
    const maxFloatThreshold = opts.maxFloat || 16;
    let floatWarningEmitted = false;
    for (let y = 0; y < designHeight && !floatWarningEmitted; y++) {
      const rowOff = y * designWidth;
      let run = 0;
      for (let x = 0; x < designWidth; x++) {
        const code = designCells[rowOff + x];
        if (code === 9) {
          run++;
          if (run > maxFloatThreshold) {
            warnings.push({
              code: 'WARN_LONG_FLOAT',
              message: `Long yarn float detected (${run} consecutive MISS needles) at row ${y}, x=${x}. Consider inserting TUCK stitches to prevent loose snagging.`,
              x, y, runLength: run
            });
            floatWarningEmitted = true;
            break;
          }
        } else {
          run = 0;
        }
      }
    }

    return {
      isValid: issues.length === 0,
      issues,
      warnings,
      colorUsage
    };
  }

  /**
   * Main Compiler: Converts logical design cells into full NTC .MD binary
   */
  function compilePattern(designWidth, designHeight, designCells, settings, options) {
    const opts = options || {};
    const mode = settings.mode || 1;
    const feederCount = Math.max(1, settings.feederCount || 1);
    const storageWidth = calcStorageWidth(designWidth);
    const storageHeight = mode === 1 ? designHeight * feederCount : designHeight;

    // Optional validation
    if (!opts.skipValidation) {
      const val = validatePatternBeforeCompile(designCells, designWidth, designHeight, settings, opts);
      if (!val.isValid && !opts.force) {
        const err = new Error(`Validation failed with ${val.issues.length} errors: ${val.issues.map(e => e.message).join('; ')}`);
        err.issues = val.issues;
        err.warnings = val.warnings;
        throw err;
      }
    }

    const cTable = settings.cTable || DEFAULT_CTABLE;
    const cTableCodes = Array.from(cTable).map((c) => (c !== 0xff ? RECOLOR_TABLE[c] : -1));

    const cells = new Uint8Array(storageWidth * storageHeight);
    cells.fill(9);

    if (mode === 1) {
      let outRow = 0;
      for (let ly = 0; ly < designHeight; ly++) {
        const rowStartDesign = ly * designWidth;
        for (let f = 0; f < feederCount; f++) {
          const km = (settings.knitMasks && settings.knitMasks[f]) || 0;
          const tm = (settings.tuckMasks && settings.tuckMasks[f]) || 0;
          const outStart = outRow * storageWidth;
          for (let lx = 0; lx < designWidth; lx++) {
            let code = designCells[rowStartDesign + lx];
            let bitIdx = 0;
            while (bitIdx < 32) {
              if (cTableCodes[bitIdx] === code) break;
              bitIdx++;
            }
            const bit = bitIdx < 32 ? 1 << bitIdx : 0;
            if ((km & bit) === 0) {
              if ((tm & bit) === 0) {
                code = 9;
              } else if (code < 8 || code > 14) {
                code = 8;
              }
            }
            const sx = designWidth - 1 - lx;
            cells[outStart + sx] = code;
          }
          outRow++;
        }
      }
    } else {
      let outRow = 0;
      for (let ly = 0; ly < designHeight; ly++) {
        const rowStartDesign = ly * designWidth;
        const outStart = outRow * storageWidth;
        for (let lx = 0; lx < designWidth; lx++) {
          const sx = designWidth - 1 - lx;
          cells[outStart + sx] = designCells[rowStartDesign + lx];
        }
        outRow++;
      }
    }

    const fullSettings = Object.assign({}, settings, {
      logicalWidth: designWidth,
      logicalHeight: mode === 2 ? storageHeight : designHeight,
      logicalHeight2: mode === 2 ? storageHeight : designHeight,
      storageWidth,
      storageHeight,
      headerCField: settings.headerCField || feederCount,
    });

    const header = buildHeader(fullSettings);
    if (settings.format === 'WAC') {
      writeAscii(header, 0x00, '@HDR  3J', 8);
    }

    const { payload, stats } = encodePayload(cells, storageWidth);
    const fileBytes = new Uint8Array(HEADER_SIZE + payload.length);
    fileBytes.set(header, 0);
    fileBytes.set(payload, HEADER_SIZE);

    // In-memory verification: decode immediately to prove integrity
    const verify = decodePayload(payload, storageWidth * storageHeight);
    if (verify.cells.length !== cells.length) {
      throw new Error(`Self-check verification failed: Decoded cells length (${verify.cells.length}) !== expected (${cells.length})`);
    }

    return {
      header,
      width: storageWidth,
      height: storageHeight,
      cells,
      payload,
      fileBytes,
      stats,
      settings: fullSettings
    };
  }

  /**
   * Nearest color quantization to PaiLung NTC 16-color palette
   */
  function nearestNtcCode(r, g, b, allowQuantize) {
    if (allowQuantize === undefined) allowQuantize = true;
    for (let i = 0; i < 16; i++) {
      const p = PALETTE_RGB[i];
      if (p[0] === r && p[1] === g && p[2] === b) return i;
    }
    if (!allowQuantize) return -1;
    // Euclidean distance
    let bestCode = 9;
    let bestDist = Infinity;
    for (let i = 0; i < 16; i++) {
      const p = PALETTE_RGB[i];
      const dr = r - p[0];
      const dg = g - p[1];
      const db = b - p[2];
      const dist = dr * dr + dg * dg + db * db;
      if (dist < bestDist) {
        bestDist = dist;
        bestCode = i;
      }
    }
    return bestCode;
  }

  /**
   * Encode 24-bit TrueColor Windows .BMP for high-fidelity pattern previews
   */
  function encodeBmp24(width, height, cells) {
    const rowStride = (width * 3 + 3) & ~3;
    const pixelDataSize = rowStride * height;
    const dataOffset = 54;
    const fileSize = dataOffset + pixelDataSize;
    const out = new Uint8Array(fileSize);

    // BITMAPFILEHEADER
    out[0] = 0x42; // 'B'
    out[1] = 0x4d; // 'M'
    writeU32LE(out, 2, fileSize);
    writeU32LE(out, 6, 0);
    writeU32LE(out, 10, dataOffset);

    // BITMAPINFOHEADER
    writeU32LE(out, 14, 40);
    writeU32LE(out, 18, width);
    writeU32LE(out, 22, height); // bottom-up
    writeU16LE(out, 26, 1);
    writeU16LE(out, 28, 24); // 24 bpp
    writeU32LE(out, 30, 0); // BI_RGB
    writeU32LE(out, 34, pixelDataSize);
    writeU32LE(out, 38, 2835);
    writeU32LE(out, 42, 2835);
    writeU32LE(out, 46, 0);
    writeU32LE(out, 50, 0);

    for (let y = 0; y < height; y++) {
      const srcRow = (height - 1 - y) * width;
      const dstRow = dataOffset + y * rowStride;
      for (let x = 0; x < width; x++) {
        const code = cells[srcRow + x];
        const rgb = (code >= 0 && code < 16) ? PALETTE_RGB[code] : [30, 41, 59];
        const p = dstRow + x * 3;
        out[p] = rgb[2];     // B
        out[p + 1] = rgb[1]; // G
        out[p + 2] = rgb[0]; // R
      }
    }
    return out;
  }

  /**
   * Encode 8-bit Indexed Windows .BMP using PaiLung NTC palette
   */
  function encodeBmp(width, height, cells) {
    const rowStride = (width + 3) & ~3;
    const pixelDataSize = rowStride * height;
    const paletteSize = 256 * 4;
    const dataOffset = 14 + 40 + paletteSize;
    const fileSize = dataOffset + pixelDataSize;
    const out = new Uint8Array(fileSize);

    // BITMAPFILEHEADER
    out[0] = 0x42; // 'B'
    out[1] = 0x4d; // 'M'
    writeU32LE(out, 2, fileSize);
    writeU32LE(out, 6, 0);
    writeU32LE(out, 10, dataOffset);

    // BITMAPINFOHEADER
    writeU32LE(out, 14, 40);
    writeU32LE(out, 18, width);
    writeU32LE(out, 22, height);
    writeU16LE(out, 26, 1);
    writeU16LE(out, 28, 8); // 8-bit indexed
    writeU32LE(out, 30, 0);
    writeU32LE(out, 34, pixelDataSize);
    writeU32LE(out, 38, 2835);
    writeU32LE(out, 42, 2835);
    writeU32LE(out, 46, 256);
    writeU32LE(out, 50, 256);

    for (let i = 0; i < 256; i++) {
      const rgb = i < 16 ? PALETTE_RGB[i] : [i, i, i];
      const pOff = 54 + i * 4;
      out[pOff] = rgb[2];
      out[pOff + 1] = rgb[1];
      out[pOff + 2] = rgb[0];
      out[pOff + 3] = 0;
    }

    for (let y = 0; y < height; y++) {
      const srcRow = (height - 1 - y) * width;
      const dstRow = dataOffset + y * rowStride;
      for (let x = 0; x < width; x++) {
        out[dstRow + x] = cells[srcRow + x];
      }
    }
    return out;
  }

  /**
   * Decode any Windows .BMP (1, 4, 8, 24, 32-bit) into NTC pattern cells
   */
  function decodeBmp(bytes, allowQuantize) {
    const buf = bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes);
    if (buf.length < 54 || buf[0] !== 0x42 || buf[1] !== 0x4d) {
      throw new Error('Invalid BMP signature');
    }
    const dataOffset = readU32LE(buf, 10);
    const headerSize = readU32LE(buf, 14);
    const width = readU32LE(buf, 18);
    let rawHeight = readU32LE(buf, 22);
    let topDown = false;
    if (rawHeight > 0x7fffffff) {
      rawHeight = 0x100000000 - rawHeight;
      topDown = true;
    }
    const height = rawHeight;
    const bpp = readU16LE(buf, 28);
    const compression = readU32LE(buf, 30);
    if (compression !== 0) {
      throw new Error('Compressed BMP is not supported; use uncompressed BMP');
    }

    const cells = new Uint8Array(width * height);
    if (bpp === 8) {
      const numColors = readU32LE(buf, 46) || 256;
      const palOffset = 14 + headerSize;
      const codeMap = new Uint8Array(256);
      for (let i = 0; i < Math.min(256, numColors); i++) {
        const b = buf[palOffset + i * 4];
        const g = buf[palOffset + i * 4 + 1];
        const r = buf[palOffset + i * 4 + 2];
        codeMap[i] = i < 16 && r === PALETTE_RGB[i][0] && g === PALETTE_RGB[i][1] && b === PALETTE_RGB[i][2]
          ? i
          : nearestNtcCode(r, g, b, allowQuantize !== false);
      }
      const rowStride = (width + 3) & ~3;
      for (let y = 0; y < height; y++) {
        const dstY = topDown ? y : height - 1 - y;
        const srcOff = dataOffset + y * rowStride;
        const dstOff = dstY * width;
        for (let x = 0; x < width; x++) {
          cells[dstOff + x] = codeMap[buf[srcOff + x]];
        }
      }
    } else if (bpp === 24 || bpp === 32) {
      const bytesPerPixel = bpp >> 3;
      const rowStride = (width * bytesPerPixel + 3) & ~3;
      for (let y = 0; y < height; y++) {
        const dstY = topDown ? y : height - 1 - y;
        const srcOff = dataOffset + y * rowStride;
        const dstOff = dstY * width;
        for (let x = 0; x < width; x++) {
          const p = srcOff + x * bytesPerPixel;
          const b = buf[p];
          const g = buf[p + 1];
          const r = buf[p + 2];
          cells[dstOff + x] = nearestNtcCode(r, g, b, allowQuantize !== false);
        }
      }
    } else {
      throw new Error(`Unsupported BMP bit depth: ${bpp} bpp`);
    }

    return { width, height, cells, format: 'BMP' };
  }

  /**
   * Sidecar Metadata (.ntc.json) generator and parser
   */
  function generateSidecarJson(settings, extraMeta) {
    const meta = {
      formatVersion: '2.0',
      sourceApp: 'LibreSprite/Aseprite NtcWT Extension',
      timestamp: new Date().toISOString(),
      machine: {
        patternName: settings.patternName || 'PATTERN.MD',
        mode: settings.mode || 1,
        gauge: settings.gauge !== undefined && settings.gauge !== null ? settings.gauge : 20,
        needles: settings.needles || 0,
        feederCount: settings.feederCount || 3,
        headerCField: settings.headerCField || settings.feederCount || 3,
        dateCode: settings.dateCode || '20261022',
        rawDate8Hex: settings.rawDate8 ? Array.from(settings.rawDate8).map(b => b.toString(16).padStart(2, '0')).join('') : null,
        knitTran: settings.knitTran || 1,
        threeFourWay: settings.threeFourWay || 1,
        slvEnabled: Boolean(settings.slvEnabled),
        slvValue: settings.slvValue || 0,
      },
      dimensions: {
        logicalWidth: settings.logicalWidth,
        logicalHeight: settings.logicalHeight,
        storageWidth: settings.storageWidth,
        storageHeight: settings.storageHeight,
      },
      feederMatrix: {
        knitMasks: (settings.knitMasks || []).slice(0, settings.feederCount || 3),
        tuckMasks: (settings.tuckMasks || []).slice(0, settings.feederCount || 3),
      },
      cTable: (settings.cTable || Array.from(DEFAULT_CTABLE)).slice(0, 32),
      rawRoll80Hex: settings.rawRoll80 ? Array.from(settings.rawRoll80).map(b => b.toString(16).padStart(2, '0')).join('') : null,
      extra: extraMeta || {}
    };
    return JSON.stringify(meta, null, 2);
  }

  function parseSidecarJson(jsonText) {
    const parsed = typeof jsonText === 'string' ? JSON.parse(jsonText) : jsonText;
    const m = parsed.machine || {};
    const d = parsed.dimensions || {};
    const fm = parsed.feederMatrix || {};

    let rawDate8 = null;
    if (m.rawDate8Hex && m.rawDate8Hex.length === 16) {
      rawDate8 = [];
      for (let i = 0; i < 16; i += 2) {
        rawDate8.push(parseInt(m.rawDate8Hex.substr(i, 2), 16));
      }
    }

    let rawRoll80 = null;
    if (parsed.rawRoll80Hex && parsed.rawRoll80Hex.length === 160) {
      rawRoll80 = [];
      for (let i = 0; i < 160; i += 2) {
        rawRoll80.push(parseInt(parsed.rawRoll80Hex.substr(i, 2), 16));
      }
    }

    return {
      patternName: m.patternName,
      mode: m.mode,
      gauge: m.gauge,
      needles: m.needles,
      feederCount: m.feederCount,
      headerCField: m.headerCField,
      dateCode: m.dateCode,
      rawDate8,
      rawRoll80,
      knitTran: m.knitTran,
      threeFourWay: m.threeFourWay,
      slvEnabled: m.slvEnabled,
      slvValue: m.slvValue,
      logicalWidth: d.logicalWidth,
      logicalHeight: d.logicalHeight,
      storageWidth: d.storageWidth,
      storageHeight: d.storageHeight,
      knitMasks: fm.knitMasks,
      tuckMasks: fm.tuckMasks,
      cTable: parsed.cTable,
      extra: parsed.extra
    };
  }

  return {
    HEADER_SIZE,
    COLOR_TABLE,
    RECOLOR_TABLE,
    DEFAULT_CTABLE,
    PALETTE_RGB,
    CODE_META,
    MACHINE_PRESETS,
    calcStorageWidth,
    buildPatternTable0x200,
    parseHeaderSettings,
    buildHeader,
    decodePayload,
    decodeFile,
    encodePayload,
    encodeFile,
    loadLogicalDesign,
    validatePatternBeforeCompile,
    compilePattern,
    nearestNtcCode,
    encodeBmp,
    encodeBmp24,
    decodeBmp,
    generateSidecarJson,
    parseSidecarJson,
  };
});
