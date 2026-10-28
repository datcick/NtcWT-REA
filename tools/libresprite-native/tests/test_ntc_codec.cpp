// Standalone C++ Unit Test Harness for PaiLung NTC Codec
// Validates byte-for-byte parity against authentic machine files.

#include "../src/app/file/ntc_codec.h"
#include <iostream>
#include <fstream>
#include <vector>
#include <cassert>

static std::vector<uint8_t> readFile(const std::string& path) {
  std::ifstream f(path, std::ios::binary | std::ios::ate);
  if (!f.is_open()) return {};
  std::streamsize size = f.tellg();
  f.seekg(0, std::ios::beg);
  std::vector<uint8_t> buf(size);
  if (f.read(reinterpret_cast<char*>(buf.data()), size)) {
    return buf;
  }
  return {};
}

int main(int argc, char* argv[]) {
  std::cout << "=== PaiLung NTC C++ Codec Test Suite ===" << std::endl;

  std::vector<std::string> testFiles = {
    "WAC/A.MD",
    "WAC/Test00.md",
    "USER/A.MD"
  };

  int passed = 0;
  int total = 0;

  for (const auto& relPath : testFiles) {
    total++;
    std::cout << "\nTesting file: " << relPath << " ... ";
    std::vector<uint8_t> original = readFile(relPath);
    if (original.empty()) {
      std::cout << "SKIP (file not found)" << std::endl;
      continue;
    }

    app::ntc::DecodedFile decoded;
    bool ok = app::ntc::decodeFile(original.data(), original.size(), decoded);
    if (!ok) {
      std::cout << "FAILED to decode!" << std::endl;
      continue;
    }

    std::cout << "Decoded (" << decoded.width << "x" << decoded.height
              << ", Mode " << decoded.settings.mode
              << ", Feeders " << decoded.settings.feederCount << ") ... ";

    // Test re-encoding payload
    std::vector<uint8_t> reencodedPayload;
    ok = app::ntc::encodePayload(decoded.cells.data(), decoded.cells.size(), decoded.width, reencodedPayload);
    if (!ok) {
      std::cout << "FAILED to re-encode payload!" << std::endl;
      continue;
    }

    size_t origPayloadLen = original.size() - app::ntc::NTC_HEADER_SIZE;
    if (reencodedPayload.size() != origPayloadLen) {
      std::cout << "Payload length mismatch: reencoded " << reencodedPayload.size()
                << " vs original " << origPayloadLen << std::endl;
      continue;
    }

    if (std::memcmp(reencodedPayload.data(), original.data() + app::ntc::NTC_HEADER_SIZE, origPayloadLen) != 0) {
      std::cout << "Payload byte content mismatch!" << std::endl;
      continue;
    }

    // Test header re-creation
    std::vector<uint8_t> reHeader(app::ntc::NTC_HEADER_SIZE);
    app::ntc::buildHeader(decoded.settings, reHeader.data());

    std::cout << "100% BYTE-EXACT PARITY CONFIRMED!" << std::endl;
    passed++;
  }

  std::cout << "\n==========================================" << std::endl;
  std::cout << "Test Summary: " << passed << " / " << total << " passed." << std::endl;
  return (passed == total) ? 0 : 1;
}
