// PaiLung NTC File Format Handler for LibreSprite (.MD / .WAC)
// Integrates natively into File > Open and File > Save As

#ifdef HAVE_CONFIG_H
#include "config.h"
#endif

#include "app/app.h"
#include "app/console.h"
#include "app/context.h"
#include "app/document.h"
#include "app/file/file.h"
#include "app/file/file_format.h"
#include "app/file/format_options.h"
#include "app/find_widget.h"
#include "app/ini_file.h"
#include "app/load_widget.h"
#include "base/file_handle.h"
#include "base/path.h"
#include "doc/doc.h"
#include "ui/ui.h"

#include "ntc_codec.h"

#include <vector>
#include <string>
#include <memory>
#include <cmath>

namespace app {

using namespace base;

class NtcFormat : public FileFormat {
public:
  class NtcOptions : public FormatOptions {
  public:
    ntc::HeaderSettings settings;
  };

  const char* onGetName() const override { return "ntc"; }
  const char* onGetExtensions() const override { return "md,wac"; }
  int onGetFlags() const override {
    return
      FILE_SUPPORT_LOAD |
      FILE_SUPPORT_SAVE |
      FILE_SUPPORT_INDEXED |
      FILE_SUPPORT_RGB |
      FILE_SUPPORT_RGBA |
      FILE_SUPPORT_GET_FORMAT_OPTIONS;
  }

  bool onLoad(FileOp* fop) override;
  bool onSave(FileOp* fop) override;
  base::SharedPtr<FormatOptions> onGetFormatOptions(FileOp* fop) override;
};

static FileFormat::Regular<NtcFormat> ff{"ntc"};

static uint8_t findClosestColor(int r, int g, int b) {
  int bestDist = 1000000;
  uint8_t bestIdx = 9; // Default MISS
  for (int i = 0; i < 16; ++i) {
    int dr = r - ntc::DEFAULT_PALETTE_RGB[i].r;
    int dg = g - ntc::DEFAULT_PALETTE_RGB[i].g;
    int db = b - ntc::DEFAULT_PALETTE_RGB[i].b;
    int dist = dr * dr + dg * dg + db * db;
    if (dist < bestDist) {
      bestDist = dist;
      bestIdx = static_cast<uint8_t>(i);
    }
  }
  return bestIdx;
}

bool NtcFormat::onLoad(FileOp* fop) {
  FileHandle handle(open_file_with_exception(fop->filename(), "rb"));
  FILE* fp = handle.get();

  std::fseek(fp, 0, SEEK_END);
  long fileSize = std::ftell(fp);
  std::fseek(fp, 0, SEEK_SET);

  if (fileSize < static_cast<long>(ntc::NTC_HEADER_SIZE)) {
    fop->setError("File is smaller than NTC 1024-byte header.\n");
    return false;
  }

  std::vector<uint8_t> buffer(fileSize);
  size_t bytesRead = std::fread(buffer.data(), 1, fileSize, fp);
  if (bytesRead != static_cast<size_t>(fileSize)) {
    fop->setError("Failed to read complete NTC file.\n");
    return false;
  }

  ntc::DecodedFile decoded;
  if (!ntc::decodeFile(buffer.data(), buffer.size(), decoded)) {
    fop->setError("Failed to parse and decode NTC RLE data.\n");
    return false;
  }

  ntc::LogicalDesign design;
  if (!ntc::loadLogicalDesign(decoded, design)) {
    fop->setError("Failed to construct logical pattern design.\n");
    return false;
  }

  Image* image = fop->sequenceImage(IMAGE_INDEXED, design.width, design.height);
  if (!image) {
    fop->setError("Cannot create canvas image for NTC pattern.\n");
    return false;
  }

  // Set standard 16-color PaiLung palette
  for (int c = 0; c < 16; ++c) {
    const auto& rgb = ntc::DEFAULT_PALETTE_RGB[c];
    fop->sequenceSetColor(c, rgb.r, rgb.g, rgb.b);
  }
  for (int c = 16; c < 256; ++c) {
    fop->sequenceSetColor(c, 0, 0, 0);
  }

  for (int y = 0; y < design.height; ++y) {
    int rowOffset = y * design.width;
    for (int x = 0; x < design.width; ++x) {
      put_pixel_fast<IndexedTraits>(image, x, y, design.cells[rowOffset + x]);
    }
    fop->setProgress(static_cast<float>(y + 1) / static_cast<float>(design.height));
  }

  // Preserve loaded settings in document format options
  base::SharedPtr<NtcOptions> opts(new NtcOptions);
  opts->settings = design.settings;
  fop->document()->setFormatOptions(opts);

  return true;
}

bool NtcFormat::onSave(FileOp* fop) {
  const Image* image = fop->sequenceImage();
  if (!image) {
    fop->setError("No active image to export.\n");
    return false;
  }

  int width = image->width();
  int height = image->height();
  std::vector<uint8_t> designCells(width * height);

  if (image->pixelFormat() == IMAGE_INDEXED) {
    for (int y = 0; y < height; ++y) {
      int rowOffset = y * width;
      for (int x = 0; x < width; ++x) {
        uint8_t idx = get_pixel_fast<IndexedTraits>(image, x, y);
        designCells[rowOffset + x] = (idx < 16) ? idx : 9;
      }
    }
  } else if (image->pixelFormat() == IMAGE_RGB) {
    for (int y = 0; y < height; ++y) {
      int rowOffset = y * width;
      for (int x = 0; x < width; ++x) {
        uint32_t c = get_pixel_fast<RgbTraits>(image, x, y);
        if (rgba_geta(c) < 128) {
          designCells[rowOffset + x] = 9; // Transparent is MISS
        } else {
          designCells[rowOffset + x] = findClosestColor(rgba_getr(c), rgba_getg(c), rgba_getb(c));
        }
      }
    }
  } else {
    fop->setError("Unsupported pixel format for NTC export.\n");
    return false;
  }

  base::SharedPtr<NtcOptions> ntc_opts = fop->sequenceGetFormatOptions();
  ntc::HeaderSettings settings;
  if (ntc_opts) {
    settings = ntc_opts->settings;
  } else {
    settings.needles = get_config_int("NTC", "Needles", 2640);
    settings.gauge = get_config_int("NTC", "Gauge", 28);
    settings.mode = get_config_int("NTC", "Mode", 1);
    settings.feederCount = get_config_int("NTC", "Feeders", 3);
  }

  // Derive pattern name from filename
  std::string fn = base::get_file_name(fop->filename());
  if (!fn.empty()) settings.patternName = fn;

  ntc::ValidationResult val;
  std::vector<uint8_t> outMdFile;
  if (!ntc::compilePattern(width, height, designCells.data(), settings, outMdFile, &val)) {
    std::string err = "NTC Pre-flight validation failed:\n";
    for (const auto& issue : val.issues) {
      err += "- " + issue.message + "\n";
    }
    fop->setError(err.c_str());
    return false;
  }

  FileHandle handle(open_file_with_exception(fop->filename(), "wb"));
  FILE* fp = handle.get();
  size_t written = std::fwrite(outMdFile.data(), 1, outMdFile.size(), fp);
  if (written != outMdFile.size()) {
    fop->setError("Failed to write entire NTC file to disk.\n");
    return false;
  }

  return true;
}

base::SharedPtr<FormatOptions> NtcFormat::onGetFormatOptions(FileOp* fop) {
  base::SharedPtr<NtcOptions> ntc_opts;
  if (fop->document()->getFormatOptions())
    ntc_opts = base::SharedPtr<NtcOptions>(fop->document()->getFormatOptions());

  if (!ntc_opts) {
    ntc_opts.reset(new NtcOptions);
    ntc_opts->settings.needles = get_config_int("NTC", "Needles", 2640);
    ntc_opts->settings.gauge = get_config_int("NTC", "Gauge", 28);
    ntc_opts->settings.mode = get_config_int("NTC", "Mode", 1);
    ntc_opts->settings.feederCount = get_config_int("NTC", "Feeders", 3);
  }

  if (!fop->context() || !App::instance()->isGui())
    return ntc_opts;

  try {
    std::unique_ptr<ui::Window> window(app::load_widget<ui::Window>("ntc_options.xml", "ntc_options"));
    if (!window) return ntc_opts;

    ui::ComboBox* cb_mode = app::find_widget<ui::ComboBox>(window.get(), "mode");
    ui::Entry* entry_needles = app::find_widget<ui::Entry>(window.get(), "needles");
    ui::Entry* entry_gauge = app::find_widget<ui::Entry>(window.get(), "gauge");
    ui::Entry* entry_feeders = app::find_widget<ui::Entry>(window.get(), "feeders");
    ui::Entry* entry_patname = app::find_widget<ui::Entry>(window.get(), "pattern_name");
    ui::Widget* ok = app::find_widget<ui::Widget>(window.get(), "ok");

    if (cb_mode) cb_mode->setSelectedItemIndex(std::max(0, std::min(2, ntc_opts->settings.mode - 1)));
    if (entry_needles) entry_needles->setText(std::to_string(ntc_opts->settings.needles).c_str());
    if (entry_gauge) entry_gauge->setText(std::to_string(ntc_opts->settings.gauge).c_str());
    if (entry_feeders) entry_feeders->setText(std::to_string(ntc_opts->settings.feederCount).c_str());

    std::string baseName = base::get_file_name(fop->filename());
    if (entry_patname && !baseName.empty()) entry_patname->setText(baseName.c_str());

    window->openWindowInForeground();

    if (window->closer() == ok) {
      if (cb_mode) ntc_opts->settings.mode = cb_mode->getSelectedItemIndex() + 1;
      if (entry_needles) ntc_opts->settings.needles = std::atoi(entry_needles->text().c_str());
      if (entry_gauge) ntc_opts->settings.gauge = std::atoi(entry_gauge->text().c_str());
      if (entry_feeders) ntc_opts->settings.feederCount = std::atoi(entry_feeders->text().c_str());
      if (entry_patname) ntc_opts->settings.patternName = entry_patname->text();

      set_config_int("NTC", "Mode", ntc_opts->settings.mode);
      set_config_int("NTC", "Needles", ntc_opts->settings.needles);
      set_config_int("NTC", "Gauge", ntc_opts->settings.gauge);
      set_config_int("NTC", "Feeders", ntc_opts->settings.feederCount);
    } else {
      ntc_opts.reset(nullptr);
    }

    return ntc_opts;
  }
  catch (std::exception& e) {
    Console::showException(e);
    return base::SharedPtr<NtcOptions>(nullptr);
  }
}

} // namespace app
