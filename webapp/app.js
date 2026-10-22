/* global MdCodec */
(function () {
  'use strict';

  const COLOR_HEX = {};
  const COLOR_ABGR = new Uint32Array(256);
  const COLOR_ABGR_DIM = new Uint32Array(256);

  function hexToAbgr(hex, dimFactor = 1.0) {
    const clean = (hex || '#ec4899').replace('#', '');
    const v = parseInt(clean, 16);
    const r = Math.round(((v >> 16) & 0xff) * dimFactor);
    const g = Math.round(((v >> 8) & 0xff) * dimFactor);
    const b = Math.round((v & 0xff) * dimFactor);
    return (0xff000000 | (b << 16) | (g << 8) | r) >>> 0;
  }

  function rebuildColorTables() {
    for (let i = 0; i < 256; i++) {
      const hex = COLOR_HEX[i] || '#ec4899';
      COLOR_ABGR[i] = hexToAbgr(hex, 1.0);
      COLOR_ABGR_DIM[i] = hexToAbgr(hex, 0.72);
    }
  }

  for (let i = 0; i < 256; i++) {
    COLOR_HEX[i] = '#ec4899';
  }
  MdCodec.CODE_META.forEach((m) => {
    COLOR_HEX[m.code] = m.color;
  });
  rebuildColorTables();

  // Authentic NtcMach Grid Colors (Green minor grid & Yellow/Amber major grid every 10 pixels)
  const MINOR_GRID_ABGR = hexToAbgr('#00c040', 0.65); // Bright green subtle grid
  const MAJOR_GRID_ABGR = hexToAbgr('#f59e0b', 0.95); // Amber/Yellow every 10 stitches
  const MASTER_BORDER_ABGR = hexToAbgr('#38bdf8', 1.0); // Cyan master frame
  const TILE_SEAM_ABGR = hexToAbgr('#ef4444', 0.85); // Red dashed seam
  const BG_OUTSIDE_ABGR = hexToAbgr('#0a0f1d', 1.0);

  const AUTO_COMPILE_MAX_CELLS = 250000;

  const state = {
    tool: 'pencil',
    activeCode: 1,
    eraseCode: 9, // MISS / WELT
    brushSize: 1,
    ditherMode: 'checker',
    wrapAround: true,
    surround4Way: true,
    dimSurround: true,
    pipVisible: true,
    rightViewMode: 'seamless', // 'seamless' | 'machine'
    repeatCount: 3,
    zoom: 8,
    showGrid: true,
    width: 48,
    height: 36,
    cells: new Uint8Array(48 * 36).fill(9),
    previewCells: null, // live shape preview buffer while dragging
    camX: -12,
    camY: -10,
    undoStack: [],
    redoStack: [],
    dragStart: null,
    isDrawing: false,
    isPanning: false,
    spacePressed: false,
    panStartClient: null,
    panStartCam: null,
    selection: null, // { x, y, w, h, data: Uint8Array }
    clipboard: null, // { w, h, data: Uint8Array }
    storageDirty: false,
    settings: {
      patternName: 'JACQ3C.MD',
      dateCode: '20261022',
      mode: 1,
      gauge: 20,
      needles: 1920,
      feederCount: 3,
      knitTran: 1,
      threeFourWay: 1,
      knitMasks: [0b001, 0b010, 0b100, 0, 0, 0, 0, 0, 0, 0, 0, 0],
      tuckMasks: [0b010, 0b100, 0b001, 0, 0, 0, 0, 0, 0, 0, 0, 0],
    },
    compiled: null,
  };

  function mod(n, m) {
    return ((n % m) + m) % m;
  }

  function pushUndo() {
    const maxUndo = state.width * state.height > 1000000 ? 5 : 35;
    state.undoStack.push({
      width: state.width,
      height: state.height,
      cells: new Uint8Array(state.cells),
    });
    while (state.undoStack.length > maxUndo) state.undoStack.shift();
    state.redoStack = [];
  }

  function centerCameraOnMasterTile() {
    const canvas = document.getElementById('designCanvas');
    const viewW = canvas.clientWidth || 800;
    const viewH = canvas.clientHeight || 600;
    const visCols = Math.max(1, Math.floor(viewW / state.zoom));
    const visRows = Math.max(1, Math.floor(viewH / state.zoom));

    state.camX = Math.floor((state.width - visCols) / 2);
    state.camY = Math.floor((state.height - visRows) / 2);
  }

  function setMessage(msg) {
    const el = document.getElementById('messageBar');
    if (el) el.textContent = msg;
  }

  function updateStatusBars(opt) {
    if (opt && opt.fileStatus) {
      const fs = document.getElementById('fileStatus');
      if (fs) fs.textContent = opt.fileStatus;
    }
    const cs = document.getElementById('cursorStatus');
    if (cs) {
      const meta = MdCodec.CODE_META.find((m) => m.code === state.activeCode) || { short: 'C' + state.activeCode };
      cs.textContent = `โหมด: ${getToolName(state.tool)} • ขนาดแปรง: ${state.brushSize} px • รหัสสี: [${meta.short}] • วาดทะลุขอบ: ${state.wrapAround ? 'ON' : 'OFF'}`;
    }
  }

  function getToolName(t) {
    switch (t) {
      case 'pencil': return 'แปรง/ดินสอ (B)';
      case 'line': return 'เส้นตรง (L)';
      case 'rect': return 'สี่เหลี่ยมขอบ (R)';
      case 'rect-fill': return 'สี่เหลี่ยมทึบ (Shift+R)';
      case 'circle': return 'วงรีขอบ (O)';
      case 'circle-fill': return 'วงกลมทึบ (Shift+O)';
      case 'diamond': return 'ข้าวหลามตัด Argyle (K)';
      case 'fill': return 'ถังเทสี (G)';
      case 'dither': return 'แปรง Dither สลับเข็ม (D)';
      case 'select': return 'เลือกบล็อก (M)';
      case 'picker': return 'ดูดสี (I)';
      case 'replace': return 'แทนที่สี (A)';
      case 'eraser': return 'ยางลบ MISS (E)';
      case 'pan': return 'เลื่อนมุมมอง (H)';
      default: return t;
    }
  }

  function updateActiveColorSwatches() {
    const fg = document.getElementById('swatchFg');
    const bg = document.getElementById('swatchBg');
    if (fg) {
      fg.style.backgroundColor = COLOR_HEX[state.activeCode] || '#e84954';
      const meta = MdCodec.CODE_META.find((m) => m.code === state.activeCode);
      fg.title = `สีวาดปัจจุบัน: ${meta ? meta.name : 'Code ' + state.activeCode}`;
    }
    if (bg) {
      bg.style.backgroundColor = COLOR_HEX[state.eraseCode] || '#1e293b';
      bg.title = 'สีลอยเข็ม MISS/WELT (รหัส 9)';
    }

    // Highlight top swatches
    document.querySelectorAll('.color-swatch-chip').forEach((chip) => {
      const code = parseInt(chip.dataset.code, 10);
      chip.classList.toggle('active', code === state.activeCode);
    });
  }

  /**
   * Main Drawing Canvas Renderer:
   * - Full viewport blitting with high-speed ImageData buffer.
   * - Shows Authentic Green minor grid & Amber major grid every 10 stitches.
   */
  function renderDesignOnly() {
    const canvas = document.getElementById('designCanvas');
    if (!canvas) return;
    const container = canvas.parentElement;
    const viewW = container.clientWidth || 800;
    const viewH = container.clientHeight || 600;

    if (canvas.width !== viewW || canvas.height !== viewH) {
      canvas.width = viewW;
      canvas.height = viewH;
    }

    const ctx = canvas.getContext('2d');
    const imgData = ctx.createImageData(viewW, viewH);
    const buf32 = new Uint32Array(imgData.data.buffer);

    const W = state.width;
    const H = state.height;
    const scale = state.zoom;
    const cells = state.previewCells || state.cells;
    const drawGridLines = state.showGrid && scale >= 4;
    const surround = state.surround4Way;
    const dimSurround = state.dimSurround;

    for (let py = 0; py < viewH; py++) {
      const worldY = state.camY + Math.floor(py / scale);
      const subY = py % scale;
      const rowOut = py * viewW;

      const inMasterY = worldY >= 0 && worldY < H;
      if (!surround && !inMasterY) {
        buf32.fill(BG_OUTSIDE_ABGR, rowOut, rowOut + viewW);
        continue;
      }

      const wrappedY = mod(worldY, H);
      const cellRowStart = wrappedY * W;
      const isMasterTopEdge = worldY === 0 && subY === 0;
      const isMasterBottomEdge = worldY === H - 1 && subY === scale - 1;
      const isTileSeamY = wrappedY === 0 && subY === 0;
      const isMajorGridY = drawGridLines && wrappedY % 10 === 0 && subY === 0;
      const isMinorGridY = drawGridLines && subY === scale - 1;

      for (let px = 0; px < viewW; px++) {
        const worldX = state.camX + Math.floor(px / scale);
        const inMasterX = worldX >= 0 && worldX < W;

        if (!surround && !inMasterX) {
          buf32[rowOut + px] = BG_OUTSIDE_ABGR;
          continue;
        }

        const subX = px % scale;
        const wrappedX = mod(worldX, W);
        const isMasterTile = inMasterX && inMasterY;

        // Draw Master Tile Cyan border
        if (
          isMasterTile &&
          (isMasterTopEdge ||
            isMasterBottomEdge ||
            (worldX === 0 && subX === 0) ||
            (worldX === W - 1 && subX === scale - 1))
        ) {
          buf32[rowOut + px] = MASTER_BORDER_ABGR;
          continue;
        }

        // Seam boundary between repeat tiles
        if (surround && (isTileSeamY || (wrappedX === 0 && subX === 0)) && ((px + py) & 4) === 0) {
          buf32[rowOut + px] = TILE_SEAM_ABGR;
          continue;
        }

        // Major Amber grid line every 10 stitches
        const isMajorGridX = drawGridLines && wrappedX % 10 === 0 && subX === 0;
        if (isMajorGridY || isMajorGridX) {
          buf32[rowOut + px] = MAJOR_GRID_ABGR;
          continue;
        }

        // Minor Green grid line around every stitch
        if (isMinorGridY || (drawGridLines && subX === scale - 1)) {
          buf32[rowOut + px] = MINOR_GRID_ABGR;
          continue;
        }

        const code = cells[cellRowStart + wrappedX];
        if (!isMasterTile && dimSurround) {
          buf32[rowOut + px] = COLOR_ABGR_DIM[code] || 0xff9948ec;
        } else {
          buf32[rowOut + px] = COLOR_ABGR[code] || 0xff9948ec;
        }
      }
    }

    ctx.putImageData(imgData, 0, 0);

    // Draw selection overlay
    if (state.selection) {
      const sx = (state.selection.x - state.camX) * scale;
      const sy = (state.selection.y - state.camY) * scale;
      const sw = state.selection.w * scale;
      const sh = state.selection.h * scale;
      ctx.save();
      ctx.strokeStyle = '#facc15';
      ctx.lineWidth = 2;
      ctx.setLineDash([4, 3]);
      ctx.strokeRect(sx, sy, sw, sh);
      ctx.restore();
    }
  }

  /**
   * Floating PIP Minimap Renderer:
   * - Mode 'seamless': Live 3x3 or 5x5 fabric repeat
   * - Mode 'machine': Compiled NTC .MD Machine Storage Grid
   */
  function renderRightPane() {
    const storageCanvas = document.getElementById('storageCanvas');
    if (!storageCanvas || state.pipVisible === false) return;

    const viewW = storageCanvas.clientWidth || 240;
    const viewH = storageCanvas.clientHeight || 180;
    if (storageCanvas.width !== viewW || storageCanvas.height !== viewH) {
      storageCanvas.width = viewW;
      storageCanvas.height = viewH;
    }
    const ctx = storageCanvas.getContext('2d');
    const imgData = ctx.createImageData(viewW, viewH);
    const buf32 = new Uint32Array(imgData.data.buffer);

    if (state.rightViewMode === 'seamless') {
      const W = state.width;
      const H = state.height;
      const cells = state.previewCells || state.cells;
      const rep = state.repeatCount || 3;
      const totalW = W * rep;
      const totalH = H * rep;
      const fitScale = Math.max(0.05, Math.min(viewW / totalW, viewH / totalH));
      const drawW = Math.min(viewW, Math.floor(totalW * fitScale));
      const drawH = Math.min(viewH, Math.floor(totalH * fitScale));
      const offX = Math.floor((viewW - drawW) / 2);
      const offY = Math.floor((viewH - drawH) / 2);

      buf32.fill(BG_OUTSIDE_ABGR);

      for (let py = 0; py < drawH; py++) {
        const ty = mod(Math.floor(py / fitScale), H);
        const rowStart = ty * W;
        const outRow = (offY + py) * viewW + offX;
        for (let px = 0; px < drawW; px++) {
          const tx = mod(Math.floor(px / fitScale), W);
          const code = cells[rowStart + tx];
          buf32[outRow + px] = COLOR_ABGR[code] || 0xff9948ec;
        }
      }
      ctx.putImageData(imgData, 0, 0);

      // Frame center master tile subtly
      const centerIdx = Math.floor(rep / 2);
      const tilePxW = W * fitScale;
      const tilePxH = H * fitScale;
      ctx.save();
      ctx.strokeStyle = '#38bdf8';
      ctx.lineWidth = 1;
      ctx.strokeRect(offX + centerIdx * tilePxW, offY + centerIdx * tilePxH, tilePxW, tilePxH);
      ctx.restore();

      const meta = document.getElementById('storageMetaLabel');
      if (meta) meta.textContent = `🧩 พรีวิวต่อลาย ${rep}×${rep} (${(W * rep).toLocaleString()} × ${(H * rep).toLocaleString()} px)`;
      return;
    }

    // Machine .MD Storage Preview mode
    if (!state.compiled) {
      ctx.fillStyle = '#070b14';
      ctx.fillRect(0, 0, viewW, viewH);
      ctx.fillStyle = '#38bdf8';
      ctx.font = '10px Segoe UI, sans-serif';
      ctx.fillText('เปิดหน้าต่างตั้งค่าเครื่องเพื่อคอมไพล์ .MD', 10, 30);
      return;
    }

    const mW = state.width;
    const mH = state.compiled.height;
    const mStride = state.compiled.width;
    const mCells = state.compiled.cells;
    const mScale = Math.max(1, Math.floor(viewW / mW));

    for (let py = 0; py < viewH; py++) {
      const gy = Math.floor(py / mScale);
      const rowOut = py * viewW;
      if (gy >= mH) {
        buf32.fill(BG_OUTSIDE_ABGR, rowOut, rowOut + viewW);
        continue;
      }
      const cellRow = gy * mStride;
      for (let px = 0; px < viewW; px++) {
        const gx = Math.floor(px / mScale);
        if (gx >= mW) {
          buf32[rowOut + px] = BG_OUTSIDE_ABGR;
        } else {
          const code = mCells[cellRow + gx];
          buf32[rowOut + px] = COLOR_ABGR[code] || 0xff9948ec;
        }
      }
    }
    ctx.putImageData(imgData, 0, 0);
    const meta = document.getElementById('storageMetaLabel');
    if (meta) meta.textContent = `⚙️ Storage ${state.compiled.width} × ${state.compiled.height} แถว`;
  }

  function runCompileNow() {
    const t0 = performance.now();
    state.compiled = MdCodec.compilePattern(state.width, state.height, state.cells, state.settings);
    state.storageDirty = false;
    const elapsed = (performance.now() - t0).toFixed(1);

    const bmp24Size = 54 + ((state.width * 3 + 3) & ~3) * state.height;
    const fBytes = document.getElementById('statFileBytes');
    if (fBytes) fBytes.textContent = `${state.compiled.fileBytes.length.toLocaleString()} bytes`;
    const bBytes = document.getElementById('statBmpBytes');
    if (bBytes) bBytes.textContent = `${bmp24Size.toLocaleString()} bytes`;
    const pBytes = document.getElementById('statPayloadBytes');
    if (pBytes) pBytes.textContent = `${state.compiled.payload.length.toLocaleString()} bytes`;
    const sDim = document.getElementById('statStorageDim');
    if (sDim) sDim.textContent = `${state.compiled.width.toLocaleString()} × ${state.compiled.height.toLocaleString()} (${elapsed} ms)`;
    const stTokens = document.getElementById('statTokens');
    if (stTokens) {
      const st = state.compiled.stats;
      stTokens.textContent = `1E:${st.long1E} | 1B:${st.rle1B} | 1F:${st.block1F} | 1D:${st.block1D} | 1C:${st.block1C}`;
    }

    renderRightPane();
  }

  function updateAfterEdit() {
    state.storageDirty = true;
    if (state.width * state.height <= AUTO_COMPILE_MAX_CELLS) {
      runCompileNow();
    }
    renderDesignOnly();
    renderRightPane();
  }

  function resizeDesignGrid(nw, nh) {
    nw = Math.max(4, Math.min(16384, nw));
    nh = Math.max(4, Math.min(16384, nh));
    if (nw === state.width && nh === state.height) return;

    pushUndo();
    const oldCells = state.cells;
    const oldW = state.width;
    const oldH = state.height;
    const next = new Uint8Array(nw * nh).fill(9);

    const copyW = Math.min(oldW, nw);
    const copyH = Math.min(oldH, nh);
    for (let y = 0; y < copyH; y++) {
      const srcRow = y * oldW;
      const dstRow = y * nw;
      for (let x = 0; x < copyW; x++) {
        next[dstRow + x] = oldCells[srcRow + x];
      }
    }

    state.cells = next;
    state.width = nw;
    state.height = nh;

    const lw = document.getElementById('labelWidth');
    const lh = document.getElementById('labelHeight');
    if (lw) lw.textContent = String(nw);
    if (lh) lh.textContent = String(nh);
    const iw = document.getElementById('inpWidth');
    const ih = document.getElementById('inpHeight');
    if (iw) iw.value = String(nw);
    if (ih) ih.value = String(nh);

    centerCameraOnMasterTile();
    updateAfterEdit();
    setMessage(`ปรับขนาดผืนผ้าเป็น ${nw} × ${nh} พิกเซล เรียบร้อย`);
  }

  // --------------------------------------------------------------------------
  // DRAWING TOOLS & SHAPES IMPLEMENTATION
  // --------------------------------------------------------------------------
  function setPixelDirect(buf, x, y, code, wrap = state.wrapAround) {
    const W = state.width;
    const H = state.height;
    if (wrap) {
      x = mod(x, W);
      y = mod(y, H);
    } else if (x < 0 || x >= W || y < 0 || y >= H) {
      return;
    }
    buf[y * W + x] = code;
  }

  function getDitherValue(x, y, primaryCode, mode = state.ditherMode) {
    const bg = state.eraseCode;
    switch (mode) {
      case 'checker':
        return ((x + y) & 1) === 0 ? primaryCode : bg;
      case 'rib2':
        return (x & 1) === 0 ? primaryCode : bg;
      case 'twill':
        return ((x + y) % 3) === 0 ? primaryCode : bg;
      case 'dot25':
        return (x & 1) === 0 && (y & 1) === 0 ? primaryCode : bg;
      default:
        return primaryCode;
    }
  }

  function applyBrushAt(buf, cx, cy, code, useDither = false) {
    const bsize = state.brushSize;
    const half = Math.floor(bsize / 2);
    for (let dy = -half; dy <= half; dy++) {
      for (let dx = -half; dx <= half; dx++) {
        const px = cx + dx;
        const py = cy + dy;
        const c = useDither ? getDitherValue(px, py, code) : code;
        setPixelDirect(buf, px, py, c);
      }
    }
  }

  function drawLineOnBuf(buf, x0, y0, x1, y1, code, useDither = false) {
    const dx = Math.abs(x1 - x0);
    const dy = Math.abs(y1 - y0);
    const sx = x0 < x1 ? 1 : -1;
    const sy = y0 < y1 ? 1 : -1;
    let err = dx - dy;
    let curX = x0;
    let curY = y0;

    while (true) {
      applyBrushAt(buf, curX, curY, code, useDither);
      if (curX === x1 && curY === y1) break;
      const e2 = 2 * err;
      if (e2 > -dy) {
        err -= dy;
        curX += sx;
      }
      if (e2 < dx) {
        err += dx;
        curY += sy;
      }
    }
  }

  function drawRectOnBuf(buf, x0, y0, x1, y1, code, filled) {
    const minX = Math.min(x0, x1);
    const maxX = Math.max(x0, x1);
    const minY = Math.min(y0, y1);
    const maxY = Math.max(y0, y1);

    if (filled) {
      for (let y = minY; y <= maxY; y++) {
        for (let x = minX; x <= maxX; x++) {
          setPixelDirect(buf, x, y, code);
        }
      }
    } else {
      for (let x = minX; x <= maxX; x++) {
        setPixelDirect(buf, x, minY, code);
        setPixelDirect(buf, x, maxY, code);
      }
      for (let y = minY; y <= maxY; y++) {
        setPixelDirect(buf, minX, y, code);
        setPixelDirect(buf, maxX, y, code);
      }
    }
  }

  function drawCircleOnBuf(buf, x0, y0, x1, y1, code, filled) {
    const rx = Math.abs(x1 - x0);
    const ry = Math.abs(y1 - y0);
    const cx = x0;
    const cy = y0;
    if (rx === 0 && ry === 0) {
      setPixelDirect(buf, cx, cy, code);
      return;
    }

    const minX = cx - rx;
    const maxX = cx + rx;
    const minY = cy - ry;
    const maxY = cy + ry;

    for (let y = minY; y <= maxY; y++) {
      for (let x = minX; x <= maxX; x++) {
        const nx = (x - cx) / (rx || 1);
        const ny = (y - cy) / (ry || 1);
        const dist = nx * nx + ny * ny;
        if (filled) {
          if (dist <= 1.0) setPixelDirect(buf, x, y, code);
        } else {
          if (dist <= 1.05 && dist >= 0.72) setPixelDirect(buf, x, y, code);
        }
      }
    }
  }

  function drawDiamondOnBuf(buf, x0, y0, x1, y1, code) {
    const rx = Math.abs(x1 - x0);
    const ry = Math.abs(y1 - y0);
    const cx = x0;
    const cy = y0;
    for (let dy = -ry; dy <= ry; dy++) {
      const spanX = Math.round((1 - Math.abs(dy) / (ry || 1)) * rx);
      for (let dx = -spanX; dx <= spanX; dx++) {
        setPixelDirect(buf, cx + dx, cy + dy, code);
      }
    }
  }

  function floodFill(startX, startY, fillCode) {
    const W = state.width;
    const H = state.height;
    const wrap = state.wrapAround;
    startX = wrap ? mod(startX, W) : startX;
    startY = wrap ? mod(startY, H) : startY;
    if (startX < 0 || startX >= W || startY < 0 || startY >= H) return;

    const targetCode = state.cells[startY * W + startX];
    if (targetCode === fillCode) return;

    pushUndo();
    const cells = state.cells;
    const queue = [[startX, startY]];
    const visited = new Uint8Array(W * H);
    visited[startY * W + startX] = 1;

    while (queue.length > 0) {
      const [cx, cy] = queue.pop();
      cells[cy * W + cx] = fillCode;

      const neighbors = [
        [cx + 1, cy],
        [cx - 1, cy],
        [cx, cy + 1],
        [cx, cy - 1],
      ];

      for (let i = 0; i < 4; i++) {
        let [nx, ny] = neighbors[i];
        if (wrap) {
          nx = mod(nx, W);
          ny = mod(ny, H);
        } else if (nx < 0 || nx >= W || ny < 0 || ny >= H) {
          continue;
        }

        const idx = ny * W + nx;
        if (!visited[idx] && cells[idx] === targetCode) {
          visited[idx] = 1;
          queue.push([nx, ny]);
        }
      }
    }
    updateAfterEdit();
  }

  function replaceColorAll(targetCode, newCode) {
    if (targetCode === newCode) return;
    pushUndo();
    for (let i = 0; i < state.cells.length; i++) {
      if (state.cells[i] === targetCode) {
        state.cells[i] = newCode;
      }
    }
    updateAfterEdit();
  }

  function shiftTile(shiftX, shiftY) {
    pushUndo();
    const W = state.width;
    const H = state.height;
    const next = new Uint8Array(W * H);
    for (let y = 0; y < H; y++) {
      const srcY = mod(y - shiftY, H);
      for (let x = 0; x < W; x++) {
        const srcX = mod(x - shiftX, W);
        next[y * W + x] = state.cells[srcY * W + srcX];
      }
    }
    state.cells = next;
    updateAfterEdit();
  }

  function flipTile(axis) {
    pushUndo();
    const W = state.width;
    const H = state.height;
    const next = new Uint8Array(W * H);
    for (let y = 0; y < H; y++) {
      const dy = axis === 'v' ? H - 1 - y : y;
      for (let x = 0; x < W; x++) {
        const dx = axis === 'h' ? W - 1 - x : x;
        next[y * W + x] = state.cells[dy * W + dx];
      }
    }
    state.cells = next;
    updateAfterEdit();
  }

  // --------------------------------------------------------------------------
  // PRESET PATTERNS
  // --------------------------------------------------------------------------
  function loadPreset(key) {
    let w = 48;
    let h = 36;
    let mode = 1;
    let knitMasks = [0b001, 0b010, 0b100, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    let tuckMasks = [0b010, 0b100, 0b001, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    let name = 'JACQ3C.MD';

    if (key === 'argyle-seamless') {
      w = 64; h = 64; name = 'ARGYLE.MD';
    } else if (key === 'houndstooth') {
      w = 32; h = 32; name = 'HOUNDS.MD';
    } else if (key === 'letter-l') {
      w = 100; h = 60; mode = 2; name = 'H-13A.MD';
    } else if (key === 'stripes-7c') {
      w = 100; h = 60; mode = 2; name = 'STRIPE.MD';
    } else if (key === 'huge-5000') {
      w = 5000; h = 5000; name = 'HUGE5K.MD';
    }

    pushUndo();
    state.width = w;
    state.height = h;
    state.cells = new Uint8Array(w * h).fill(9);
    state.settings.mode = mode;
    state.settings.patternName = name;
    state.settings.knitMasks = knitMasks;
    state.settings.tuckMasks = tuckMasks;

    // Fill sample pattern data
    if (key === 'jacquard-3c') {
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
          const v = (Math.sin(x * 0.26) + Math.cos(y * 0.35)) * 0.5;
          const c = v > 0.3 ? 1 : v < -0.3 ? 2 : ((x + y) & 2 ? 3 : 9);
          state.cells[y * w + x] = c;
        }
      }
    } else if (key === 'argyle-seamless') {
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
          const mx = x % 32;
          const my = y % 32;
          const dist = Math.abs(mx - 16) + Math.abs(my - 16);
          state.cells[y * w + x] = dist <= 4 ? 3 : dist === 16 ? 1 : 2;
        }
      }
    } else if (key === 'houndstooth') {
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
          const rx = x % 8;
          const ry = y % 8;
          state.cells[y * w + x] = (rx < 4 && ry < 4) || (rx >= 4 && ry >= 4 && ((rx + ry) & 1)) ? 1 : 9;
        }
      }
    } else if (key === 'letter-l') {
      for (let y = 0; y < h; y++) {
        for (let x = 0; x < w; x++) {
          state.cells[y * w + x] = (x >= 15 && x < 25 && y >= 10 && y < 50) || (x >= 15 && x < 45 && y >= 40 && y < 50) ? 1 : 9;
        }
      }
    }

    const lw = document.getElementById('labelWidth');
    const lh = document.getElementById('labelHeight');
    if (lw) lw.textContent = String(w);
    if (lh) lh.textContent = String(h);
    const iw = document.getElementById('inpWidth');
    const ih = document.getElementById('inpHeight');
    if (iw) iw.value = String(w);
    if (ih) ih.value = String(h);

    centerCameraOnMasterTile();
    renderFeederMatrix();
    updateAfterEdit();
    setMessage(`โหลดลายตัวอย่าง: ${name} (${w} × ${h} พิกเซล) สำเร็จ`);
  }

  // --------------------------------------------------------------------------
  // FEEDER MATRIX (Like ui_101.png)
  // --------------------------------------------------------------------------
  function renderFeederMatrix() {
    const tbody = document.getElementById('feederMatrixBody');
    if (!tbody) return;
    tbody.innerHTML = '';
    const fcount = state.settings.feederCount;

    for (let f = 0; f < fcount; f++) {
      const tr = document.createElement('tr');
      const tdLabel = document.createElement('td');
      tdLabel.style.fontWeight = 'bold';
      tdLabel.style.background = '#d4d0c8';
      tdLabel.textContent = `F${f + 1}`;
      tr.appendChild(tdLabel);

      for (let c = 1; c <= 7; c++) {
        const td = document.createElement('td');
        const bit = 1 << (c - 1);
        const isKnit = (state.settings.knitMasks[f] & bit) !== 0;
        const isTuck = (state.settings.tuckMasks[f] & bit) !== 0;

        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'feeder-cell-btn ' + (isKnit ? 'cell-knit' : isTuck ? 'cell-tuck' : 'cell-miss');
        btn.textContent = isKnit ? 'K' : isTuck ? 'T' : '·';
        btn.title = `Feeder ${f + 1}, Color ${c}: คลิกเพื่อสลับ K -> T -> MISS`;

        btn.addEventListener('click', () => {
          if (isKnit) {
            state.settings.knitMasks[f] &= ~bit;
            state.settings.tuckMasks[f] |= bit;
          } else if (isTuck) {
            state.settings.tuckMasks[f] &= ~bit;
          } else {
            state.settings.knitMasks[f] |= bit;
          }
          renderFeederMatrix();
          updateAfterEdit();
        });

        td.appendChild(btn);
        tr.appendChild(td);
      }
      tbody.appendChild(tr);
    }
  }

  // --------------------------------------------------------------------------
  // TOPBAR QUICK KNIT & TUCK COLOR STRIP
  // --------------------------------------------------------------------------
  function renderTopColorStrips() {
    const knitContainer = document.getElementById('topKnitSwatches');
    const tuckContainer = document.getElementById('topTuckSwatches');
    if (!knitContainer || !tuckContainer) return;

    knitContainer.innerHTML = '';
    tuckContainer.innerHTML = '';

    // Knit: 0..8
    [0, 1, 2, 3, 4, 5, 6, 7, 8].forEach((code) => {
      const chip = document.createElement('div');
      chip.className = 'color-swatch-chip' + (code === state.activeCode ? ' active' : '');
      chip.dataset.code = String(code);
      chip.style.backgroundColor = COLOR_HEX[code] || '#333';
      chip.textContent = String(code);
      chip.title = `Knit Code ${code}: ${MdCodec.CODE_META.find((m) => m.code === code)?.name || ''}`;

      chip.addEventListener('click', () => {
        state.activeCode = code;
        updateActiveColorSwatches();
        updateStatusBars();
        setMessage(`เลือกรหัสสีถัก: Knit ${code}`);
      });
      knitContainer.appendChild(chip);
    });

    // Tuck: Letters G, H, I, J, K, L, M, N, O
    const tuckLetters = ['G', 'H', 'I', 'J', 'K', 'L', 'M', 'N', 'O'];
    tuckLetters.forEach((letter, idx) => {
      const code = 10 + idx; // mapping
      const chip = document.createElement('div');
      chip.className = 'color-swatch-chip' + (code === state.activeCode ? ' active' : '');
      chip.dataset.code = String(code);
      chip.style.backgroundColor = COLOR_HEX[code] || '#64748b';
      chip.textContent = letter;
      chip.title = `Tuck ${letter} (Code ${code})`;

      chip.addEventListener('click', () => {
        state.activeCode = code;
        updateActiveColorSwatches();
        updateStatusBars();
        setMessage(`เลือกรหัสสีคล้อง: Tuck ${letter}`);
      });
      tuckContainer.appendChild(chip);
    });
  }

  // --------------------------------------------------------------------------
  // FILE IMPORT & EXPORT
  // --------------------------------------------------------------------------
  function triggerDownload(bytes, filename) {
    const blob = new Blob([bytes], { type: 'application/octet-stream' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = filename;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
    setMessage(`บันทึกไฟล์ ${filename} (${bytes.length.toLocaleString()} bytes) สำเร็จ`);
  }

  function buildExportData(fmt) {
    fmt = fmt || document.getElementById('selExportFormat')?.value || 'MD';
    const baseName = state.settings.patternName.replace(/\.[^/.]+$/, '') || 'PATTERN';

    if (fmt === 'MD') {
      const compiled = MdCodec.compilePattern(state.width, state.height, state.cells, state.settings);
      return { bytes: compiled.fileBytes, filename: `${baseName}.MD` };
    }
    if (fmt === 'BMP24') {
      const bytes = MdCodec.encodeBmp24(state.width, state.height, state.cells, COLOR_HEX);
      return { bytes, filename: `${baseName}.BMP` };
    }
    if (fmt === 'BMP8') {
      const bytes = MdCodec.encodeBmp(state.width, state.height, state.cells, COLOR_HEX);
      return { bytes, filename: `${baseName}_8bit.BMP` };
    }
    if (fmt === 'PNG') {
      const c = document.createElement('canvas');
      c.width = state.width;
      c.height = state.height;
      const ctx = c.getContext('2d');
      const img = ctx.createImageData(state.width, state.height);
      const b32 = new Uint32Array(img.data.buffer);
      for (let i = 0; i < state.cells.length; i++) {
        b32[i] = COLOR_ABGR[state.cells[i]] || 0xff000000;
      }
      ctx.putImageData(img, 0, 0);
      return { dataUrl: c.toDataURL('image/png'), filename: `${baseName}.PNG` };
    }
    if (fmt === 'PNG3X3') {
      const rep = 3;
      const c = document.createElement('canvas');
      c.width = state.width * rep;
      c.height = state.height * rep;
      const ctx = c.getContext('2d');
      const img = ctx.createImageData(c.width, c.height);
      const b32 = new Uint32Array(img.data.buffer);
      for (let py = 0; py < c.height; py++) {
        const sy = py % state.height;
        for (let px = 0; px < c.width; px++) {
          const sx = px % state.width;
          b32[py * c.width + px] = COLOR_ABGR[state.cells[sy * state.width + sx]] || 0xff000000;
        }
      }
      ctx.putImageData(img, 0, 0);
      return { dataUrl: c.toDataURL('image/png'), filename: `${baseName}_3x3.PNG` };
    }
    if (fmt === 'PCX') {
      const bytes = MdCodec.encodePcx(state.width, state.height, state.cells, COLOR_HEX);
      return { bytes, filename: `${baseName}.PCX` };
    }
    if (fmt === 'WAC') {
      const compiled = MdCodec.compilePattern(state.width, state.height, state.cells, state.settings);
      return { bytes: compiled.fileBytes, filename: `${baseName}.WAC` };
    }

    const compiled = MdCodec.compilePattern(state.width, state.height, state.cells, state.settings);
    return { bytes: compiled.fileBytes, filename: `${baseName}.MD` };
  }

  async function importAnyFileObject(file) {
    const ext = file.name.split('.').pop().toLowerCase();
    const ab = await file.arrayBuffer();
    const buf = new Uint8Array(ab);

    if (ext === 'md' || ext === 'wac') {
      const decoded = MdCodec.decodeFile(buf);
      const logical = MdCodec.loadLogicalDesign(decoded);
      pushUndo();
      state.width = logical.width;
      state.height = logical.height;
      state.cells = new Uint8Array(logical.cells);
      if (decoded.settings) {
        state.settings.mode = decoded.settings.mode;
        state.settings.gauge = decoded.settings.gauge;
        state.settings.needles = decoded.settings.needles;
        state.settings.feederCount = decoded.settings.feederCount;
        state.settings.knitTran = decoded.settings.knitTran;
        state.settings.patternName = file.name.toUpperCase();
      }
      syncInputsFromState();
      centerCameraOnMasterTile();
      renderFeederMatrix();
      updateAfterEdit();
      setMessage(`เปิดไฟล์เครื่องทอ .${ext.toUpperCase()}: ${file.name} (${logical.width} × ${logical.height} px) สำเร็จ`);
      return;
    }

    if (ext === 'bmp') {
      const bmp = MdCodec.decodeBmp(buf);
      pushUndo();
      state.width = bmp.width;
      state.height = bmp.height;
      state.cells = new Uint8Array(bmp.cells);
      state.settings.patternName = file.name.toUpperCase().replace('.BMP', '.MD');
      syncInputsFromState();
      centerCameraOnMasterTile();
      updateAfterEdit();
      setMessage(`เปิดไฟล์ภาพ .BMP: ${file.name} (${bmp.width} × ${bmp.height} px) สำเร็จ`);
      return;
    }

    if (ext === 'pcx') {
      const pcx = MdCodec.decodePcx(buf);
      pushUndo();
      state.width = pcx.width;
      state.height = pcx.height;
      state.cells = new Uint8Array(pcx.cells);
      state.settings.patternName = file.name.toUpperCase().replace('.PCX', '.MD');
      syncInputsFromState();
      centerCameraOnMasterTile();
      updateAfterEdit();
      setMessage(`เปิดไฟล์ภาพ .PCX: ${file.name} (${pcx.width} × ${pcx.height} px) สำเร็จ`);
      return;
    }

    // PNG / JPG image
    const blob = new Blob([buf]);
    const bmpObj = await createImageBitmap(blob);
    const canvas = document.createElement('canvas');
    canvas.width = bmpObj.width;
    canvas.height = bmpObj.height;
    const ctx = canvas.getContext('2d');
    ctx.drawImage(bmpObj, 0, 0);
    const imgData = ctx.getImageData(0, 0, bmpObj.width, bmpObj.height);
    const rgba = imgData.data;
    const palette = MdCodec.getNtcPaletteRgb();

    pushUndo();
    state.width = bmpObj.width;
    state.height = bmpObj.height;
    state.cells = new Uint8Array(state.width * state.height);
    for (let i = 0; i < state.cells.length; i++) {
      const r = rgba[i * 4];
      const g = rgba[i * 4 + 1];
      const b = rgba[i * 4 + 2];
      state.cells[i] = MdCodec.nearestNtcCode(r, g, b, palette);
    }
    state.settings.patternName = file.name.toUpperCase().replace(/\.[^/.]+$/, '.MD');
    syncInputsFromState();
    centerCameraOnMasterTile();
    updateAfterEdit();
    setMessage(`เปิดไฟล์รูปภาพ: ${file.name} (${bmpObj.width} × ${bmpObj.height} px) สำเร็จ`);
  }

  function syncInputsFromState() {
    const lw = document.getElementById('labelWidth');
    const lh = document.getElementById('labelHeight');
    if (lw) lw.textContent = String(state.width);
    if (lh) lh.textContent = String(state.height);
    const iw = document.getElementById('inpWidth');
    const ih = document.getElementById('inpHeight');
    if (iw) iw.value = String(state.width);
    if (ih) ih.value = String(state.height);
    const ipName = document.getElementById('inpPatternName');
    if (ipName) ipName.value = state.settings.patternName;
    const ipMode = document.getElementById('inpMode');
    if (ipMode) ipMode.value = String(state.settings.mode);
    const ipGauge = document.getElementById('inpGauge');
    if (ipGauge) ipGauge.value = String(state.settings.gauge);
    const ipNeedles = document.getElementById('inpNeedles');
    if (ipNeedles) ipNeedles.value = String(state.settings.needles);
    const ipFeeders = document.getElementById('inpFeeders');
    if (ipFeeders) ipFeeders.value = String(state.settings.feederCount);
    const ipKnitTran = document.getElementById('inpKnitTran');
    if (ipKnitTran) ipKnitTran.value = String(state.settings.knitTran);
  }

  // --------------------------------------------------------------------------
  // EVENT LISTENERS & USER INTERACTIONS
  // --------------------------------------------------------------------------
  function initEvents() {
    const canvas = document.getElementById('designCanvas');

    // Tool switching
    document.querySelectorAll('[data-tool]').forEach((btn) => {
      btn.addEventListener('click', (e) => {
        document.querySelectorAll('[data-tool]').forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
        state.tool = btn.dataset.tool;
        updateStatusBars();
        setMessage(`เปลี่ยนเครื่องมือ: ${getToolName(state.tool)}`);
      });
    });

    // Brush sizes
    document.querySelectorAll('[data-size]').forEach((btn) => {
      btn.addEventListener('click', () => {
        document.querySelectorAll('[data-size]').forEach((b) => b.classList.remove('active'));
        btn.classList.add('active');
        state.brushSize = parseInt(btn.dataset.size, 10) || 1;
        updateStatusBars();
        setMessage(`ขนาดแปรง: ${state.brushSize} พิกเซล`);
      });
    });

    // Active color swatches click
    const fgSwatch = document.getElementById('swatchFg');
    if (fgSwatch) {
      fgSwatch.addEventListener('click', () => {
        const next = (state.activeCode % 7) + 1;
        state.activeCode = next;
        updateActiveColorSwatches();
        updateStatusBars();
      });
    }

    // Modal Triggers
    const modalMachine = document.getElementById('modalMachineSettings');
    const modalFeeder = document.getElementById('modalFeederMatrix');
    const modalUsb = document.getElementById('modalUsbExplorer');
    const modalPresets = document.getElementById('modalPresets');

    document.getElementById('btnOpenMachineModal')?.addEventListener('click', () => {
      syncInputsFromState();
      modalMachine?.classList.remove('hidden');
    });
    document.getElementById('btnCloseMachineModal')?.addEventListener('click', () => modalMachine?.classList.add('hidden'));
    document.getElementById('btnDoneMachineModal')?.addEventListener('click', () => modalMachine?.classList.add('hidden'));

    document.getElementById('btnOpenFeederModal')?.addEventListener('click', () => {
      renderFeederMatrix();
      modalFeeder?.classList.remove('hidden');
    });
    document.getElementById('btnCloseFeederModal')?.addEventListener('click', () => modalFeeder?.classList.add('hidden'));
    document.getElementById('btnDoneFeederModal')?.addEventListener('click', () => modalFeeder?.classList.add('hidden'));

    document.getElementById('btnOpenUsbModal')?.addEventListener('click', () => {
      modalUsb?.classList.remove('hidden');
    });
    document.getElementById('btnCloseUsbModal')?.addEventListener('click', () => modalUsb?.classList.add('hidden'));
    document.getElementById('btnCloseUsbModalDone')?.addEventListener('click', () => modalUsb?.classList.add('hidden'));

    document.getElementById('btnOpenPresets')?.addEventListener('click', () => {
      modalPresets?.classList.remove('hidden');
    });
    document.getElementById('btnClosePresetsModal')?.addEventListener('click', () => modalPresets?.classList.add('hidden'));
    document.getElementById('btnCancelPresetsModal')?.addEventListener('click', () => modalPresets?.classList.add('hidden'));
    document.getElementById('btnLoadSelectedPreset')?.addEventListener('click', () => {
      const sel = document.getElementById('selPreset');
      if (sel) loadPreset(sel.value);
      modalPresets?.classList.add('hidden');
    });

    // Quick Save MD
    document.getElementById('btnQuickSaveMd')?.addEventListener('click', () => {
      const exp = buildExportData('MD');
      triggerDownload(exp.bytes, exp.filename);
    });

    // Export Button in Machine Settings Modal
    document.getElementById('btnExportMd')?.addEventListener('click', () => {
      const exp = buildExportData();
      if (exp.dataUrl) {
        const a = document.createElement('a');
        a.href = exp.dataUrl;
        a.download = exp.filename;
        a.click();
        setMessage(`บันทึกไฟล์ภาพ ${exp.filename} สำเร็จ`);
      } else {
        triggerDownload(exp.bytes, exp.filename);
      }
    });

    // Edit actions
    document.getElementById('btnUndo')?.addEventListener('click', () => {
      if (!state.undoStack.length) return;
      state.redoStack.push({ width: state.width, height: state.height, cells: new Uint8Array(state.cells) });
      const prev = state.undoStack.pop();
      state.width = prev.width;
      state.height = prev.height;
      state.cells = prev.cells;
      syncInputsFromState();
      updateAfterEdit();
      setMessage('ย้อนกลับ (Undo) เรียบร้อย');
    });

    document.getElementById('btnRedo')?.addEventListener('click', () => {
      if (!state.redoStack.length) return;
      state.undoStack.push({ width: state.width, height: state.height, cells: new Uint8Array(state.cells) });
      const next = state.redoStack.pop();
      state.width = next.width;
      state.height = next.height;
      state.cells = next.cells;
      syncInputsFromState();
      updateAfterEdit();
      setMessage('ทำซ้ำ (Redo) เรียบร้อย');
    });

    document.getElementById('btnWrapAround')?.addEventListener('click', (e) => {
      state.wrapAround = !state.wrapAround;
      e.currentTarget.classList.toggle('active', state.wrapAround);
      updateStatusBars();
      setMessage(`โหมดวาดทะลุขอบ 4 ทิศ: ${state.wrapAround ? 'เปิดใช้งาน' : 'ปิด'}`);
    });

    document.getElementById('btnShiftHalf')?.addEventListener('click', () => {
      shiftTile(Math.floor(state.width / 2), Math.floor(state.height / 2));
      setMessage('ดึงขอบทั้ง 4 ด้านเข้ากลางภาพ (Shift 50%) แล้ว');
    });

    document.getElementById('btnFlipH')?.addEventListener('click', () => {
      flipTile('h');
      setMessage('กลับด้านซ้าย-ขวา เรียบร้อย');
    });

    document.getElementById('btnFlipV')?.addEventListener('click', () => {
      flipTile('v');
      setMessage('กลับด้านบน-ล่าง เรียบร้อย');
    });

    document.getElementById('btnClear')?.addEventListener('click', () => {
      if (confirm('คุณต้องการล้างกระดานวาดทั้งหมดเป็นรหัส MISS หรือไม่?')) {
        pushUndo();
        state.cells.fill(9);
        updateAfterEdit();
        setMessage('ล้างกระดานวาดเรียบร้อย');
      }
    });

    // View controls
    document.getElementById('btnZoomIn')?.addEventListener('click', () => {
      state.zoom = Math.min(24, state.zoom + 2);
      renderDesignOnly();
      setMessage(`ขยายมุมมอง: ${state.zoom}x`);
    });

    document.getElementById('btnZoomOut')?.addEventListener('click', () => {
      state.zoom = Math.max(1, state.zoom - 2);
      renderDesignOnly();
      setMessage(`ย่อมุมมอง: ${state.zoom}x`);
    });

    document.getElementById('btnCenterView')?.addEventListener('click', () => {
      centerCameraOnMasterTile();
      renderDesignOnly();
      setMessage('จัดกึ่งกลางกระดานวาดเรียบร้อย');
    });

    document.getElementById('btnToggleGrid')?.addEventListener('click', (e) => {
      state.showGrid = !state.showGrid;
      e.currentTarget.classList.toggle('active', state.showGrid);
      renderDesignOnly();
      setMessage(`เส้นตารางพิกเซล: ${state.showGrid ? 'เปิด' : 'ปิด'}`);
    });

    const pipWindow = document.getElementById('pipWindow');
    document.getElementById('btnTogglePip')?.addEventListener('click', (e) => {
      state.pipVisible = !state.pipVisible;
      e.currentTarget.classList.toggle('active', state.pipVisible);
      pipWindow?.classList.toggle('hidden', !state.pipVisible);
      if (state.pipVisible) renderRightPane();
      setMessage(`หน้าต่างพรีวิวต่อลาย 3×3: ${state.pipVisible ? 'แสดง' : 'ซ่อน'}`);
    });
    document.getElementById('btnClosePip')?.addEventListener('click', () => {
      state.pipVisible = false;
      document.getElementById('btnTogglePip')?.classList.remove('active');
      pipWindow?.classList.add('hidden');
    });

    document.getElementById('selRepeatCount')?.addEventListener('change', (e) => {
      state.repeatCount = parseInt(e.target.value, 10) || 3;
      renderRightPane();
    });

    document.getElementById('selRightMode')?.addEventListener('change', (e) => {
      state.rightViewMode = e.target.value;
      renderRightPane();
    });

    // Canvas Mouse & Interaction
    function clientToWorld(clientX, clientY) {
      const rect = canvas.getBoundingClientRect();
      const px = clientX - rect.left;
      const py = clientY - rect.top;
      const scale = state.zoom;
      const wx = state.camX + Math.floor(px / scale);
      const wy = state.camY + Math.floor(py / scale);
      return { wx, wy, px, py };
    }

    canvas.addEventListener('contextmenu', (e) => e.preventDefault());

    canvas.addEventListener('mousemove', (e) => {
      const { wx, wy } = clientToWorld(e.clientX, e.clientY);
      const wrappedX = mod(wx, state.width);
      const wrappedY = mod(wy, state.height);
      const cxEl = document.getElementById('coordX');
      const cyEl = document.getElementById('coordY');
      if (cxEl) cxEl.textContent = String(wrappedX);
      if (cyEl) cyEl.textContent = String(wrappedY);

      if (state.isPanning) {
        const dx = e.clientX - state.panStartClient.x;
        const dy = e.clientY - state.panStartClient.y;
        state.camX = state.panStartCam.x - Math.floor(dx / state.zoom);
        state.camY = state.panStartCam.y - Math.floor(dy / state.zoom);
        renderDesignOnly();
        return;
      }

      if (!state.isDrawing) return;

      const code = e.buttons === 2 ? state.eraseCode : state.activeCode;

      if (state.tool === 'pencil' || state.tool === 'eraser') {
        applyBrushAt(state.cells, wx, wy, code, false);
        renderDesignOnly();
      } else if (state.tool === 'dither') {
        applyBrushAt(state.cells, wx, wy, code, true);
        renderDesignOnly();
      } else if (['line', 'rect', 'rect-fill', 'circle', 'circle-fill', 'diamond'].includes(state.tool)) {
        state.previewCells = new Uint8Array(state.cells);
        const p0 = state.dragStart;
        if (state.tool === 'line') drawLineOnBuf(state.previewCells, p0.x, p0.y, wx, wy, code);
        else if (state.tool === 'rect') drawRectOnBuf(state.previewCells, p0.x, p0.y, wx, wy, code, false);
        else if (state.tool === 'rect-fill') drawRectOnBuf(state.previewCells, p0.x, p0.y, wx, wy, code, true);
        else if (state.tool === 'circle') drawCircleOnBuf(state.previewCells, p0.x, p0.y, wx, wy, code, false);
        else if (state.tool === 'circle-fill') drawCircleOnBuf(state.previewCells, p0.x, p0.y, wx, wy, code, true);
        else if (state.tool === 'diamond') drawDiamondOnBuf(state.previewCells, p0.x, p0.y, wx, wy, code);
        renderDesignOnly();
      } else if (state.tool === 'select') {
        const x0 = Math.min(state.dragStart.x, wx);
        const y0 = Math.min(state.dragStart.y, wy);
        const w0 = Math.abs(wx - state.dragStart.x) + 1;
        const h0 = Math.abs(wy - state.dragStart.y) + 1;
        state.selection = { x: x0, y: y0, w: w0, h: h0 };
        renderDesignOnly();
      }
    });

    canvas.addEventListener('mousedown', (e) => {
      const { wx, wy } = clientToWorld(e.clientX, e.clientY);

      if (e.button === 1 || state.spacePressed || state.tool === 'pan') {
        state.isPanning = true;
        state.panStartClient = { x: e.clientX, y: e.clientY };
        state.panStartCam = { x: state.camX, y: state.camY };
        return;
      }

      // Eyedropper on right-click or picker tool
      if (e.button === 2 || state.tool === 'picker') {
        const wrapX = mod(wx, state.width);
        const wrapY = mod(wy, state.height);
        const picked = state.cells[wrapY * state.width + wrapX];
        if (e.button === 2 && state.tool !== 'picker') {
          state.eraseCode = picked;
        } else {
          state.activeCode = picked;
        }
        updateActiveColorSwatches();
        updateStatusBars();
        setMessage(`ดูดสีพิกเซล (X:${wrapX}, Y:${wrapY}): Code ${picked}`);
        if (state.tool === 'picker') return;
      }

      if (state.tool === 'fill') {
        floodFill(wx, wy, state.activeCode);
        return;
      }

      if (state.tool === 'replace') {
        const wrapX = mod(wx, state.width);
        const wrapY = mod(wy, state.height);
        const target = state.cells[wrapY * state.width + wrapX];
        replaceColorAll(target, state.activeCode);
        setMessage(`แทนที่สีเดิม (Code ${target}) ด้วยสีใหม่ (Code ${state.activeCode}) ทั้งผืนแล้ว`);
        return;
      }

      pushUndo();
      state.isDrawing = true;
      state.dragStart = { x: wx, y: wy };

      const code = e.button === 2 ? state.eraseCode : state.activeCode;
      if (state.tool === 'pencil' || state.tool === 'eraser') {
        applyBrushAt(state.cells, wx, wy, code, false);
        renderDesignOnly();
      } else if (state.tool === 'dither') {
        applyBrushAt(state.cells, wx, wy, code, true);
        renderDesignOnly();
      }
    });

    window.addEventListener('mouseup', () => {
      if (state.isPanning) {
        state.isPanning = false;
        return;
      }
      if (!state.isDrawing) return;
      state.isDrawing = false;
      if (state.previewCells) {
        state.cells = state.previewCells;
        state.previewCells = null;
      }
      updateAfterEdit();
    });

    // Zoom via wheel
    canvas.addEventListener('wheel', (e) => {
      e.preventDefault();
      const delta = e.deltaY < 0 ? 1 : -1;
      const prevZoom = state.zoom;
      state.zoom = Math.max(1, Math.min(24, state.zoom + delta));
      if (state.zoom !== prevZoom) {
        renderDesignOnly();
      }
    }, { passive: false });

    // File Input change
    document.getElementById('fileInputAny')?.addEventListener('change', async (e) => {
      const file = e.target.files[0];
      if (!file) return;
      try {
        await importAnyFileObject(file);
      } catch (err) {
        alert(`ไม่สามารถเปิดไฟล์ ${file.name} ได้: ${err.message}`);
      }
    });

    // Machine Settings input changes
    ['inpPatternName', 'inpMode', 'inpGauge', 'inpNeedles', 'inpFeeders', 'inpKnitTran'].forEach((id) => {
      document.getElementById(id)?.addEventListener('change', () => {
        state.settings.patternName = document.getElementById('inpPatternName')?.value || 'CUSTOM.MD';
        state.settings.mode = parseInt(document.getElementById('inpMode')?.value, 10) || 1;
        state.settings.gauge = parseInt(document.getElementById('inpGauge')?.value, 10) || 0;
        state.settings.needles = parseInt(document.getElementById('inpNeedles')?.value, 10) || 0;
        state.settings.feederCount = Math.max(1, Math.min(12, parseInt(document.getElementById('inpFeeders')?.value, 10) || 3));
        state.settings.knitTran = parseInt(document.getElementById('inpKnitTran')?.value, 10) || 1;
        renderFeederMatrix();
        updateAfterEdit();
      });
    });

    document.getElementById('btnApplySize')?.addEventListener('click', () => {
      const nw = parseInt(document.getElementById('inpWidth')?.value, 10) || state.width;
      const nh = parseInt(document.getElementById('inpHeight')?.value, 10) || state.height;
      resizeDesignGrid(nw, nh);
      document.getElementById('modalMachineSettings')?.classList.add('hidden');
    });

    // Draggable Floating PIP window
    const pipHeader = pipWindow?.querySelector('.pip-header');
    if (pipHeader && pipWindow) {
      let isDraggingPip = false;
      let startX, startY, origLeft, origTop;
      pipHeader.addEventListener('mousedown', (e) => {
        if (e.target.tagName === 'BUTTON') return;
        isDraggingPip = true;
        startX = e.clientX;
        startY = e.clientY;
        const rect = pipWindow.getBoundingClientRect();
        origLeft = rect.left;
        origTop = rect.top;
        pipWindow.style.right = 'auto';
        pipWindow.style.bottom = 'auto';
        pipWindow.style.left = `${origLeft}px`;
        pipWindow.style.top = `${origTop}px`;
      });
      window.addEventListener('mousemove', (e) => {
        if (!isDraggingPip) return;
        const dx = e.clientX - startX;
        const dy = e.clientY - startY;
        pipWindow.style.left = `${Math.max(10, origLeft + dx)}px`;
        pipWindow.style.top = `${Math.max(40, origTop + dy)}px`;
      });
      window.addEventListener('mouseup', () => {
        isDraggingPip = false;
      });
    }

    // Window Resize
    window.addEventListener('resize', () => {
      renderDesignOnly();
      renderRightPane();
    });

    // Keyboard Shortcuts
    window.addEventListener('keydown', (e) => {
      if (['INPUT', 'SELECT', 'TEXTAREA'].includes(e.target.tagName)) return;
      if (e.key === ' ' && !state.spacePressed) {
        state.spacePressed = true;
        canvas.style.cursor = 'grab';
      }
      if (e.ctrlKey && e.key.toLowerCase() === 'z') {
        e.preventDefault();
        document.getElementById('btnUndo')?.click();
      }
      if (e.ctrlKey && (e.key.toLowerCase() === 'y' || (e.shiftKey && e.key.toLowerCase() === 'z'))) {
        e.preventDefault();
        document.getElementById('btnRedo')?.click();
      }
      if (e.key.toLowerCase() === 'b') document.querySelector('[data-tool="pencil"]')?.click();
      if (e.key.toLowerCase() === 'l') document.querySelector('[data-tool="line"]')?.click();
      if (e.key.toLowerCase() === 'r') document.querySelector('[data-tool="rect"]')?.click();
      if (e.key.toLowerCase() === 'o') document.querySelector('[data-tool="circle"]')?.click();
      if (e.key.toLowerCase() === 'k') document.querySelector('[data-tool="diamond"]')?.click();
      if (e.key.toLowerCase() === 'g') document.querySelector('[data-tool="fill"]')?.click();
      if (e.key.toLowerCase() === 'd') document.querySelector('[data-tool="dither"]')?.click();
      if (e.key.toLowerCase() === 'e') document.querySelector('[data-tool="eraser"]')?.click();
      if (e.key.toLowerCase() === 'i') document.querySelector('[data-tool="picker"]')?.click();
      if (e.key.toLowerCase() === 'a') document.querySelector('[data-tool="replace"]')?.click();
      if (e.key.toLowerCase() === 'm') document.querySelector('[data-tool="select"]')?.click();
    });

    window.addEventListener('keyup', (e) => {
      if (e.key === ' ') {
        state.spacePressed = false;
        canvas.style.cursor = 'crosshair';
      }
    });

    // USB Native Bridge
    let usbDirHandle = null;
    let usbFallbackEntries = [];
    let hybridServerDir = null;

    async function loadHybridServerDir(dirPath) {
      try {
        const res = await fetch(`/api/dirload?dir=${encodeURIComponent(dirPath)}`);
        if (!res.ok) return false;
        const data = await res.json();
        hybridServerDir = data.dir;
        const container = document.getElementById('usbFileList');
        if (!container) return false;
        container.innerHTML = '';
        const badge = document.getElementById('usbFolderBadge');
        if (badge) badge.textContent = `📁 ${data.dir} (${data.files.length})`;

        data.files.forEach((f) => {
          const row = document.createElement('div');
          row.className = 'usb-file-row';
          row.innerHTML = `<span>📄 ${f.name}</span><strong>${f.ext}</strong>`;
          row.addEventListener('click', async () => {
            const r = await fetch(`/api/readfile?path=${encodeURIComponent(f.path)}`);
            if (!r.ok) return;
            const blob = await r.blob();
            blob.name = f.name;
            await importAnyFileObject(blob);
            document.getElementById('modalUsbExplorer')?.classList.add('hidden');
          });
          container.appendChild(row);
        });
        return true;
      } catch (_e) {
        return false;
      }
    }

    document.getElementById('btnMountUsb')?.addEventListener('click', async () => {
      if (typeof window.showDirectoryPicker === 'function') {
        try {
          usbDirHandle = await window.showDirectoryPicker({ mode: 'readwrite' });
          const container = document.getElementById('usbFileList');
          if (container) container.innerHTML = '';
          const validExt = /\.(bmp|png|jpg|jpeg|pcx|md|wac)$/i;
          for await (const entry of usbDirHandle.values()) {
            if (entry.kind === 'file' && validExt.test(entry.name)) {
              const row = document.createElement('div');
              row.className = 'usb-file-row';
              row.innerHTML = `<span>📄 ${entry.name}</span>`;
              row.addEventListener('click', async () => {
                const f = await entry.getFile();
                await importAnyFileObject(f);
                document.getElementById('modalUsbExplorer')?.classList.add('hidden');
              });
              container.appendChild(row);
            }
          }
          const badge = document.getElementById('usbFolderBadge');
          if (badge) badge.textContent = `📁 ${usbDirHandle.name}`;
          return;
        } catch (_err) {}
      }
      document.getElementById('dirInputFallback')?.click();
    });

    document.getElementById('btnSaveUsbDirect')?.addEventListener('click', async () => {
      const { bytes, filename } = buildExportData('MD');
      if (usbDirHandle) {
        try {
          const fh = await usbDirHandle.getFileHandle(filename, { create: true });
          const w = await fh.createWritable();
          await w.write(bytes);
          await w.close();
          setMessage(`⚡ DIRSAVE บันทึกไฟล์ ${filename} ลง USB เรียบร้อย!`);
          document.getElementById('modalUsbExplorer')?.classList.add('hidden');
          return;
        } catch (err) {
          alert(`ไม่สามารถบันทึกลง USB ได้: ${err.message}`);
        }
      }
      if (hybridServerDir) {
        try {
          const res = await fetch(
            `/api/dirsave?dir=${encodeURIComponent(hybridServerDir)}&name=${encodeURIComponent(filename)}`,
            { method: 'POST', body: bytes }
          );
          if (res.ok) {
            setMessage(`⚡ DIRSAVE บันทึก ${filename} ลงไดรฟ์สำเร็จ!`);
            document.getElementById('modalUsbExplorer')?.classList.add('hidden');
            return;
          }
        } catch (_e) {}
      }
      triggerDownload(bytes, filename);
    });

    fetch('/api/status')
      .then((r) => (r.ok ? r.json() : null))
      .then((info) => {
        if (info && info.defaultDirs && info.defaultDirs.length) {
          loadHybridServerDir(info.defaultDirs[0]);
        }
      })
      .catch(() => {});
  }

  window.addEventListener('DOMContentLoaded', () => {
    renderTopColorStrips();
    updateActiveColorSwatches();
    initEvents();
    loadPreset('jacquard-3c');
  });
})();
