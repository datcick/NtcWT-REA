--[[
  Aseprite Script: Import PaiLung NTC Pattern (.MD / .WAC)
  Direct binary loader into Aseprite Indexed sprite with PaiLung NTC palette.
--]]

local PALETTE_RGB = {
  {15, 23, 42},    -- 0: CTRL 0
  {232, 73, 84},   -- 1: KNIT C1
  {39, 146, 230},  -- 2: KNIT C2
  {245, 187, 54},  -- 3: KNIT C3
  {70, 177, 120},  -- 4: KNIT C4
  {162, 107, 209}, -- 5: KNIT C5
  {42, 183, 194},  -- 6: KNIT C6
  {236, 132, 50},  -- 7: KNIT C7
  {100, 116, 139}, -- 8: TUCK
  {30, 41, 59},    -- 9: MISS / WELT
  {244, 63, 94},   -- 10: KNIT C8
  {51, 65, 85},    -- 11: Reserve 11
  {71, 85, 105},   -- 12: Reserve 12
  {148, 163, 184}, -- 13: Reserve 13
  {203, 213, 225}, -- 14: Reserve 14
  {241, 245, 249}, -- 15: Reserve 15
}

local function readU16LE(str, offset)
  local b1, b2 = string.byte(str, offset + 1, offset + 2)
  return b1 + b2 * 256
end

local function readU16BE(str, offset)
  local b1, b2 = string.byte(str, offset + 1, offset + 2)
  return b1 * 256 + b2
end

local function decodePayload(payloadStr, expectedCells)
  local cells = {}
  local pos = 1
  local len = #payloadStr
  local outPos = 1

  while pos <= len do
    local marker = string.byte(payloadStr, pos)
    pos = pos + 1

    if marker == 0x1E then
      if pos + 2 > len then error("Truncated 1E token") end
      local hi = string.byte(payloadStr, pos)
      local lo = string.byte(payloadStr, pos + 1)
      local count = hi * 256 + lo
      local val = string.byte(payloadStr, pos + 2)
      pos = pos + 3
      for c = 1, count do
        cells[outPos] = val
        outPos = outPos + 1
      end
    elseif marker == 0x1B or marker == 0x1C or marker == 0x1D or marker == 0x1F then
      local bsize = 1
      if marker == 0x1C then bsize = 2
      elseif marker == 0x1D then bsize = 3
      elseif marker == 0x1F then bsize = 4 end

      if pos + bsize > len then error("Truncated repeat token") end
      local count = string.byte(payloadStr, pos)
      pos = pos + 1
      local block = {}
      for k = 1, bsize do
        block[k] = string.byte(payloadStr, pos)
        pos = pos + 1
      end
      for c = 1, count do
        for k = 1, bsize do
          cells[outPos] = block[k]
          outPos = outPos + 1
        end
      end
    else
      cells[outPos] = marker
      outPos = outPos + 1
    end
  end

  if outPos - 1 ~= expectedCells then
    error(string.format("Expected %d cells, decoded %d", expectedCells, outPos - 1))
  end
  return cells
end

local function runImport(filePath, viewMode)
  local file, err = io.open(filePath, "rb")
  if not file then
    app.alert("Cannot open file: " .. tostring(err))
    return
  end
  local content = file:read("*a")
  file:close()

  if #content < 1024 then
    app.alert("File is shorter than 1024-byte header!")
    return
  end

  local header = string.sub(content, 1, 1024)
  local payload = string.sub(content, 1025)

  local needles = readU16BE(header, 0x08)
  local patternName = string.match(string.sub(header, 0x0A + 1, 0x15 + 1), "^[^\0 ]*") or "PATTERN"
  local storageWidth = readU16LE(header, 0x34)
  local storageHeight = readU16LE(header, 0x36) + 1
  local mode = string.byte(header, 0x1B1 + 1) or 1
  local logicalWidth = readU16LE(header, 0x1B2)
  local logicalHeight = readU16LE(header, 0x1B4)

  -- Count active feeders
  local feederCount = 1
  for f = 0, 23 do
    local off = 0x40 + f * 8
    local km1, km2, km3, km4 = string.byte(header, off + 1, off + 4)
    local tm1, tm2, tm3, tm4 = string.byte(header, off + 5, off + 8)
    if (km1 + km2 + km3 + km4 + tm1 + tm2 + tm3 + tm4) > 0 then
      feederCount = f + 1
    end
  end

  local rawCells = decodePayload(payload, storageWidth * storageHeight)

  local outWidth = storageWidth
  local outHeight = storageHeight
  local outCells = rawCells

  if viewMode == "logical" and mode == 1 then
    outWidth = (logicalWidth > 0) and logicalWidth or storageWidth
    outHeight = (logicalHeight > 0) and logicalHeight or math.floor(storageHeight / feederCount)
    outCells = {}
    for i = 1, outWidth * outHeight do outCells[i] = 9 end

    for sy = 0, math.min(storageHeight - 1, outHeight * feederCount - 1) do
      local ly = math.floor(sy / feederCount)
      local rowOffset = sy * storageWidth
      for sx = 0, outWidth - 1 do
        local code = rawCells[rowOffset + sx + 1]
        if code < 8 or code > 14 then
          local lx = outWidth - 1 - sx
          outCells[ly * outWidth + lx + 1] = code
        end
      end
    end
  end

  -- Create Aseprite Sprite
  local spr = Sprite(outWidth, outHeight, ColorMode.INDEXED)
  spr.filename = patternName .. ".ase"

  -- Setup Palette
  local pal = Palette(#PALETTE_RGB)
  for i, rgb in ipairs(PALETTE_RGB) do
    pal:setColor(i - 1, Color{r=rgb[1], g=rgb[2], b=rgb[3], a=255})
  end
  spr:setPalette(pal)

  -- Draw pixels
  local img = spr.cels[1].image
  for y = 0, outHeight - 1 do
    for x = 0, outWidth - 1 do
      local code = outCells[y * outWidth + x + 1] or 9
      img:drawPixel(x, y, code)
    end
  end

  app.alert(string.format("Imported PaiLung NTC Pattern!\nName: %s\nSize: %dx%d\nMode: Mode %d (%s)",
    patternName, outWidth, outHeight, mode, viewMode))
end

-- Dialog
local dlg = Dialog("Import PaiLung NTC (.MD / .WAC)")
dlg:file{ id="path", label="File:", open=true, filetypes={"md", "wac", "MD", "WAC"} }
dlg:combobox{ id="view", label="View Mode:", options={"logical", "machine"}, default="logical" }
dlg:button{ id="ok", text="Import & Open", onclick=function()
  local data = dlg.data
  dlg:close()
  if data.path and data.path ~= "" then
    runImport(data.path, data.view)
  end
end }
dlg:button{ id="cancel", text="Cancel" }
dlg:show()
