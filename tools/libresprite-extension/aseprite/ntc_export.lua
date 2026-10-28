--[[
  Aseprite Script: Export PaiLung NTC Pattern (.MD / .WAC)
  Direct binary compiler and exporter for Aseprite.
--]]

local function writeU16LE(val)
  return string.char(val % 256, math.floor(val / 256) % 256)
end

local function writeU16BE(val)
  return string.char(math.floor(val / 256) % 256, val % 256)
end

local function writeU32LE(val)
  local b1 = val % 256
  local b2 = math.floor(val / 256) % 256
  local b3 = math.floor(val / 65536) % 256
  local b4 = math.floor(val / 16777216) % 256
  return string.char(b1, b2, b3, b4)
end

local function padAscii(str, len, padChar)
  padChar = padChar or " "
  if #str >= len then
    return string.sub(str, 1, len)
  end
  return str .. string.rep(padChar, len - #str)
end

local function calcStorageWidth(activeWidth)
  return math.floor((activeWidth + 255) / 256) * 256
end

local function encodePayload(cells, rowWidth)
  local chunks = {}
  local totalCells = #cells

  for start = 1, totalCells, rowWidth do
    local pos = 0
    while pos < rowWidth do
      local val = cells[start + pos]
      local endPos = pos + 1
      while endPos < rowWidth and cells[start + endPos] == val and (endPos - pos) < 65535 do
        endPos = endPos + 1
      end
      local runLen = endPos - pos
      if runLen >= 256 then
        table.insert(chunks, string.char(0x1E, math.floor(runLen / 256), runLen % 256, val))
        pos = pos + runLen
      elseif runLen >= 4 then
        table.insert(chunks, string.char(0x1B, runLen, val))
        pos = pos + runLen
      else
        local matched = false
        for _, bsize in ipairs({4, 3, 2}) do
          local scan = pos + bsize
          while scan + bsize <= rowWidth do
            local same = true
            for k = 0, bsize - 1 do
              if cells[start + scan + k] ~= cells[start + pos + k] then
                same = false
                break
              end
            end
            if not same then break end
            scan = scan + bsize
          end
          local totalBytes = scan - pos
          if totalBytes > 4 then
            local rep = math.floor(totalBytes / bsize)
            local marker = 0x1C
            if bsize == 3 then marker = 0x1D
            elseif bsize == 4 then marker = 0x1F end
            while rep > 0 do
              local chunk = rep > 255 and 255 or rep
              local blk = {}
              for k = 0, bsize - 1 do
                table.insert(blk, string.char(cells[start + pos + k]))
              end
              table.insert(chunks, string.char(marker, chunk) .. table.concat(blk))
              rep = rep - chunk
            end
            pos = scan
            matched = true
            break
          end
        end
        if not matched then
          if val >= 0x1B and val <= 0x1F then
            table.insert(chunks, string.char(0x1B, 1, val))
          else
            table.insert(chunks, string.char(val))
          end
          pos = pos + 1
        end
      end
    end
  end
  return table.concat(chunks)
end

local function buildTable0x200(mode, storageHeight, logicalWidth, knitTran, threeFourWay)
  local t = {}
  for i = 1, 180 do t[i] = 0 end

  local function setU16(offset, val)
    t[offset + 1] = val % 256
    t[offset + 2] = math.floor(val / 256) % 256
  end

  if mode == 1 and (knitTran == 2) then
    local fGrp = (threeFourWay == 2) and 4 or 3
    local s10 = fGrp * 3
    setU16(0, s10)
    setU16(2, 0)
    setU16(4, s10 - 1)
    local iVar9 = storageHeight - 1
    local bodyLen = iVar9 - s10 + 1
    local repVal = bodyLen > 0 and (30000 - (30000 % bodyLen)) or 30000
    for idx = 1, 26 do
      setU16(idx * 6, repVal)
      setU16(idx * 6 + 2, s10)
      setU16(idx * 6 + 4, iVar9)
    end
    setU16(27 * 6, 0xFFE6)
    setU16(27 * 6 + 2, logicalWidth)
    setU16(27 * 6 + 4, 0)
    setU16(28 * 6, 0xFFFF)
    setU16(28 * 6 + 2, 0xFFFF)
    setU16(28 * 6 + 4, 0xFFFF)
  else
    local idx = 0
    setU16(idx * 6, storageHeight)
    setU16(idx * 6 + 2, 0)
    setU16(idx * 6 + 4, storageHeight - 1)
    idx = idx + 1
    setU16(idx * 6, 0xFFE6)
    setU16(idx * 6 + 2, logicalWidth)
    setU16(idx * 6 + 4, 0)
    idx = idx + 1
    setU16(idx * 6, 0xFFFF)
    setU16(idx * 6 + 2, 0xFFFF)
    setU16(idx * 6 + 4, 0xFFFF)
  end

  local chars = {}
  for i = 1, 180 do chars[i] = string.char(t[i]) end
  return table.concat(chars)
end

local function runExport(cfg)
  local spr = app.activeSprite
  if not spr then
    app.alert("No active sprite found!")
    return
  end

  local width = spr.width
  local height = spr.height
  local mode = cfg.mode or 1
  local needles = cfg.needles or 1872
  local gauge = cfg.gauge or 24
  local feeders = cfg.feeders or 3
  local patName = cfg.patternName or "JACQ.MD"

  -- Validation
  if needles > 0 and width > needles then
    app.alert(string.format("Design width (%d) exceeds cylinder needles (%d)!", width, needles))
    return
  end

  -- Flatten visible layers
  local img = Image(width, height, spr.colorMode)
  img:drawSprite(spr, 1)

  local designCells = {}
  for y = 0, height - 1 do
    for x = 0, width - 1 do
      local px = img:getPixel(x, y)
      local code = 9
      if spr.colorMode == ColorMode.INDEXED then
        code = px % 16
      else
        local r, g, b = app.pixelColor.rgbaR(px), app.pixelColor.rgbaG(px), app.pixelColor.rgbaB(px)
        -- Nearest or exact
        code = 9
      end
      table.insert(designCells, code)
    end
  end

  -- Compile
  local storageWidth = calcStorageWidth(width)
  local storageHeight = (mode == 1) and (height * feeders) or height

  local defaultKnitMasks = {0x01, 0x02, 0x04, 0x08, 0x10, 0x20, 0x40, 0x80}
  local outCells = {}
  for i = 1, storageWidth * storageHeight do outCells[i] = 9 end

  if mode == 1 then
    local outRow = 0
    for ly = 0, height - 1 do
      local rowStart = ly * width
      for f = 0, feeders - 1 do
        local km = defaultKnitMasks[f + 1] or 0
        local outStart = outRow * storageWidth
        for lx = 0, width - 1 do
          local code = designCells[rowStart + lx + 1]
          local bit = 0
          if code >= 1 and code <= 7 then bit = 2 ^ (code - 1)
          elseif code == 10 then bit = 128 end
          if (km & bit) == 0 then code = 9 end
          local sx = width - 1 - lx
          outCells[outStart + sx + 1] = code
        end
        outRow = outRow + 1
      end
    end
  else
    local outRow = 0
    for ly = 0, height - 1 do
      local rowStart = ly * width
      local outStart = outRow * storageWidth
      for lx = 0, width - 1 do
        local sx = width - 1 - lx
        outCells[outStart + sx + 1] = designCells[rowStart + lx + 1]
      end
      outRow = outRow + 1
    end
  end

  -- Build Header 1024 bytes
  local h = {}
  for i = 1, 1024 do h[i] = 0 end
  local function setBytes(offset, str)
    for i = 1, #str do
      h[offset + i] = string.byte(str, i)
    end
  end

  if mode == 1 then
    local prefix = string.format("m %d\n", feeders - 1)
    setBytes(0, prefix)
  else
    setBytes(0, "@HDR  SC")
  end

  setBytes(0x08, writeU16BE(needles))
  setBytes(0x0A, padAscii(patName, 11) .. "\0")
  setBytes(0x16, "126102\xC0\x08")
  setBytes(0x1E, padAscii(string.format("%dG", gauge), 8))
  setBytes(0x26, padAscii(string.format("  %dC", feeders), 12))
  setBytes(0x32, "\x80\x00")
  setBytes(0x34, writeU16LE(storageWidth))
  setBytes(0x36, writeU16LE(storageHeight - 1))

  -- Feeder masks
  for f = 0, feeders - 1 do
    local off = 0x40 + f * 8
    local km = defaultKnitMasks[f + 1] or 0
    setBytes(off, writeU32LE(km))
    setBytes(off + 4, writeU32LE(0))
  end

  setBytes(0x100, "@SUBPTKF")
  -- Copy 14 bytes from 0x08
  for i = 0, 13 do h[0x108 + i + 1] = h[0x08 + i + 1] end

  -- cTable
  local cTable = {8, 4, 12, 9, 7, 14, 3, 1}
  for i = 1, 32 do
    h[0x140 + i] = cTable[i] or 0xFF
  end

  h[0x1B1 + 1] = mode
  setBytes(0x1B2, writeU16LE(width))
  setBytes(0x1B4, writeU16LE(mode == 2 and storageHeight or height))
  setBytes(0x1B6, "\x00\x00")
  setBytes(0x1B8, writeU16LE(width))
  setBytes(0x1BA, writeU16LE(mode == 2 and storageHeight or height))

  local tbl = buildTable0x200(mode, storageHeight, width, 1, 1)
  setBytes(0x200, tbl)

  local headerChars = {}
  for i = 1, 1024 do headerChars[i] = string.char(h[i]) end
  local headerStr = table.concat(headerChars)

  local payloadStr = encodePayload(outCells, storageWidth)
  local file, err = io.open(cfg.outputPath, "wb")
  if not file then
    app.alert("Cannot write output file: " .. tostring(err))
    return
  end
  file:write(headerStr)
  file:write(payloadStr)
  file:close()

  app.alert(string.format("PaiLung NTC Export Success!\nSaved: %s\nSize: %d bytes\nMode: %d (%dx%d)",
    cfg.outputPath, 1024 + #payloadStr, mode, storageWidth, storageHeight))
end

-- Dialog
local spr = app.activeSprite
if not spr then
  app.alert("Please open a pattern in Aseprite first.")
  return
end

local dlg = Dialog("Export PaiLung NTC (.MD)")
dlg:entry{ id="name", label="Pattern Name:", text="JACQ3C.MD" }
dlg:file{ id="out", label="Save Destination:", save=true, filetypes={"md", "MD"} }
dlg:number{ id="mode", label="Mode (1=Mask, 2=Direct):", decimals=0, text="1" }
dlg:number{ id="gauge", label="Gauge (G):", decimals=0, text="24" }
dlg:number{ id="needles", label="Needles:", decimals=0, text="1872" }
dlg:number{ id="feeders", label="Feeders:", decimals=0, text="3" }

dlg:button{ id="export", text="Validate & Export", onclick=function()
  local data = dlg.data
  dlg:close()
  if data.out and data.out ~= "" then
    runExport{
      patternName = data.name,
      outputPath = data.out,
      mode = data.mode,
      gauge = data.gauge,
      needles = data.needles,
      feeders = data.feeders,
    }
  end
end }
dlg:button{ id="cancel", text="Cancel" }
dlg:show()
