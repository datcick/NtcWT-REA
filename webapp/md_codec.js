/**
 * NTC `.MD` Binary Codec & Machine Compiler (Browser / ES Module + Global)
 * Reconstructed via REA/Ghidra from NTCDLLM.DLL, NtcMach.exe, and Wt_dvc.dat.
 */
(function (root, factory) {
  if (typeof module === 'object' && module.exports) {
    module.exports = factory();
  } else {
    root.MdCodec = factory();
  }
})(typeof globalThis !== 'undefined' ? globalThis : window, function () {
  'use strict';

  const HEADER_SIZE = 0x400;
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

  const DEFAULT_CTABLE = new Uint8Array(32);
  DEFAULT_CTABLE.fill(0xff);
  [8, 4, 12, 9, 7, 14, 3, 1].forEach((v, i) => {
    DEFAULT_CTABLE[i] = v;
  });

  const CODE_META = [
    { code: 1, name: 'Yarn 1 (KNIT)', short: 'C1', role: 'knit', bit: 0, color: '#e84954' },
    { code: 2, name: 'Yarn 2 (KNIT)', short: 'C2', role: 'knit', bit: 1, color: '#2792e6' },
    { code: 3, name: 'Yarn 3 (KNIT)', short: 'C3', role: 'knit', bit: 2, color: '#f5bb36' },
    { code: 4, name: 'Yarn 4 (KNIT)', short: 'C4', role: 'knit', bit: 3, color: '#46b178' },
    { code: 5, name: 'Yarn 5 (KNIT)', short: 'C5', role: 'knit', bit: 4, color: '#a26bd1' },
    { code: 6, name: 'Yarn 6 (KNIT)', short: 'C6', role: 'knit', bit: 5, color: '#2ab7c2' },
    { code: 7, name: 'Yarn 7 (KNIT)', short: 'C7', role: 'knit', bit: 6, color: '#ec8432' },
    { code: 8, name: 'TUCK (คล้องห่วง)', short: 'TK', role: 'tuck', bit: -1, color: '#64748b' },
    { code: 9, name: 'MISS / WELT (ลอยเข็ม)', short: 'MS', role: 'miss', bit: -1, color: '#1e293b' },
    { code: 0, name: 'Code 0 (Control)', short: 'C0', role: 'ctrl', bit: -1, color: '#0f172a' },
  ];

  function calcStorageWidth(activeWidth) {
    if (activeWidth <= 0) throw new Error('Active width must be positive');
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

  function writeAscii(buf, offset, str, maxLen, padChar = 0x20) {
    for (let i = 0; i < maxLen; i++) {
      buf[offset + i] = i < str.length ? str.charCodeAt(i) & 0xff : padChar;
    }
  }

  function buildPatternTable0x200({
    mode = 1,
    storageHeight = 120,
    logicalWidth = 100,
    knitTran = 1,
    threeFourWay = 1,
    slvEnabled = false,
    slvValue = 0,
    widthFfe6 = null,
  }) {
    const out = new Uint8Array(180);
    const wFfe6 = widthFfe6 == null ? logicalWidth : widthFfe6;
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

    const dc = (settings.dateCode || '20261022').padEnd(8, '0');
    const yymmd = dc.slice(2, 7);
    hdr[0x16] = 0x31; // '1'
    writeAscii(hdr, 0x17, yymmd, 5, 0x30);
    hdr[0x1c] = 0xc0;
    hdr[0x1d] = 0x08;

    writeAscii(hdr, 0x1e, `${settings.gauge ?? 20}G`, 8, 0x20);
    const cVal = settings.headerCField || feederCount;
    writeAscii(hdr, 0x26, `  ${cVal}C`, 12, 0x20);
    hdr[0x32] = 0x80;
    hdr[0x33] = 0x00;

    const storageWidth = settings.storageWidth || calcStorageWidth(settings.logicalWidth || 100);
    const storageHeight =
      settings.storageHeight ||
      (mode === 1 || mode === 2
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
      return { width: lw, height: lh, cells: logicalCodes };
    } else {
      // Mode 2 / Mode 3: extract active columns and un-mirror horizontally.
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
      return { width: lw, height: lh, cells: logicalCodes };
    }
  }

  function compilePattern(designWidth, designHeight, designCells, settings) {
    const mode = settings.mode || 1;
    const feederCount = Math.max(1, settings.feederCount || 1);
    const storageWidth = calcStorageWidth(designWidth);
    // Mode 1 expands each drawn row once per feeder; in Modes 2/3 each drawn row is one machine row
    // (compile_mode2 with expand_feeders=False in tools/md-exporter/md_codec.py).
    const storageHeight = mode === 1 ? designHeight * feederCount : designHeight;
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
      for (let ly = 0; ly < designHeight; ly++) {
        const rowStartDesign = ly * designWidth;
        const outStart = ly * storageWidth;
        for (let lx = 0; lx < designWidth; lx++) {
          const sx = designWidth - 1 - lx;
          cells[outStart + sx] = designCells[rowStartDesign + lx];
        }
      }
    }

    const fullSettings = {
      ...settings,
      logicalWidth: designWidth,
      logicalHeight: mode === 2 ? storageHeight : designHeight,
      logicalHeight2: mode === 2 ? storageHeight : designHeight,
      storageWidth,
      storageHeight,
      headerCField: feederCount,
    };
    const header = buildHeader(fullSettings);
    if (settings.format === 'WAC') {
      writeAscii(header, 0x00, '@HDR  3J', 8);
    }
    const { payload, stats } = encodePayload(cells, storageWidth);
    const fileBytes = new Uint8Array(HEADER_SIZE + payload.length);
    fileBytes.set(header, 0);
    fileBytes.set(payload, HEADER_SIZE);

    return {
      header,
      width: storageWidth,
      height: storageHeight,
      cells,
      payload,
      fileBytes,
      stats,
      settings: fullSettings,
    };
  }

  // Helper: Build 256-entry RGB palette [r, g, b] for NTC codes
  function getNtcPaletteRgb() {
    const pal = new Array(256);
    for (let i = 0; i < 256; i++) {
      const h = (i * 47) % 360;
      pal[i] = [40 + (h % 180), 60 + ((i * 73) % 160), 80 + ((i * 29) % 150)];
    }
    CODE_META.forEach((m) => {
      const hex = m.color.replace('#', '');
      pal[m.code] = [
        parseInt(hex.slice(0, 2), 16),
        parseInt(hex.slice(2, 4), 16),
        parseInt(hex.slice(4, 6), 16),
      ];
    });
    return pal;
  }

  function nearestNtcCode(r, g, b) {
    const pal = getNtcPaletteRgb();
    const candidates = [1, 2, 3, 4, 5, 6, 7, 8, 9, 0];
    let bestCode = 9;
    let bestDist = Infinity;
    for (let i = 0; i < candidates.length; i++) {
      const code = candidates[i];
      const [pr, pg, pb] = pal[code];
      const dr = r - pr;
      const dg = g - pg;
      const db = b - pb;
      const dist = dr * dr + dg * dg + db * db;
      if (dist < bestDist) {
        bestDist = dist;
        bestCode = code;
      }
    }
    return bestCode;
  }

  /**
   * Encode pattern grid (width x height Uint8Array) as 8-bit Indexed Windows .BMP
   */
  function encodeBmp(width, height, cells) {
    const rowStride = (width + 3) & ~3;
    const pixelDataSize = rowStride * height;
    const paletteSize = 256 * 4;
    const dataOffset = 14 + 40 + paletteSize;
    const fileSize = dataOffset + pixelDataSize;
    const out = new Uint8Array(fileSize);

    // BITMAPFILEHEADER (14 bytes)
    out[0] = 0x42; // 'B'
    out[1] = 0x4d; // 'M'
    writeU32LE(out, 2, fileSize);
    writeU32LE(out, 6, 0);
    writeU32LE(out, 10, dataOffset);

    // BITMAPINFOHEADER (40 bytes)
    writeU32LE(out, 14, 40);
    writeU32LE(out, 18, width);
    writeU32LE(out, 22, height); // bottom-up
    writeU16LE(out, 26, 1); // planes
    writeU16LE(out, 28, 8); // 8-bit indexed
    writeU32LE(out, 30, 0); // BI_RGB
    writeU32LE(out, 34, pixelDataSize);
    writeU32LE(out, 38, 2835); // 72 DPI
    writeU32LE(out, 42, 2835);
    writeU32LE(out, 46, 256);
    writeU32LE(out, 50, 256);

    // Color table (256 * BGRA)
    const pal = getNtcPaletteRgb();
    for (let i = 0; i < 256; i++) {
      const [r, g, b] = pal[i];
      const pOff = 54 + i * 4;
      out[pOff] = b;
      out[pOff + 1] = g;
      out[pOff + 2] = r;
      out[pOff + 3] = 0;
    }

    // Bottom-up scanlines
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
   * Decode 8-bit, 24-bit, or 32-bit Windows .BMP into NTC pattern grid
   */
  function decodeBmp(bytes) {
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
      throw new Error('Compressed BMP is not supported; use uncompressed 8-bit or 24-bit BMP');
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
        codeMap[i] = i <= 9 && r === getNtcPaletteRgb()[i][0] && g === getNtcPaletteRgb()[i][1]
          ? i
          : nearestNtcCode(r, g, b);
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
    } else if (bpp === 4) {
      const numColors = readU32LE(buf, 46) || 16;
      const palOffset = 14 + headerSize;
      const codeMap = new Uint8Array(16);
      for (let i = 0; i < Math.min(16, numColors); i++) {
        const b = buf[palOffset + i * 4];
        const g = buf[palOffset + i * 4 + 1];
        const r = buf[palOffset + i * 4 + 2];
        codeMap[i] = nearestNtcCode(r, g, b);
      }
      const rowStride = (((width + 1) >> 1) + 3) & ~3;
      for (let y = 0; y < height; y++) {
        const dstY = topDown ? y : height - 1 - y;
        const srcOff = dataOffset + y * rowStride;
        const dstOff = dstY * width;
        for (let x = 0; x < width; x++) {
          const byteVal = buf[srcOff + (x >> 1)];
          const nib = (x & 1) === 0 ? byteVal >> 4 : byteVal & 0x0f;
          cells[dstOff + x] = codeMap[nib];
        }
      }
    } else if (bpp === 1) {
      const palOffset = 14 + headerSize;
      const code0 = nearestNtcCode(buf[palOffset + 2], buf[palOffset + 1], buf[palOffset]);
      const code1 = nearestNtcCode(buf[palOffset + 6], buf[palOffset + 5], buf[palOffset + 4]);
      const rowStride = (((width + 7) >> 3) + 3) & ~3;
      for (let y = 0; y < height; y++) {
        const dstY = topDown ? y : height - 1 - y;
        const srcOff = dataOffset + y * rowStride;
        const dstOff = dstY * width;
        for (let x = 0; x < width; x++) {
          const bit = (buf[srcOff + (x >> 3)] >> (7 - (x & 7))) & 1;
          cells[dstOff + x] = bit ? code1 : code0;
        }
      }
    } else if (bpp === 24 || bpp === 32) {
      const bytesPerPixel = bpp >> 3;
      const rowStride = ((width * bytesPerPixel + 3) & ~3);
      for (let y = 0; y < height; y++) {
        const dstY = topDown ? y : height - 1 - y;
        const srcOff = dataOffset + y * rowStride;
        const dstOff = dstY * width;
        for (let x = 0; x < width; x++) {
          const p = srcOff + x * bytesPerPixel;
          const b = buf[p];
          const g = buf[p + 1];
          const r = buf[p + 2];
          cells[dstOff + x] = nearestNtcCode(r, g, b);
        }
      }
    } else {
      throw new Error('Unsupported BMP bit depth: ' + bpp);
    }

    return { width, height, cells, format: 'BMP' };
  }

  /**
   * Encode pattern grid (width x height Uint8Array) as 24-bit TrueColor Windows .BMP
   */
  function encodeBmp24(width, height, cells) {
    const rowStride = (width * 3 + 3) & ~3;
    const pixelDataSize = rowStride * height;
    const dataOffset = 54;
    const fileSize = dataOffset + pixelDataSize;
    const out = new Uint8Array(fileSize);

    out[0] = 0x42;
    out[1] = 0x4d;
    writeU32LE(out, 2, fileSize);
    writeU32LE(out, 6, 0);
    writeU32LE(out, 10, dataOffset);

    writeU32LE(out, 14, 40);
    writeU32LE(out, 18, width);
    writeU32LE(out, 22, height);
    writeU16LE(out, 26, 1);
    writeU16LE(out, 28, 24);
    writeU32LE(out, 30, 0);
    writeU32LE(out, 34, pixelDataSize);
    writeU32LE(out, 38, 2835);
    writeU32LE(out, 42, 2835);
    writeU32LE(out, 46, 0);
    writeU32LE(out, 50, 0);

    const pal = getNtcPaletteRgb();
    for (let y = 0; y < height; y++) {
      const srcRow = (height - 1 - y) * width;
      const dstRow = dataOffset + y * rowStride;
      for (let x = 0; x < width; x++) {
        const code = cells[srcRow + x];
        const rgb = pal[code] || [30, 41, 59];
        const p = dstRow + x * 3;
        out[p] = rgb[2];
        out[p + 1] = rgb[1];
        out[p + 2] = rgb[0];
      }
    }
    return out;
  }

  /**
   * Encode pattern grid (width x height Uint8Array) as ZSoft .PCX (v5, 8-bit RLE + 256-color VGA palette)
   */
  function encodePcx(width, height, cells) {
    const bytesPerLine = width + (width & 1);
    const header = new Uint8Array(128);
    header[0] = 0x0a; // ZSoft PCX
    header[1] = 0x05; // Version 5
    header[2] = 0x01; // RLE encoding
    header[3] = 0x08; // 8 bits per pixel
    writeU16LE(header, 4, 0); // xmin
    writeU16LE(header, 6, 0); // ymin
    writeU16LE(header, 8, width - 1); // xmax
    writeU16LE(header, 10, height - 1); // ymax
    writeU16LE(header, 12, 72); // hdpi
    writeU16LE(header, 14, 72); // vdpi

    const pal = getNtcPaletteRgb();
    for (let i = 0; i < 16; i++) {
      header[16 + i * 3] = pal[i][0];
      header[16 + i * 3 + 1] = pal[i][1];
      header[16 + i * 3 + 2] = pal[i][2];
    }
    header[64] = 0;
    header[65] = 1; // 1 color plane
    writeU16LE(header, 66, bytesPerLine);
    writeU16LE(header, 68, 1); // Color/BW palette

    const rleBytes = [];
    const lineBuf = new Uint8Array(bytesPerLine);
    for (let y = 0; y < height; y++) {
      const rowStart = y * width;
      lineBuf.fill(9);
      for (let x = 0; x < width; x++) {
        lineBuf[x] = cells[rowStart + x];
      }
      let x = 0;
      while (x < bytesPerLine) {
        const val = lineBuf[x];
        let run = 1;
        while (x + run < bytesPerLine && lineBuf[x + run] === val && run < 63) {
          run++;
        }
        if (run > 1 || (val & 0xc0) === 0xc0) {
          rleBytes.push(0xc0 | run, val);
        } else {
          rleBytes.push(val);
        }
        x += run;
      }
    }

    const out = new Uint8Array(128 + rleBytes.length + 1 + 768);
    out.set(header, 0);
    for (let i = 0; i < rleBytes.length; i++) {
      out[128 + i] = rleBytes[i];
    }
    const palMarkerOff = 128 + rleBytes.length;
    out[palMarkerOff] = 0x0c;
    for (let i = 0; i < 256; i++) {
      out[palMarkerOff + 1 + i * 3] = pal[i][0];
      out[palMarkerOff + 1 + i * 3 + 1] = pal[i][1];
      out[palMarkerOff + 1 + i * 3 + 2] = pal[i][2];
    }
    return out;
  }

  /**
   * Decode ZSoft .PCX (8-bit 1-plane RLE) into NTC pattern grid
   */
  function decodePcx(bytes) {
    const buf = bytes instanceof Uint8Array ? bytes : new Uint8Array(bytes);
    if (buf.length < 128 || buf[0] !== 0x0a) {
      throw new Error('Invalid PCX header signature');
    }
    const bpp = buf[3];
    const xmin = readU16LE(buf, 4);
    const ymin = readU16LE(buf, 6);
    const xmax = readU16LE(buf, 8);
    const ymax = readU16LE(buf, 10);
    const planes = buf[65];
    const bytesPerLine = readU16LE(buf, 66);
    const width = xmax - xmin + 1;
    const height = ymax - ymin + 1;

    if (bpp !== 8 || planes !== 1) {
      throw new Error('Only 8-bit 1-plane PCX files are supported (got ' + bpp + 'bpp, ' + planes + ' planes)');
    }

    const codeMap = new Uint8Array(256);
    const ntcPal = getNtcPaletteRgb();
    if (buf.length > 769 && buf[buf.length - 769] === 0x0c) {
      const palStart = buf.length - 768;
      for (let i = 0; i < 256; i++) {
        const r = buf[palStart + i * 3];
        const g = buf[palStart + i * 3 + 1];
        const b = buf[palStart + i * 3 + 2];
        codeMap[i] = i <= 9 && r === ntcPal[i][0] && g === ntcPal[i][1]
          ? i
          : nearestNtcCode(r, g, b);
      }
    } else {
      for (let i = 0; i < 256; i++) {
        codeMap[i] = i <= 9 ? i : 9;
      }
    }

    const cells = new Uint8Array(width * height);
    cells.fill(9);
    let srcPos = 128;
    const dataEnd = buf.length > 769 && buf[buf.length - 769] === 0x0c ? buf.length - 769 : buf.length;
    const totalLineBytes = bytesPerLine * planes;

    for (let y = 0; y < height; y++) {
      let lineIdx = 0;
      while (lineIdx < totalLineBytes && srcPos < dataEnd) {
        const b = buf[srcPos++];
        let count = 1;
        let val = b;
        if ((b & 0xc0) === 0xc0) {
          count = b & 0x3f;
          val = srcPos < dataEnd ? buf[srcPos++] : 0;
        }
        for (let k = 0; k < count && lineIdx < totalLineBytes; k++, lineIdx++) {
          if (lineIdx < width) {
            cells[y * width + lineIdx] = codeMap[val];
          }
        }
      }
    }

    return { width, height, cells, format: 'PCX' };
  }

  return {
    HEADER_SIZE,
    COLOR_TABLE,
    RECOLOR_TABLE,
    DEFAULT_CTABLE,
    CODE_META,
    calcStorageWidth,
    buildPatternTable0x200,
    parseHeaderSettings,
    buildHeader,
    decodePayload,
    decodeFile,
    encodePayload,
    loadLogicalDesign,
    compilePattern,
    encodeBmp,
    encodeBmp24,
    decodeBmp,
    encodePcx,
    decodePcx,
    nearestNtcCode,
    getNtcPaletteRgb,
  };
});
