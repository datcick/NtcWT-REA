// PaiLung NTC Circular Knitting Machine File Format Codec for LibreSprite
// Reverse-engineered from NTCDLLM.DLL, NtcMach.exe, and Wt_dvc.dat
// 100% exact parity with authentic machine .MD and .WAC files.

#ifndef APP_FILE_NTC_CODEC_H_INCLUDED
#define APP_FILE_NTC_CODEC_H_INCLUDED

#include <cstdint>
#include <cstddef>
#include <string>
#include <vector>
#include <array>

namespace app {
namespace ntc {

constexpr size_t NTC_HEADER_SIZE = 1024;

// Standard PaiLung 16-color palette (RGB888)
struct RgbColor {
  uint8_t r, g, b;
};

extern const std::array<RgbColor, 16> DEFAULT_PALETTE_RGB;
extern const std::array<uint8_t, 256> COLOR_TABLE;
extern const std::array<uint8_t, 256> RECOLOR_TABLE;
extern const std::array<uint8_t, 32> DEFAULT_CTABLE;

struct HeaderSettings {
  std::string patternName = "PATTERN.MD";
  std::string dateCode = "202610220";
  std::vector<uint8_t> rawDate8;
  std::vector<uint8_t> rawRoll80;
  int gauge = 28;
  int needles = 2640;
  int feederCount = 3;
  int headerCField = 3;
  int mode = 1; // 1: Jacquard/Feeder Mask, 2: Direct 16-Color, 3: SLV
  int logicalWidth = 100;
  int logicalHeight = 60;
  int logicalHeight2 = 60;
  int storageWidth = 256;
  int storageHeight = 180;
  std::vector<uint32_t> knitMasks; // 24 feeders
  std::vector<uint32_t> tuckMasks; // 24 feeders
  std::vector<uint8_t> cTable;     // 32 bytes
  int knitTran = 1;
  int threeFourWay = 1;
  bool slvEnabled = false;
  int slvValue = 0;
  int widthFfe6 = 100;

  HeaderSettings();
};

struct ValidationIssue {
  std::string code;
  std::string message;
  int x = -1;
  int y = -1;
  int value = -1;
};

struct ValidationResult {
  bool isValid = true;
  std::vector<ValidationIssue> issues;
  std::vector<ValidationIssue> warnings;
  std::array<size_t, 16> colorUsage = {};
};

struct DecodedFile {
  HeaderSettings settings;
  int width = 0;
  int height = 0;
  std::vector<uint8_t> cells;
};

struct LogicalDesign {
  int width = 0;
  int height = 0;
  std::vector<uint8_t> cells; // Logical pixel codes (0..15)
  HeaderSettings settings;
};

// Utilities
int calcStorageWidth(int activeWidth);

// Header serialization & parsing
bool parseHeader(const uint8_t* headerData, size_t size, HeaderSettings& outSettings);
void buildHeader(const HeaderSettings& settings, uint8_t* outHeader);

// RLE payload encoding & decoding
bool decodePayload(const uint8_t* payload, size_t payloadLen, uint8_t* outCells, size_t expectedCells);
bool encodePayload(const uint8_t* cells, size_t cellCount, size_t rowWidth, std::vector<uint8_t>& outPayload);

// Whole-file operations
bool decodeFile(const uint8_t* fileBytes, size_t fileSize, DecodedFile& out);
bool loadLogicalDesign(const DecodedFile& decoded, LogicalDesign& out);

// Validation
ValidationResult validateDesign(const uint8_t* designCells, int width, int height, const HeaderSettings& settings, int maxFloat = 16);

// Compilation (Logical Design -> Machine .MD binary)
bool compilePattern(int designWidth, int designHeight, const uint8_t* designCells,
                    const HeaderSettings& settings, std::vector<uint8_t>& outMdFile,
                    ValidationResult* outValidation = nullptr);

} // namespace ntc
} // namespace app

#endif // APP_FILE_NTC_CODEC_H_INCLUDED
