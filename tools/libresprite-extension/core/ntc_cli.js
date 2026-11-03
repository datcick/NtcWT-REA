#!/usr/bin/env node
/**
 * Command-line Interface and Bridge for PaiLung NTC .MD / .WAC Files
 * Supports Import, Export, Inspect, and Industrial Safety Validation.
 */
const fs = require('fs');
const path = require('path');
const NtcCore = require('./ntc_codec_core.js');

function printUsage() {
  console.log(`
PaiLung NTC .MD / .WAC Pattern CLI Tool
Usage:
  node ntc_cli.js import <input.md> [output.bmp] [options]
  node ntc_cli.js export <input.bmp> <output.md> [options]
  node ntc_cli.js inspect <input.md>
  node ntc_cli.js validate <input.bmp|input.md> [options]

Options:
  --preset <presetId>     Use machine preset: WAC_3C_JACQ, WAC_4C_JACQ, STRIPER_2C, MODE3_SLV
  --sidecar <file.json>   Load/save sidecar machine metadata
  --mode <1|2|3>          Compile mode (default: 1)
  --gauge <N>             Machine gauge, e.g. 14, 20, 24, 28 (default: 24)
  --needles <N>           Cylinder needle count (default: 1872)
  --feeders <N>           Number of active feeders 1..24 (default: 3)
  --view <logical|machine> Import view: 'logical' (default) or 'machine' (expanded rows)
  --allow-quantize        Allow nearest color mapping for non-exact RGB values
  --force                 Ignore validation warnings and force export
`);
}

function parseArgs(args) {
  const parsed = { _: [] };
  for (let i = 0; i < args.length; i++) {
    const arg = args[i];
    if (arg.startsWith('--')) {
      const key = arg.slice(2);
      if (i + 1 < args.length && !args[i + 1].startsWith('--')) {
        parsed[key] = args[++i];
      } else {
        parsed[key] = true;
      }
    } else {
      parsed._.push(arg);
    }
  }
  return parsed;
}

function runImport(args) {
  const inputMdPath = args._[1];
  if (!inputMdPath) {
    console.error('Error: Missing input .MD file path.');
    process.exit(1);
  }
  const fullInputPath = path.resolve(inputMdPath);
  if (!fs.existsSync(fullInputPath)) {
    console.error(`Error: File not found: ${fullInputPath}`);
    process.exit(1);
  }

  const rawBytes = fs.readFileSync(fullInputPath);
  const raster = NtcCore.decodeFile(new Uint8Array(rawBytes));
  const settings = raster.settings || NtcCore.parseHeaderSettings(raster.header);

  const viewMode = args.view || 'logical';
  let exportWidth = raster.width;
  let exportHeight = raster.height;
  let exportCells = raster.cells;

  if (viewMode === 'logical' && settings.mode === 1) {
    const logical = NtcCore.loadLogicalDesign(raster);
    exportWidth = logical.width;
    exportHeight = logical.height;
    exportCells = logical.cells;
  }

  const baseName = path.basename(fullInputPath, path.extname(fullInputPath));
  const dirName = path.dirname(fullInputPath);
  const outputBmpPath = args._[2] ? path.resolve(args._[2]) : path.join(dirName, `${baseName}.bmp`);
  const sidecarPath = args.sidecar ? path.resolve(args.sidecar) : path.join(dirName, `${baseName}.ntc.json`);

  // Write 24-bit preview BMP
  const bmpBytes = NtcCore.encodeBmp24(exportWidth, exportHeight, exportCells);
  fs.writeFileSync(outputBmpPath, Buffer.from(bmpBytes));

  // Write Sidecar JSON
  const sidecarJson = NtcCore.generateSidecarJson(settings, {
    importedFrom: fullInputPath,
    viewMode
  });
  fs.writeFileSync(sidecarPath, sidecarJson, 'utf8');

  console.log(`Successfully imported: ${path.basename(fullInputPath)}`);
  console.log(`  Pattern Name:    ${settings.patternName}`);
  console.log(`  Mode:            Mode ${settings.mode}`);
  console.log(`  Machine Gauge:   ${settings.gauge}G`);
  console.log(`  Needles:         ${settings.needles}`);
  console.log(`  Active Feeders:  ${settings.feederCount}`);
  console.log(`  Logical Size:    ${settings.logicalWidth} x ${settings.logicalHeight}`);
  console.log(`  Storage Size:    ${raster.width} x ${raster.height}`);
  console.log(`  Output BMP:      ${outputBmpPath}`);
  console.log(`  Sidecar Meta:    ${sidecarPath}`);
}

function runExport(args) {
  const inputBmpPath = args._[1];
  const outputMdPath = args._[2];
  if (!inputBmpPath || !outputMdPath) {
    console.error('Error: Both input .BMP and output .MD paths are required.');
    process.exit(1);
  }

  const fullBmpPath = path.resolve(inputBmpPath);
  if (!fs.existsSync(fullBmpPath)) {
    console.error(`Error: File not found: ${fullBmpPath}`);
    process.exit(1);
  }

  const bmpBuffer = fs.readFileSync(fullBmpPath);
  const allowQuantize = Boolean(args['allow-quantize']);
  const bmp = NtcCore.decodeBmp(new Uint8Array(bmpBuffer), allowQuantize);
  const settings = resolveExportSettings(args, fullBmpPath, outputMdPath);

  // Pre-flight validation
  const validation = NtcCore.validatePatternBeforeCompile(bmp.cells, bmp.width, bmp.height, settings);
  if (!printValidation(validation) && !args.force) {
    console.error('\nExport aborted due to validation errors. Use --force to override.');
    process.exit(1);
  }

  // Compile pattern
  const compiled = NtcCore.compilePattern(bmp.width, bmp.height, bmp.cells, settings, { force: Boolean(args.force) });
  const fullMdPath = path.resolve(outputMdPath);
  fs.writeFileSync(fullMdPath, Buffer.from(compiled.fileBytes));

  // Write updated sidecar
  const outDir = path.dirname(fullMdPath);
  const outBase = path.basename(fullMdPath, path.extname(fullMdPath));
  const outSidecar = path.join(outDir, `${outBase}.ntc.json`);
  fs.writeFileSync(outSidecar, NtcCore.generateSidecarJson(compiled.settings), 'utf8');

  console.log(`\nSuccessfully compiled and exported: ${path.basename(fullMdPath)}`);
  console.log(`  File Size:       ${compiled.fileBytes.length.toLocaleString()} bytes`);
  console.log(`  Dimensions:      ${compiled.width} x ${compiled.height} (Logical: ${bmp.width} x ${bmp.height})`);
  console.log(`  Mode:            Mode ${compiled.settings.mode}`);
  console.log(`  Feeders:         ${compiled.settings.feederCount}`);
  console.log(`  Tokens:          RLE 1B=${compiled.stats.rle1B}, Block 1C=${compiled.stats.block1C}, Long 1E=${compiled.stats.long1E}, Literals=${compiled.stats.literal}`);
  console.log(`  Output Path:     ${fullMdPath}`);
  console.log(`  Sidecar Meta:    ${outSidecar}`);
}

// Prints warnings and errors; returns true when the pattern is valid.
function printValidation(validation) {
  if (validation.warnings.length > 0) {
    console.log('\nValidation Warnings:');
    validation.warnings.forEach(w => console.warn(`  [!] ${w.message}`));
  }
  if (!validation.isValid) {
    console.error('\nValidation Errors:');
    validation.issues.forEach(i => console.error(`  [X] ${i.message}`));
  }
  return validation.isValid;
}

function runValidate(args) {
  const inputPath = args._[1];
  if (!inputPath) {
    console.error('Error: Missing .BMP or .MD file path to validate.');
    process.exit(1);
  }
  const fullPath = path.resolve(inputPath);
  if (!fs.existsSync(fullPath)) {
    console.error(`Error: File not found: ${fullPath}`);
    process.exit(1);
  }

  const rawBytes = new Uint8Array(fs.readFileSync(fullPath));
  let design;
  let settings;
  if (path.extname(fullPath).toLowerCase() === '.bmp') {
    design = NtcCore.decodeBmp(rawBytes, Boolean(args['allow-quantize']));
    settings = resolveExportSettings(args, fullPath, fullPath);
  } else {
    const raster = NtcCore.decodeFile(rawBytes);
    settings = raster.settings || NtcCore.parseHeaderSettings(raster.header);
    design = settings.mode === 1 ? NtcCore.loadLogicalDesign(raster) : raster;
  }

  const validation = NtcCore.validatePatternBeforeCompile(design.cells, design.width, design.height, settings);
  const ok = printValidation(validation);
  console.log(`\n${path.basename(fullPath)}: ${design.width} x ${design.height}, Mode ${settings.mode}, ${settings.feederCount} feeders`);
  console.log(ok ? 'Validation passed.' : 'Validation failed.');
  if (!ok) process.exit(1);
}

// Determine settings: Sidecar -> Preset -> CLI args -> Defaults
function resolveExportSettings(args, fullBmpPath, outputMdPath) {
  let settings = {};
  const baseName = path.basename(fullBmpPath, path.extname(fullBmpPath));
  const autoSidecar = path.join(path.dirname(fullBmpPath), `${baseName}.ntc.json`);
  const sidecarPath = args.sidecar ? path.resolve(args.sidecar) : (fs.existsSync(autoSidecar) ? autoSidecar : null);

  if (sidecarPath && fs.existsSync(sidecarPath)) {
    try {
      settings = NtcCore.parseSidecarJson(fs.readFileSync(sidecarPath, 'utf8'));
      console.log(`Loaded settings from sidecar: ${path.basename(sidecarPath)}`);
    } catch (e) {
      console.warn(`Warning: Failed to parse sidecar JSON (${e.message}), using defaults.`);
    }
  } else if (args.preset && NtcCore.MACHINE_PRESETS[args.preset]) {
    settings = Object.assign({}, NtcCore.MACHINE_PRESETS[args.preset]);
    console.log(`Loaded preset: ${settings.label}`);
  } else {
    // Default preset: WAC 3C Jacquard
    settings = Object.assign({}, NtcCore.MACHINE_PRESETS.WAC_3C_JACQ);
  }

  // Override with CLI flags if provided
  if (args.mode) settings.mode = parseInt(args.mode, 10);
  if (args.gauge) settings.gauge = parseInt(args.gauge, 10);
  if (args.needles) settings.needles = parseInt(args.needles, 10);
  if (args.feeders) settings.feederCount = parseInt(args.feeders, 10);
  if (args['pattern-name']) settings.patternName = args['pattern-name'];
  else if (!settings.patternName) settings.patternName = path.basename(outputMdPath);

  return settings;
}

function runInspect(args) {
  const filePath = args._[1];
  if (!filePath) {
    console.error('Error: Missing file path to inspect.');
    process.exit(1);
  }
  const fullPath = path.resolve(filePath);
  if (!fs.existsSync(fullPath)) {
    console.error(`Error: File not found: ${fullPath}`);
    process.exit(1);
  }
  const rawBytes = fs.readFileSync(fullPath);
  const raster = NtcCore.decodeFile(new Uint8Array(rawBytes));
  const s = raster.settings;

  console.log(`\n=== Header 1024-Byte Inspection: ${path.basename(fullPath)} ===`);
  console.log(`File Size:       ${rawBytes.length.toLocaleString()} bytes`);
  console.log(`Pattern Name:    ${s.patternName}`);
  console.log(`Compile Mode:    Mode ${s.mode}`);
  console.log(`Gauge:           ${s.gauge}G`);
  console.log(`Cylinder Needles:${s.needles}`);
  console.log(`Active Feeders:  ${s.feederCount} (Header C-field: ${s.headerCField})`);
  console.log(`Logical Size:    ${s.logicalWidth} x ${s.logicalHeight}`);
  console.log(`Storage Size:    ${s.storageWidth} x ${s.storageHeight}`);
  console.log(`Knit Transfer:   ${s.knitTran} (${s.knitTran === 2 ? 'Rib Border Repeat' : 'Single Pass'})`);
  console.log(`Feeder Grouping: ${s.threeFourWay === 2 ? '4-Way (12 rows)' : '3-Way (9 rows)'}`);
  if (s.mode === 3) console.log(`SLV Control:     Enabled=${s.slvEnabled}, Value=${s.slvValue}`);

  console.log('\nFeeder Matrix (KNIT / TUCK masks):');
  for (let f = 0; f < Math.min(s.feederCount, 24); f++) {
    const km = s.knitMasks[f];
    const tm = s.tuckMasks[f];
    console.log(`  F${(f + 1).toString().padStart(2, ' ')}: KNIT=0x${km.toString(16).padStart(2, '0')} (b${km.toString(2).padStart(8, '0')}) | TUCK=0x${tm.toString(16).padStart(2, '0')} (b${tm.toString(2).padStart(8, '0')})`);
  }

  console.log('\nPayload Compression Statistics:');
  console.log(`  Literal Bytes:  ${raster.stats.literal.toLocaleString()}`);
  console.log(`  RLE 1B Runs:    ${raster.stats.rle1B.toLocaleString()}`);
  console.log(`  Block 1C (2B):  ${raster.stats.block1C.toLocaleString()}`);
  console.log(`  Block 1D (3B):  ${raster.stats.block1D.toLocaleString()}`);
  console.log(`  Block 1F (4B):  ${raster.stats.block1F.toLocaleString()}`);
  console.log(`  Long 1E Runs:   ${raster.stats.long1E.toLocaleString()}`);
}

function main() {
  const args = parseArgs(process.argv.slice(2));
  const command = args._[0];

  switch (command) {
    case 'import':
      runImport(args);
      break;
    case 'export':
      runExport(args);
      break;
    case 'inspect':
      runInspect(args);
      break;
    case 'validate':
      runValidate(args);
      break;
    default:
      printUsage();
      break;
  }
}

if (require.main === module) {
  main();
}
