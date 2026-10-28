// PaiLung NTC Circular Knitting Machine File Format Codec for LibreSprite
// Implementation of C++17 Core Codec & Machine Safety Validator

#include "ntc_codec.h"
#include <algorithm>
#include <cstring>
#include <cmath>

namespace app {
namespace ntc {

const std::array<RgbColor, 16> DEFAULT_PALETTE_RGB = {{
  { 15,  23,  42}, // Index 0: CTRL 0 (#0F172A)
  {232,  73,  84}, // Index 1: KNIT C1 (#E84954)
  { 39, 146, 230}, // Index 2: KNIT C2 (#2792E6)
  {245, 187,  54}, // Index 3: KNIT C3 (#F5BB36)
  { 70, 177, 120}, // Index 4: KNIT C4 (#46B178)
  {162, 107, 209}, // Index 5: KNIT C5 (#A26BD1)
  { 42, 183, 194}, // Index 6: KNIT C6 (#2AB7C2)
  {236, 132,  50}, // Index 7: KNIT C7 (#EC8432)
  {100, 116, 139}, // Index 8: TUCK (#64748B)
  { 30,  41,  59}, // Index 9: MISS / WELT (#1E293B)
  {244,  63,  94}, // Index 10: KNIT C8 (#F43F5E)
  { 51,  65,  85}, // Index 11: Reserve 11 (#334155)
  { 71,  85, 105}, // Index 12: Reserve 12 (#475569)
  {148, 163, 184}, // Index 13: Reserve 13 (#94A3B8)
  {203, 213, 225}, // Index 14: Reserve 14 (#CBD5E1)
  {241, 245, 249}  // Index 15: Reserve 15 (#F1F5F9)
}};

static const uint8_t s_baseColor[16]   = {0, 8, 4, 12, 9, 7, 14, 3, 5, 2, 1, 6, 10, 11, 13, 15};
static const uint8_t s_baseRecolor[16] = {0, 10, 9, 7, 2, 8, 11, 5, 1, 4, 12, 13, 3, 14, 6, 15};

static std::array<uint8_t, 256> initColorTable() {
  std::array<uint8_t, 256> t;
  for (size_t i = 0; i < 256; ++i)
    t[i] = (i < 16) ? s_baseColor[i] : static_cast<uint8_t>(i);
  return t;
}

static std::array<uint8_t, 256> initRecolorTable() {
  std::array<uint8_t, 256> t;
  for (size_t i = 0; i < 256; ++i)
    t[i] = (i < 16) ? s_baseRecolor[i] : static_cast<uint8_t>(i);
  return t;
}

static std::array<uint8_t, 32> initDefaultCTable() {
  std::array<uint8_t, 32> t;
  t.fill(0xff);
  const uint8_t vals[] = {8, 4, 12, 9, 7, 14, 3, 1};
  for (size_t i = 0; i < 8; ++i)
    t[i] = vals[i];
  return t;
}

const std::array<uint8_t, 256> COLOR_TABLE = initColorTable();
const std::array<uint8_t, 256> RECOLOR_TABLE = initRecolorTable();
const std::array<uint8_t, 32> DEFAULT_CTABLE = initDefaultCTable();

HeaderSettings::HeaderSettings() {
  knitMasks.assign(24, 0);
  tuckMasks.assign(24, 0);
  knitMasks[0] = 0x01;
  knitMasks[1] = 0x02;
  knitMasks[2] = 0x04;
  cTable.assign(DEFAULT_CTABLE.begin(), DEFAULT_CTABLE.end());
}

int calcStorageWidth(int activeWidth) {
  if (activeWidth <= 0) return 256;
  return ((activeWidth + 255) >> 8) << 8;
}

static inline void writeU16LE(uint8_t* buf, size_t offset, uint16_t val) {
  buf[offset] = static_cast<uint8_t>(val & 0xff);
  buf[offset + 1] = static_cast<uint8_t>((val >> 8) & 0xff);
}

static inline void writeU16BE(uint8_t* buf, size_t offset, uint16_t val) {
  buf[offset] = static_cast<uint8_t>((val >> 8) & 0xff);
  buf[offset + 1] = static_cast<uint8_t>(val & 0xff);
}

static inline void writeU32LE(uint8_t* buf, size_t offset, uint32_t val) {
  buf[offset] = static_cast<uint8_t>(val & 0xff);
  buf[offset + 1] = static_cast<uint8_t>((val >> 8) & 0xff);
  buf[offset + 2] = static_cast<uint8_t>((val >> 16) & 0xff);
  buf[offset + 3] = static_cast<uint8_t>((val >> 24) & 0xff);
}

static inline uint16_t readU16LE(const uint8_t* buf, size_t offset) {
  return static_cast<uint16_t>(buf[offset] | (buf[offset + 1] << 8));
}

static inline uint16_t readU16BE(const uint8_t* buf, size_t offset) {
  return static_cast<uint16_t>((buf[offset] << 8) | buf[offset + 1]);
}

static inline uint32_t readU32LE(const uint8_t* buf, size_t offset) {
  return static_cast<uint32_t>(buf[offset] |
                               (buf[offset + 1] << 8) |
                               (buf[offset + 2] << 16) |
                               (buf[offset + 3] << 24));
}

static void writeAscii(uint8_t* buf, size_t offset, const std::string& str, size_t maxLen, uint8_t padChar = 0x20) {
  for (size_t i = 0; i < maxLen; ++i) {
    buf[offset + i] = (i < str.length()) ? static_cast<uint8_t>(str[i]) : padChar;
  }
}

static std::string asciiSlice(const uint8_t* buf, size_t start, size_t end) {
  std::string s;
  for (size_t i = start; i < end; ++i) {
    if (buf[i] == 0) break;
    s += static_cast<char>(buf[i]);
  }
  return s;
}

static void buildPatternTable0x200(const HeaderSettings& s, uint8_t* out) {
  std::memset(out, 0, 180);
  int mode = s.mode;
  int storageHeight = s.storageHeight;
  int logicalWidth = s.logicalWidth;
  int knitTran = s.knitTran;
  int threeFourWay = s.threeFourWay;
  bool slvEnabled = s.slvEnabled;
  int slvValue = s.slvValue;
  int wFfe6 = (s.widthFfe6 != 0) ? s.widthFfe6 : logicalWidth;

  if (mode == 1 && (knitTran & 2) != 0) {
    int fGrp = ((threeFourWay & 2) != 0) ? 4 : 3;
    int s10 = fGrp * 3;
    writeU16LE(out, 0, static_cast<uint16_t>(s10));
    writeU16LE(out, 2, 0);
    writeU16LE(out, 4, static_cast<uint16_t>(s10 - 1));

    int iVar9 = storageHeight - 1;
    int bodyLen = iVar9 - s10 + 1;
    int repVal = (bodyLen > 0) ? (30000 - (30000 % bodyLen)) : 30000;
    for (size_t idx = 1; idx < 27; ++idx) {
      writeU16LE(out, idx * 6, static_cast<uint16_t>(repVal));
      writeU16LE(out, idx * 6 + 2, static_cast<uint16_t>(s10));
      writeU16LE(out, idx * 6 + 4, static_cast<uint16_t>(iVar9));
    }
    writeU16LE(out, 27 * 6, 0xffe6);
    writeU16LE(out, 27 * 6 + 2, static_cast<uint16_t>(wFfe6));
    writeU16LE(out, 27 * 6 + 4, 0);

    writeU16LE(out, 28 * 6, 0xffff);
    writeU16LE(out, 28 * 6 + 2, 0xffff);
    writeU16LE(out, 28 * 6 + 4, 0xffff);
  } else {
    size_t idx = 0;
    writeU16LE(out, idx * 6, static_cast<uint16_t>(storageHeight));
    writeU16LE(out, idx * 6 + 2, 0);
    writeU16LE(out, idx * 6 + 4, static_cast<uint16_t>(storageHeight - 1));
    idx++;

    if (mode == 3 && slvEnabled) {
      writeU16LE(out, idx * 6, 0xffcd);
      writeU16LE(out, idx * 6 + 2, static_cast<uint16_t>(slvValue));
      writeU16LE(out, idx * 6 + 4, 0);
      idx++;
    }

    writeU16LE(out, idx * 6, 0xffe6);
    writeU16LE(out, idx * 6 + 2, static_cast<uint16_t>(wFfe6));
    writeU16LE(out, idx * 6 + 4, 0);
    idx++;

    writeU16LE(out, idx * 6, 0xffff);
    writeU16LE(out, idx * 6 + 2, 0xffff);
    writeU16LE(out, idx * 6 + 4, 0xffff);
  }
}

bool parseHeader(const uint8_t* headerData, size_t size, HeaderSettings& out) {
  if (size < NTC_HEADER_SIZE) return false;

  out.needles = readU16BE(headerData, 0x08);
  out.patternName = asciiSlice(headerData, 0x0a, 0x15);
  // trim trailing spaces
  while (!out.patternName.empty() && out.patternName.back() == ' ')
    out.patternName.pop_back();

  std::string yyMmD = asciiSlice(headerData, 0x17, 0x1c);
  out.dateCode = "20" + yyMmD + "0";

  out.rawDate8.assign(headerData + 0x16, headerData + 0x1e);

  std::string gaugeText = asciiSlice(headerData, 0x1e, 0x26);
  size_t gPos = gaugeText.find('G');
  if (gPos != std::string::npos) gaugeText = gaugeText.substr(0, gPos);
  try { out.gauge = std::stoi(gaugeText); } catch (...) { out.gauge = 28; }

  std::string cFieldText = asciiSlice(headerData, 0x26, 0x32);
  size_t cPos = cFieldText.find('C');
  if (cPos != std::string::npos) cFieldText = cFieldText.substr(0, cPos);
  try { out.headerCField = std::stoi(cFieldText); } catch (...) { out.headerCField = 1; }

  out.storageWidth = readU16LE(headerData, 0x34);
  out.storageHeight = readU16LE(headerData, 0x36) + 1;

  out.knitMasks.assign(24, 0);
  out.tuckMasks.assign(24, 0);
  int lastNonzeroF = -1;
  for (int f = 0; f < 24; ++f) {
    out.knitMasks[f] = readU32LE(headerData, 0x40 + f * 8);
    out.tuckMasks[f] = readU32LE(headerData, 0x44 + f * 8);
    if (out.knitMasks[f] != 0 || out.tuckMasks[f] != 0) lastNonzeroF = f;
  }

  out.cTable.assign(headerData + 0x140, headerData + 0x160);
  out.rawRoll80.assign(headerData + 0x160, headerData + 0x1b0);

  out.mode = headerData[0x1b1];
  if (out.mode == 0) out.mode = 1;

  out.logicalWidth = readU16LE(headerData, 0x1b2);
  out.logicalHeight = readU16LE(headerData, 0x1b4);
  out.logicalHeight2 = readU16LE(headerData, 0x1ba);

  out.feederCount = (out.mode == 1 && lastNonzeroF >= 0) ? (lastNonzeroF + 1) : out.headerCField;

  uint16_t rec0A = readU16LE(headerData, 0x200);
  uint16_t rec1A = readU16LE(headerData, 0x206);
  uint16_t rec1B = readU16LE(headerData, 0x208);

  out.knitTran = 1;
  out.threeFourWay = (out.feederCount == 4) ? 2 : 1;
  out.slvEnabled = false;
  out.slvValue = 0;
  out.widthFfe6 = out.logicalWidth;

  if (out.mode == 1 && (rec0A == 9 || rec0A == 12) && rec0A != out.storageHeight) {
    out.knitTran = 2;
    out.threeFourWay = (rec0A == 12) ? 2 : 1;
    out.widthFfe6 = readU16LE(headerData, 0x200 + 27 * 6 + 2);
  } else if (rec1A == 0xffcd) {
    out.slvEnabled = true;
    out.slvValue = rec1B;
    out.widthFfe6 = readU16LE(headerData, 0x20e);
  } else if (rec1A == 0xffe6) {
    out.widthFfe6 = rec1B;
  }

  return true;
}

void buildHeader(const HeaderSettings& s, uint8_t* out) {
  std::memset(out, 0, NTC_HEADER_SIZE);
  int mode = s.mode;
  int feederCount = std::max(1, s.feederCount);

  writeAscii(out, 0x00, "@HDR  SC", 8);
  if (mode == 1) {
    char prefix[16];
    std::snprintf(prefix, sizeof(prefix), "m %d\n", feederCount - 1);
    size_t plen = std::strlen(prefix);
    for (size_t i = 0; i < plen; ++i) out[i] = static_cast<uint8_t>(prefix[i]);
    out[plen] = 0x00;
  }

  writeU16BE(out, 0x08, static_cast<uint16_t>(s.needles & 0xffff));
  writeAscii(out, 0x0a, s.patternName.substr(0, 11), 11, 0x20);
  out[0x15] = 0x00;

  if (s.rawDate8.size() == 8) {
    std::memcpy(out + 0x16, s.rawDate8.data(), 8);
  } else {
    std::string dc = s.dateCode;
    while (dc.length() < 8) dc += '0';
    std::string yymmd = dc.substr(2, 5);
    out[0x16] = 0x31; // '1'
    writeAscii(out, 0x17, yymmd, 5, 0x30);
    out[0x1c] = 0xc0;
    out[0x1d] = 0x08;
  }

  char gBuf[16];
  std::snprintf(gBuf, sizeof(gBuf), "%dG", s.gauge);
  writeAscii(out, 0x1e, gBuf, 8, 0x20);

  int cVal = (s.headerCField > 0) ? s.headerCField : feederCount;
  char cBuf[16];
  std::snprintf(cBuf, sizeof(cBuf), "  %dC", cVal);
  writeAscii(out, 0x26, cBuf, 12, 0x20);

  out[0x32] = 0x80;
  out[0x33] = 0x00;

  int storageWidth = (s.storageWidth > 0) ? s.storageWidth : calcStorageWidth(s.logicalWidth);
  int storageHeight = (s.storageHeight > 0) ? s.storageHeight :
                      ((mode == 1) ? s.logicalHeight * feederCount : s.logicalHeight);

  writeU16LE(out, 0x34, static_cast<uint16_t>(storageWidth));
  writeU16LE(out, 0x36, static_cast<uint16_t>(storageHeight - 1));

  for (size_t f = 0; f < 24; ++f) {
    uint32_t km = (f < s.knitMasks.size()) ? s.knitMasks[f] : 0;
    uint32_t tm = (f < s.tuckMasks.size()) ? s.tuckMasks[f] : 0;
    writeU32LE(out, 0x40 + f * 8, km);
    writeU32LE(out, 0x44 + f * 8, tm);
  }

  writeAscii(out, 0x100, "@SUBPTKF", 8);
  std::memcpy(out + 0x108, out + 0x08, 0x16 - 0x08);

  for (size_t i = 0; i < 32; ++i) {
    out[0x140 + i] = (i < s.cTable.size()) ? s.cTable[i] : 0xff;
  }

  if (s.rawRoll80.size() == 80) {
    std::memcpy(out + 0x160, s.rawRoll80.data(), 80);
  }

  int logicalWidth = (s.logicalWidth > 0) ? s.logicalWidth : 100;
  int logicalHeightHeader = (mode == 2) ? storageHeight :
                            ((s.logicalHeight > 0) ? s.logicalHeight : (storageHeight / feederCount));
  int logicalHeight2 = (s.logicalHeight2 > 0) ? s.logicalHeight2 : logicalHeightHeader;

  out[0x1b0] = 0x00;
  out[0x1b1] = static_cast<uint8_t>(mode);
  writeU16LE(out, 0x1b2, static_cast<uint16_t>(logicalWidth));
  writeU16LE(out, 0x1b4, static_cast<uint16_t>(logicalHeightHeader));
  writeU16LE(out, 0x1b6, 0);
  writeU16LE(out, 0x1b8, static_cast<uint16_t>(logicalWidth));
  writeU16LE(out, 0x1ba, static_cast<uint16_t>(logicalHeight2));

  buildPatternTable0x200(s, out + 0x200);
}

bool decodePayload(const uint8_t* payload, size_t payloadLen, uint8_t* outCells, size_t expectedCells) {
  size_t outPos = 0;
  size_t pos = 0;

  while (pos < payloadLen) {
    uint8_t marker = payload[pos++];
    size_t count = 1;
    const uint8_t* block = nullptr;
    size_t bsize = 1;

    if (marker == 0x1e) {
      if (pos + 3 > payloadLen) return false;
      count = (payload[pos] << 8) | payload[pos + 1];
      block = payload + pos + 2;
      bsize = 1;
      pos += 3;
    } else if (marker == 0x1b || marker == 0x1c || marker == 0x1d || marker == 0x1f) {
      if (marker == 0x1b) bsize = 1;
      else if (marker == 0x1c) bsize = 2;
      else if (marker == 0x1d) bsize = 3;
      else if (marker == 0x1f) bsize = 4;

      if (pos + 1 + bsize > payloadLen) return false;
      count = payload[pos];
      block = payload + pos + 1;
      pos += 1 + bsize;
    } else {
      if (outPos + 1 > expectedCells) return false;
      outCells[outPos++] = marker;
      continue;
    }

    if (outPos + bsize * count > expectedCells) return false;
    for (size_t c = 0; c < count; ++c) {
      std::memcpy(outCells + outPos, block, bsize);
      outPos += bsize;
    }
  }

  return (outPos == expectedCells);
}

bool encodePayload(const uint8_t* cells, size_t cellCount, size_t rowWidth, std::vector<uint8_t>& outPayload) {
  if (rowWidth == 0 || cellCount == 0 || (cellCount % rowWidth) != 0) return false;
  outPayload.clear();

  for (size_t start = 0; start < cellCount; start += rowWidth) {
    size_t pos = 0;
    while (pos < rowWidth) {
      uint8_t value = cells[start + pos];
      size_t end = pos + 1;
      while (end < rowWidth && cells[start + end] == value && (end - pos) < 65535) {
        end++;
      }
      size_t runLen = end - pos;
      if (runLen >= 256) {
        outPayload.push_back(0x1e);
        outPayload.push_back(static_cast<uint8_t>((runLen >> 8) & 0xff));
        outPayload.push_back(static_cast<uint8_t>(runLen & 0xff));
        outPayload.push_back(value);
        pos += runLen;
      } else if (runLen >= 4) {
        outPayload.push_back(0x1b);
        outPayload.push_back(static_cast<uint8_t>(runLen));
        outPayload.push_back(value);
        pos += runLen;
      } else {
        bool matchedBlock = false;
        const size_t bsizeList[] = {4, 3, 2};
        for (size_t bsize : bsizeList) {
          size_t scan = pos + bsize;
          while (scan + bsize <= rowWidth) {
            bool same = true;
            for (size_t k = 0; k < bsize; ++k) {
              if (cells[start + scan + k] != cells[start + pos + k]) {
                same = false;
                break;
              }
            }
            if (!same) break;
            scan += bsize;
          }
          size_t totalBytes = scan - pos;
          if (totalBytes > 4) {
            size_t rep = totalBytes / bsize;
            uint8_t marker = static_cast<uint8_t>((3 >> (4 - bsize)) | 0x1c);
            while (rep > 0) {
              uint8_t chunk = (rep > 255) ? 255 : static_cast<uint8_t>(rep);
              outPayload.push_back(marker);
              outPayload.push_back(chunk);
              for (size_t k = 0; k < bsize; ++k)
                outPayload.push_back(cells[start + pos + k]);
              rep -= chunk;
            }
            pos = scan;
            matchedBlock = true;
            break;
          }
        }
        if (!matchedBlock) {
          if (value >= 0x1b && value <= 0x1f) {
            outPayload.push_back(0x1b);
            outPayload.push_back(1);
            outPayload.push_back(value);
          } else {
            outPayload.push_back(value);
          }
          pos += 1;
        }
      }
    }
  }
  return true;
}

bool decodeFile(const uint8_t* fileBytes, size_t fileSize, DecodedFile& out) {
  if (fileSize < NTC_HEADER_SIZE) return false;
  if (!parseHeader(fileBytes, NTC_HEADER_SIZE, out.settings)) return false;

  out.width = out.settings.storageWidth;
  out.height = out.settings.storageHeight;
  size_t totalCells = static_cast<size_t>(out.width) * static_cast<size_t>(out.height);

  out.cells.resize(totalCells);
  return decodePayload(fileBytes + NTC_HEADER_SIZE, fileSize - NTC_HEADER_SIZE, out.cells.data(), totalCells);
}

bool loadLogicalDesign(const DecodedFile& decoded, LogicalDesign& out) {
  out.settings = decoded.settings;
  int lw = (decoded.settings.logicalWidth > 0) ? decoded.settings.logicalWidth : decoded.width;
  int fCnt = std::max(1, decoded.settings.feederCount);
  int mode = decoded.settings.mode;

  if (mode == 1) {
    int lh = (decoded.settings.logicalHeight > 0) ? decoded.settings.logicalHeight : (decoded.height / fCnt);
    out.width = lw;
    out.height = lh;
    out.cells.assign(lw * lh, 9);

    for (int sy = 0; sy < std::min(decoded.height, lh * fCnt); ++sy) {
      int ly = sy / fCnt;
      int rowOffset = sy * decoded.width;
      for (int sx = 0; sx < lw; ++sx) {
        uint8_t code = decoded.cells[rowOffset + sx];
        if (code < 8 || code > 14) {
          int lx = lw - 1 - sx;
          out.cells[ly * lw + lx] = code;
        }
      }
    }
    return true;
  } else {
    int lh = (mode == 2) ? std::max(1, decoded.height / fCnt) : decoded.height;
    out.width = lw;
    out.height = lh;
    out.cells.assign(lw * lh, 9);

    for (int ly = 0; ly < lh; ++ly) {
      int sy = (mode == 2) ? ly * fCnt : ly;
      int rowOffset = sy * decoded.width;
      for (int sx = 0; sx < std::min(lw, decoded.width); ++sx) {
        int lx = lw - 1 - sx;
        out.cells[ly * lw + lx] = decoded.cells[rowOffset + sx];
      }
    }
    return true;
  }
}

ValidationResult validateDesign(const uint8_t* designCells, int width, int height, const HeaderSettings& settings, int maxFloat) {
  ValidationResult res;
  res.isValid = true;
  int mode = settings.mode;
  int needles = settings.needles;
  int feederCount = std::max(1, settings.feederCount);

  if (width <= 0 || height <= 0) {
    res.issues.push_back({"ERR_EMPTY_DIM", "Invalid pattern dimensions"});
    res.isValid = false;
  }
  if (needles > 0 && width > needles) {
    res.issues.push_back({"ERR_WIDTH_EXCEEDS_NEEDLES",
      "Pattern width exceeds cylinder needles (" + std::to_string(width) + " > " + std::to_string(needles) + ")"});
    res.isValid = false;
  }
  if (needles > 0 && width > 0 && (needles % width) != 0) {
    int rem = needles % width;
    res.warnings.push_back({"WARN_SEAM_MISMATCH",
      "Pattern width does not divide needles evenly (remainder " + std::to_string(rem) + " needles). May cause visible seam."});
  }

  int storageHeight = (mode == 1) ? height * feederCount : height;
  if (storageHeight > 65535) {
    res.issues.push_back({"ERR_HEIGHT_OVERFLOW", "Storage height exceeds 65535 rows"});
    res.isValid = false;
  }

  bool invalidFound = false;
  for (int y = 0; y < height; ++y) {
    int rowOff = y * width;
    for (int x = 0; x < width; ++x) {
      uint8_t c = designCells[rowOff + x];
      if (c > 15) {
        if (!invalidFound) {
          res.issues.push_back({"ERR_INVALID_PIXEL", "Pixel value exceeds 15", x, y, c});
          invalidFound = true;
          res.isValid = false;
        }
      } else {
        res.colorUsage[c]++;
      }
    }
  }

  if (mode == 1) {
    // Check orphan colors
    const uint8_t knitCodes[] = {1, 2, 3, 4, 5, 6, 7, 10};
    for (uint8_t code : knitCodes) {
      if (res.colorUsage[code] > 0) {
        int bitIdx = -1;
        for (int b = 0; b < 32 && b < static_cast<int>(settings.cTable.size()); ++b) {
          uint8_t raw = settings.cTable[b];
          uint8_t mapped = (raw != 0xff) ? RECOLOR_TABLE[raw] : 0xff;
          if (mapped == code) {
            bitIdx = b;
            break;
          }
        }
        if (bitIdx == -1) {
          res.warnings.push_back({"WARN_COLOR_NO_BIT",
            "Yarn color " + std::to_string(code) + " has no bit in c_table."});
        } else {
          uint32_t bit = 1u << bitIdx;
          bool active = false;
          for (int f = 0; f < feederCount && f < static_cast<int>(settings.knitMasks.size()); ++f) {
            if ((settings.knitMasks[f] & bit) || (settings.tuckMasks[f] & bit)) {
              active = true;
              break;
            }
          }
          if (!active) {
            res.warnings.push_back({"WARN_ORPHAN_COLOR",
              "Yarn color " + std::to_string(code) + " has no active feeder mask and will knit as MISS (9)."});
          }
        }
      }
    }

    // Dead feeder check
    for (int f = 0; f < feederCount && f < static_cast<int>(settings.knitMasks.size()); ++f) {
      if (settings.knitMasks[f] == 0 && settings.tuckMasks[f] == 0) {
        res.warnings.push_back({"WARN_DEAD_FEEDER", "Feeder " + std::to_string(f + 1) + " has both knit/tuck masks set to 0."});
      }
    }
  }

  // Long yarn float check
  bool floatWarned = false;
  for (int y = 0; y < height && !floatWarned; ++y) {
    int rowOff = y * width;
    int run = 0;
    for (int x = 0; x < width; ++x) {
      if (designCells[rowOff + x] == 9) {
        run++;
        if (run > maxFloat) {
          res.warnings.push_back({"WARN_LONG_FLOAT",
            "Long float (" + std::to_string(run) + " consecutive MISS needles) at y=" + std::to_string(y), x, y, run});
          floatWarned = true;
          break;
        }
      } else {
        run = 0;
      }
    }
  }

  return res;
}

bool compilePattern(int designWidth, int designHeight, const uint8_t* designCells,
                    const HeaderSettings& settings, std::vector<uint8_t>& outMdFile,
                    ValidationResult* outValidation) {
  ValidationResult val = validateDesign(designCells, designWidth, designHeight, settings);
  if (outValidation) *outValidation = val;
  if (!val.isValid) return false;

  int mode = settings.mode;
  int feederCount = std::max(1, settings.feederCount);
  int storageWidth = calcStorageWidth(designWidth);
  int storageHeight = (mode == 1) ? designHeight * feederCount : designHeight;

  std::vector<uint8_t> cTableCodes(32, 0xff);
  for (size_t i = 0; i < 32 && i < settings.cTable.size(); ++i) {
    uint8_t c = settings.cTable[i];
    cTableCodes[i] = (c != 0xff) ? RECOLOR_TABLE[c] : 0xff;
  }

  std::vector<uint8_t> raster(storageWidth * storageHeight, 9);

  if (mode == 1) {
    int outRow = 0;
    for (int ly = 0; ly < designHeight; ++ly) {
      int rowStartDesign = ly * designWidth;
      for (int f = 0; f < feederCount; ++f) {
        uint32_t km = (f < static_cast<int>(settings.knitMasks.size())) ? settings.knitMasks[f] : 0;
        uint32_t tm = (f < static_cast<int>(settings.tuckMasks.size())) ? settings.tuckMasks[f] : 0;
        int outStart = outRow * storageWidth;
        for (int lx = 0; lx < designWidth; ++lx) {
          uint8_t code = designCells[rowStartDesign + lx];
          int bitIdx = 0;
          while (bitIdx < 32) {
            if (cTableCodes[bitIdx] == code) break;
            bitIdx++;
          }
          uint32_t bit = (bitIdx < 32) ? (1u << bitIdx) : 0;
          if ((km & bit) == 0) {
            if ((tm & bit) == 0) {
              code = 9;
            } else if (code < 8 || code > 14) {
              code = 8;
            }
          }
          int sx = designWidth - 1 - lx;
          raster[outStart + sx] = code;
        }
        outRow++;
      }
    }
  } else {
    int outRow = 0;
    for (int ly = 0; ly < designHeight; ++ly) {
      int rowStartDesign = ly * designWidth;
      int outStart = outRow * storageWidth;
      for (int lx = 0; lx < designWidth; ++lx) {
        int sx = designWidth - 1 - lx;
        raster[outStart + sx] = designCells[rowStartDesign + lx];
      }
      outRow++;
    }
  }

  std::vector<uint8_t> payload;
  if (!encodePayload(raster.data(), raster.size(), storageWidth, payload)) {
    return false;
  }

  HeaderSettings hdrSettings = settings;
  hdrSettings.logicalWidth = designWidth;
  hdrSettings.logicalHeight = designHeight;
  hdrSettings.storageWidth = storageWidth;
  hdrSettings.storageHeight = storageHeight;

  outMdFile.resize(NTC_HEADER_SIZE + payload.size());
  buildHeader(hdrSettings, outMdFile.data());
  std::memcpy(outMdFile.data() + NTC_HEADER_SIZE, payload.data(), payload.size());

  return true;
}

} // namespace ntc
} // namespace app
