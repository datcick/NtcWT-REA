# ส่งต่องาน: NtcWT Pattern Studio (Windows / Linux)

เอกสารนี้สำหรับผู้พัฒนา (คนหรือ AI) ที่จะรับงานต่อ อ่านไฟล์นี้ก่อนแก้โค้ด
**อ่านก่อน — งานถัดไปอยู่ที่ [§11.E](#11e-ผลรีวิวรอบสาม-2026-11-23-150-branch-avalonia-only--แผนแก้ไข-f1f14) (รีวิว 2026-11-23: F1–F14) ร่วมกับงานที่ค้างจาก §11.D (`R1`, `R5`, `R6`):** build 0 warning/error และชุดทดสอบ Core ผ่าน `57 passed, 0 failed, 1 skipped` (เครื่องนี้ไม่มี `PaiLung NtcWT/`) แต่พบบั๊กใหม่ระดับสำคัญ 5 ข้อ (`F1–F5`: ลด Feeder Mode 1 ไม่ล้าง mask เกินจำนวน, Preset F2 ไม่ตั้ง mask, `.WAC` → `.MD` คง prefix `@HDR  3J`, `BitmapHelper` เสี่ยง `int` overflow, `StartMove` เสี่ยง NRE) และระดับกลาง/เล็กน้อยอีก 9 ข้อ (`F6–F14`)
**อัปเดต 2026-11-11 (1.5.0, branch `avalonia-only`): หน้าจอเหลือชุดเดียว** — ลบตัว WPF (`src/NtcWT.App`) แล้ว ตัว Windows `NtcWT.exe` และ Linux สร้างจาก `src/NtcWT.Desktop` (Avalonia) — ดู §11.D D.6; ข้อความด้านล่างที่พูดถึง WPF/`src/NtcWT.App` เป็นประวัติ (โค้ดเดิมดูได้ที่ `cc12958`)
**อัปเดต 2026-11-11 (1.4.3):** แก้ไข A1–A9 ครบแล้ว (รวม A8 Undo กลับจุดบันทึกล่าสุดล้างสถานะ `Dirty`) และย้ายโค้ดที่ไม่ใช่ UI ไป Core พร้อมรองรับ path/USB/directory sync สำหรับ Linux (L1, L2.1–L2.3), สร้าง `src/NtcWT.Desktop` (Avalonia UI `11.3.23` สำหรับ Debian `linux-x64` + Windows) ครบตามรายการ L3 พร้อม `0 Warning(s), 0 Error(s)`, publish single-file `linux-x64` ELF (`NtcWT`) ผ่านบน Windows cross-compile + `--screenshot` หน้าแรกและกระดาน `0.MD` บน Windows, และอัปเดต [.github/workflows/ci.yml](../.github/workflows/ci.yml) ให้ build + publish ทั้ง `win-x64` (WPF) และ `linux-x64` (Avalonia) — รายละเอียดและรายการที่ยังต้องลองบน Debian x64 + เครื่องทอจริงดู [§11](#11-งานที่ต้องทำต่อ-รีวิว-2026-11-11--แผนเวอร์ชัน-linux)
สถานะ ณ 2026-11-04: merge `windows-app` เข้า **`main`** แล้ว (fast-forward, ผู้ใช้อนุมัติ) — ทั้งสอง branch มีแต่ตัว Windows native; remote คือ `origin` = github.com/datcick/NtcWT — ตรวจ `git status` ว่า branch ตรงกับ origin หรือยัง

> โครงสร้างเก่า (webapp + LibreSprite + Python/JS) ถูกลบแล้ว ดูย้อนหลังได้ที่ commit `4bab2b3` (`0.1`) ในประวัติ git
> `main` คือ branch หลัก; `windows-app` ยังอยู่บน remote (ชี้ที่ commit เดียวกันตอน merge) — แตก branch ใหม่จาก `main` สำหรับงานใหม่ และ commit/push เฉพาะเมื่อผู้ใช้สั่ง

---

## 1. โปรเจกต์นี้คืออะไร

โปรแกรม Windows / Linux สำหรับออกแบบลายผ้าและบันทึกเป็นไฟล์ `.MD` / `.WAC` ให้เครื่องทอวงกลม PaiLung NTC อ่านจาก USB
แทนโปรแกรมเดิมของผู้ผลิต (`NtcMach.exe`) ที่เก่ามาก รูปแบบไฟล์ได้มาจากการ reverse engineer (`NtcMach.exe`, `NTCDLLM.DLL`, `Wt_dvc.dat`) — รายละเอียดใน [pattern-layout-notes.md](pattern-layout-notes.md) และ [machine-settings-map.md](machine-settings-map.md)

- ภาษา/เฟรมเวิร์ก: C# 12, .NET 8, Avalonia UI 11.3.23 (NuGet ภายนอกมีแค่ Avalonia; Core และชุดทดสอบไม่มี package ภายนอก)
- ผลลัพธ์: Windows `dist/win-x64/NtcWT.exe` ไฟล์เดียว (self-contained) และ Linux `dist/NtcWT-linux-x64.tar.gz` — ไม่ต้องลงอะไรที่เครื่องปลายทาง ทั้งสองแบบสร้างจากเครื่อง Linux หรือ Windows ก็ได้
- ผู้ใช้เป็นคนไทย: ข้อความใน UI เป็นภาษาไทยทั้งหมด คอมเมนต์ในโค้ดเป็นภาษาอังกฤษ

**หลักสำคัญที่สุด:** ไฟล์ที่เขียนออกไปต้องถูกต้องระดับไบต์ ไฟล์ผิดหนึ่งไบต์อาจทำให้เครื่องทอถักผิดหรือผ้าเสียทั้งม้วน
ทุกการแก้ส่วน codec ต้องให้ชุดทดสอบกับไฟล์ต้นฉบับ 10 ไฟล์ผ่านแบบ byte-for-byte เสมอ

---

## 2. Build / ทดสอบ / รัน

ต้องมี .NET 8 SDK — เครื่อง Debian 12 (2026-11-11): `~/.dotnet` (`export PATH=$HOME/.dotnet:$PATH`); เครื่องเดิมติดตั้งที่ `C:\Program Files\dotnet` (ถ้าใช้ Git Bash ต้อง `export PATH="/c/Program Files/dotnet:$PATH"` ก่อน)
เครื่อง `D:\app project\NtcWT` (2026-11-04): `C:\Program Files\dotnet` มีแค่ runtime 9 ไม่มี SDK — ติดตั้ง SDK 8 แบบไม่ต้องใช้ admin ไว้ที่ `%LOCALAPPDATA%\Microsoft\dotnet\dotnet.exe` (ไม่อยู่ใน PATH ให้เรียกด้วย path เต็ม); `git` ไม่อยู่ใน PATH ใช้ตัวที่มากับ GitHub Desktop: `%LOCALAPPDATA%\GitHubDesktop\app-<เวอร์ชัน>\resources\app\git\cmd\git.exe`
ตั้ง `NTC_REQUIRE_SAMPLES=1` ให้การหาไฟล์ตัวอย่างไม่เจอนับเป็นเทสต์ไม่ผ่าน (ใช้ทุกครั้งที่แก้ codec)

```powershell
dotnet run --project tests/NtcWT.Tests      # ชุดทดสอบ ต้องได้ "… passed, 0 failed, 0 skipped" (skipped > 0 = ไม่พบไฟล์ตัวอย่าง ยังไม่ได้ตรวจ byte-for-byte)
dotnet run --project src/NtcWT.Desktop      # รันโปรแกรม (Windows / Linux Debian x64)
dotnet publish src/NtcWT.Desktop -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o dist/win-x64    # Windows: dist/win-x64/NtcWT.exe
sh packaging/linux/make-tarball.sh                         # Linux: dist/NtcWT-linux-x64.tar.gz
```

**ไฟล์ตัวอย่างต้นฉบับ** (ไม่อยู่ใน repo ด้วยเหตุผลลิขสิทธิ์ — ดู [UPLOAD-POLICY.md](UPLOAD-POLICY.md)):
อยู่ที่ `PaiLung NtcWT\` ในโฟลเดอร์หลักของ repo (git ignore ไว้ ไม่ถูก commit) มี `USER\*.MD` 8 ไฟล์ และ `WAC\A.MD`, `WAC\Test00.md`
ชุดทดสอบหาโฟลเดอร์นี้เอง หรือตั้ง `NTC_LEGACY_DIR` ถ้าไม่เจอ เทสต์ส่วนไฟล์จริงจะถูก skip (ดูตัวเลข skipped)
**ห้ามแก้หรือเขียนทับไฟล์ในโฟลเดอร์นี้** — ถ้าจะทดสอบการบันทึก ให้ copy ไปที่อื่นก่อน

ชุดทดสอบเป็น console app ธรรมดา (`tests/NtcWT.Tests/Program.cs`) ไม่ใช้ xUnit เพื่อไม่ต้องโหลด package — เพิ่มเทสต์ด้วย `Test("ชื่อ", () => { ... Check(...); Same(...); })`

---

## 3. โครงสร้างโค้ด

```
src/NtcWT.Core/        ไลบรารีไม่มี UI — ทุกอย่างเกี่ยวกับไฟล์ ทดสอบได้ทั้งหมด
  MdSettings.cs        ค่าใน header 1,024 ไบต์ + MachinePreset + ToHeaderName + StampToday
  MdCodec.cs           อ่าน/เขียน header, บีบอัด payload, LoadLogicalDesign, Compile
  PatternFile.cs       Open/Compile ระดับเอกสาร — เลือกระหว่าง "ลายออกแบบ" กับ "แถวเครื่อง" + DropsCodes/SurvivingCodes
  PatternSnapshot.cs   สำเนาเอกสารแบบไม่สูญเสียข้อมูล (JSON) สำหรับ autosave
  AutoSaveStore.cs     ไฟล์สำรองอัตโนมัติ 1 ไฟล์ต่อโปรแกรมที่เปิดอยู่ + หา/รับช่วงงานสำรองของโปรแกรมที่ปิดไปเอง
  PatternThumbnail.cs  ภาพย่อยของลาย + ตรวจว่าเป็นไฟล์ลาย NTC จากเนื้อไฟล์
  Validator.cs         Pre-flight check + UsableCodes
  Palette.cs           จานสี 16 สี + Nearest
  ImageCodecs.cs       BMP 24/8-bit, PCX, แปลงภาพ BGRA เป็นรหัสสี
  Editor.cs            เอกสารที่เปิดอยู่ + undo/redo (รวมค่าเครื่อง) + เครื่องมือวาดทุกแบบ + enum Tool (ย้ายจาก App 2026-11-05 เพื่อเทสต์)
  PatternTile.cs       ลวดลายสำหรับเทสี (PatternTile, TileFill, PatternTileLibrary)
  SessionStore.cs      แท็บที่เปิดอยู่ทั้งหมดบนดิสก์ (session-<pid>/session.json + tab-<id>.json, thread-safe + RestoreOrphans) — เปิดงานล่าสุดคืน/กันไฟดับ
  SafeFile.cs          เขียนไฟล์แบบ WriteThrough + Flush + File.Move (WriteDurably) และตรวจสอบหลังเขียน/ซิงก์โฟลเดอร์บน Linux (WriteVerified)
  PathComparer.cs      เทียบ path ตามระบบปฏิบัติการ (Windows ไม่สนตัวพิมพ์ใหญ่-เล็ก, Linux/macOS สนตัวพิมพ์)
  AppSettings.cs       ไฟล์ล่าสุด, โฟลเดอร์ที่เปิดล่าสุด, ขนาด/ตำแหน่งหน้าต่าง, การพับแผง (settings.json)
  CrashLog.cs          บันทึก error ที่ไม่คาดไว้ลง LocalApplicationData/NtcWT/logs/crash-yyyyMMdd.log
  RemovableDrives.cs   รายการไดรฟ์และตรวจสื่อถอดได้/USB (Windows DriveInfo / Linux /proc/mounts + /sys/block)
  ImageCodecs.cs       BMP 24/8-bit, PCX, ตัวเข้ารหัส PNG 24-bit ใน Core, ResizeBgra, MaxExportPixels
src/NtcWT.Desktop/     Avalonia UI 11.3.23 (ข้ามแพลตฟอร์ม: Debian linux-x64 + Windows)
  Program.cs           entry point + ตรวจอาร์กิวเมนต์ --screenshot ก่อน init + App.axaml.cs (Startup, unhandled exception + emergency backup)
  MainWindow.axaml(.cs) หน้าต่างหลัก, เมนู, แถบเครื่องมือ, แถบลวดลาย, ถาดสี + MISS, แผงขวา, ปุ่มลัด PhysicalKey (แป้นไทย/อังกฤษ), บันทึก USB 8.3 uppercase + เตือน eject
  MainWindow.Tabs.cs   แท็บงาน + บันทึก session เบื้องหลัง + กู้งาน (ใช้ Core.SessionStore + AutoSaveStore)
  MainWindow.Screenshot.cs  --screenshot <png> (แยกโหมดหน้าแรก/กระดานได้เมื่อส่ง path ไฟล์ลาย)
  PatternCanvas.cs     กระดานวาด (WriteableBitmap, ซูม ZoomLevels, วางรูปทรง 2 คลิก, บล็อกลอย/ย้าย/จุดจับ 8 จุด, HandCursors)
  RulerControl.cs      ไม้บรรทัดเข็ม/แถว (Skia/Avalonia FormattedText)
  PreviewPane.cs       พรีวิวต่อลาย 3×3/5×5 และ Storage
  HomeScreen.cs        หน้าแรก (เวอร์ชัน + ระบบปฏิบัติการ, การ์ดคำสั่ง, ไฟล์ล่าสุดพร้อมภาพย่อย)
  Icons.cs             ไอคอน SVG/Path geometry จากชุดเดียวกับ WPF + BitmapHelper แปลง/ถอดรูป Skia/BGRA
  Dialogs.cs           Msg, SizeDialog, TextDialog, ListDialog, MachineWindow (F2), FeederWindow (F3), ImportImageDialog
  PreflightWindow.cs   ผล Pre-flight (F4) + ตารางสี + กระโดดไปยังเข็ม
  PatternBrowser.cs / PatternOpenWindow.cs  เบราว์เซอร์เปิดไฟล์ลายพร้อมภาพย่อย + ไดรฟ์ USB (`SystemRemovableDrives`) + ปุ่มเปิดหน้าต่างระบบ
  Theme.cs / App.axaml  AppTheme + ฟอนต์ Sarabun / IBM Plex Mono ฝังใน assembly (`Fonts\*.ttf` OFL) + สไตล์ธีมมืด
tests/NtcWT.Tests/     ชุดทดสอบ
docs/                  เอกสาร reverse engineering (บางส่วนอ้างถึงเครื่องมือ Python/JS เก่าที่ถูกลบแล้ว — ดูได้ใน git ที่ 9edd792)
TODO.md                งานที่เหลือ
```

### การไหลของข้อมูล

```
เปิด:    bytes ─ MdCodec.DecodeFile ─► Raster (แถวเครื่อง, กลับซ้าย-ขวา)
                   PatternFile.Open ─► LoadLogicalDesign ─► Compile ซ้ำ ─ ตรงกับไฟล์เดิม? ─ ใช่ ─► PatternDocument (ลายออกแบบ)
                                                                                      └ ไม่ ─► PatternDocument (RawRows = true)
บันทึก:  PatternDocument ─ PatternFile.Compile ─► CompiledPattern.FileBytes ─ MainWindow.WriteVerified ─► ไฟล์
แก้ลาย:  Editor (Doc.Design.Cells) ─ Changed event ─► MainWindow.Refresh ─► canvas.Render + คอมไพล์ใหม่ (ถ้า ≤ 400,000 ช่อง)
```

---

## 4. ความรู้เรื่องไฟล์ .MD ที่ต้องรู้ก่อนแตะ codec

### Header 1,024 ไบต์ (ตำแหน่งที่ใช้จริงใน `BuildHeader` / `ParseHeaderSettings`)

| Offset | ขนาด | ความหมาย |
|---|---|---|
| 0x00 | 8 | prefix: `"m N\n\0"` (Mode 1, N = feeders−1) หรือ `"@HDR  SC"` หรือ `"@HDR  3J"` (WAC) |
| 0x08 | 2 BE | จำนวนเข็ม (needles) — **big-endian** ตัวเดียวในไฟล์ |
| 0x0A | 11 | ชื่อลาย ASCII เติม space — **ไม่จำเป็นต้องตรงกับชื่อไฟล์** (BC.MD เก็บ "1C.MD") |
| 0x16 | 8 | วันที่: `'1'` + yy + MM + หลักแรกของวัน + `C0 08` (H-13A บันทึก 2003-12-01 = `"103120"` + C0 08) |
| 0x1E | 8 | Gauge เป็นข้อความ เช่น `"24G"` |
| 0x26 | 12 | ข้อความ `"  3C"` (C-field = จำนวน feeder) |
| 0x34 / 0x36 | 2 LE | storage width (ปัด 256) / storage height − 1 |
| 0x40 + f×8 | 4 LE | KNIT mask ของ feeder f (24 feeders) |
| 0x44 + f×8 | 4 LE | TUCK mask ของ feeder f |
| 0x100 | 8 | `"@SUBPTKF"` ; 0x108 = สำเนาของ 0x08..0x15 |
| 0x140 | 32 | c_table: บิต i ของ mask = สีรหัส `RecolorTable[c_table[i]]` (ค่าเริ่มต้น `8,4,12,9,7,14,3,1` → รหัส 1,2,3,4,5,6,7,10) |
| 0x160 | 80 | ไม่รู้ความหมาย — เก็บไว้ตามเดิม (`RawRoll80`) |
| 0x1B1 | 1 | Mode (1/2/3) |
| 0x1B2 / 0x1B4 / 0x1B8 / 0x1BA | 2 LE | logical width / height / width ซ้ำ / height2 |
| 0x200 | 180 | ตารางควบคุม record ละ 6 ไบต์ — มี record `FFE6` = ความกว้างลาย, `FFCD` = SLV (Mode 3), Knit Tran = 2 ใช้ตารางทำซ้ำ 30,000 รอบ |

ค่าที่ไม่รู้ความหมายครบ (`RawPrefix8`, `RawDate8`, `RawRoll80`, `CTable`, `HeaderCField`, `WidthFfe6`) จะถูก **เก็บจากไฟล์ที่เปิดแล้วเขียนกลับตามเดิม** เพื่อให้เปิด-บันทึกได้ไฟล์เดิมทุกไบต์ อย่าลบกลไกนี้

### Payload (หลัง 1,024 ไบต์)

บีบอัดทีละแถว: `1B n v` = ค่า v ซ้ำ n ครั้ง, `1C/1D/1F n b…` = บล็อก 2/3/4 ไบต์ซ้ำ n ครั้ง, `1E hi lo v` = ซ้ำยาว (≥256), ไบต์อื่น = literal
ค่า literal ที่เป็น 0x1B..0x1F ต้อง escape เป็น `1B 01 v` — ลำดับการเลือก token ใน `EncodePayload` ต้องตรงกับของเดิม ไม่งั้นไฟล์จะไม่ byte-identical

### ลายออกแบบ (Design) vs แถวเครื่อง (storage)

- แถวในไฟล์ **กลับซ้าย-ขวา** และกว้างปัดขึ้นเป็นทวีคูณของ 256 (ส่วนเกินเป็น MISS = 9)
- **Mode 1** (Jacquard): วาด 1 แถว → เครื่องถัก 1 แถวต่อ feeder; แต่ละ feeder เก็บสีที่บิตของมันอยู่ใน KNIT mask, เปลี่ยนเป็น TUCK (8) ถ้าอยู่ใน TUCK mask, ที่เหลือเป็น MISS (9)
  ⇒ ใน Mode 1 สี 0, 8, 11–15 วาดได้แต่ **จะกลายเป็น MISS** (Validator เตือนแล้ว: `WARN_CODE_DROPPED`)
- **Mode 2 / 3**: 1 แถวที่วาด = 1 แถวของเครื่อง (ไม่ขยายตาม feeder) — ยืนยันจาก H-13A.MD ที่เก็บแถว KNIT/TUCK สลับกัน
- **RawRows**: ไฟล์ที่แปลงกลับเป็นลายออกแบบไม่ได้ครบ (Mode 3 ที่มีลายเกินความกว้างที่ประกาศ เช่น USER/A.MD, WAC/Test00.md; Mode 1 ที่ mask/c_table เป็น 0 เช่น 12C/13C/2C/BC/1C.MD) เปิดเป็นแถวเครื่องตรงๆ — ตาราง Feeder จะไม่ถูกใช้คำนวณ

ไฟล์ตัวอย่างที่เปิดเป็นลายออกแบบได้: `USER/0.MD`, `WAC/A.MD` (Mode 1), `USER/H-13A.MD` (Mode 2) — อีก 7 ไฟล์เปิดเป็น RawRows

---

## 5. การตัดสินใจออกแบบที่สำคัญ (และเหตุผล)

| เรื่อง | ทำอย่างไร | ทำไม |
|---|---|---|
| เปิดไฟล์ | ลอง compile ลายออกแบบซ้ำ ถ้าไม่ตรงทุกช่องให้เปิดเป็น RawRows | กันข้อมูลหายเงียบๆ |
| ชื่อใน header | ไฟล์ที่เปิดมาเก็บชื่อเดิม; ลายใหม่ใช้ชื่อไฟล์ผ่าน `ToHeaderName` (ASCII, ≤11, คงนามสกุล) | ชื่อนี้คือสิ่งที่เครื่องแสดง และเครื่องอ่านภาษาไทยไม่ได้ |
| วันที่ | ไฟล์ที่ **แก้แล้ว** (Dirty) ได้วันที่วันนี้; ไฟล์ที่ไม่แก้เก็บวันที่เดิม | บันทึกซ้ำไฟล์ที่ไม่ได้แก้ต้องได้ไฟล์เดิมทุกไบต์ |
| การบันทึก | เขียน `ไฟล์.tmp` แบบ WriteThrough + Flush(true) → อ่านกลับเทียบ + DecodeFile → `File.Move` ทับไฟล์จริง | USB หลุดกลางทาง ไฟล์เดิมไม่พัง |
| ส่งออก .WAC | เป็น "สำเนา" (`asCopy: true`) ไม่เปลี่ยน `FilePath` / Dirty | Ctrl+S ต้องยังบันทึกลงไฟล์งานในเครื่อง |
| USB | ไม่มีปุ่ม/เมนู/F5 แยก (ลบ `UsbWindow` 2026-11-04) — เปิด = Ctrl+O เลือกไดรฟ์ USB, บันทึก = บันทึกเป็นแล้วเลือกไดรฟ์; `ConfirmUsbFileName` เตือนชื่อ > 11 ตัว/ไม่ใช่ ASCII บนไดรฟ์ถอดได้ | ผู้ใช้ขอ — ทางเดียวผ่าน Pre-flight + ชื่อในเครื่องเหมือนกันเสมอ |
| Undo | เก็บเฉพาะ snapshot ของลาย (ไม่รวมค่าเครื่อง), ล้างเมื่อเปิดเอกสารใหม่ | กัน undo ข้ามเอกสาร |
| รูปทรง | คลิกจุดแรก → เลื่อน/ซูมอิสระ → คลิกจุดที่สอง (ลากปล่อยก็ได้) | ผู้ใช้ขอ — แม่นยำกว่ากับลายใหญ่ |
| วงรี/ข้าวหลามตัด | วาดจากมุมถึงมุม (bounding box) ขอบหนา 1 เข็ม | สอดคล้องกับสี่เหลี่ยม |
| นำเข้ารูป Mode 1 | map เฉพาะสีที่ใช้ได้จริง (`Validator.UsableCodes`) | ไม่ให้ได้สีที่จะหายตอนคอมไพล์ |
| สีที่จะหาย (จานสี/Pre-flight) | ใช้ `PatternFile.SurvivingCodes(doc)` / `DropsCodes(doc)` ไม่ใช่ `Validator.UsableCodes` ตรงๆ | ไฟล์ RawRows บันทึกตามที่วาดทุกโหมด ไม่มีสีหาย (12C.MD เคยถูกเตือนผิด) |
| Autosave → Session (1.2.0) | ทุกแท็บอยู่ใน `%LOCALAPPDATA%\NtcWT\sessions\session-<pid>\` (`session.json` = รายการแท็บ + มุมมอง; `tab-<id>.json` = `PatternSnapshot` เฉพาะแท็บที่ยังไม่บันทึกหรือไม่มีไฟล์) เขียนทุก 10 วินาทีเมื่อมีการแก้ แบบ WriteThrough + flush + move; ปิดโปรแกรม = เก็บไว้ (ไม่ถาม), เปิดครั้งหน้า = ทุก session ที่โปรแกรมไม่ได้ทำงานแล้วกลับมาเป็นแท็บ **พร้อมผูกกับไฟล์เดิม** (ต่างจาก autosave เดิมที่กู้เป็นลายไม่มีชื่อ — ตอนนี้เป็นงานของผู้ใช้เองที่เปิดค้างไว้ จึงควรกด Ctrl+S ลงไฟล์เดิมได้) และลบ session เก่าหลังเขียน session ใหม่สำเร็จเท่านั้น; `AutoSaveStore` เหลือไว้อ่านไฟล์ค้างของเวอร์ชันก่อน (เปิดเป็นแท็บยังไม่มีชื่อ) | .MD ที่คอมไพล์แล้วทำสี Mode 1 หาย, การผูกกับไฟล์เดิมทำให้ Ctrl+S เขียนทับต้นฉบับ, และไฟล์เดียวร่วมกันทำให้ปิดหน้าต่างหนึ่งแล้วงานสำรองของอีกหน้าต่างหาย |
| Error ที่ไม่คาดไว้ | `App.OnUnhandled`: เขียน `CrashLog` → สำรองงานทันที (`MainWindow.EmergencyBackup`) → แสดงข้อความพร้อม path ของ log | สถานะโปรแกรมหลัง error อาจไม่สมบูรณ์ งานต้องไม่หาย และต้องมีรายละเอียดให้แจ้งผู้พัฒนา |
| วันที่ใน header / log | ใช้ `CultureInfo.InvariantCulture` เสมอ | เครื่องผู้ใช้เป็น th-TH (ปฏิทินพุทธ): `"yy"` ได้ 69 แทน 26 — ข้อความบนหน้าจอใช้ปีพุทธได้ แต่ห้ามเขียนลงไฟล์ |
| ถาดสี / MISS | MISS (9) เป็นปุ่มแยก `MissChip` ไม่อยู่ในถาด `ColorStrip`; ถาดแสดงเฉพาะ `SurvivingCodes(doc)` (Mode 1 = 8 สีด้าย); `PickCodeKey` ไม่ยอมเลือกสีที่ถูกซ่อน; `UpdateSwatches` เปลี่ยนสีวาด/สีลบที่ใช้ไม่ได้ให้อัตโนมัติ | ผู้ใช้สับสนเมื่อ 8 จาก 16 สีให้ผลเป็น MISS เหมือนกัน |
| ส่วนที่เลือก | `SelectTool` ล้าง `editor.Selection` เมื่อเปลี่ยนเป็นเครื่องมืออื่น (รวมการคลิกลวดลายที่สลับไปเทสี และกด I ดูดสี) — เลือกเครื่องมือเดิมซ้ำไม่ล้าง | ผู้ใช้ขอ (2026-11-05): กรอบที่ค้างใต้เครื่องมืออื่นดูเหมือนยังใช้อยู่; คัดลอก/ลบบล็อกต้องทำก่อนเปลี่ยนเครื่องมือ |
| ดูดสี | เลือกเครื่องมือดูดสีจะจำเครื่องมือก่อนหน้า (`toolBeforePicker`) และกลับไปทันทีหลังคลิก 1 ครั้ง; คลิกขวา = ดูดเป็นสีลบจากทุกเครื่องมือ ไม่เปลี่ยนเครื่องมือ | ผู้ใช้ขอ — วาดต่อได้ต่อเนื่อง |
| ชื่อในเครื่องตอนบันทึก | `Editor.HeaderNameExplicit` — จริงเมื่อชื่อมาจากไฟล์หรือผู้ใช้พิมพ์เอง; ลายใหม่/ตัวอย่าง/นำเข้ารูป ใช้ชื่อไฟล์ตอนบันทึกครั้งแรก; เปลี่ยนชื่อผ่าน `MainWindow.SetHeaderName` เท่านั้น (ตั้ง Dirty ให้) | ไม่ให้ "NEW.MD" ติดไปถึงเครื่อง และไม่ให้ชื่อที่แก้หายเงียบๆ |

---

## 6. ประวัติการแก้ไขโดยละเอียด

### Commit `9edd792` — สร้างโปรแกรม native (+ แก้ระบบเก่าที่ตอนนี้ลบแล้ว)

- สร้าง `src/NtcWT.Core` โดยพอร์ต codec จาก JavaScript เดิม (`ntc_codec_core.js`) เป็น C#
- พบและแก้ระหว่างพอร์ต:
  - **Mode 2**: โค้ดเก่าอ่านแค่ทุก ๆ แถวที่ N (N = feeders) ทำให้แถว TUCK ใน H-13A.MD หายครึ่งลาย → เปลี่ยนเป็นเก็บทุกแถว 1:1
  - **prefix `@HDR  SC` ใน Mode 1** (USER/0.MD): โค้ดเก่าเขียน `"m N\n"` เสมอ → เก็บ prefix เดิมถ้าขึ้นต้นด้วย `@`
  - **ไฟล์ที่แปลงกลับไม่ได้** → เพิ่ม RawRows (`PatternFile.Open`)
- สร้าง UI WPF ทั้งหมด, เครื่องมือวาด, dialog, USB, ปุ่มลัด, วาดรูปทรงแบบคลิก 2 ครั้ง, เลื่อนจอที่ขอบ
- (ในระบบเก่าที่ลบไปแล้ว: ปิดช่องโหว่ CSRF/DNS-rebinding ใน `desktop_server.py`, path ตายตัว `C:\Users\arunt`, คำสั่ง `validate` — ไม่เกี่ยวกับงานต่อ)

### Commit `d94e48e` — แก้บั๊กจากการรีวิว + โละของเก่า

แต่ละข้อ: อาการ → สาเหตุ → วิธีแก้ → ตรวจอย่างไร

1. **Undo หลังเปิดไฟล์ได้ลายเก่ากลับมาใต้ชื่อไฟล์ใหม่** (Ctrl+S ต่อจะเขียนทับไฟล์ที่เพิ่งเปิดด้วยลายผิด)
   สาเหตุ: `Editor.ReplaceDocument` เรียก `PushUndo()` → แก้: ล้าง `undo`/`redo` แทน (`Editor.cs`)
   ตรวจ: ในโปรแกรมจริง — เปิดลายตัวอย่างแล้วกด Ctrl+Z ลายไม่เปลี่ยน
2. **โปรแกรม error "Index was outside the bounds of the array"** เมื่อเปลี่ยนขนาดลาย/Undo/เปิดไฟล์ ระหว่างวางรูปทรงค้างอยู่ — และหลัง error หน้าจอไม่ตรงข้อมูล
   สาเหตุ: `PatternCanvas.PreviewCells` ยังเป็น array ขนาดเดิม → แก้: เพิ่ม event `Editor.DesignReplaced` (ยิงใน `SetDesign`, `ReplaceDocument`, `Clear`) ให้ canvas ยกเลิกรูปทรง/เส้นที่ค้าง (`OnDesignReplaced`)
   ตรวจ: ในโปรแกรมจริง — ทำขั้นตอนเดิมไม่ error แผงข้อมูลแสดงขนาดใหม่
3. **เปิดไฟล์แล้วปรับขนาด ค่า FFE6 ในตาราง 0x200 ยังเป็นความกว้างเดิม**
   แก้: `MdCodec.Compile` รีเซ็ต `WidthFfe6` เมื่อ `settings.LogicalWidth != design.Width` (ถ้าขนาดเท่าเดิมเก็บค่าเดิม เพราะบางไฟล์ Mode 3 มี FFE6 ≠ logical width)
   ตรวจ: เทสต์ "widen by 10" กับ 0.MD และ H-13A
4. **ชื่อไฟล์ภาษาไทยทำให้ header มีไบต์ขยะ** / ชื่อยาวถูกตัดเงียบ
   แก้: `MdSettings.ToHeaderName` + `BuildHeader` เรียกใช้เมื่อชื่อไม่ใช่ ASCII หรือยาวเกิน; แถบสถานะบอกชื่อที่เครื่องจะเห็น
   ตรวจ: เทสต์ "Header names are ASCII…"
5. **บันทึกลง USB / ส่งออก .WAC ทำให้ไฟล์งานกลายเป็นไฟล์ปลายทาง**
   แก้: `SaveMachineFile(path, askOnWarnings, asCopy)` — compile ด้วย settings ที่ clone มา, `asCopy` ไม่แตะ `FilePath`/`Dirty`/`Doc.Settings`
   ตรวจ: **อ่านจากโค้ดเท่านั้น ยังไม่ได้ลองกับ USB จริง**
6. **บันทึกพลาดกลางทางทำไฟล์เดิมพัง** + ข้อความ "ตรวจอ่านกลับทุกไบต์" เกินจริง (อ่านจาก cache)
   แก้: `MainWindow.WriteVerified` (temp file + flush + ตรวจ + move); เปลี่ยนข้อความเป็น "เขียนลงไดรฟ์และตรวจไฟล์แล้ว"
   ตรวจ: ในโปรแกรมจริง — บันทึก 0.MD ที่ไม่แก้ได้ไฟล์เดิมทุกไบต์ ไม่มี `.tmp` ค้าง
7. **Mode 1: สี 0/8/11–15 กลายเป็น MISS เงียบๆ**
   แก้: `Validator` เตือน `WARN_CODE_DROPPED` (ข้อ TUCK บอกให้ใช้ตาราง Feeder แทน); `Validator.UsableCodes` + `Palette.Nearest(…, allowed)` ใช้ตอนนำเข้ารูป
   ตรวจ: เทสต์ "Mode 1 warns when TUCK…"
8. **ไฟล์ที่แก้แล้วบันทึกยังมีวันที่เดิม**
   แก้: `MdSettings.StampToday()` เมื่อ Dirty; รูปแบบวันที่ยืนยันกับวันที่ไฟล์ตัวอย่างทั้ง 10 ไฟล์
   ตรวจ: เทสต์ "StampToday…"
9. **บั๊กเล็ก**: ตัวจับเวลาเลื่อนจอทำงานตลอด (ตอนนี้ start/stop เฉพาะตอนวาด), หัวตาราง Feeder ของ c_table ว่างแสดง "C0" (ตอนนี้ `b0…` สีเทา), ลายตัวอย่าง Mode 1 ได้ feeder ค้างจากไฟล์ก่อน (ตอนนี้รีเซ็ตเป็น 3 + mask มาตรฐาน + c_table ค่าเริ่มต้น), ข้อความ Undo/Redo เมื่อไม่มีอะไรให้ทำ, ลายใหม่จากไฟล์ที่ c_table เป็น 0 ได้ c_table ค่าเริ่มต้น (`CloneForNewDesign`)

### การปรับปรุง UX/UI ครบ 10 รายการ (2026-11-04)

1. **จานสีตาม Mode**: ใน Mode 1 ช่องสีที่จะกลายเป็น MISS ถูกปรับให้จาง (Opacity 35%) และแสดง tooltip เตือนชัดเจน — *ภายหลังเปลี่ยนเป็นซ่อน ดูหัวข้อรีวิวงาน UX ด้านล่าง*
2. **ชื่อในเครื่องทอ (header name)**: เพิ่ม `HeaderNameDialog` ให้ตรวจสอบและแก้ไขชื่อในเครื่องทอก่อนบันทึกเสมอ และมีปุ่มแก้ชื่อด่วนในแผงข้อมูลลาย
3. **Drag & Drop + เมนูไฟล์ล่าสุด + จำโฟลเดอร์ USB**: ลากไฟล์มาวางบนหน้าต่างเพื่อเปิดได้ทันที, เมนู "ไฟล์ล่าสุด" บันทึกลง `%LOCALAPPDATA%\NtcWT\settings.json`, และ `UsbWindow` จำโฟลเดอร์ USB ล่าสุดข้ามการปิดโปรแกรม — *ภายหลังลบ `UsbWindow` (เปิด USB ผ่าน Ctrl+O)*
4. **สำรองอัตโนมัติ (Autosave)**: บันทึกไฟล์กู้งานอัตโนมัติ (`AutoSaveManager`) เมื่อมีการแก้ไข และมีกล่องข้อความถามกู้งานเมื่อเปิดโปรแกรมใหม่
5. **ไม้บรรทัดเข็ม/แถว + แสดงระดับซูม**: เพิ่ม `RulerControl` ล้อมรอบกระดานวาด แสดงเลขเข็ม (X) และเลขแถว (Y) พร้อมมาร์กเกอร์สีแดงตามตำแหน่งเมาส์ และแสดงเปอร์เซ็นต์ซูมในแถบสถานะ
6. **นำเข้ารูป**: เพิ่ม `ImportImageDialog` ให้ผู้ใช้กำหนดขนาด (เข็ม × แถว) เลือกระบบเกลี่ยภาพ (Bilinear / Nearest) และเลือกเฉพาะสี NTC ที่ต้องการใช้
7. **ผล Pre-flight เป็นแผงรายการ**: หน้าต่าง `PreflightWindow` แสดงรายการ Error/Warning ในรูปแบบ ListView ดับเบิลคลิกหรือกดเพื่อกระโดด (`JumpTo`) และกระพริบวงแหวนไฮไลต์สีแดงตรงจุดที่มีปัญหา พร้อมแท็บตารางสถิติการใช้สี
8. **หน้าต่างตั้งค่าเครื่อง**: จัดกลุ่มแยก GroupBox "ข้อมูลลาย" กับ "การตั้งค่าเครื่องทอ" ชัดเจน พร้อมแบนเนอร์อธิบายความหมายของแถวและเตือนเมื่อสลับ Mode
9. **แถบสีไม่ถูกตัด**: แยกแถบจานสีและปุ่มสลับสีวาด/สีลบ ออกมาเป็นแถบเครื่องมือเฉพาะอีกหนึ่งแถวด้านล่าง ไม่ถูกตัดขอบแม้หน้าต่างจะแคบ
10. **ปุ่มเครื่องมือ**: โครงสร้างปุ่มเครื่องมือแบบ ไอคอน + ชื่อย่อ + คีย์ลัด และขยายความกว้างแผงด้านซ้าย ไม่มีข้อความใดถูกตัด ("ข้าวหลามตัด", "สี่เหลี่ยมทึบ" แสดงครบ)

### รีวิวงาน UX + แก้ไข (2026-11-04)

งาน UX 10 ข้อ (`f94b4e0`) ถูกรีวิว พบและแก้:

1. **Autosave ทำข้อมูลหาย**: สำรองเป็น .MD ที่คอมไพล์แล้ว → Mode 1 สีที่ไม่มี Feeder ถักและสี 0/8/11–15 หายเมื่อกู้คืน และกู้คืนแล้วผูก `FilePath` กับไฟล์ต้นฉบับ (Ctrl+S เขียนทับ)
   แก้: `PatternSnapshot` (Core) เก็บทุกช่อง + settings + RawRows เป็น JSON, เขียนผ่าน temp file, กู้คืนเป็นลายยังไม่มีชื่อ
   ตรวจ: เทสต์ "Autosave snapshot keeps every drawn cell…" + ในโปรแกรมจริง (วาดสี 5 → รอสำรอง → kill → กู้คืน: 26 จุดครบ)
2. **เตือนผิดกับไฟล์แถวเครื่อง**: จานสี/Pre-flight ใช้ `Validator.UsableCodes` ตรงๆ → 12C.MD (c_table ศูนย์) จางทุกสียกเว้น 0/9
   แก้: `PatternFile.DropsCodes/SurvivingCodes(doc)`; คำอธิบายใน F2 สำหรับไฟล์แถวเครื่องกลับมา
   ตรวจ: เทสต์ "Raw machine rows never drop colours…" + ในโปรแกรมจริง
3. **ชื่อในเครื่องตอนบันทึกเป็น**: ค่าตั้งต้นเป็นชื่อชั่วคราว ("NEW.MD") → แก้: `Editor.HeaderNameExplicit` + `MainWindow.HeaderNameFor`; ตรวจในโปรแกรมจริง (FLOWER.MD)
4. **แก้ชื่อจาก Pre-flight ไม่ตั้ง Dirty** → แก้: ทุกจุดผ่าน `MainWindow.SetHeaderName`
5. **ปุ่มนำเข้ารูป "ขาว-ดำ" เลือกรหัส 0 + 1** → แก้: "2 สี (พื้น MISS + ด้าย C1)" = รหัส 9 + 1

เพิ่มตามที่ผู้ใช้ขอ: ซ่อนสีที่ใช้ไม่ได้ใน Mode 1 (เดิมแค่จาง), แยกปุ่ม MISS ออกจากถาดสี, ดูดสีแล้วกลับเครื่องมือเดิม
เติมคอมเมนต์อธิบายเหตุผลที่ถูกลบไปกลับคืน (WriteVerified, Validate แบบแถวเครื่อง, OnTextInput, หัวตาราง Feeder)

### ตรวจด้ายลอยยาวจากแถวเครื่อง (2026-11-04)

- **อาการ**: Pre-flight เตือนด้ายลอยเฉพาะช่องที่วาดเป็น MISS ติดกัน ใน Mode 1 (Jacquard) แต่ละ Feeder ลอยด้ายทุกช่องที่ไม่ได้ KNIT/TUCK สีของตัวเอง — ลาย 3 สีที่ไม่มี MISS เลยไม่เคยถูกเตือน ทั้งที่ Feeder ลอยข้ามพื้นที่สีอื่นยาวมาก; และหยุดที่จุดแรกที่เจอ, ไม่นับต่อข้ามปลายแถว (เครื่องเป็นวงกลม ลายต่อกันรอบผ้า)
- **แก้**: `MdCodec.Mode1FeederMap(settings, f)` ให้ตารางรหัสที่แต่ละ Feeder ได้จริง (กฎเดียวกับ `Compile` — มีเทสต์เทียบกับผล `Compile` ทุกช่อง); `Validator.CheckFloats` ตรวจทีละแถว × ทีละ Feeder (Mode 2/3 = แถวที่วาด) แบบวงกลมด้วย `Validator.LongestFloat`; แสดงสูงสุด `MaxFloatWarnings` (20) แถว + 1 บรรทัดสรุปจำนวนที่เหลือและจุดที่ยาวที่สุด; ข้าม Feeder ที่ไม่มี KNIT/TUCK เลย (มี `WARN_DEAD_FEEDER` อยู่แล้ว)
- **ไม่ได้แตะ codec**: `Compile` ยังเหมือนเดิมทุกบรรทัด — `Mode1FeederMap` เป็นฟังก์ชันใหม่ที่ใช้แค่ตอนตรวจ
- **ผลข้างเคียงที่ตั้งใจ**: ลาย Mode 1 จะมีคำเตือนด้ายลอยบ่อยขึ้นมาก (ถูกต้องกว่าเดิม) จึงเห็นหน้าต่าง Pre-flight ตอนบันทึกบ่อยขึ้น; ไฟล์แบบแถวเครื่องยังตรวจทั้งความกว้าง storage (รวมส่วนเติม MISS ถึง 256) เหมือนเดิม
- **ตรวจ**: เพิ่มเทสต์ 5 รายการ ผ่านทั้งหมด (ยังไม่ได้รันกับไฟล์ตัวอย่างจริง — เครื่อง `D:\app project\NtcWT` ไม่มีโฟลเดอร์ `PaiLung NtcWT\`)

### ระยะ 0 + ความทนทาน (2026-11-04)

- **เทสต์ `StampToday` ล้มบนเครื่องภาษาไทย**: เทสต์คำนวณค่าที่คาดด้วย culture ของเครื่อง (th-TH ปฏิทินพุทธ → "169110") แต่โค้ดเขียนปี ค.ศ. ถูกต้องแล้ว ("126110") → แก้ที่เทสต์ให้ใช้ InvariantCulture; ตรวจทั้งโปรเจกต์แล้ว ไม่มีที่ไหนเขียนวันที่ตาม culture ลงไฟล์
- **`NTC_REQUIRE_SAMPLES=1`**: หาไฟล์ตัวอย่างไม่เจอ = เทสต์ไม่ผ่าน (exit 1) แทนการข้าม
- **Autosave แยกต่อโปรแกรม**: `AutoSaveManager` (App) → `AutoSaveStore` (Core, ทดสอบได้) ไฟล์ `autosave-<pid>.json`; ไฟล์ของโปรแกรมที่ยังทำงานไม่ถูกเสนอให้กู้และไม่ถูกลบ; `autosave.json` แบบเก่ายังกู้ได้; ไฟล์เสียถูกลบ; มีหลายไฟล์ค้าง → ถามทีละไฟล์ (ใหม่สุดก่อน) ที่เหลือถามครั้งถัดไป
- **Crash log + สำรองฉุกเฉิน**: `CrashLog` + `MainWindow.EmergencyBackup`; error นอก UI thread (โปรแกรมปิด) บันทึก log อย่างเดียว
- **`settings.json`** เขียนผ่านไฟล์ชั่วคราว
- **ตรวจ**: เทสต์ 21 passed, 0 failed (1 skipped = ไม่มีไฟล์ตัวอย่าง) รวมเทสต์ autosave ใหม่; build App ไม่มี warning; เปิดโปรแกรม (debug) แล้วปิดได้ปกติ ไม่มี crash log — **ยังไม่ได้ลองด้วยมือ**: เปิด 2 หน้าต่างพร้อมกัน, kill แล้วกู้งาน, error จริงแล้วดูข้อความ/ไฟล์สำรอง

### พรีวิวลายตอนเปิดไฟล์ (2026-11-04)

- **ที่มา**: ผู้ใช้ขอ — แบบเดียวกับโปรแกรม RAMBO ([ref-rambo.md](ref-rambo.md))
- **ทำ**: Core `PatternThumbnail` (ภาพย่อย + ตรวจเนื้อไฟล์), App `PatternBrowser` (ใช้ร่วมกันใน `PatternOpenWindow` สำหรับ Ctrl+O และ `UsbWindow` สำหรับ F5 — *ภายหลังลบ `UsbWindow` ดูหัวข้อถัดไป*), `AppSettings.LastOpenFolder`
- **การตัดสินใจ**: ทำหน้าต่างเองแทนการเพิ่มพรีวิวในหน้าต่างเปิดไฟล์ของ Windows (WPF เพิ่มได้ยาก) แต่มีปุ่มไปหน้าต่างของ Windows; ภาพโหลดเบื้องหลังทีละไฟล์ (USB ช้า) และทิ้งผลถ้าเปลี่ยนโฟลเดอร์ไปแล้ว; ตรวจเนื้อไฟล์เฉพาะไฟล์ที่**ไม่มีนามสกุล** (ไม่อ่านทุกไฟล์ในโฟลเดอร์ใหญ่); ไฟล์ > 64 MB ไม่ถอดภาพ; error ใดๆ ตอนถอดภาพ = ช่อง ⚠ ไม่ใช่ error ของโปรแกรม
- **ตรวจ**: เทสต์ 2 รายการ (ภาพย่อย, ตรวจเนื้อไฟล์); render หน้าต่างเปิดไฟล์นอกจอกับโฟลเดอร์ทดสอบ (MD Mode 1/2, ไฟล์ไม่มีนามสกุล, ไฟล์เสีย, PCX, BMP, ลายกว้าง 1,872) — ภาพและรายละเอียดถูกต้อง; **ยังไม่ได้ลองด้วยมือ** (คลิก/คีย์บอร์ด, USB จริง, หน้าต่าง F5)
- **กับดัก**: อย่าทดสอบ UI ด้วยการส่งปุ่มกดเข้าหน้าจอ — Windows ไม่ยอมให้สลับหน้าต่างมาหน้าสุด ปุ่มไปเข้าโปรแกรมอื่นแทน; ใช้ render นอกจอ (`RenderTargetBitmap`) แทน

### แผงเครื่องมือ, ขนาดแปรง, เอาบันทึก USB ออก (2026-11-04)

- **ที่มา**: ผู้ใช้ลองใช้แล้วขอ 3 ข้อ
- **แผงซ้ายตามเครื่องมือ**: `MainWindow.ShowToolOptions` (เรียกใน `SelectTool`) — `BrushGroup` เฉพาะดินสอ/ยางลบ/Dither (ตรงกับที่ `PatternCanvas` ใช้ `BrushSize`), `DitherGroup` เฉพาะ Dither, `ToolHelpGroup` แสดง `ToolHint`
- **ขนาดแปรง**: ช่องพิมพ์ 1–`MaxBrushSize` (99) + − / +; `[ ]` ทีละ 1 (เดิมกระโดด 1/3/5/7); `Editor.BrushReach` ทำให้ขนาดคู่ได้ N×N จริง (เดิม `size/2` ทำให้ขนาด 2 ได้ 3×3) — กรอบใต้เมาส์ใช้ฟังก์ชันเดียวกัน; Enter/Esc คืนโฟกัสให้กระดาน เพราะ `OnKey` ไม่รับปุ่มลัดตอนโฟกัสอยู่ใน TextBox
- **USB**: ลบ `UsbWindow` ทั้งหน้าต่าง (ปุ่ม 🔌 USB, เมนู, F5, `AppSettings.LastUsbFolder`) — ผู้ใช้ขอ เพราะหน้าต่าง Ctrl+O มีรายการไดรฟ์ที่บอกว่าไดรฟ์ไหนเป็น USB อยู่แล้ว; กฎชื่อไฟล์ ≤ 11 ตัว ASCII ที่เคยบังคับในหน้าต่าง USB ย้ายมาเป็นคำเตือนใน `Save` เมื่อปลายทางเป็นไดรฟ์ถอดได้ — หมายเหตุ: โค้ดเดิมของปุ่ม USB ก็เรียก Pre-flight (`SaveMachineFile` → `RunPreflight`) ผู้ใช้รายงานว่าไม่ขึ้นเตือน แต่ยังไม่ได้หาสาเหตุ เพราะเอาปุ่มออกแล้ว
- **ตรวจ**: build + เทสต์ 23 passed; render หน้าต่างหลักนอกจอ (ดินสอ + แปรง 12, Dither + 5, สี่เหลี่ยม; ไม่มีปุ่ม USB แล้ว) — **ยังไม่ได้ลองพิมพ์ในช่องด้วยมือ**

### ธีมมืด + จัดหน้าจอใหม่ (2026-11-04)

- **ที่มา**: ผู้ใช้ขอ UX/UI แบบโปรแกรมวาดรายใหญ่ เลือกธีมมืด — แผน 5 ขั้นอยู่ใน [TODO.md](../TODO.md) ระยะ 5 (ทำแล้วขั้น 1–2 และหน้าต่างย่อยเปลี่ยนสีแล้ว)
- **ชุดหน้าตา**: สีอยู่ใน `Theme.cs` ที่เดียว (`App.xaml` อ้างด้วย `<x:Static x:Key=... Member="local:Theme.X"/>`); `App.xaml` มีสไตล์ของทุก control ที่ใช้ — ปุ่มใช้ชั้น `Hover`/`Pressed` โปร่งแสงทับสีพื้น จึงใช้ template เดียวได้กับทุกสี (เช่นปุ่ม K/T ของ F3); ทับ `SystemColors.*BrushKey` ด้วย เพราะ template ในตัวของ WPF บางส่วนยังอ่านสีระบบ; key `ClassicWindow` เปลี่ยนชื่อเป็น `AppWindow`; `App.OnStartup` ลงทะเบียนให้ทุกหน้าต่างใช้แถบชื่อมืด (`DwmSetWindowAttribute` 20/19)
- **ไอคอน**: วาดเป็น Path เองใน `Icons.cs` แทนฟอนต์ไอคอนของ Windows (ไม่แน่ใจว่าทุกเครื่องมีตัวเดียวกัน) — สีผูกกับ `TextElement.Foreground` ของปุ่ม จึงเปลี่ยนตาม hover/เลือก
- **หน้าจอ**: แถบไอคอนเครื่องมือ (`ToolGrid`, ตาราง `Tools` มีชื่อไอคอนและเส้นแบ่งกลุ่ม), แถบตัวเลือก (`BrushOptions`, `DitherOptions`, `ChkWrap`, `ToolHelpText`), แผงขวา `RightDock` (Expander: `PreviewPanel`, สีด้าย, `InfoGrid`, มุมมอง) แทนหน้าต่างพรีวิวลอย (ลบโค้ดลากหน้าต่าง), แถบสถานะ (`SavedState`, `ZoomSlider` ซิงก์ผ่าน `UpdateZoomUi`); เมนู "หน้าต่างพรีวิว" → "แผงด้านขวา" (`MenuPanels`); พรีวิวไม่วาดใหม่ตอนพับอยู่
- **ไม่ได้แตะ**: การวาด, คีย์ลัด, การบันทึก, codec — คำสั่งทุกอย่างเดิมยังอยู่ที่เดิมในเมนู
- **ตรวจ**: build 0 warning, เทสต์ 23 passed; render นอกจอผ่าน `App.InitializeComponent()` จริง: หน้าจอหลัก (ดินสอ, Dither, สี่เหลี่ยม), เมนู drop-down, F2, F3, Pre-flight, เปิดไฟล์, ชื่อในเครื่อง — อ่านออกครบ — **ยังไม่ได้ลองด้วยมือ** (hover, popup จริง, หน้าต่างแคบ, DPI สูง); MessageBox ยังเป็นสีสว่างของ Windows

### ลวดลายสำหรับเทสี + ยุบแถบเครื่องมือ (2026-11-04)

- **ที่มา**: ผู้ใช้ขอ — บันทึกส่วนที่เลือกเป็นลวดลายหลายแบบ แสดงเป็นภาพย่อยที่แถบด้านบน แล้วเทสีเป็นลวดลาย; และรวมเครื่องมือที่ซ้ำกัน (เช่น สี่เหลี่ยมขอบ/ทึบ)
- **Core** (`PatternTile.cs`): `PatternTile` (ชื่อ, ขนาด, รหัสเข็ม; `At(x, y)` วนซ้ำจากจุด 0,0 ของลาย เทหลายครั้งจึงต่อกันพอดี), `TileFill.Region` (พื้นที่ติดกันแบบ 4 ทิศ ข้ามขอบเมื่อวาดทะลุขอบ หรือทุกจุดสีเดียวกัน) + `Apply` + `WouldChange`, `PatternTileLibrary` (`fill-patterns.json` ใน LocalAppData, temp+move, ข้ามรายการเสีย, สูงสุด 60 แบบ / 256×256) — เทสต์ 4 รายการ
- **Editor**: `FloodFill` + `ReplaceAll` → `FillAt(x, y, contiguous)` ตัวเดียว ใช้ `ActiveCode` หรือ `FillTile`; undo เฉพาะเมื่อมีจุดเปลี่ยนจริง; `SelectionAsTile`
- **UI**: แถบลวดลายอยู่ขวาของแถบตัวเลือก (`TileStrip` ใน `TileScroll` ซ่อน scroll bar, เลื่อนด้วยล้อเมาส์), ปุ่ม + (`OnSaveSelectionAsTile` — ไม่มีส่วนที่เลือกจะสลับไปเครื่องมือเลือกบล็อกและบอกวิธี), คลิกขวา = เปลี่ยนชื่อ (`TextDialog`) / ลบ; ตัวเลือกเทสี "สีวาด / ลวดลาย" + "เฉพาะพื้นที่ติดกัน" (ไม่ติ๊ก = `Tool.Replace`)
- **แถบเครื่องมือ**: `ToolGroups` — ปุ่มเดียวต่อกลุ่ม (Rect+RectFill, Ellipse+EllipseFill, Fill+Replace) ปุ่มแสดงไอคอนแบบที่ใช้ล่าสุด (`lastVariant`), แถบตัวเลือกสลับแบบ (`ShapeOptions`, `FillOptions`); enum `Tool` และปุ่มลัดไม่เปลี่ยน; `selectingTool` กันการเรียก `SelectTool` ซ้อนตอนตั้ง `IsChecked`
- **ตรวจ**: เทสต์ 27 passed; render นอกจอ: บันทึก 3 ลวดลายจากส่วนที่เลือก → แถบแสดงภาพย่อย → เทลวดลาย 8×8 ลงพื้นที่ 148 เข็มถูกต้อง, ปุ่มสี่เหลี่ยมทึบ/ขอบ — **ยังไม่ได้ลองด้วยมือ** (คลิกขวา, ล้อเมาส์, tooltip ภาพใหญ่)

### งานที่ทำได้โดยไม่ต้องรอเครื่องทอ (2026-11-05)

- **ที่มา**: ผู้ใช้ยังเอาไฟล์เข้าเครื่องทอไม่ได้ ให้ทำส่วนที่ทำได้ก่อน
- **`Editor` ย้ายไป Core** (`git mv`, namespace `NtcWT.Core`) + เทสต์ 8 รายการ → รวม 35 passed
- **Undo ค่าเครื่อง**: ขั้น undo เก็บ `MdSettings.Clone()` คู่กับลาย; `Editor.ChangeSettings(apply, w, h)` = 1 ขั้น (F2 ที่เปลี่ยนทั้งค่าและขนาดย้อนพร้อมกัน); `Resize(…, undoStep: false)` สำหรับใช้ข้างใน
- **ลวดลายในรูปทรงทึบ/ส่วนที่เลือก**: `Rect`/`EllipseBox`/`DiamondBox` รับ `PatternTile?` (เฉพาะส่วนทึบ ขอบยังเป็นสีวาด), `FillSelection(code, usePattern)`; แถบตัวเลือก "เติมด้วย" (`FillSourceOptions`) ใช้ร่วมกันกับเทสี, เครื่องมือเลือกบล็อกมีปุ่ม "เติมส่วนที่เลือก" / "บันทึกเป็นลวดลาย"; คลิกลวดลายตอนใช้เครื่องมือที่เติมพื้นที่ได้จะไม่เปลี่ยนเครื่องมือ
- **หน้าแรก** (`HomeScreen`): แสดงเมื่อเปิดโปรแกรมด้วยลายตัวอย่าง (ไม่ได้เปิดไฟล์/กู้งาน), ซ่อนเองเมื่อมีเอกสารใหม่ (`editor.DesignReplaced`), Esc = ไปกระดาน
- **บั๊กที่เจอระหว่างทำ (แก้แล้ว)**: `PatternBrowser.TileBack` เป็นแปรงที่ไม่ freeze — หน้าแรกเรียก `PatternBrowser.Thumbnail` บน background thread ก่อน ทำให้แปรงเป็นของ thread นั้น แล้วเปิด Ctrl+O = error "different thread"; แก้โดยใช้ `Theme.Back` (frozen) และ freeze pen ที่ใช้ร่วมใน `RulerControl`/`PreviewPane` ด้วย — **กฎ: Freezable ที่เป็น static ต้อง Freeze เสมอ**
- **อื่นๆ**: `Msg.Show` (กล่องข้อความมืด, Enter/Esc, Ctrl+C), `ShowToast`, จำหน้าต่าง/แผง (`RestoreLayout`/`SaveLayout` — ตำแหน่งที่จอถูกถอดไปแล้วจะไม่ใช้), เวอร์ชัน 1.1.0 (`Theme.Version`)
- **ตรวจ**: เทสต์ 35 passed; render นอกจอ: หน้าแรก, สี่เหลี่ยมทึบลวดลาย, แจ้งเตือน, กล่องข้อความ, F2/F3/F4/เปิดไฟล์ หลังหน้าแรก (ไม่ error แล้ว) — **ยังไม่ได้ลองด้วยมือ**

### แก้จากรีวิว 1.4.1: ย้าย / ย่อ-ขยาย / วาง (2026-11-06, 1.4.2)

- **ที่มา**: รีวิวโค้ดของ 1.4.1 (อ่านโค้ด ไม่ได้มาจากผู้ใช้แจ้ง)
- **บั๊ก 1 — ย้ายแล้วคลิปบอร์ดถูกแทน**: `Stamp` ตั้งคลิปบอร์ดทุกครั้ง → Ctrl+C แล้วลากย้ายส่วนอื่น Ctrl+V ได้ส่วนที่ย้าย; แก้: `Stamp(..., setClipboard)` — ย้ายส่ง `false` (วาง/นำเข้ายังตั้งคลิปบอร์ดเหมือนเดิม)
- **บั๊ก 2 — Esc ยกเลิกการย้ายทิ้ง "รู" ไว้ใน redo**: เดิมยกเลิกด้วย `Undo()` ซึ่งเก็บสภาพตอนยกบล็อก (ที่เดิมเป็นสีลบ) ไว้ใน redo และตั้งสถานะยังไม่บันทึก; แก้: `Editor.CancelLift()` — คืนลาย ส่วนที่เลือก `Dirty` และ redo เดิม ไม่เหลือขั้น undo/redo; ใช้ได้เฉพาะเมื่อไม่มีอะไรเปลี่ยนลายหลังยก (`LiftState` จำ list + จำนวน undo; `PushUndo`/`Undo`/`Redo`/สลับเอกสาร/เปิดไฟล์/`Stamp(undoStep:false)` ล้าง)
- **บั๊ก 3 — Delete ระหว่างลากย้าย**: `LiftSelection` ไม่ล้างส่วนที่เลือก Delete จึงลบที่เดิม + เพิ่มขั้น undo กลางการย้าย; แก้: ยกแล้ว `Selection = null` (Delete/เติม/คัดลอกไม่มีอะไรให้ทำ)
- **บั๊ก 4 — เมาส์ค้างกับกระดาน**: `OnDesignReplaced` ล้างสถานะลากจุดจับ/รอย้าย/ลากย้าย แต่ไม่ปล่อย mouse capture; แก้: ปล่อยเมื่อสถานะที่ถือเมาส์ถูกล้าง + ล้าง `floatingCancelled`/`floatingDrag`; เพิ่ม `OnLostMouseCapture` (Alt+Tab, หน้าต่างอื่นเด้งขึ้นระหว่างลาก): ย้าย = ยกเลิกกลับที่เดิม, ย่อ-ขยาย = ยกเลิก, เส้นที่กำลังวาด = เก็บไว้เหมือนปล่อยปุ่ม, เลื่อนจอ = จบ — ทุกทางที่โค้ดปล่อยเมาส์เองล้างสถานะก่อน `ReleaseMouseCapture` จึงไม่ซ้ำ
- **UX**: ส่วนที่เลือกเล็กบนจอ (กว้างหรือสูง < 32 px) แสดงเฉพาะจุดจับมุม และจับได้จากด้านนอกกรอบ — กดข้างในเป็นการย้ายเสมอ (`SmallOnScreen`); ลากจุดจับไปที่ขอบจอ จอเลื่อนตาม (`edgeTimer` + `ViewMoved` คำนวณ `resizeTo` ใหม่)
- **ตรวจ**: เทสต์ 45 passed (+1: คลิปบอร์ดหลังย้าย, ไม่มีส่วนที่เลือกตอนยก, `CancelLift` ไม่ทิ้งร่องรอย/redo เดิมยังอยู่); build ไม่มี warning — **ส่วนเมาส์ (capture, จุดจับเล็ก, ขอบจอตอนย่อ-ขยาย) ยังไม่ได้ลองด้วยเมาส์จริง**

### วางแบบติดเมาส์ + ย้ายส่วนที่เลือก (2026-11-06, 1.4.1)

- **ที่มา**: ผู้ใช้แจ้งว่า Ctrl+V วางไปเฉยๆ ทันที — ต้องการให้ส่วนที่วางยังเป็นส่วนที่เลือก และเลือก/ย้ายตำแหน่งได้
- **ทำ**: โหมดบล็อกลอยของ `PatternCanvas` (เดิมใช้กับนำเข้ารูป) ใช้ร่วมกับวางและย้าย — เพิ่มจุดจับ (`grabX/Y`), โหมดลาก (`floatingDrag`: วางตอนปล่อยปุ่ม), `floatingCancelled`; `PlaceFloating` เขียนด้วย `Editor.Stamp` (ซึ่งตั้งส่วนที่เลือกเป็นบล็อกที่วาง); ย้าย = `pendingMove` ตอนกดในกรอบ → `StartMove` ยกบล็อก (`Editor.LiftSelection`) เมื่อเมาส์ขยับจริง → วางด้วย `Stamp(undoStep:false)` จึงเป็น undo เดียว, ยกเลิก = `Editor.Undo()` + คืนส่วนที่เลือก; `OnPaste` สลับเป็นเครื่องมือเลือกบล็อกแล้วเริ่มบล็อกลอยจับที่กลาง; `Editor.Clipboard` (อ่านได้)
- **ตรวจ**: เทสต์ 44 passed (+1 ย้าย = undo เดียว); ขับขั้นตอนเดียวกับเมาส์นอกจอ: คัดลอก 8×8 → วาง → วางที่ (40,40) ข้อมูลตรง + เป็นส่วนที่เลือก → ย้ายไป (50,45) ข้อมูลตรง ที่เดิมเป็นสีลบ → Ctrl+Z ครั้งเดียวกลับที่ (40,40) — **ยังไม่ได้ลองด้วยเมาส์จริง**

### ย่อ-ขยายส่วนที่เลือก, เคอร์เซอร์มือ, แถบลวดลายเฉพาะเทสี (2026-11-06, 1.4.0)

- **ที่มา**: 3 ข้อที่ผู้ใช้จดไว้เมื่อ 2026-11-05 ([TODO.md](../TODO.md))
- **ย่อ-ขยาย**: `Editor.ResizeSelection(target)` (Core + เทสต์) — สุ่มเข็มใกล้สุด, ที่เดิมเป็น `EraseCode`, ตัดที่ขอบลาย, 1 ขั้น undo; `PatternCanvas`: จุดจับ 8 จุด (`HandlePoints`/`HitHandle`, เคอร์เซอร์ลูกศรปรับขนาด), ลาก = กรอบเส้นประสีฟ้าแสดงขนาดใหม่ (`ResizedRect`, Shift ที่มุมคงสัดส่วน), ปล่อย = ย่อ-ขยาย, `CancelPlacement` ยกเลิกได้; ปุ่ม "ย่อ-ขยาย..." (`OnResizeSelection` + `SizeDialog`) — undo ล้างส่วนที่เลือก (พฤติกรรมเดิมของ `SetDesign`)
- **เคอร์เซอร์**: `HandCursors.Open/Closed` — วาด geometry → `RenderTargetBitmap` → .cur (BMP 32-bit + alpha) ใน `MemoryStream`; `PatternCanvas.IdleCursor` (แบมือเมื่อ Space/เครื่องมือเลื่อนจอ), กำมือระหว่าง `panning`
- **แถบลวดลาย**: `TileBar` (XAML) + `UpdateTileBarVisibility` เรียกจาก `ShowToolOptions` และ `ApplyFillSource`
- **ตรวจ**: เทสต์ 43 passed (+1); render นอกจอ: แถบตัวเลือกดินสอไม่มีแถบลวดลาย/เทสีมี, จุดจับ 8 จุดบนส่วนที่เลือก, ภาพเคอร์เซอร์ขยาย 4 เท่า — **การลากจุดจับและเคอร์เซอร์จริงยังไม่ได้ลอง** (ส่งเมาส์นอกจอไม่ได้)

### รูปที่นำเข้าติดกับเมาส์ (2026-11-05, 1.3.2)

- **ที่มา**: ผู้ใช้ขอเลือกจุดวางเองด้วยเมาส์ แทนการวางที่มุมจออัตโนมัติ
- **ทำ**: `PatternCanvas` มีโหมดรูปลอย (`floating`, `floatX/Y`, `BeginPlacePicture`) — `Render` แสดงรูปทับเฉพาะในขอบลาย (`FloatingCode`, ไม่แตะ `Editor`), กรอบเส้นประแสดงขนาดเต็มรวมส่วนที่จะเกินขอบ; คลิกซ้าย (ก่อนเช็กเครื่องมือ/เลื่อนจอ) = `Editor.Stamp`; `CancelPlacement` (Esc/คลิกขวา/เปลี่ยนเครื่องมือ/สลับแท็บ) และ `OnDesignReplaced` ยกเลิกรูปลอย; ตำแหน่งตามเมาส์ทั้งตอนขยับ, ลากเลื่อนจอ, ซูม และเลื่อนที่ขอบจอ
- **ตรวจ**: render นอกจอ — รูปลอยที่ (10,20) แสดงถูก ลายไม่เปลี่ยนจนกว่าจะคลิก, Esc ยกเลิกได้; เทสต์ 42 passed — **การคลิกวางจริงยังไม่ได้ลอง** (ทดสอบนอกจอส่งเมาส์ไม่ได้; ส่วนเขียนลายใช้ `Stamp` ที่มีเทสต์)

### นำเข้ารูป = วางขนาดจริงลงในลาย (2026-11-05, 1.3.1)

- **ที่มา**: ผู้ใช้แจ้งว่านำเข้ารูปแล้วลายถูกปรับให้เท่ารูป — ต้องการให้นำเข้าได้ขนาดจริงและลายขนาดเท่าเดิม; การได้ลายเท่ารูปให้เป็นการ "เปิด"
- **ทำ**: `Editor.Stamp(picture, keep, x, y)` (Core + เทสต์) — ตัดที่ขอบเสมอ (ไม่วนทะลุขอบแม้ `WrapAround`), `keep` = พิกเซลที่ alpha ≥ 128, 1 ขั้น undo, ตั้ง Selection + คลิปบอร์ด; `OnImportImage` ถอดรูป (`DecodePicture` ใช้ร่วมกับ `OpenPath`) → `ImportImageDialog(placeOn: …)` (ขนาดล็อกเท่ารูป, ซ่อนเกลี่ยภาพ/พอดีเข็ม, บอกตำแหน่งและส่วนที่จะถูกตัด) → `FromBgra` ขนาดจริง → `Stamp` ที่มุมซ้ายบนของจอ (`canvas.CamX/CamY` บีบให้อยู่ในลาย); การ์ดหน้าแรกเปลี่ยนเป็น "เปิดรูปภาพเป็นลาย" (`OnOpenImage`) เพราะหน้าแรกไม่มีลายให้นำเข้าใส่
- **ตรวจ**: เทสต์ 42 passed (+1 Stamp); render นอกจอ: รูป 100×60 ลง ARGYLE 64×64 ที่ (10,20) → ลายยัง 64×64, เขียน 2,376 เข็ม, ส่วนที่เลือก 54×44 — **ยังไม่ได้ลองด้วยมือ**
- **กับดักของตัวทดสอบ**: harness ชื่อโปรเซสไม่ใช่ NtcWT → `IsProgramRunning` มองว่าโปรแกรมจริงที่เปิดอยู่ไม่ได้ทำงาน และรับ session ของผู้ใช้ไป — ต้องสำรอง/คืน `%LOCALAPPDATA%\NtcWT` ทุกครั้งที่รัน harness

### ซูมย่อลายกว้าง + นำเข้ารูปภาพ (2026-11-05, 1.3.0)

- **อาการที่ผู้ใช้แจ้ง**: สร้างลายกว้าง 5000 แต่เห็นแค่ถึงประมาณ 3500 — ไม่ใช่ขนาดถูกตัด (`Editor.Resize`/กล่องขนาด รับ 16,384 × 65,535) แต่ `PatternCanvas.Zoom` เป็น int ต่ำสุด 1 px ต่อเข็ม `FitView` จึงได้ 1 แล้วจัดกลาง → เห็นเฉพาะช่วงกลางที่จอกว้างพอ
- **แก้**: `Zoom` เป็น double; `ZoomLevels` (1/16 … 40) ใช้กับ +/−, ล้อเมาส์ (`ZoomBy`), แถบซูม (index ของ `ZoomLevels`) และ `FitView`; ต่ำกว่า 1 วาดด้วย `RenderZoomedOut` (1 จุด = เข็มแรกของ n×n, ไม่มีเส้นตาราง, ขอบลาย/รอยต่อยังแสดง); ไม้บรรทัดเพิ่มระยะตัวเลข 200/500/1000/2000; มุมมองต่อแท็บ/ใน session เก็บซูมเป็น double (ไฟล์ session เก่าที่เป็นตัวเลขเต็มอ่านได้)
- **นำเข้ารูป**: `OnImportImage` (Ctrl+I, ปุ่มแถบบน, การ์ดหน้าแรก) → หน้าต่าง Windows กรองเฉพาะรูป → `OpenPath` (กล่องนำเข้าเดิม); `ImportImageDialog` รับพิกเซลรูปเพิ่มเพื่อแสดงตัวอย่างสด (คำนวณที่ ≤ 300×300 แล้วขยายทีละเข็ม, หน่วง 250 ms หลังแก้ค่า); `AppSettings.LastImageFolder`
- **ตรวจ**: เทสต์ 41 passed; render นอกจอ: ลาย 5000×400 พอดีจอที่ 1 px ต่อ 6 เข็ม เห็นครบ 0–5000, กล่องนำเข้าพร้อมตัวอย่าง (สำรอง/คืนข้อมูล LocalAppData รวม session ของผู้ใช้) — **ยังไม่ได้ลองด้วยมือ**

### แท็บงาน + เปิดงานล่าสุด/กันไฟดับ (2026-11-05, 1.2.0)

- **ที่มา**: ผู้ใช้ขอ — ทำงานใหม่คู่กันโดยไม่ต้องปิดงานเก่า, กันงานหายตอนไฟดับ, เปิดโปรแกรมแล้วได้งานล่าสุด
- **Editor** (Core): `Editor.DocumentState` (ลาย, ไฟล์, Dirty, ชื่อในเครื่อง, ส่วนที่เลือก, undo/redo ของตัวเอง) + `SwitchTo(next)` คืนเอกสารเดิม; `NewDocument(...)` — editor ตัวเดียว สลับเอกสาร (เครื่องมือ/สี/แปรงใช้ร่วมทุกแท็บ) จึงไม่ต้องสร้าง canvas/panel ใหม่ต่อแท็บ
- **UI** (`MainWindow.Tabs.cs`): `DocTab` (Stored = เอกสารเมื่ออยู่เบื้องหลัง, มุมมอง, Version/SavedVersion, Pristine); `PrepareNewTab()` เรียกก่อน `ReplaceDocument` ทุกที่ที่เปิดเอกสารใหม่ (หลังกล่องถาม เพื่อไม่ให้เกิดแท็บว่างเมื่อกดยกเลิก) — แท็บลายตัวอย่างตอนเปิดโปรแกรมที่ยังไม่ได้แตะถูกใช้แทน; `ActivateTabFor(path)` กันเปิดซ้ำ; ปิดแท็บสุดท้าย = ลายตัวอย่าง + หน้าแรก; เอา `ConfirmDiscard` ออกจาก เปิด/ใหม่/ตัวอย่าง/ล่าสุด/ลากวาง (ไม่ทิ้งงานแล้ว) เหลือที่ปิดแท็บ
- **ตรวจ**: เทสต์ 41 passed (+3); รันจริงนอกจอ (`scratchpad\tabshot`) โดยสำรอง/คืนข้อมูลใน LocalAppData: เปิด 3 ไฟล์ + แก้ → ปิด → เปิดใหม่ 3 แท็บ งานที่แก้อยู่ครบ, แท็บที่ใช้อยู่ตรง → แก้ต่อ → kill (Environment.Exit) หลัง 13 วินาที → เปิดใหม่ได้งานล่าสุด — **ยังไม่ได้ลองด้วยมือ/ถอดปลั๊กจริง**
- **ข้อจำกัด**: ดับเบิลคลิกไฟล์ตอนโปรแกรมเปิดอยู่ = หน้าต่างที่ 2 (ยังไม่มีการส่งไฟล์เข้าหน้าต่างเดิม); Undo ไม่ข้ามการปิดโปรแกรม; ลายใหญ่มากที่ยังไม่บันทึก (เช่น 1,872×1,000) เขียน JSON ~2.5 MB ต่อครั้งที่มีการแก้

### รีวิวทั้งโปรเจกต์ (2026-11-05, ผู้ใช้ขอ "ลองตรวจสอบ")

ก่อนแก้: build 0 warning, เทสต์ 35 passed / 1 skipped (ไม่มีไฟล์ตัวอย่าง) — เครื่องนี้ไม่มี SDK จึงติดตั้ง .NET SDK 8.0.427 ใหม่ที่ `%LOCALAPPDATA%\Microsoft\dotnet` (รันโปรแกรม debug ต้องตั้ง `DOTNET_ROOT` เป็นโฟลเดอร์นั้น เพราะ `C:\Program Files\dotnet` มีแค่ runtime 9)
เขียนเทสต์ให้ล้มก่อนทุกข้อ แล้วจึงแก้:

1. **ลายใหม่ได้วันที่ผิด**: `SaveMachineFile` ประทับวันที่เฉพาะ `Dirty && RawDate8 != null` → ลายใหม่ (F-ลายใหม่แล้วบันทึกทันที, ลายตัวอย่าง, นำเข้ารูป) ได้ `DateCode` ค้างจากไฟล์ที่เปิดก่อนหน้า (`CloneForNewDesign` ไม่ล้าง) หรือค่าตายตัว 2026-10-22 — แก้: `MdSettings.NeedsDateStamp(dirty)` = `dirty || RawDate8 == null`; ไฟล์ที่เปิดมาแล้วไม่แก้ยังเก็บวันที่เดิม (byte-identical ไม่เปลี่ยน)
2. **ไฟล์ .MD เสีย = error ไม่คาดไว้**: header ขนาด 65535×65536 → `width * height` ล้น int (`OverflowException`) หรือจองหน่วยความจำเป็น GB ก่อนจะรู้ว่าไฟล์เสีย (หน้าต่างเปิดไฟล์ถอดภาพย่อยทุกไฟล์ในโฟลเดอร์); Mode 1 ที่ logical width > ความกว้างที่เก็บ → `IndexOutOfRangeException` — แก้: `DecodeFile` ปฏิเสธ width 0 และขนาดที่ payload สร้างไม่ได้ (token ยาวสุด 4 ไบต์ = 65,535 ช่อง), `LoadLogicalDesign` Mode 1 อ่านไม่เกินแถวที่เก็บ (ตกไป RawRows ตามกลไกเดิม) — **ไม่เปลี่ยนการเขียนไฟล์**
3. **PCX ที่ขนาดใน header เสีย** → `OverflowException` — แก้: `DecodePcx` ตรวจขนาด 1..16384 × 1..65535 (เท่ากับ `Editor.Resize`)
4. **ไฟล์ลายที่ไม่มีนามสกุล**: หน้าต่างเปิดไฟล์แสดงภาพย่อย (ตรวจจากเนื้อไฟล์) แต่ `OpenPath` ส่งไปตัวนำเข้ารูป → "เปิดไม่ได้" — แก้: ใช้กฎเดียวกัน (`LooksLikePattern`) ใน `OpenPath`; รูปเสียที่ WIC โยน `COMException`/รูปใหญ่ล้น buffer แสดงเป็น "เปิดไม่ได้" แทน error ไม่คาดไว้
5. **เพิ่ม `--screenshot <file.png>`** (`MainWindow.Screenshot.cs`): เปิดตามปกติขนาดคงที่ 1440×900, รอ ~120 เฟรม, บันทึกภาพหน้าต่างเป็น PNG แล้วปิด (exit 0/1) — ไม่ถามกู้งาน, ไม่ใช้/ไม่เขียนทับ layout ที่ผู้ใช้บันทึกไว้ ใช้สำหรับตรวจอัตโนมัติหลัง build

ตรวจ: เทสต์ 38 passed, 0 failed, 1 skipped; build 0 warning; `NtcWT.exe --screenshot shots\now.png` ได้ภาพหน้าแรกครบ
ข้อสังเกตที่ยังไม่แก้ (เล็ก): Validator ถือว่าเกิน 65,535 แถวเป็น error แต่ header รับได้ 65,536 (เข้มกว่า ไม่อันตราย); ลายตัวอย่าง Mode 2 รับ mask/c_table จากไฟล์ก่อนหน้าไปเขียนใน header (Mode 2 ไม่ใช้ค่าเหล่านี้ในการคอมไพล์ แต่ยังไม่ได้ยืนยันกับเครื่องว่าไม่สนใจ)

ยังไม่ได้แก้ (เล็กน้อย): ไม้บรรทัดนับเลขหลังรอยต่อแปลก (เช่นกว้าง 48: …40, [0], 2, 12…) และทำเส้นรอยต่อเฉพาะรอยแรก; % ซูมคิดจากฐาน 12 px

**การจัดโครงสร้าง**: ลบ `webapp/`, `tools/` (LibreSprite/Aseprite extension, Python exporter, LibreSprite native fork), `desktop_server.py`, launcher `.bat`; ย้าย `windows-app/*` ขึ้น root และ `reverse-engineering/` → `docs/`

**ย้าย repo ขึ้นหนึ่งระดับ** (หลัง `f572c3e`): repo root คือโฟลเดอร์ `Drawing(PaiLung NtcWT)` ทั้งโฟลเดอร์ (เดิมเป็นโฟลเดอร์ย่อย `NtcWT`) ไฟล์ vendor (`PaiLung NtcWT/`, `Instructions.pdf`), ผลทดสอบเก่า (`output/`), หลักฐาน REA ดิบใน `docs/` และ `.local/` อยู่ในโฟลเดอร์เดียวกันแต่ git ignore ไว้ — ดู [UPLOAD-POLICY.md](UPLOAD-POLICY.md)

---

## 7. สิ่งที่ยังไม่ได้ยืนยัน (สำคัญ)

- **ยังไม่เคยโหลดไฟล์ที่โปรแกรมนี้สร้างเข้าเครื่องทอจริงเลย** — byte-identical กับไฟล์เดิมยืนยันแล้ว แต่ไฟล์ลายใหม่ (โดยเฉพาะ Mode 3, Knit Tran 2, SLV, หลายขนาด) ยังไม่ผ่านเครื่องจริง
- **ไฟล์ `.WAC` จริงไม่มีตัวอย่าง** — ไฟล์ใน `WAC\` เป็น `.MD` ทั้งหมด; การส่งออก `.WAC` (prefix `"@HDR  3J"`) มาจากโค้ดเก่า ยังไม่ได้พิสูจน์
- RawRows ที่ถูก **ปรับขนาด**: ค่า logical width/height ใน header เดาจากขนาดใหม่ (`PatternFile.CompileRawRows`) ยังไม่มีไฟล์จริงยืนยัน
- การบันทึกลง USB จริง (บันทึกเป็น → ไดรฟ์ USB), การขยับเมาส์เฉยๆ ระหว่างวางรูปทรง, การเลื่อนจอที่ขอบระหว่างวางรูปทรง — ยังไม่ได้ลองด้วยมือ

## 7.1 บั๊กที่รู้แล้ว

### ส่วนที่เลือกค้างหลังบันทึกเป็นลวดลาย (ผู้ใช้แจ้ง 2026-11-04 — แก้แล้ว 2026-11-05)

- **อาการ**: เลือกพื้นที่ด้วยเครื่องมือเลือกบล็อก → กด + บันทึกเป็นลวดลาย → กรอบส่วนที่เลือกยังค้างบนกระดาน และเลือกพื้นที่ใหม่เพื่อสร้างลวดลายแบบถัดไปไม่ได้
- **สาเหตุที่พบในโค้ด** (ทำซ้ำด้วยการเรียกขั้นตอนเลือกพื้นที่จริงของ `PatternCanvas` นอกจอ ไม่ใช่การคลิกจริง):
  1. `OnSaveSelectionAsTile` ไม่ล้าง `editor.Selection` และไม่คืนโฟกัสให้กระดาน — กรอบเก่าค้างอยู่
  2. ถ้ากด + ตอนการเลือกยังรอมุมที่สอง (`canvas.Anchor` ค้าง) ส่วนที่เลือกยังตามเมาส์ และคลิกถัดไปบนกระดานเป็นการจบการเลือกเก่า (`CommitPlacement`) ไม่ใช่เริ่มใหม่
  3. `CommitPlacement` ของเครื่องมือเลือกบล็อกใช้ขนาดจาก mouse-move ครั้งล่าสุด ไม่ใช่จากจุดที่คลิก — คลิกมุมที่สองโดยไม่มี mouse-move ก่อนได้ส่วนที่เลือกผิดขนาด (การเรียกแบบนี้ได้ลวดลาย 1×1 ทุกแบบ)
- **แก้**: (1) หลังบันทึกล้างส่วนที่เลือก, คงเครื่องมือเลือกบล็อก, `canvas.Focus()`; (2) กด + ขณะยังรอมุมที่สอง = ไม่บันทึก และบอกให้คลิกมุมที่สองก่อน; (3) `CommitPlacement` สร้าง `Selection` จากมุมแรกกับจุดที่คลิก
- **ตรวจ**: เรียกขั้นตอนเลือกพื้นที่ 3 รอบติดกัน (8×8, 32×32, 4×4) + กด + ก่อนมุมที่สอง → ได้ 3 ลวดลายขนาดถูก, ไม่มีส่วนที่เลือกค้างหลังบันทึก, กดก่อนมุมที่สองถูกปฏิเสธ; เทสต์ 27 passed — **ยังไม่ได้ลองด้วยการคลิกจริง**

## 8. ข้อจำกัดที่รู้อยู่ (ยังไม่ใช่บั๊กที่ต้องแก้ทันที)

- คลิปบอร์ดคัดลอก/วางเป็นของภายในโปรแกรม ไม่ใช่ Windows clipboard
- คอมไพล์อัตโนมัติเฉพาะลาย ≤ 400,000 ช่อง (`MainWindow.AutoCompileMaxCells`) ลายใหญ่กว่านั้นคอมไพล์ตอนบันทึก
- `App.OnUnhandled` จับ exception ทุกตัว (เขียน log + สำรองงานแล้ว) แล้วให้ใช้ต่อ — สถานะโปรแกรมหลัง error อาจไม่สมบูรณ์
- เกณฑ์ "ด้ายลอยยาว" ตายตัวที่ 16 เข็ม (`Validator.Validate(maxFloat)`) — ยังไม่มีที่ให้ผู้ใช้ปรับ และยังไม่ได้ถามโรงงานว่าเครื่อง/เส้นด้ายแต่ละแบบรับได้กี่เข็ม
- พิกัดในแถบสถานะเริ่มจาก 0

## 9. กับดักตอนพัฒนา/ทดสอบ

- เครื่องนี้ใช้ **แป้นพิมพ์ภาษาไทย** — ปุ่มลัดอ่านจาก `Key` (virtual key) จึงทำงานทั้งสองภาษา; ตัวเลขรับทั้ง KeyDown และ `PreviewTextInput` (`OnTextInput`) อย่าลบอันใดอันหนึ่ง
- ถ้าใช้เครื่องมือควบคุมหน้าจออัตโนมัติ: การขยับเมาส์โดยไม่กดปุ่ม **อาจไม่ส่ง mouse-move เข้า WPF** ทำให้ดูเหมือนรูปไม่ตามเมาส์ — ใช้ลากหรือ scroll ทดสอบแทน ไม่ใช่บั๊กของโปรแกรม
- `PatternCanvas` คำนวณเป็น **device pixel** (`Dpi`) — ระวังเวลาแก้การแปลงพิกัดเมาส์
- บรรทัดใหม่: repo ใช้ `* text=auto` — git จะเตือน LF→CRLF เป็นปกติ
- `dist/`, `bin/`, `obj/`, `*.exe` ถูก ignore — อย่า commit exe

## 10. งานต่อไป

> งานจากรีวิว 2026-11-11 และแผนเวอร์ชัน Linux อยู่ใน §11 ด้านล่าง (ใหม่กว่ารายการในหัวข้อนี้) — งานในหัวข้อนี้ที่ยังไม่เสร็จ (ระยะ 1 ทดสอบกับเครื่องทอจริง) ยังต้องทำเหมือนเดิม

แผนเต็มแบ่งเป็นระยะอยู่ใน [TODO.md](../TODO.md) (จัดใหม่ 2026-11-04) — สรุปลำดับ:
0. **เตรียมเครื่อง** — .NET 8 SDK + Git + ไฟล์ตัวอย่าง แล้วรันเทสต์ให้ได้ `0 failed, 0 skipped` (งานตรวจด้ายลอยยังไม่เคยรันเทสต์) ก่อนแก้โค้ดอื่น
1. **ทดสอบกับเครื่องทอจริง** (ทั้งลายใหม่และไฟล์ที่เปิดมาแก้) + ถามโรงงานเรื่องค่า TUCK ตั้งต้น, การนับเลขเข็ม, ด้ายลอยสูงสุด — ถ้าเครื่องปฏิเสธไฟล์ ให้เทียบ header กับไฟล์ต้นฉบับที่ใกล้เคียงที่สุดก่อนแก้ codec
2. **ความถูกต้อง/ความทนทาน** — เกณฑ์ด้ายลอยปรับได้, crash log + สำรองฉุกเฉิน, autosave แยกต่อหน้าต่าง, เรื่องเล็กที่ค้าง (ไม้บรรทัดหลังรอยต่อ, % ซูม)
3. **พรีวิวลายตอนเปิดไฟล์** (เสร็จแล้ว) — หน้าต่างเลือกลายของเราเอง (Ctrl+O, มีไดรฟ์ USB ในรายการ) ดูวิธีที่โปรแกรม RAMBO ทำใน [ref-rambo.md](ref-rambo.md)
4. **โครงสร้างโค้ด** — ย้าย `Editor` ไป Core + เทสต์, แยก `MainWindow`, undo ค่าเครื่อง, CI, เลขเวอร์ชัน

โปรแกรมอ้างอิงของ vendor อื่นอยู่ที่ `ref/<ชื่อ>/` บนเครื่องเดิมเท่านั้น (git ignore) — เอกสารของแต่ละตัว (`docs/ref-*.md`) บอก SHA-256 ของไฟล์ไว้ ถ้าเครื่องใหม่ไม่มีโฟลเดอร์ `ref/` ก็อ่านข้อค้นพบจากเอกสารได้เลย ไม่ต้องใช้ไฟล์โปรแกรม — ถ้าจะวิเคราะห์ binary ต่อ ต้องลง REA + Ghidra เองตาม [REA-SETUP.md](REA-SETUP.md) (ไม่มากับ repo)

กติกาเวลาแก้ codec: เพิ่มเทสต์ก่อน → รัน `tests/NtcWT.Tests` ต้องผ่านครบทั้ง 10 ไฟล์ตัวอย่าง → ถ้าต้องเปลี่ยนการเขียน header ต้องมีหลักฐานจากไฟล์ต้นฉบับหรือเอกสารใน `docs/` ไม่เดา

---

## 11. งานที่ต้องทำต่อ (รีวิว 2026-11-11 + แผนเวอร์ชัน Linux)

ที่มา: ผู้ใช้ขอ "รีวิวโปรเจคนี้ และหาสิ่งที่จะแก้ไข พร้อมวางแผนทำเวอร์ชั่น linux ด้วย" (2026-11-11)
**ความคืบหน้า 2026-11-11 (1.4.3):** ทำ A1–A9 (รวม A8) + `L0` (CI workflow) + `L1` + `L2.1`–`L2.3` (Core/App บน Windows) เสร็จแล้ว; ผู้ใช้เลือกเป้าหมาย **Linux Debian x64**, พฤติกรรมทั่วไป (A8 ล้าง `Dirty` เมื่อ Undo กลับจุดที่บันทึก, ใช้ Avalonia NuGet สร้าง `src/NtcWT.Desktop` คู่กับ WPF ก่อน, แพ็กเกจ `.tar.gz`/`.desktop` หรือมาตรฐานทั่วไป), และอนุมัติ bump version 1.4.3 + commit/push + เริ่ม L3 (`NtcWT.Desktop`)

### 11.0 สถานะล่าสุด และสิ่งที่ตรวจแล้ว/ยังไม่ได้ตรวจ

| เรื่อง | ผล | ตรวจอย่างไร |
|---|---|---|
| ชุดทดสอบ Windows | `78 passed, 0 failed, 0 skipped` (`NTC_REQUIRE_SAMPLES=1`, ครบ 10 ไฟล์ตัวอย่าง) | รัน `dotnet run --project tests/NtcWT.Tests` จริงหลังแก้ทั้งหมด |
| A1 (ไฟล์ .MD เสีย & `RestoreSession`) | แก้ครบใน `MdCodec`/`PatternFile`/`PatternSnapshot`/`ImageCodecs`/`SessionStore`/`MainWindow.Tabs` | เทสต์ใหม่ (logical 65535×65535, C-field ใหญ่, fuzz 2,000 รอบ, snapshot 65536×65536, `RestoreOrphans`) ผ่านครบ + ตัวอย่าง 10 ไฟล์ byte-for-byte |
| A2 (`dist\NtcWT.exe`) | ย้าย `<Version>1.4.3</Version>` ไป `Directory.Build.props`, build `NtcWT.App` 0 warnings/0 errors และ publish `dist\NtcWT.exe` (1.4.3) แล้ว | รัน `dist\NtcWT.exe --screenshot` ออกรหัส 0 และตรวจภาพจริง (ยังไม่ได้ลองคลิก UI ด้วยมือ) |
| A3 (`SaveSession` บน UI thread) | วัด 5000×5000 (`From=9ms`, `ToJson=110ms`, `Save=244ms`); ย้าย `SessionStore.Save` ไป `Task.Run` + lock + ข้ามการโคลนแท็บที่ไม่เปลี่ยน (`KeepExistingContent`/`HasWrittenContent`) | เทสต์ `KeepExistingContent`/`HasWrittenContent` ผ่าน — เส้นทาง timer บน WPF จริงยังไม่ได้ลองด้วยมือ |
| A4 (ส่งออกรูปใหญ่ + PNG ใน Core) | จำกัด `MaxExportPixels = 200_000_000`, `EncodePng` Pure Core (24-bit + zlib + CRC32), เช็กใน `MainWindow.OnExport` + แก้ `(long)editor.Width * editor.Height` ใน `Refresh` | เทสต์ `EncodePng` 1×/3× และ guard ขนาดใหญ่ผ่าน — ยังไม่ได้ลองกดส่งออกใน UI จริง |
| A5, A6, A7 | แก้ข้อความ crash dialog, ลบ `AutoSaveEnabled`/`AutoSaveIntervalSeconds` (เทสต์อ่าน JSON เก่าแล้ว), ใช้ค่าคงที่ `MdCodec.MaxWidth`/`MaxHeight` (16384×65535) ร่วมกันทุกจุด | ผ่านในชุดทดสอบ + App build |
| A8 (Undo/Redo คืนสถานะ `Dirty`) | ใช้ `StateId` + `cleanStateId` ต่อเอกสารใน `Editor` (รวม `ChangeSettings`, `SwitchTo`, `CancelLift`), ลบ `NotifyChanged()` ซ้ำใน `OnMachine`/`OnFeeders`, แก้ `Resize(..., undoStep:false)` ไม่ยิงซ้ำ | เขียนเทสต์ 6 กรณีล้มก่อน → แก้ → ผ่านครบ (`78 passed`) — ยังไม่ได้ลองกด Ctrl+Z ใน UI จริง |
| A9 (`Mode1FeederMap` speed + CI) | `Compile` Mode 1 ใช้ตาราง `Mode1FeederMap` (256 ช่อง) แทน `Array.IndexOf` ต่อเข็ม: 640×625 เร็วขึ้นจาก 20.79 ms → 11.08 ms; เพิ่ม [.github/workflows/ci.yml](../.github/workflows/ci.yml) | วัด benchmark (`-c Release`) + ผ่าน 10 ไฟล์ตัวอย่าง byte-for-byte |
| L1 / L2.1–L2.3 (Core + App wiring) | สร้าง `PathComparer`, `SafeFile`, `CrashLog`, `AppSettings`, `RemovableDrives`, เพิ่ม `SaveToFile`/`IsMachineFriendlyFileName`/`RestoreOrphans` ใน Core และลบไฟล์ซ้ำใน App | ทดสอบแล้วทั้งหมดบน Windows (`78 passed`) |
| ทุกอย่างเรื่อง Linux | เป้าหมายคือ **Debian `linux-x64`** (Avalonia UI); มี `.github/workflows/ci.yml` (`ubuntu-latest`) และโค้ด Linux (`/proc/mounts`, `/sys/block`, `libc fsync`, `PathComparer`) พร้อมใน Core | **ยังไม่ได้รันบน Linux จริง** (เครื่องนี้ไม่มี WSL Linux/distro มีแต่ `docker-desktop Stopped`) — รอผล GitHub Actions `ubuntu-latest` หลัง push |

กติกาเดิมยังใช้ทุกข้อ: เขียนเทสต์ให้ล้มก่อนแล้วจึงแก้, ไฟล์ที่เขียนออกต้องตรงทุกไบต์, ห้ามแตะ `PaiLung NtcWT\`, commit/push เฉพาะเมื่อผู้ใช้สั่ง, เพิ่ม `<Version>` ทุกครั้งที่ส่ง exe, แตก branch จาก `main`

---

### 11.A งานแก้ไขจากรีวิว (ทำบน Windows ได้เลย ไม่ต้องรอ Linux)

ลำดับแนะนำ: A1 → A2 → A3 → A4…A9 (A1 ควรเสร็จก่อนเริ่มงาน Linux เพราะแก้ใน Core ที่ทั้งสองหน้าจอใช้)

#### A1. ไฟล์ .MD ที่ header เสียทำให้ `OverflowException` หลุดออกมา — สำคัญที่สุด

- **อาการ**: `PatternFile.Open(bytes)` กับไฟล์ที่ header เสียบางแบบโยน `OverflowException` ("Arithmetic operation resulted in an overflow") แทน `MdFormatException`
- **จุดที่เกิด** (จากผล fuzz 8 กรณี: 6 + 1 + 1):
  - [MdCodec.cs:512](../src/NtcWT.Core/MdCodec.cs) `Design.Blank(lw, lh)` ใน `LoadLogicalDesign` — `lw`/`lh` มาจาก logical width/height ใน header (0x1B2/0x1B4) ซึ่ง `DecodeFile` ไม่ได้ตรวจ (ตรวจแค่ storage width/height ที่ 0x34/0x36 — บรรทัด 396)
  - [MdCodec.cs:30](../src/NtcWT.Core/MdCodec.cs) `new byte[width * height]` ใน `Design.Blank`
  - [MdCodec.cs:590](../src/NtcWT.Core/MdCodec.cs) `new byte[storageWidth * storageHeight]` ใน `Compile` (ถูกเรียกจาก `PatternFile.Open` ตอนลอง compile ซ้ำ)
  - โปรเจกต์**ไม่ได้**เปิด `CheckForOverflowUnderflow` — การคูณ int ที่ล้นจะ wrap เงียบๆ; exception เกิดเมื่อผลคูณ wrap เป็นค่าลบแล้ว `new byte[ค่าลบ]` โยน `OverflowException` ส่วนกรณีที่ wrap เป็นค่าบวกจะได้ array ผิดขนาดโดยไม่มี error ตรงนั้น (ใน fuzz ไม่พบว่าหลุดเป็น exception อื่น แต่เป็นเหตุผลที่ต้องคูณเป็น `long` แล้วตรวจ ไม่ใช่แค่ดัก exception)
- **ทำไมหลุด**: [PatternFile.cs:29](../src/NtcWT.Core/PatternFile.cs) เรียก `LoadLogicalDesign` **นอก** `try`; และ `catch` ที่บรรทัด 36 ดักแค่ `MdFormatException or ArgumentException`
- **ผลกระทบ**:
  - เปิดด้วยมือ (Ctrl+O, ลากวาง, ไฟล์ล่าสุด): ไม่เป็นไร — `MainWindow.OpenPath` ดัก `OverflowException` อยู่แล้ว
  - หน้าต่างเปิดไฟล์/ภาพย่อย: ไม่เป็นไร — `PatternBrowser` ดักทุก exception เป็นช่อง ⚠
  - **เปิดโปรแกรม**: [MainWindow.Tabs.cs:319](../src/NtcWT.App/MainWindow.Tabs.cs) `RestoreSession` ดักแค่ `IOException or UnauthorizedAccessException or MdFormatException or ArgumentException` ถ้าไฟล์ที่เปิดค้างไว้ในแท็บ (แท็บที่ไม่มีงานค้าง จึงเปิดจาก `FilePath`) เสียแบบนี้ระหว่างโปรแกรมปิดอยู่ (เช่น USB ถูกถอดระหว่างเขียนด้วยโปรแกรมอื่น) `RestoreSession` จะโยน exception ใน `OnLoaded` **ทุกครั้งที่เปิดโปรแกรม** และ session เก่าทั้งชุด (รวมแท็บอื่นที่มีงานยังไม่บันทึก) จะไม่ถูกเปิดคืนและไม่ถูกลบ — ข้อมูลยังอยู่ใน `%LOCALAPPDATA%\NtcWT\sessions\` แต่ผู้ใช้ไม่เห็น (ส่วนนี้อ่านจากโค้ด ยังไม่ได้ทำซ้ำ)
- **วิธีแก้ที่แนะนำ** (แก้ที่ Core เป็นหลัก ไม่เปลี่ยนการเขียนไฟล์):
  1. `Design.Blank`: คำนวณ `(long)width * height` ถ้า ≤ 0 หรือเกินขนาดสูงสุดที่โปรแกรมรับ (16,384 × 65,535 เท่ากับ `Editor.Resize` และ `DecodePcx`) ให้โยน `MdFormatException`
  2. `LoadLogicalDesign`: ตรวจ `lw`, `lh` ก่อนจองหน่วยความจำ — ค่าที่เป็นไปไม่ได้ให้โยน `MdFormatException` **แล้วให้ `PatternFile.Open` ตกไปเปิดแบบ RawRows** (ไฟล์ที่ storage ถูกแต่ logical เสียยังควรเปิดได้เป็นแถวเครื่อง ตามหลัก "กันข้อมูลหายเงียบๆ") — ต้องย้ายการเรียก `LoadLogicalDesign` เข้าไปใน `try` ของ `PatternFile.Open`
  3. `Compile` (บรรทัด 590) และ `PatternFile.CompileRawRows` ([PatternFile.cs:66](../src/NtcWT.Core/PatternFile.cs)): คูณเป็น `long` แล้วตรวจก่อน
  4. ชั้นกันที่สอง: เพิ่ม `OverflowException` (และควรพิจารณา `IndexOutOfRangeException`) ใน `catch` ของ `RestoreSession` บรรทัด 319 ให้ไฟล์เสียนับเป็น `missing` — งานของแท็บอื่นต้องกลับมาเสมอ
  5. ดูจุดคล้ายกัน: [ImageCodecs.cs:216](../src/NtcWT.Core/ImageCodecs.cs) `FromBgra` (`new byte[width * height]`), `ResizeBgra` (`dstW * dstH * 4`) — ผู้เรียกใน App ดักไว้แล้วบางทาง ให้ตรวจว่าครบ
- **เทสต์ที่ต้องเพิ่มก่อนแก้** (ใน `tests/NtcWT.Tests/Program.cs`):
  - สร้างไฟล์จาก `Compile` ของลายเล็ก แล้วเขียนทับ 0x1B2/0x1B4 (logical width/height) เป็น `FF FF` ทั้งคู่ → `PatternFile.Open` ต้องไม่โยนอะไรนอกจาก `MdFormatException` (หรือเปิดเป็น RawRows ได้)
  - เทสต์ fuzz ขนาดเล็กแบบกำหนด seed (เช่น 2,000 รอบจากไฟล์ที่ `Compile` เอง ไม่ต้องใช้ไฟล์ตัวอย่าง จึงรันบน CI ได้): ทุกรอบต้องได้ "เปิดได้" หรือ `MdFormatException`/`ArgumentException` เท่านั้น และถ้าเปิดได้ `PatternThumbnail.Render`, `Validator.Validate`, `PatternFile.Compile` ต้องไม่โยน exception อื่น
- **วิธี fuzz ที่ใช้ตอนรีวิว** (โปรแกรมอยู่ในโฟลเดอร์ชั่วคราว ไม่ได้อยู่ใน repo — ให้เขียนใหม่เป็นเทสต์ตามข้อบน): อ่านไฟล์ตัวอย่างทุกไฟล์ที่ ≤ 300,000 ไบต์ (อ่านอย่างเดียว) → ไฟล์ละ 1,500 รอบ, `Random(12345)` → แต่ละรอบแก้ 1–3 ไบต์ (1 ใน 3 เป็นตำแหน่งสุ่มทั้งไฟล์ ที่เหลือสุ่มจาก offset สำคัญ `0x08,0x09,0x26–0x29,0x34–0x37,0x1B1–0x1B5,0x1BA,0x1BB,0x200,0x201,0x206,0x207`; ค่าใหม่ 1 ใน 3 เป็น `0xFF` ที่เหลือสุ่ม) → 1 ใน 10 ตัดท้ายไฟล์ที่ตำแหน่งสุ่มหลังไบต์ 1,024 → เรียก `PatternFile.Open` แล้วตามด้วย `PatternThumbnail.Render` / `Validator.Validate` / `PatternFile.Compile`
  ผล: 15,000 ไฟล์, เปิดได้ 8,718, exception ที่ไม่ใช่ `MdFormatException`/`ArgumentException` มีแค่ 8 กรณีข้างบน (ไม่มีกรณีหลังเปิดสำเร็จ)
- **ตรวจหลังแก้**: เทสต์ใหม่ผ่าน + ไฟล์ตัวอย่าง 10 ไฟล์ยัง byte-for-byte (`NTC_REQUIRE_SAMPLES=1`) + ลองจริง: เปิดไฟล์ → ปิดโปรแกรม → แก้ไบต์ 0x1B2–0x1B5 ของ**สำเนา**ไฟล์นั้นเป็น `FF` → เปิดโปรแกรม ต้องเปิดได้และแท็บอื่นกลับมาครบ (สำรอง `%LOCALAPPDATA%\NtcWT` ก่อนลอง)

#### A2. `dist\NtcWT.exe` เก่ากว่าโค้ด

- `dist\NtcWT.exe` ลงวันที่ 2026-11-04 11:00 แต่ `<Version>` ใน [NtcWT.App.csproj](../src/NtcWT.App/NtcWT.App.csproj) เป็น 1.4.2 (commit ล่าสุด 2026-11-09) — exe ในเครื่องนี้**ไม่มี**แท็บ, session, ย้าย/ย่อ-ขยายส่วนที่เลือก
- ทำ: publish ใหม่ด้วยคำสั่งใน §2 **หลังแก้ A1** (และเพิ่มเลขเวอร์ชันถ้าจะส่งโรงงาน) แล้วเปิดดูเลขเวอร์ชันที่หน้าแรก/เกี่ยวกับ; รัน `dist\NtcWT.exe --screenshot <ไฟล์.png>` ตรวจว่าเปิดได้
- `dist/` ถูก git ignore — ไม่ต้อง commit

#### A3. บันทึก session ทำบน UI thread

- [MainWindow.Tabs.cs:257](../src/NtcWT.App/MainWindow.Tabs.cs) `SaveSession` ถูกเรียกจาก `DispatcherTimer` ทุก 10 วินาที (`SessionSeconds`) บน UI thread: `PatternSnapshot.From` (คัดลอกลาย) → `ToJson` → `SessionStore.WriteDurably` (`FileOptions.WriteThrough` + `Flush(true)`) → `File.Move`
- HANDOFF เดิมจดไว้ว่าลาย 1,872×1,000 = JSON ~2.5 MB ต่อครั้ง; ลายสูงสุด 16,384×65,535 จะใหญ่กว่ามาก → จอน่าจะค้างเป็นช่วงๆ ระหว่างวาด โดยเฉพาะดิสก์ช้า — **ยังไม่ได้วัด**
- ทำ: (1) วัดก่อน — จับเวลา `SaveSession` กับลาย 5,000×5,000 ที่แก้แล้ว (2) ถ้าเกิน ~50 ms: ทำสำเนาลาย (`PatternSnapshot.From`) บน UI thread แล้วย้าย `ToJson` + เขียนดิสก์ไป `Task.Run` โดยมี lock/คิวเดียว ห้ามเขียนซ้อน และ `OnClosing`/`EmergencyBackup` ต้องรอหรือเขียนแบบ synchronous ให้จบก่อนโปรแกรมปิด (3) `SessionStore.Save` ใช้ `writtenVersions` (Dictionary ธรรมดา) — ถ้าย้าย thread ต้องให้เรียกจาก thread เดียวหรือ lock
- ระวัง: ลำดับ "เขียน session ใหม่สำเร็จก่อน แล้วจึงลบ session เก่า" (`Discard`) ต้องคงเดิม

#### A4. ส่งออก PNG ของลายใหญ่มาก

- [MainWindow.xaml.cs:1391](../src/NtcWT.App/MainWindow.xaml.cs) `EncodePng(repeat)`: `new int[w * h]` — PNG 3×3 ของลายใหญ่ (เช่น 16,384×65,535 × 3) ล้น int → `OverflowException` หรือ `OutOfMemoryException`; `OnExport` (บรรทัด ~1385) ดักแค่ `IOException or UnauthorizedAccessException` จึงไปถึง `App.OnUnhandled`
- เช่นเดียวกับ `ImageCodecs.EncodeBmp24/EncodeBmp8` (`stride * d.Height`)
- ทำ: ตรวจขนาดก่อนส่งออก (จำนวนพิกเซลเป็น `long`) ถ้าเกินขีดที่กำหนด (เสนอ ~200 ล้านพิกเซล) แสดงข้อความภาษาไทยว่าลายใหญ่เกินจะส่งออกเป็นรูป; เพิ่ม `OverflowException`/`OutOfMemoryException` ใน catch เป็นชั้นกันที่สอง

#### A5. ข้อความตอน error ไม่ตรงกับพฤติกรรมปัจจุบัน

- [App.xaml.cs:29](../src/NtcWT.App/App.xaml.cs): "…ถ้าโปรแกรมปิดไปเอง **จะถามกู้งานเมื่อเปิดใหม่**" — ตั้งแต่ 1.2.0 ไม่ถามแล้ว เปิดคืนเป็นแท็บเอง
- ทำ: แก้เป็นทำนอง "…งานจะกลับมาเป็นแท็บเองเมื่อเปิดโปรแกรมใหม่"

#### A6. ค่าตั้งที่ไม่มีที่ใช้แล้ว

- [AppSettings.cs:11–12](../src/NtcWT.App/AppSettings.cs) `AutoSaveEnabled`, `AutoSaveIntervalSeconds` — เหลือจาก autosave เดิม ไม่มีโค้ดอ่าน (ค้นทั้ง `src/` แล้วไม่พบที่อื่น)
- ทำ: ลบออก (ไฟล์ `settings.json` เก่าที่ยังมี 2 ค่านี้ต้องยังอ่านได้ — `System.Text.Json` ข้าม property ที่ไม่รู้จักโดยปริยาย ให้ยืนยันด้วยเทสต์/ลองจริง)

#### A7. ขีดจำกัดจำนวนแถวไม่ตรงกัน

- [Validator.cs:46](../src/NtcWT.Core/Validator.cs) error เมื่อ storage height > 65,535 แต่ [MdCodec.cs:588](../src/NtcWT.Core/MdCodec.cs) และ [PatternFile.cs:64](../src/NtcWT.Core/PatternFile.cs) ยอมถึง 65,536 (header เก็บ height − 1 ใน 16 บิต จึงเก็บ 65,536 ได้จริง); `Editor.Resize` จำกัด 65,535
- จดไว้แล้วตั้งแต่รีวิว 2026-11-05 ว่า "เข้มกว่า ไม่อันตราย" — ทำ: เลือกค่าเดียว (เสนอ 65,535 ทุกที่ เพราะไม่มีไฟล์ตัวอย่างสูง 65,536 ยืนยัน) และใช้ค่าคงที่ร่วมกัน (`MdCodec.MaxWidth`/`MaxHeight`) แทนตัวเลขกระจาย 5 จุด (`Editor.cs:351–352`, `ImageCodecs.cs:115`, `Validator.cs:46`, `MdCodec.cs:588`, `PatternFile.cs:64`) — **ห้ามเปลี่ยนผลการเขียนไฟล์ที่ผ่านอยู่แล้ว**

#### A8. Undo กลับถึงจุดที่บันทึกแล้วยังขึ้น "ยังไม่บันทึก"

- `Editor.Undo`/`Redo` ตั้ง `Dirty = true` เสมอ — บันทึก → วาด 1 ครั้ง → Ctrl+Z ยังขึ้นยังไม่บันทึก และบันทึกซ้ำจะประทับวันที่ใหม่ (ไฟล์ไม่เหมือนเดิมทุกไบต์ทั้งที่ลายเหมือนเดิม)
- ทำ (ถ้าผู้ใช้ต้องการ — เป็นการปรับพฤติกรรม ไม่ใช่บั๊กร้ายแรง): จำ "ตำแหน่ง undo ตอนบันทึกล่าสุด" ต่อเอกสาร แล้ว `Dirty` = ตำแหน่งปัจจุบัน ≠ ตำแหน่งนั้น; ต้องคิดกรณี `CancelLift`, undo ค่าเครื่อง, และตัด undo เก่าทิ้งเมื่อเกินจำนวน
- เกี่ยวข้อง: ลายเกิน 1 ล้านช่องเก็บ undo ได้สูงสุด 5 ขั้นแบบสำเนาเต็ม (ลาย 16,384×65,535 = ~1 GB ต่อขั้น) — ยังไม่เคยลองกับลายขนาดสูงสุดจริง ให้ลองแล้วดูหน่วยความจำ

#### A9. เรื่องโครงสร้าง (มีใน TODO ระยะ 4 อยู่แล้ว)

- **ไม่มี CI** (ไม่มีโฟลเดอร์ `.github`) — รวมอยู่ในงาน L0 ข้างล่าง
- [MainWindow.xaml.cs](../src/NtcWT.App/MainWindow.xaml.cs) ยาว 1,779 บรรทัด — การแยกโค้ดที่ไม่ใช่หน้าจอออก (งาน L1) จะลดขนาดไปเอง ไม่ต้องรื้อแยกต่างหาก
- `Compile` Mode 1 ใช้ `Array.IndexOf(cCodes, code)` ต่อช่อง — ช้ากว่าที่ควรสำหรับลายใหญ่ (`MainWindow.Refresh` คอมไพล์ใหม่ทุกครั้งที่แก้ถ้า ≤ 400,000 ช่อง) ทำตาราง 256 ช่องครั้งเดียวได้ — ทำเฉพาะเมื่อวัดแล้วช้าจริง และต้องผ่าน byte-for-byte

---

### 11.B แผนเวอร์ชัน Linux

#### B.0 ภาพรวมและการตัดสินใจ

- WPF รันบน Linux ไม่ได้ → ต้องทำหน้าจอใหม่ทั้งชั้น `NtcWT.App`; `NtcWT.Core` (`net8.0`, ไม่มี UI, ไม่มี P/Invoke) ใช้ต่อได้ทั้งหมด
- **ทางที่แนะนำ: Avalonia UI** — C#/XAML ใกล้ WPF ที่สุด, ได้ Windows + Linux (+ macOS) จากโค้ดชุดเดียว, มี `WriteableBitmap`/`RenderTargetBitmap`/`DispatcherTimer`/`StorageProvider` ที่ใช้แทนของ WPF ได้ตรงตัว
  - ข้อแลก: ต้องใช้ NuGet package เป็นครั้งแรก (ขัดกับหลัก "ไม่มี NuGet ภายนอก" ใน §1) — ต้อง pin เวอร์ชัน และ build ต้องต่อเน็ตครั้งแรก (หรือเก็บ package cache ไว้)
  - ใช้เวอร์ชัน stable ล่าสุด ณ วันเริ่ม — ตรวจเอกสาร Avalonia ตอนนั้น อย่าเชื่อชื่อ API ในไฟล์นี้โดยไม่ตรวจ
- **ทางลัด: Wine** — รัน `NtcWT.exe` เดิมบน Linux โดยไม่แก้โค้ด ลองได้ใน 1 ชั่วโมง แต่ WPF บน Wine ไม่เสถียร (ฟอนต์ไทย, `dwmapi`, การเขียน USB) ใช้เป็นทางชั่วคราวเท่านั้น ไม่ควรส่งให้โรงงานใช้จริง
- วางโปรเจกต์ใหม่ **คู่กับ** WPF (`src/NtcWT.Desktop`) ไม่ลบ WPF จนกว่าตัวใหม่ทำได้ครบและผ่านการลองใช้ — ระหว่างนั้น exe ที่ส่งโรงงานยังเป็นตัว WPF

**คำตอบจากผู้ใช้ก่อนเริ่มระยะ L3 (2026-11-11):**

1. **เครื่อง Linux ปลายทาง**: ตระกูล **Debian (`linux-x64`)** (รองรับ X11/Wayland ผ่าน Avalonia)
2. **แนวทางโปรเจกต์/แพ็กเกจ/A8**: "เอาตามสมควร ที่แอปทั่วไปใช้กัน" →
   - เก็บ `src/NtcWT.App` (WPF) ไว้คู่กันระหว่างทำ `src/NtcWT.Desktop` จนกว่าตัว Avalonia จะครบและผ่านการใช้งานจริง
   - ยอมรับ NuGet (`Avalonia` stable) สำหรับ `src/NtcWT.Desktop`
   - รูปแบบแจกจ่ายมาตรฐาน Linux (`tar.gz` พร้อม binary + `.desktop` + ไอคอน, และ/หรือ AppImage ใน L4)
   - A8: Undo/Redo กลับถึงจุดที่บันทึกไว้ล่าสุดจะล้างสถานะ `Dirty` (พฤติกรรมมาตรฐานของโปรแกรมแก้ไขทั่วไป)

#### L0. เตรียม (ทำก่อน ไม่ขึ้นกับคำตอบข้างบน)

- [x] แก้ A1 (อยู่ใน Core ที่ทั้งสองหน้าจอใช้)
- [ ] รันชุดทดสอบบน Linux จริง (WSL2 Ubuntu ก็พอ): `dotnet run --project tests/NtcWT.Tests` — เครื่องนี้ยังไม่มี distro Linux/WSL Ubuntu พร้อมใช้ (`docker-desktop Stopped`) จึงยังไม่ได้รันบน Linux จริง จุดที่ต้องตรวจบน Linux จริง: ตัวแบ่ง path ในเทสต์, ชื่อโฟลเดอร์ตัวอย่าง (`USER`/`WAC`), `IsProgramRunning`, culture/ปฏิทิน
  - ไฟล์ตัวอย่างต้องก๊อปไปเอง (ไม่อยู่ใน repo) แล้วตั้ง `NTC_LEGACY_DIR` + `NTC_REQUIRE_SAMPLES=1`
- [x] GitHub Actions ([.github/workflows/ci.yml](../.github/workflows/ci.yml)): matrix `windows-latest` + `ubuntu-latest` — build Core + Run Tests + build `NtcWT.Desktop` (Avalonia); `windows-latest` publish `NtcWT.exe` (`NtcWT-win-x64`) และ `ubuntu-latest` publish `NtcWT` ELF (`NtcWT-linux-x64`) เป็น artifact — **ยังไม่ได้ push รอผู้ใช้สั่ง**
- [ ] (ไม่บังคับ) ลอง Wine กับ `dist\NtcWT.exe` ที่ publish ใหม่ เพื่อรู้ว่าใช้เป็นทางชั่วคราวได้แค่ไหน

#### L1. ย้ายโค้ดที่ไม่ใช่หน้าจอออกจาก `NtcWT.App` ไป Core

> **สถานะ 2026-11-11:** ย้ายชิ้นสำคัญครบแล้ว (`SafeFile`, `PatternFile.SaveToFile`, `PatternFile.IsMachineFriendlyFileName`, `SessionStore.RestoreOrphans`, `AppSettings`, `CrashLog`, `ImageCodecs.EncodePng`, `RemovableDrives`) พร้อมเทสต์ผ่านครบบน Windows — เหลือ `IPictureDecoder` (BMP/PCX/PNG/JPEG) ซึ่งยังไม่จำเป็นจนกว่าจะเริ่ม `NtcWT.Desktop` (L3)

เป้าหมาย: ให้สองหน้าจอใช้ตรรกะเดียวกัน และเทสต์ได้ ทำบน Windows โดย WPF ยังทำงานเหมือนเดิมทุกขั้น (ย้ายทีละชิ้น → build → เทสต์ → `--screenshot`)

| ชิ้น | อยู่ที่ไหนตอนนี้ | ย้ายเป็น | หมายเหตุ |
|---|---|---|---|
| เขียนไฟล์แบบตรวจแล้ว | `MainWindow.WriteVerified` ([MainWindow.xaml.cs:1305](../src/NtcWT.App/MainWindow.xaml.cs)) | `Core/SafeFile.WriteVerified(path, bytes)` | tmp + WriteThrough + `Flush(true)` + อ่านกลับ + `DecodeFile` + `File.Move`; รวมกับ `SessionStore.WriteDurably` ให้ใช้ตัวเขียนเดียว; เพิ่ม sync หลัง move สำหรับ Linux (L2.3) |
| กฎชื่อไฟล์ USB | `MainWindow.ConfirmUsbFileName` (บรรทัด 1241) | `Core`: ฟังก์ชันล้วน "ชื่อนี้เครื่องทออ่านได้ไหม" (≤ 11 ตัว, ASCII) + `IRemovableDrives` | ส่วนถามผู้ใช้ยังอยู่ที่หน้าจอ |
| ขั้นตอนบันทึก | `Save` / `SaveMachineFile` (บรรทัด ~1213–1300) | `Core`: clone settings → `NeedsDateStamp` → `Compile` → `WriteVerified` คืนผลลัพธ์ | Pre-flight dialog/ชื่อในเครื่อง ยังเป็นของหน้าจอ; `asCopy` ต้องคงพฤติกรรม |
| รายการแท็บ + session | `MainWindow.Tabs.cs` (`DocTab`, `SaveSession`, `RestoreSession`) | `Core`: ตัวจัดการเอกสารหลายแท็บที่ไม่รู้จัก control | ส่วนสร้างปุ่มแท็บอยู่ที่หน้าจอ; แก้ catch ตาม A1 ไปพร้อมกัน |
| ค่าตั้งโปรแกรม | `AppSettings.cs` | `Core/AppSettings` | ขนาดหน้าต่างเก็บเป็นตัวเลขธรรมดา (ไม่อ้าง type ของ WPF); ทำ A6 พร้อมกัน |
| Crash log | `CrashLog.cs` | `Core/CrashLog` | |
| เขียน PNG | `EncodePng` ใช้ `PngBitmapEncoder` ของ WPF | ตัวเข้ารหัส PNG ใน Core (zlib ผ่าน `System.IO.Compression.ZLibStream` + CRC32 เขียนเอง ~60 บรรทัด) หรือให้แต่ละหน้าจอใช้ของตัวเอง | เขียนเองได้เปรียบ: ไม่ขึ้นกับ UI, เทสต์ได้; ทำ A4 พร้อมกัน |
| ถอดรูปนำเข้า | `DecodePicture` (บรรทัด 1033) + `PatternBrowser.cs:303` ใช้ WIC | interface `IPictureDecoder` (bytes → กว้าง, สูง, BGRA) | BMP/PCX ถอดใน Core ได้เองอยู่แล้ว; PNG/JPEG ใช้ของแต่ละหน้าจอ |

ทุกชิ้นที่ย้ายต้องมีเทสต์ใน `tests/NtcWT.Tests` (โดยเฉพาะ `WriteVerified`: ไฟล์เดิมไม่พังเมื่อเขียนล้ม, ไม่มี `.tmp` ค้าง)

#### L2. แก้จุดที่ผูกกับ Windows (รายการที่พบจากการค้นโค้ด 2026-11-11)

**L2.1–L2.3 สถานะ 2026-11-11:** ย้าย `PathComparer`, `SystemRemovableDrives` (`/proc/mounts` + `/sys/block`), และ `SafeFile.WriteVerified` (`libc open`/`fsync`/`close` + อ่านกลับหลัง move บน Linux) เข้า Core แล้ว — **โค้ดส่วน Linux ยังไม่ได้ทดสอบบน Linux/USB จริง** และข้อความเตือน eject + บังคับชื่อตัวพิมพ์ใหญ่ 8.3 บน FAT ยังต้องทำในหน้าจอ Linux (`L3`) + ทดสอบเครื่องทอจริง

**L2.1 การเทียบ path ไม่สนตัวพิมพ์** — บน Linux `a.md` กับ `A.MD` เป็นคนละไฟล์ จุดที่เทียบ "path เดียวกันไหม" ด้วย `OrdinalIgnoreCase`:

- [MainWindow.Tabs.cs:174](../src/NtcWT.App/MainWindow.Tabs.cs) (เปิดซ้ำ = สลับแท็บ), [:294](../src/NtcWT.App/MainWindow.Tabs.cs) (`seenFiles` ตอนเปิดคืน)
- [AppSettings.cs:65](../src/NtcWT.App/AppSettings.cs) (ไฟล์ล่าสุด)
- [SessionStore.cs:75](../src/NtcWT.Core/SessionStore.cs), [:122](../src/NtcWT.Core/SessionStore.cs); [AutoSaveStore.cs:68](../src/NtcWT.Core/AutoSaveStore.cs)
- ทำ: เพิ่ม `Core/PathComparer` (Windows = `OrdinalIgnoreCase`, อื่นๆ = `Ordinal`) แล้วใช้ทุกจุดข้างบน
- **ไม่ต้องแก้**: การเทียบ**นามสกุล** (`.md`/`.wac`/`.pcx` — `MainWindow.xaml.cs:1213, 1264`, `PatternBrowser`) ต้องไม่สนตัวพิมพ์ต่อไปทุกระบบ (ไฟล์จากเครื่องทอเป็น `.MD` ตัวใหญ่); การเรียงชื่อใน `PatternBrowser.cs:146, 152`; `AutoSaveStore.cs:93, 105`

**L2.2 หา USB** — [PatternBrowser.cs:111–116](../src/NtcWT.App/PatternBrowser.cs) และ [MainWindow.xaml.cs:1244](../src/NtcWT.App/MainWindow.xaml.cs) ใช้ `DriveInfo` + `DriveType.Removable`

- บน Linux `DriveInfo.GetDrives()` คืน mount point ทั้งระบบ (รวม `/proc`, `/sys`, snap ฯลฯ) และ `DriveType` ของ USB ไม่น่าเชื่อถือ (**ต้องลองบนเครื่องจริง**)
- ทำ: `IRemovableDrives` ใน Core — Windows ใช้ของเดิม; Linux อ่าน `/proc/mounts` เอาเฉพาะ mount ใต้ `/media/<user>/`, `/run/media/<user>/`, `/mnt/` แล้วยืนยันด้วย `/sys/block/<dev>/removable` = 1 ถ้าอ่านได้
- รายการ "ไดรฟ์" ทางซ้ายของหน้าต่างเปิดไฟล์บน Linux: โฟลเดอร์บ้าน, เอกสาร, USB ที่เสียบอยู่ (ไม่มีตัวอักษรไดรฟ์)
- `ConfirmUsbFileName` ต้องยังเตือนชื่อ > 11 ตัว/ไม่ใช่ ASCII เมื่อปลายทางเป็น USB

**L2.3 บันทึกลง USB ให้ลงจริง** — สำคัญต่อหลัก "ไฟล์ผิดหนึ่งไบต์ = ผ้าเสีย"

- `Flush(true)` บน Linux = `fsync` ของไฟล์ แต่การ rename (`File.Move`) อยู่ใน directory entry ที่ยังไม่ถูก sync และ USB แบบ vfat มักถูก mount แบบ async → ถอดทันทีหลัง "บันทึกแล้ว" ไฟล์อาจหายหรือเหลือ `.tmp`
- ทำ: หลัง `File.Move` บนระบบที่ไม่ใช่ Windows ให้ sync โฟลเดอร์ปลายทาง (ทางเลือก: P/Invoke `open`+`fsync` กับ directory ผ่าน `libc`, หรือเรียก `sync -f <path>`) แล้ว**อ่านไฟล์ปลายทางกลับมาเทียบอีกครั้งหลัง move**; ข้อความหลังบันทึกลง USB บน Linux ต้องบอกให้ "นำอุปกรณ์ออกอย่างปลอดภัย (eject) ก่อนถอด"
- **ชื่อไฟล์บน FAT**: เครื่องทออ่านชื่อ 8.3 ตัวพิมพ์ใหญ่ — บน Linux ชื่อที่ได้ขึ้นกับตัวเลือก mount ของ vfat (`shortname=`) ให้โปรแกรมบังคับชื่อไฟล์เป็นตัวพิมพ์ใหญ่ทั้งหมดเมื่อบันทึกลง USB แล้ว**ต้องลองกับเครื่องทอจริง** ว่าไฟล์ที่เขียนจาก Linux ถูกมองเห็นและอ่านได้ (เทียบกับ USB เดียวกันที่เขียนจาก Windows)
- รายการนี้ต้องทำคู่กับ TODO ระยะ 1 (ทดสอบกับเครื่องทอจริง) — ซึ่งตัว Windows เองก็ยังไม่เคยทำ

**L2.4 ฟอนต์และตัวอักษร**

- [Theme.cs](../src/NtcWT.App/Theme.cs) ใช้ `Segoe UI, Leelawadee UI, Tahoma` และ `Cascadia Mono, Consolas` — ไม่มีบน Linux; เครื่อง Linux ที่ไม่ได้ลงฟอนต์ไทยจะเห็นเป็นกล่องสี่เหลี่ยมทั้งโปรแกรม
- ทำ: แนบฟอนต์ไทยที่สัญญาอนุญาตเปิด (OFL) ไปกับโปรแกรมเป็น resource เช่น Noto Sans Thai หรือ Sarabun + ฟอนต์ความกว้างคงที่ 1 ตัว และใช้ชุดเดียวกันบน Windows ด้วยเพื่อให้หน้าตาเหมือนกัน; ตรวจสระ/วรรณยุกต์ซ้อน (เช่น "ที่", "น้ำ", "ปุ่ม") ว่าไม่ลอยหรือทับ
- อีโมจิในหน้าจอ (`PatternBrowser`: 🔌 💽 📁, ⚠ และที่อื่น — ค้นด้วย regex ช่วง emoji ทั้ง `src/NtcWT.App`) → เปลี่ยนเป็นไอคอนวาดเองใน `Icons.cs` (มีระบบอยู่แล้ว) เพราะฟอนต์อีโมจิบน Linux ไม่แน่นอน

**L2.5 อื่นๆ ที่ผูกกับ Windows**

| ของ Windows | ที่ไหน | บน Avalonia/Linux |
|---|---|---|
| `dwmapi.dll` แถบชื่อหน้าต่างมืด | [Theme.cs:60](../src/NtcWT.App/Theme.cs) | ไม่ต้องมี (ใช้ `RequestedThemeVariant = Dark`); ถ้าเก็บ WPF ไว้ ให้ครอบด้วย `OperatingSystem.IsWindows()` |
| `Microsoft.Win32.OpenFileDialog`/`SaveFileDialog`/`OpenFolderDialog` | `MainWindow.xaml.cs`, `PatternBrowser.cs:71`, `PatternOpenWindow.cs` | `TopLevel.StorageProvider` (เป็น async — โค้ดที่เรียก `ShowDialog` แล้วใช้ผลต่อทันทีต้องเปลี่ยนเป็น `await`) |
| WIC `BitmapDecoder` (PNG/JPEG/GIF/TIFF/BMP) | `MainWindow.xaml.cs:1047`, `PatternBrowser.cs:303` | `Avalonia.Media.Imaging.Bitmap` (Skia) — เข้าใจว่า**ไม่รองรับ TIFF** (ยังไม่ได้ตรวจ) ถ้าใช่ต้องเอา TIFF ออกจากตัวกรองไฟล์ |
| `PngBitmapEncoder` | `EncodePng`, `MainWindow.Screenshot.cs` | ตัวเข้ารหัสใน Core (L1) หรือ `Bitmap.Save` |
| เคอร์เซอร์ `.cur` ในหน่วยความจำ | `HandCursors.cs` | `new Cursor(bitmap, hotspot)` |
| `WriteableBitmap` + device pixel (`Dpi`) | `PatternCanvas.cs:474`, `PreviewPane.cs:65` | `WriteableBitmap.Lock()`; สเกลจอมาจาก `TopLevel.RenderScaling` — ระวังการแปลงพิกัดเมาส์ (กับดักเดิมใน §9) |
| ปุ่มลัดจาก `Key` (virtual key) ทำงานทั้งแป้นไทย/อังกฤษ | `MainWindow.OnKey`, `OnTextInput` | **ต้องตรวจบน Linux กับแป้นไทย** — ถ้า `Key` เปลี่ยนตามภาษาแป้น ให้ใช้ `PhysicalKey`; ตัวเลขเลือกสียังต้องรับทั้ง key และ text input |
| `Process.ProcessName` | [AutoSaveStore.cs:105](../src/NtcWT.Core/AutoSaveStore.cs) | ใช้ได้ถ้ารันผ่าน apphost (`./NtcWT`) — ถ้ารัน `dotnet NtcWT.dll` ชื่อจะเป็น `dotnet` (กับดักเดียวกับ harness ใน §6); ตัว WPF กับตัว Avalonia ถ้าชื่อโปรเซสต่างกันจะมองอีกตัวว่า "ไม่ได้ทำงาน" แล้วรับ session ไป → ให้ชื่อ executable เดียวกัน หรือแยกโฟลเดอร์ข้อมูล |
| `%LOCALAPPDATA%\NtcWT` | `SessionStore`, `AutoSaveStore`, `PatternTile`, `AppSettings`, `CrashLog` | `SpecialFolder.LocalApplicationData` บน Linux = `~/.local/share` (หรือ `$XDG_DATA_HOME`) — ใช้ได้เลย แก้ข้อความ/เอกสารที่เขียน path แบบ Windows |
| `SpecialFolder.MyPictures`/`MyDocuments` | `MainWindow.xaml.cs:1024, 1063, 1114` | บน Linux อาจคืนค่าว่างถ้าไม่มี XDG user dirs → ถ้าว่างให้ใช้โฟลเดอร์บ้าน |
| ผูกนามสกุล `.md` | (Explorer) | บน Linux `.md` = Markdown — **อย่าผูกด้วยนามสกุล**; ถ้าจะผูก ใช้ MIME type ที่ตรวจจากเนื้อไฟล์ (`@SUBPTKF` ที่ offset 0x100) |
| `App.xaml` 718 บรรทัด (template ของทุก control) | `App.xaml` | ต้องเขียนใหม่ — เริ่มจาก Fluent theme โหมดมืดของ Avalonia แล้วทับสีจาก `Theme.cs` (สีอยู่ที่เดียวอยู่แล้ว); ไม่ต้องลอกทีละ template |
| `Msg.cs` แทน `MessageBox`, `App.OnUnhandled` ใช้ `MessageBox` ของระบบ | `Msg.cs`, `App.xaml.cs` | Avalonia ไม่มี MessageBox ในตัว — ใช้หน้าต่าง `Msg` ของเราเองทุกที่ |

#### L3. โปรเจกต์ `src/NtcWT.Desktop` (Avalonia) — สถานะ 2026-11-11

**พอร์ตโค้ดครบ L3.1–L3.9 แล้ว (build + cross-compile `linux-x64` ผ่าน `0 Warning(s), 0 Error(s)`):**

1. **โครง (`NtcWT.Desktop.csproj`, `App.axaml(.cs)`, `Theme.cs`, `Fonts/`)**: `net8.0` + Avalonia `11.3.23` (`Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`), อ้าง `NtcWT.Core`, ฝังฟอนต์ Sarabun + IBM Plex Mono (OFL) และ `Assets/app.ico` ใน assembly, ธีมมืด (`AppTheme`) และลบ global `TextBlock` foreground setter เพื่อให้ปุ่มไอคอน/แถบสถานะรับสีตามสไตล์ได้อย่างถูกต้อง; เพิ่ม `NtcWT.Desktop` เข้า [NtcWT.sln](../NtcWT.sln)
2. **กระดานวาด + ไม้บรรทัด (`PatternCanvas.cs`, `RulerControl.cs`, `HandCursors.cs`)**: render ลง `WriteableBitmap`, ซูม `ZoomLevels` (1/16…40), เส้นตาราง, ลายต่อรอบ 4 ทิศ, รอยต่อ, ไม้บรรทัด, เคอร์เซอร์มือ (`new Cursor(bitmap, hotspot)`), แปลงพิกัดตาม `RenderScaling`, จัดการ `PointerCaptureLost`
3. **เครื่องมือวาดทั้งหมด**: ดินสอ/ยางลบ/Dither/เส้นตรง/สี่เหลี่ยม(ขอบ+ทึบ)/วงรี(ขอบ+ทึบ)/ข้าวหลามตัด/เทสี(พื้นที่+ทั้งผืน)/ดูดสี/เลือกบล็อก + จุดจับ 8 จุด/ลากย้าย/`CancelLift`/บล็อกลอย
4. **หน้าต่างหลัก (`MainWindow.axaml(.cs)`)**: เมนูครบทุกคำสั่ง, แถบเครื่องมือ (`ToolGroups`), แถบตัวเลือก (แปรง 1–99/Dither/แบบขอบ-ทึบ/เติมด้วยสี-ลวดลาย/เฉพาะพื้นที่ติดกัน/วาดทะลุขอบ/ปุ่มเลือกบล็อก), แถบลวดลาย (`TileStrip`), ถาดสี Mode-aware + ปุ่ม `MISS`, แผงขวา (`PreviewPane`, ข้อมูลลาย, มุมมอง — Expander กระชับ), แถบสถานะ + `ZoomSlider`, ปุ่มลัดรับ `PhysicalKey` ก่อน `Key` (เพื่อแป้นไทยบน Linux) + `OnTextInput`, `ShowToast`
   - *หมายเหตุความต่างเล็กน้อย*: `MenuItem` ป้ายคีย์ลัด "พอดีหน้าจอ" บน Avalonia แสดง `D0` (ส่วนการกดทั้งเลข `0`, Numpad `0`, `+`/`-` ใน `OnKey` ทำงานเหมือน WPF); `MenuItem` ติ๊กถูกในเมนูมุมมองซิงก์ผ่าน `PropertyChanged` (`IsCheckedProperty`) ร่วมกับ checkbox ใน `ViewPanel`
5. **ไฟล์และ USB (`MainWindow.axaml.cs`)**: เปิด/บันทึก/บันทึกเป็น/ส่งออก (`.WAC`/`.MD`/`.BMP`/`.PNG`/`.PCX`) ด้วย `TopLevel.StorageProvider` (ใส่ทั้ง `*.md` และ `*.MD` ให้ Linux file picker), `DefaultFolder` fallback กัน XDG dir ว่างบน Linux, ลากวางไฟล์ผ่าน `e.DataTransfer.TryGetFiles()`, ไฟล์ล่าสุด, และบนระบบที่ไม่ใช่ Windows เมื่อบันทึกลง USB (`SystemRemovableDrives`) จะแปลงชื่อ 8.3 เป็นตัวพิมพ์ใหญ่ (เมื่อปลอดภัย/เป็นไฟล์ใหม่), เตือนชื่อ > 11 ตัว/ไม่ใช่ ASCII และเพิ่มข้อความเตือนให้นำ USB ออกอย่างปลอดภัย (eject)
6. **แท็บ + session (`MainWindow.Tabs.cs`)**: แท็บงาน, ป้องกันเปิดไฟล์ซ้ำ, บันทึก session เบื้องหลังทุก 10 วินาที, กู้คืนงานค้าง/crash ของหน้าต่างที่ปิดไปแล้ว ผ่าน `Core.SessionStore` + `Core.AutoSaveStore`
7. **หน้าต่างย่อย (`Dialogs.cs`, `PreflightWindow.cs`, `Msg.cs`)**: F2 `MachineWindow`, F3 `FeederWindow`, F4 `PreflightWindow`, `SizeDialog`, `HeaderNameDialog`, `ImportImageDialog` (preview สด), `TextDialog`, `ListDialog`, `Msg` ธีมมืดครบทุกจุด
8. **เปิดไฟล์แบบมีภาพย่อย (`PatternBrowser.cs`, `PatternOpenWindow.cs`)**: ภาพย่อยเบื้องหลัง + cache + รายการไดรฟ์/USB (`SystemRemovableDrives`) + ปุ่มเปิดหน้าต่างระบบ
9. **หน้าแรก + ตรวจอัตโนมัติ (`HomeScreen.cs`, `MainWindow.Screenshot.cs`, `App.axaml.cs`)**: หน้าแรก (แสดง OS เป็น `(Windows)`/`(Linux)`), จำตำแหน่งหน้าต่าง/แผง, `--screenshot <png>` (รองรับทั้งหน้าแรกและส่งไฟล์ลายเช่น `0.MD` เพื่อจับภาพกระดาน), และ `DispatcherUnhandledException`/`AppDomain.UnhandledException` + `EmergencyBackup`

**ผลตรวจที่รันแล้ว (บนเครื่องพัฒนา Windows):**
- `NtcWT.Tests` (`NTC_REQUIRE_SAMPLES=1`): `78 passed, 0 failed, 0 skipped`
- `dotnet build src/NtcWT.App/NtcWT.App.csproj -c Release`: `0 Warning(s), 0 Error(s)` (ตัว WPF เดิมไม่พัง)
- `dotnet build src/NtcWT.Desktop/NtcWT.Desktop.csproj -c Release` (Windows) และ `-r linux-x64`: `0 Warning(s), 0 Error(s)` ทั้งคู่
- `dotnet publish src/NtcWT.Desktop/NtcWT.Desktop.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true ...`: ได้ไฟล์ ELF `NtcWT` (`7F 45 4C 46`, 45,242,877 ไบต์)
- `--screenshot` บน Windows: ตรวจภาพหน้าแรก (`HomeScreen`) และกระดานเปิดสำเนา `USER/0.MD` (131 KB, ฟอนต์ Sarabun + Mono ชัด, จานสี Mode 1 กรองเฉพาะสี 1–2 + MISS, รอยต่อ/ไม้บรรทัด/พรีวิว 3×3/ZoomSlider ครบ)
- **สิ่งที่ยังไม่ได้ลอง (ต้องตรวจต่อ)**: การรันจริงบนเครื่อง **Debian x64 (X11/Wayland)**, แป้นไทย/IME บน Linux, เมาส์ลาก/จุดจับ 8 จุด/Drag&Drop แบบโต้ตอบจริง, USB FAT บน Linux + เครื่องทอจริง (รายการ L5 และระยะ 1)

#### L4. แพ็กเกจ

- [x] ทดสอบ `dotnet publish src/NtcWT.Desktop -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true` — ได้ ELF single-file 45.2 MB (ฟอนต์ฝังใน assembly แล้ว)
- [x] เลขเวอร์ชัน: ใช้ `<Version>1.4.3</Version>` ร่วมกันใน [Directory.Build.props](../Directory.Build.props) และแสดงว่าเป็น `(Windows)` / `(Linux)` ใน "เกี่ยวกับ" และหน้าแรก
- [x] CI ([.github/workflows/ci.yml](../.github/workflows/ci.yml)): เพิ่ม build `NtcWT.Desktop` บนทั้ง Windows/Linux และ job `ubuntu-latest` publish + upload artifact `NtcWT-linux-x64` (`dist/linux-x64/NtcWT`) คู่กับ `NtcWT-win-x64` (ยังไม่ได้ push)
- [ ] สร้างชุดแพ็กเกจ Debian x64 (`tar.gz` พร้อม binary, ไอคอน PNG, `ntcwt.desktop`, คู่มือสั้นภาษาไทยวิธีเปิดและ eject USB) และตรวจไลบรารีระบบที่ Avalonia/Skia ต้องใช้ (เช่น `libx11-6`, `libice6`, `libsm6`, `libfontconfig1`) บนเครื่อง Debian x64 จริง

#### L5. ตรวจรับ (ต้องผ่านก่อนส่งให้ใช้จริง)

- [ ] ชุดทดสอบผ่านบน Linux พร้อมไฟล์ตัวอย่าง: `0 failed, 0 skipped`
- [ ] เปิดไฟล์ตัวอย่างทั้ง 10 ไฟล์ (สำเนา) บน Linux → บันทึกโดยไม่แก้ → ต้องตรงกับต้นฉบับทุกไบต์
- [ ] ลายใหม่เดียวกัน (ค่าเครื่องเดียวกัน) บันทึกจากตัว Windows และตัว Linux → ไฟล์ต้องตรงกันทุกไบต์ (ยกเว้นวันที่ถ้าทำคนละวัน — ทำวันเดียวกัน)
- [ ] ข้อความไทยทุกหน้าจออ่านได้ ไม่ถูกตัด บนเครื่อง Linux ที่**ไม่ได้ลงฟอนต์ไทย**
- [ ] ปุ่มลัดทั้งหมดทำงานทั้งแป้นไทยและอังกฤษ
- [ ] บันทึกลง USB (FAT) จาก Linux → eject → เสียบ Windows: ชื่อไฟล์ตัวพิมพ์ใหญ่ 8.3, เนื้อไฟล์ตรงทุกไบต์, ไม่มี `.tmp` ค้าง
- [ ] USB เดียวกันเข้าเครื่องทอจริง: เครื่องเห็นไฟล์และถักได้ (รวมกับ TODO ระยะ 1)
- [ ] kill โปรแกรม (`kill -9`) ระหว่างมีงานค้าง → เปิดใหม่ งานกลับมาครบ; เปิด 2 หน้าต่างแล้ว kill ตัวเดียว → อีกตัวไม่ถูกแย่ง session
- [ ] จอ HiDPI/สเกล 125–200%: เส้นตารางคม, พิกัดเมาส์ตรงเข็ม

#### ประมาณขนาดงาน (ประเมินจากจำนวนโค้ด ไม่ใช่คำมั่น)

`NtcWT.App` มี ~20 ไฟล์ โดย `MainWindow.xaml.cs` 1,779 บรรทัด + `App.xaml` 718 บรรทัด + `PatternCanvas`/`Dialogs`/`PatternBrowser` ขนาดใหญ่ — L0–L2 เป็นงานเล็กถึงกลาง ทำบน Windows ได้ทั้งหมด; L3 คืองานส่วนใหญ่ (เขียนชั้นหน้าจอใหม่ทั้งชั้น); L5 ต้องมีเครื่อง Linux จริง + USB + เครื่องทอ

---

### 11.C ลำดับงานที่แนะนำ (รวมทุกอย่าง)

1. **[ทำแล้ว] A1, A5, A6, A8** (Core + WPF 1.4.3)
2. **[ทำแล้ว] A2** publish `dist\NtcWT.exe` 1.4.3
3. **[ทำแล้วส่วน CI]** ตั้ง [.github/workflows/ci.yml](../.github/workflows/ci.yml) (`windows-latest` + `ubuntu-latest`) — **ค้าง** push เพื่อรันบน Linux CI จริง และรันเทสต์บนเครื่อง Debian x64 จริง
4. **[ทำแล้ว] A3, A4, A7** + **L1, L2.1–L2.3**
5. **[ทำแล้ว] L3 (`src/NtcWT.Desktop`)** — build + `linux-x64` single-file publish + `--screenshot` บน Windows ผ่านแล้ว
6. **[ทำแล้วส่วนหนึ่ง — เหลือ R1, R5]** แผนรอบสอง R1–R7 ใน §11.D (`R2`, `R3`, `R4`, `R7`, `L4` ทำแล้วใน D.5/D.6 — เหลือ `R1` เทสต์หน้าจอใน repo + CI และ `R5` Core tests/`SessionStore`)
6.1 **[ถัดไป — รีวิว 2026-11-23]** แผนแก้ไข **F1–F14** ใน [§11.E](#11e-ผลรีวิวรอบสาม-2026-11-23-150-branch-avalonia-only--แผนแก้ไข-f1f14): ชุดเร่งด่วน **F1–F5** (ความถูกต้องไฟล์ `.MD`/`.WAC`, Preset F2, overflow/NRE) → **F6–F11** (UX/Session/Linux USB/CRLF) → **F12–F14** (ประสิทธิภาพ/Validator/polish)
6.2 **L5 (= R6)**: ตรวจรับบนเครื่อง Linux จริง + USB + CI หลัง push
7. **ตลอดเวลา:** **TODO ระยะ 1 (ทดสอบกับเครื่องทอจริง) ยังเป็นความเสี่ยงใหญ่ที่สุดของโปรเจกต์** — ถ้ามีโอกาสเข้าโรงงานให้ทำก่อนทุกอย่างในหัวข้อนี้

งานค้างเดิมที่ไม่เกี่ยวกับรีวิวรอบนี้ (ลองด้วยมือหลายรายการ, เกณฑ์ด้ายลอยปรับได้, ไม้บรรทัดหลังรอยต่อ, ธีมสว่าง ฯลฯ) ยังอยู่ใน [TODO.md](../TODO.md) ครบ ไม่ได้ย้ายมาที่นี่

---

### 11.D ผลตรวจรอบสอง (2026-11-11) และแผนแก้ไขรอบถัดไป

ที่มา: ผู้ใช้ให้ตรวจงานที่ทำตามแผน §11 (ทำด้วยโมเดลอื่น): commit `1ec5a22` (1.4.3: A1–A9, L1, L2.1–L2.3, CI) และงานที่ยังไม่ commit (`src/NtcWT.Desktop`, แก้ `ci.yml`/`NtcWT.sln`/เอกสาร) รอบตรวจนี้**ไม่ได้แก้โค้ด** — แก้เฉพาะเอกสารหัวข้อนี้

#### D.0 ตรวจอะไรไปแล้ว ได้ผลอย่างไร

| ตรวจอะไร | วิธี | ผล |
|---|---|---|
| ชุดทดสอบ Core | `NTC_REQUIRE_SAMPLES=1 dotnet run --project tests/NtcWT.Tests` | `78 passed, 0 failed, 0 skipped` |
| Build | `dotnet build -c Release` ของ `NtcWT.App` และ `NtcWT.Desktop` | 0 warning, 0 error ทั้งคู่ |
| ไฟล์ .MD เสีย (A1) | fuzz เดิม 15,000 ไฟล์ (วิธีอยู่ใน A1) กับ Core ใหม่ | เปิดได้ 8,726; **ไม่มี exception อื่นหลุด** (เดิม 8) |
| Publish Linux | `dotnet publish src/NtcWT.Desktop -r linux-x64 …` บน Windows | สำเร็จ ไฟล์เดียว 45.2 MB — **ยังไม่เคยรันไฟล์นี้** |
| เปิดโปรแกรม Avalonia จริง | `NtcWT.exe --screenshot` (หน้าแรก และสำเนา `0.MD`) | เปิดได้ ภาพถูกต้อง ฟอนต์ไทยอ่านได้ |
| โต้ตอบกับหน้าต่าง Avalonia | ตัวทดสอบแบบไม่มีจอ (D.1) จำลองเมาส์/คีย์บอร์ด | 32 ข้อผ่านหมด |
| หน้าต่างย่อย | ตัวทดสอบเดียวกัน เปิด-จับภาพ-ปิด | 12 ข้อผ่านหมด |
| Core ใน 1.4.3 | อ่าน diff `28a9bf8..1ec5a22` | ไม่พบบั๊ก (รายละเอียด D.2) |

สิ่งที่ตัวทดสอบโต้ตอบครอบคลุม (ทุกข้อผ่าน):

- เปิด `0.MD` + `H-13A.MD` (สำเนา) → 2 แท็บ; เปิดซ้ำ = สลับไปแท็บเดิม; Ctrl+Tab
- บันทึกสำเนาโดยไม่แก้ → **ตรงต้นฉบับทุกไบต์ทั้งสองไฟล์**; แก้ 1 เข็มแล้วบันทึกชื่อใหม่ → เปิดกลับได้ลายเดิม, ไม่มี `.tmp` ค้าง, `Dirty` = false
- ดินสอลากเส้น, คลิกเดียว 1 เข็ม, Ctrl+Z คืนลาย **และล้างสถานะยังไม่บันทึก (A8)**, Ctrl+Y
- ปุ่มลัดเมื่อแป้นเป็นภาษาไทย (ส่งเฉพาะ `PhysicalKey` + สัญลักษณ์ไทย ไม่มี `Key`): G = เทสี, Shift+R = สี่เหลี่ยมทึบ; เลข 2 = เลือกสี
- สี่เหลี่ยมทึบแบบคลิก 2 ครั้ง, เลือกบล็อก 8×8 แบบคลิก 2 ครั้ง, Ctrl+C → Ctrl+V (บล็อกลอย) → คลิกวาง (เป็นส่วนที่เลือก, ข้อมูลตรง) → ลากย้าย (+10,+5) → Ctrl+Z สองครั้งกลับลายเดิม
- ล้อเมาส์ซูม, ลูกศรเลื่อนจอ, `SaveSession` สำเร็จ
- หน้าต่างย่อย: F1, F2 (+ Esc ไม่เปลี่ยนค่า), F3, F4, Ctrl+N (+ Enter สร้างลายใหม่), Ctrl+O, Ctrl+W ตอนมีงานค้าง (ถาม), เปิด PNG → `ImportImageDialog`, เปิดไฟล์เสีย → กล่องข้อความ (ไม่ error)

**สิ่งที่ยังไม่ได้ตรวจ** (ตัวทดสอบไม่มีจอ ทำไม่ได้ หรือไม่มีเครื่อง):

- **ทุกอย่างบน Linux** — เครื่องพัฒนานี้ไม่มี WSL distro (มีแต่ `docker-desktop` ที่ปิดอยู่) และ CI ยังไม่เคยรันเพราะยังไม่ได้ push
- หน้าต่างเลือกไฟล์ของระบบ (`StorageProvider`), ลากไฟล์มาวาง, เคอร์เซอร์, จุดจับ 8 จุด (ย่อ-ขยาย), เลื่อนจอที่ขอบ, แถบลวดลาย, หน้าแรก (คลิกการ์ด/ไฟล์ล่าสุด), การจำ layout, DPI ≠ 100%
- USB จริง (ทั้งรายการไดรฟ์, เตือนชื่อ, ตัวพิมพ์ใหญ่, sync/eject) และเครื่องทอจริง
- เปิดคืน session หลัง kill ในตัว Avalonia (โค้ดร่วมใน Core มีเทสต์ แต่ส่วนหน้าจอยังไม่ได้ลอง)
- ตัว WPF หลัง 1.4.3: build ผ่าน แต่**ไม่ได้ลองโต้ตอบ** (บันทึก session เบื้องหลัง A3 ตรวจจากการอ่านโค้ดเท่านั้น)

#### D.1 วิธีทดสอบโต้ตอบแบบไม่มีจอ (ใช้ซ้ำได้ — เป็นฐานของงาน R1)

ตัวทดสอบรอบนี้อยู่ในโฟลเดอร์ชั่วคราว **ไม่ได้อยู่ใน repo** สร้างใหม่ได้ตามนี้: โปรเจกต์ console `net8.0` อ้าง `Avalonia.Headless` + `Avalonia.Skia` (เวอร์ชันเดียวกับ `NtcWT.Desktop` = 11.3.23) และ `ProjectReference` ไป `NtcWT.Desktop.csproj`

```csharp
AppBuilder.Configure<App>().UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .SetupWithoutStarting();
var win = new MainWindow { Width = 1440, Height = 900 };
win.Show();
// ปั๊มงานของ UI: วนเรียก Dispatcher.UIThread.RunJobs() + AvaloniaHeadlessPlatform.ForceRenderTimerTick()
// เมาส์/คีย์: win.MouseDown/MouseMove/MouseUp/MouseWheel(point, …), win.KeyPress/KeyRelease(key, modifiers, physicalKey, symbol)
// ภาพ: win.CaptureRenderedFrame()?.Save("x.png"); หน้าต่างย่อย: win.OwnedWindows.Last()
```

- `editor`, `canvas`, `tabs` เป็น field private ของ `MainWindow` — อ่านด้วย reflection (หรือเพิ่ม `InternalsVisibleTo` ตอนทำ R1)
- พิกัดเข็ม → จุดบนหน้าต่าง: `((wx - canvas.CamX + 0.5) * canvas.Zoom / RenderScaling, …)` แล้ว `canvas.TranslatePoint(p, win)`
- งาน async (`OpenPathAsync`, `SaveMachineFileAsync(path, askOnWarnings: false)`) ต้องปั๊มจนกว่า Task จบ — ถ้าไม่จบแปลว่ามีกล่องข้อความเปิดรออยู่
- อย่าส่ง `KeyRelease` ให้หน้าต่างที่ปิดไปแล้ว (Enter/Esc ปิด dialog ตั้งแต่ `KeyPress`) — โยน `TopLevel must be a headless window`
- **กับดักเดิม (§6)**: ตัวทดสอบสร้าง `MainWindow` โดยไม่มี `--screenshot` จึง**อ่านและเขียน session จริง**ใน `%LOCALAPPDATA%\NtcWT\sessions\` — สำรองโฟลเดอร์ก่อนรัน แล้วลบ `sessions\` + คืน `settings.json` หลังรัน (รอบนี้ทำแล้ว) งาน R1 ต้องแก้ให้เทสต์ชี้โฟลเดอร์ข้อมูลไปที่อื่นได้

#### D.2 ข้อสังเกตจากการอ่านโค้ด 1.4.3 (ไม่ใช่บั๊ก แต่ควรรู้)

- `MdCodec.DecodeFile` ตอนนี้ปฏิเสธ storage width > 16,384 และ height = 65,536 (เดิมรับ) — เข้มขึ้นตาม A7; ไฟล์ตัวอย่าง 10 ไฟล์ไม่กระทบ ถ้าเจอไฟล์จริงจากโรงงานที่เปิดไม่ได้ด้วยข้อความ "outside the supported … range" ให้ดูตรงนี้ก่อน
- `MdCodec.Compile` Mode 1 เปลี่ยนไปใช้ `Mode1FeederMap` (ตาราง 256 ช่องต่อ Feeder) — ตรรกะเท่าของเดิมทุกกรณี (รวม Feeder ที่เกินจำนวน mask = MISS ทั้งแถว) แต่**เทสต์ "Mode1FeederMap ตรงกับ Compile ทุกช่อง" กลายเป็นเทียบกับตัวเอง** หลักฐานที่เหลือคือ byte-for-byte ของ `0.MD` และ `WAC/A.MD` — งาน R5 เพิ่มเทสต์อิสระ
- `SessionStore.Save`: แท็บที่ส่ง `KeepExistingContent` แต่ไฟล์ `tab-<id>.json` หายไปจากดิสก์ (ถูกลบจากภายนอก) จะถูกเขียนลง manifest เป็น `HasContent = false` และไม่ถูกเขียนใหม่จนกว่าจะแก้ลายอีกครั้ง — โอกาสเกิดต่ำมาก (ต้องมีคนลบไฟล์ใน `sessions\` ระหว่างโปรแกรมเปิด) งาน R5
- `SafeFile.WriteVerified` บน Linux อ่านไฟล์กลับหลัง rename จาก page cache — ยืนยันได้ว่า rename สำเร็จ ไม่ได้ยืนยันว่าลง USB แล้ว (ยังต้องพึ่ง fsync โฟลเดอร์ + ให้ผู้ใช้ eject)
- WPF กับ Avalonia ใช้ `AssemblyName` = `NtcWT` และโฟลเดอร์ session เดียวกัน — ถูกต้องตามที่ตั้งใจ (มองเห็นกันว่า "กำลังทำงาน" ไม่แย่ง session กัน)

#### D.3 แผนแก้ไขรอบถัดไป

ลำดับ: **R1 → R2 → R3 → R4 → R5** ทำได้บนเครื่อง Windows นี้ทั้งหมด; R6 ต้องมีเครื่อง Linux; R7 รอผู้ใช้ตัดสินใจ
ก่อนเริ่ม: งาน `src/NtcWT.Desktop` ยัง**ไม่ได้ commit** — ถามผู้ใช้ว่าจะ commit ก่อนหรือรวมกับรอบนี้ (commit/push เฉพาะเมื่อผู้ใช้สั่ง)

**R1. ชุดทดสอบหน้าจอใน repo + รันบน CI ทั้ง Windows และ Ubuntu** — สำคัญที่สุด

- ทำไม: `NtcWT.Desktop` ~7,500 บรรทัดไม่มีเทสต์ใน repo เลย และ Avalonia headless + Skia รันบน `ubuntu-latest` ได้ จึงเป็นทางเดียวที่จะได้ "ตรวจบน Linux" โดยยังไม่มีเครื่อง
- ทำ:
  - [ ] `tests/NtcWT.Desktop.Tests` (console runner แบบเดียวกับ `tests/NtcWT.Tests`: `Test(...)`/`Check(...)`, exit 1 เมื่อมีข้อล้ม) ตามวิธีใน D.1 ครอบคลุมรายการใน D.0 ทั้ง 44 ข้อ
  - [ ] ให้เทสต์ไม่แตะข้อมูลผู้ใช้: เพิ่มทางกำหนดโฟลเดอร์ข้อมูล (เช่น env `NTCWT_DATA_DIR` ที่ `SessionStore.Default`, `AutoSaveStore.Default`, `AppSettings`, `PatternTileLibrary`, `CrashLog` อ่านร่วมกันจากที่เดียวใน Core) แล้วเทสต์ตั้งเป็นโฟลเดอร์ชั่วคราว
  - [ ] ไม่ใช้ไฟล์ตัวอย่างของ vendor (CI ไม่มี): สร้างไฟล์ทดสอบจาก `Editor.Samples`/`MdCodec.Compile` เอง; เทสต์ byte-for-byte กับไฟล์จริงทำเพิ่มเมื่อพบ `NTC_LEGACY_DIR` (ข้ามได้เหมือนชุด Core)
  - [ ] เพิ่มที่รอบนี้ยังไม่ครอบคลุม: ย่อ-ขยายด้วยจุดจับ, Esc ระหว่างย้าย (`CancelLift`), เทสี/เทลวดลาย, ดูดสี (คลิกขวา), Dither, วงรี/ข้าวหลามตัด/เส้น + Shift, F2 เปลี่ยน Mode/ขนาดแล้วตกลง + undo ขั้นเดียว, F3 คลิกช่องแล้วตกลง, ปิดแล้วเปิดคืน session (สร้าง `MainWindow` ตัวที่สองในโฟลเดอร์ข้อมูลเดียวกันหลังตัวแรกปิด), หน้าแรก
  - [ ] `ci.yml`: เพิ่มขั้น `dotnet run --project tests/NtcWT.Desktop.Tests -c Release` ทั้งสอง OS (Ubuntu อาจต้อง `apt-get install -y libfontconfig1` — ดูจาก error ครั้งแรก)
- เสร็จเมื่อ: เทสต์ผ่านบนเครื่องนี้ และ**หลังผู้ใช้สั่ง push** job `ubuntu-latest` เขียว (เป็นครั้งแรกที่ Core tests และหน้าจอรันบน Linux)

**R2. [ทำแล้ว D.5] `/mnt/` ถูกนับเป็น USB ทุกกรณี** — [RemovableDrives.cs](../src/NtcWT.Core/RemovableDrives.cs) `ListLinuxRemovableMounts`

- อาการ (อ่านจากโค้ด): mount ใดก็ตามใต้ `/mnt/` ผ่านเงื่อนไข `underUserMedia` โดยไม่ตรวจ `/sys/block/<dev>/removable` → ดิสก์ถาวร/แชร์เครือข่ายที่ mount ใต้ `/mnt` (และ `/mnt/c` ใน WSL) ขึ้นในรายการ USB, ถูกเตือนชื่อไฟล์ > 11 ตัว และ**ชื่อไฟล์ถูกเปลี่ยนเป็นตัวพิมพ์ใหญ่ตอนบันทึกเป็น**
- ทำ: `/media/<user>/` และ `/run/media/<user>/` นับเป็น USB เหมือนเดิม (udisks mount เฉพาะสื่อถอดได้); `/mnt/` ต้องผ่าน `IsSysBlockRemovable` ด้วย; แยกส่วน parse `/proc/mounts` เป็นฟังก์ชันล้วนที่รับข้อความ + ตัวตรวจ removable เพื่อเขียนเทสต์ได้บน Windows (กรณี: `/media/u/USB`, `/mnt/data` บน `sda1` ถาวร, `/mnt/usb` บน `sdb1` ถอดได้, ชื่อ mount มีช่องว่าง `\040`, อุปกรณ์ `mmcblk0p1`/`nvme0n1p1`)
- หมายเหตุ: USB hard disk หลายรุ่นรายงาน `removable = 0` — ถ้า mount ใต้ `/media/<user>/` ยังถูกนับ (ถูกต้อง) ถ้า mount เองใต้ `/mnt` จะไม่ถูกนับ (ยอมรับได้ จดไว้ในคู่มือ)

**R3. [ทำแล้ว D.5 — ยังไม่ได้ลองโต้ตอบ] บันทึกผิดแท็บได้ถ้าหน้าต่างเลือกไฟล์ไม่ล็อกหน้าต่างหลัก** — [MainWindow.axaml.cs](../src/NtcWT.Desktop/MainWindow.axaml.cs) `SaveAsync` / `SaveMachineFileAsync` / `OnExport`

- อาการ (อ่านจากโค้ด **ยังไม่ได้ทำซ้ำ** — ขึ้นกับว่า file picker ของ Linux desktop นั้นเป็น modal จริงหรือไม่): `SaveAsync` รอ `SaveFilePickerAsync` แล้ว `SaveMachineFileAsync` จึงอ่าน `editor.Doc` — ถ้าระหว่างหน้าต่างเลือกไฟล์เปิดอยู่ผู้ใช้สลับแท็บ/ปิดแท็บได้ ลายของ**แท็บอื่น**จะถูกบันทึกลงชื่อที่เลือก และ `editor.FilePath` ของแท็บนั้นถูกเปลี่ยน
- ตัว WPF ไม่มีปัญหานี้ (หน้าต่างของ Windows เป็น modal และโค้ดเป็น synchronous)
- ทำ: จำแท็บที่ใช้อยู่ (`ActiveDoc`/`Id`) ก่อน `await` แรก แล้วหลังทุก `await` ที่เป็นหน้าต่างของระบบให้ตรวจว่ายังเป็นแท็บเดิม — ถ้าไม่ใช่ให้ยกเลิกพร้อมข้อความ; หรือง่ายกว่า: ตั้งธง "กำลังเปิดหน้าต่างระบบ" ให้ `OnKey`/เมนู/แท็บ ไม่รับคำสั่งระหว่างนั้น (ครอบคลุม `OnOpen` ผ่านปุ่มหน้าต่างระบบ, `OnImportImage`, `OnExport` ด้วย)
- เทสต์ (ใน R1): เรียก `SaveAsync(null)` ไม่ได้ในโหมดไม่มีจอ (picker คืน null) — แยกส่วน "บันทึกเอกสาร X ลง path" ให้รับเอกสารเป็นพารามิเตอร์ แล้วเทสต์ว่าสลับแท็บระหว่างทางไม่เปลี่ยนเอกสารที่ถูกบันทึก

**R4. เรื่องเล็กของตัว Avalonia**

- [x] **ไฟล์ Linux จาก CI ไม่มีสิทธิ์ execute**: `actions/upload-artifact` ไม่เก็บ permission → ใน `ci.yml` ให้ `chmod +x` แล้ว `tar -czf NtcWT-linux-x64.tar.gz` ก่อน upload (รวมกับ L4: ใส่ `ntcwt.desktop`, ไอคอน PNG, คู่มือสั้นไว้ใน tar เดียวกัน)
- [x] ปุ่ม **"หน้าต่างเปิดไฟล์ของ Windows..."** ใน `PatternOpenWindow` ขึ้นบน Linux ด้วย → "หน้าต่างเปิดไฟล์ของระบบ..." (ค้นคำว่า "ของ Windows" ทั้ง `src/NtcWT.Desktop`)
- [x] `Avalonia.Fonts.Inter` อยู่ใน [NtcWT.Desktop.csproj](../src/NtcWT.Desktop/NtcWT.Desktop.csproj) แต่ไม่มีที่ใช้ (ไม่มี `WithInterFont`, ฟอนต์จริงคือ Sarabun) → ลบออก ลดขนาดไฟล์
- [x] หัวแท็บใน `PreflightWindow` ("รายการตรวจสอบ" / "ตารางการใช้สี") ตัวใหญ่กว่าที่เหลือของโปรแกรมมาก → กำหนดขนาดใน `App.axaml` สไตล์ `TabItem`
- [x] `Program.cs` กับ `MainWindow.Screenshot.cs` อ่าน `--screenshot` ซ้ำกันสองที่ (`App.ScreenshotPath` ไม่ถูกใช้จริง: `_ = screenshotPath`) → เหลือที่เดียว
- [x] ป้ายปุ่มลัด "พอดีหน้าจอ" แสดง `D0` (จดไว้แล้วใน L3 ข้อ 4) → ใส่ข้อความ `InputGesture` เองเป็น `0`
- [x] ไม่มี `Assets/app.png` สำหรับไอคอนบน Linux (มีแต่ `.ico`) — ทำพร้อม L4

**R5. เสริมความมั่นใจใน Core (เล็ก)**

- [ ] เทสต์อิสระของ Mode 1: เขียนตรรกะเดิมแบบตรงไปตรงมาในเทสต์ (หาบิตจาก c_table → KNIT/TUCK/MISS ต่อช่อง) แล้วเทียบกับ `Compile` ทุกช่อง สำหรับ c_table ค่าเริ่มต้น, c_table ที่มีรหัสซ้ำ, mask ศูนย์, Feeder มากกว่าจำนวน mask
- [ ] `SessionStore.Save`: เมื่อ `KeepExistingContent` แต่ไม่มีไฟล์/เวอร์ชันไม่ตรง ให้**คืนค่าให้ผู้เรียกรู้** (เช่นล้าง `writtenVersions` ของแท็บนั้นแล้วคืน false) เพื่อให้รอบถัดไปส่ง `Content` มาเขียนใหม่ แทนการเขียน manifest ว่าไม่มีงานค้าง + เทสต์ (ลบไฟล์ tab ระหว่างสอง Save)
- [ ] ลองตัว WPF 1.4.3 ด้วยมือสั้นๆ: วาด → รอ 10 วินาที → kill → เปิดใหม่ งานกลับมา (ยืนยัน A3 บนของจริง) และจับเวลา `SaveSession` กับลาย 5,000×5,000 (A3 ระบุให้วัด ยังไม่มีตัวเลขในเอกสาร)

**R6. ต้องมีเครื่อง Linux จริง (= L4 ที่เหลือ + L5 ทั้งหมด ข้างบน)** — ไม่เปลี่ยนจากเดิม เพิ่มข้อที่ต้องดูเป็นพิเศษจากรอบนี้:

- หน้าต่างเลือกไฟล์ของระบบเป็น modal หรือไม่ (ยืนยัน/ตัดข้อ R3)
- ตัวกรองไฟล์ `*.md`/`*.MD` ใน picker, ลากไฟล์จากตัวจัดการไฟล์มาวาง
- เลขเลือกสีบนแป้นไทย: `OnKey` (ผ่าน `PhysicalKey`) กับ `OnTextInput` ไม่ทำงานซ้อนกันจนผิด (ผลซ้อนไม่อันตราย — เลือกสีเดิมซ้ำ — แต่ให้ดูข้อความสถานะ)
- รัน `./NtcWT --screenshot x.png` เป็นอย่างแรกบนเครื่องที่ลงใหม่ เพื่อรู้ว่าขาดไลบรารีระบบตัวไหน

**R7. [ทำแล้ว D.6 — ผู้ใช้สั่ง 2026-11-11] โค้ดหน้าจอซ้ำสองชุด**

- `src/NtcWT.App` (WPF) กับ `src/NtcWT.Desktop` (Avalonia) เกือบเหมือนกันบรรทัดต่อบรรทัด (เทียบชื่อเมธอดทั้งสองชุดแล้วต่างกันเฉพาะ API ของเฟรมเวิร์ก) — แก้บั๊ก/เพิ่มฟีเจอร์ต้องทำสองที่ และ `dist\NtcWT.exe` ที่ส่งโรงงานตอนนี้ยังเป็นตัว WPF
- ตัว Avalonia รันบน Windows ได้อยู่แล้ว — ข้อเสนอ: เมื่อ R1–R3 เสร็จ ให้ผู้ใช้ลองตัว Avalonia บน Windows กับงานจริงช่วงหนึ่ง ถ้าไม่พบปัญหาให้เปลี่ยน exe ที่ส่งโรงงานเป็นตัว Avalonia แล้วลบ `src/NtcWT.App` (ยังดูย้อนหลังได้ใน git) และแก้คำสั่ง publish ใน §2 + `ci.yml`
- จนกว่าจะตัดสินใจ: **บั๊กที่แก้ในตัวหนึ่งต้องแก้อีกตัวด้วยเสมอ**

#### D.5 รอบที่ทำบน Debian 12 x64 (2026-11-11) — ทำ R2, R3, R4 และ L4 แล้ว

เครื่องพัฒนาตอนนี้เป็น **Debian 12 (bookworm) x64 มีจอ (X11)** — ติดตั้ง .NET SDK 8.0.428 แบบไม่ใช้ sudo ไว้ที่ `~/.dotnet` (ไม่อยู่ใน PATH: `export PATH=$HOME/.dotnet:$PATH`); ไม่มีไฟล์ตัวอย่าง `PaiLung NtcWT/` บนเครื่องนี้ (byte-for-byte ถูก skip)

| ตรวจอะไร | ผล |
|---|---|
| ชุดทดสอบ Core บน Linux (ครั้งแรก) | `57 passed, 0 failed, 1 skipped` (skipped = ไม่มีไฟล์ตัวอย่าง) |
| Build `NtcWT.Desktop` Release บน Linux | 0 warning, 0 error |
| `dotnet run … --screenshot` และ binary single-file จาก `make-tarball.sh` `--screenshot` | exit 0 ภาพหน้าแรกถูกต้อง **ฟอนต์ไทยอ่านได้** ไม่ต้องลงไลบรารีเพิ่ม |
| เปิดหน้าต่างจริงบน X11 10 วินาที | ไม่มี error; สร้าง `~/.local/share/NtcWT/settings.json` |
| `install.sh` / `--uninstall` ใน HOME ชั่วคราว | วาง binary + `.desktop` + ไอคอนถูกที่ และลบออกหมด |

สิ่งที่แก้:

- **R2** `SystemRemovableDrives.ParseRemovableMounts` (ฟังก์ชันล้วน) + `BlockDeviceName`: `/media/<user>/`, `/run/media/<user>/` = USB; ที่อื่นรวม `/mnt/` ต้อง `/sys/block/<dev>/removable = 1` — เทสต์ใหม่ครอบคลุมทุกกรณีใน R2 (+ `\040`, `\r\n`, mount ที่หายไป, `//nas`, `/mnt/c` ของ WSL)
- **R3** `ShowSystemDialogAsync` ปิด `IsEnabled` ของเนื้อหาหน้าต่างหลัก + `OnKey`/`OnTextInput`/ลากวาง ไม่รับคำสั่งระหว่างหน้าต่างเลือกไฟล์ของระบบเปิดอยู่ และ `StillOnTab` ตรวจหลังเลือกไฟล์ว่ายังเป็นแท็บเดิม (บันทึกเป็น, ส่งออก, นำเข้ารูป) ไม่เช่นนั้นยกเลิกพร้อมข้อความ — **ยังไม่ได้ลองโต้ตอบ** (รอ R1 / ลองด้วยมือ)
- **R4** ลบ `Avalonia.Fonts.Inter`; สไตล์ `TabItem` 13 px ใน `App.axaml` (ยังไม่ได้ดูภาพ Pre-flight); `--screenshot` อ่านที่เดียว (`MainWindow.ScreenshotPath`, ตัด `App.ScreenshotPath` และพารามิเตอร์ constructor — `new MainWindow()`); เมนู "พอดีหน้าจอ (0)" แทน `D0`; `Assets/app.png` (256 px จาก `.ico`); ปุ่ม "หน้าต่างเปิดไฟล์ของ…" ใช้ `AppTheme.PlatformLabel` อยู่แล้ว
- **L4** `packaging/linux/`: `make-tarball.sh` (publish + `dist/NtcWT-linux-x64.tar.gz` ที่ binary มีสิทธิ์ execute), `install.sh` (ติดตั้งเฉพาะผู้ใช้ ไม่ใช้ sudo, `--uninstall`), `ntcwt.desktop`, `README.txt` ภาษาไทย; `ci.yml` ใช้สคริปต์นี้และ upload ไฟล์ `.tar.gz` — **CI ยังไม่ได้รัน** (ยังไม่ push)

ที่เหลือ: **R1** (ชุดทดสอบหน้าจอใน repo — ตอนนี้รันบนเครื่อง Linux นี้ได้โดยตรงแล้ว), **R5**, ส่วน L5/R6 ที่ต้องลองด้วยมือบนเครื่องนี้ (หน้าต่างเลือกไฟล์เป็น modal หรือไม่, ลากไฟล์มาวาง, แป้นไทย, USB จริง, kill แล้วเปิด session คืน), และ R7

#### D.6 หน้าจอชุดเดียว (1.5.0, 2026-11-11, branch `avalonia-only`)

ผู้ใช้สั่ง "เริ่ม branch ใหม่แล้วทำ avalonia ชุดเดียว" (ทำ R7 โดยข้ามขั้น "ลองตัว Avalonia บน Windows ก่อน")

- ลบ `src/NtcWT.App` (WPF) และเอาออกจาก `NtcWT.sln`; เวอร์ชัน 1.5.0 ใน `Directory.Build.props`
- `ci.yml`: Windows publish `src/NtcWT.Desktop` เป็น `dist/win-x64/NtcWT.exe` (artifact `NtcWT-win-x64`), Linux ใช้ `packaging/linux/make-tarball.sh`
- ตรวจว่าตัว Avalonia มีของที่ตัว WPF ใช้เฉพาะ Windows: แถบชื่อหน้าต่างมืด (`RequestedThemeVariant="Dark"` — Avalonia ตั้งให้เองบน Windows 10/11, **ยังไม่ได้ดูบนเครื่องจริง**), ตรวจหน้าต่างหลุดจอตอนเปิดคืน (`RestoreLayout` ใช้ `Screens`), หน้าต่างเลือกไฟล์ของระบบ, คัดลอกข้อความจากกล่องข้อความ, `app.manifest` PerMonitorV2 — มีครบ
- path ข้อมูลผู้ใช้ไม่เปลี่ยน (`%LOCALAPPDATA%\NtcWT`, ชื่อ assembly `NtcWT` เหมือนเดิม) → ผู้ใช้ตัว WPF เดิมได้ settings/session/ไฟล์ล่าสุดกลับมา
- **ความเสี่ยง:** ตัว Avalonia บน Windows เคยตรวจแค่แบบไม่มีจอ (D.0, 44 ข้อ) + `--screenshot` — ก่อนส่งโรงงานให้เปิด `NtcWT.exe` 1.5.0 บน Windows จริงแล้วลองรายการ "ยังไม่ได้ตรวจ" ใน D.0 (หน้าต่างเลือกไฟล์, ลากวาง, จุดจับ, DPI ≠ 100%, USB) อย่างน้อยหนึ่งรอบ; ถ้าเจอปัญหาหนัก `dist\NtcWT.exe` 1.4.3 (WPF) ยัง build ได้จาก `main`

#### D.7 บั๊กสเกลจอ (ผู้ใช้แจ้ง 2026-11-11 บน Windows, 1.5.0)

- อาการ: เครื่องมือรูปทรง คลิกลากแล้วมุมไม่ตรงเมาส์ ยิ่งลากไกลยิ่งคลาด
- สาเหตุ: `PatternCanvas` และ `PreviewPane` สร้าง `WriteableBitmap` ที่ DPI `96 × RenderScaling` แล้ว `DrawImage(bitmap, rect)` — Avalonia ใช้ขนาดต้นทางเป็น DIP จึงวาดเฉพาะส่วนซ้ายบน 1/scale ของภาพขยายเต็มกระดาน ภาพลายจึงใหญ่กว่าที่ไม้บรรทัด/เมาส์คิด (Windows สเกล 125%/150% เป็นค่าปกติของโน้ตบุ๊ก; เครื่อง Linux ที่ตรวจเป็น 100% จึงไม่เห็น) — ตัว WPF ไม่มีปัญหานี้เพราะ WPF ใช้ทั้งภาพเสมอ
- แก้: สร้าง bitmap ที่ 96 DPI (ยังเป็น 1 พิกเซลต่อพิกเซลจอเหมือนเดิม) ทั้งสองที่
- ตรวจ: ทำซ้ำบน Linux ด้วย `AVALONIA_GLOBAL_SCALE_FACTOR=1.5 NtcWT --screenshot x.png ไฟล์.MD` — ก่อนแก้ ลายเริ่มที่ x≈443 แต่ไม้บรรทัดเข็ม 0 อยู่ที่ x≈340 (ต่างกัน 1.5 เท่า) หลังแก้ตรงกันที่ 100/125/150% **ยังไม่ได้ลองลากด้วยเมาส์บน Windows จริง**
- เพิ่ม: ย้ายหน้าต่างไปจอที่สเกลต่างกัน (เช่น โน้ตบุ๊ก 150% → จอนอก 100%) ขนาด DIP อาจไม่เปลี่ยน → `MainWindow` ฟัง `ScalingChanged` แล้ววาดกระดาน/พรีวิวใหม่ (ทำซ้ำบน Linux ไม่ได้ — ต้องลองบน Windows ที่มี 2 จอ); ตรวจภาพที่ 175% แล้วตรงกัน
- ใช้วิธีนี้ตรวจที่สเกลจอ 125%/150% ทุกครั้งที่แก้การวาดภาพบนกระดานหรือพรีวิว

#### D.4 สถานะเอกสาร

- บรรทัดสรุปใน [TODO.md](../TODO.md) เคยเขียนว่า L3 "ครบ 1:1 กับ WPF" — แก้แล้วให้ตรงกับที่ตรวจจริง (D.0) การเทียบชื่อเมธอด/เมนูของสองชุดไม่พบคำสั่งที่ขาด แต่ "ครบ" ยังต้องยืนยันด้วย R1 + R6
- รายการ L3 ข้อ 1–9 ข้างบนเป็นคำบรรยายของผู้พอร์ต ส่วนที่มีหลักฐานจากการรันคือ D.0 เท่านั้น

---

### 11.E ผลรีวิวรอบสาม (2026-11-23, 1.5.0 branch `avalonia-only`) — แผนแก้ไข F1–F14

> **เริ่มงานต่อจากตรงนี้** (ควบคู่กับงานค้างจาก §11.D: `R1`, `R5`, `R6` และระยะ 1 เครื่องทอจริง)
> ที่มา: ผู้ใช้สั่งรีวิวทั้งโปรเจกต์หลังย้ายเป็น Avalonia ชุดเดียว (`1.5.0`, branch `avalonia-only`) รอบนี้**ไม่ได้แก้โค้ดโปรแกรม** — อัปเดตเฉพาะเอกสารส่งต่องาน (`docs/HANDOFF.md` และ `TODO.md`)

#### E.0 สิ่งที่ตรวจแล้วในรอบนี้

| ตรวจอะไร | วิธี | ผล |
|---|---|---|
| Build Solution | `dotnet build NtcWT.sln --no-restore` (.NET SDK `8.0.428` บน Windows) | `0 Warning(s), 0 Error(s)` |
| ชุดทดสอบ Core | `dotnet run --project tests/NtcWT.Tests --no-build` | `57 passed, 0 failed, 1 skipped` (เครื่องนี้ไม่มีโฟลเดอร์ `PaiLung NtcWT/`, ยังไม่ได้รัน byte-for-byte กับไฟล์ตัวอย่าง 10 ไฟล์) |
| ตรวจโค้ดทั้งโปรเจกต์ | อ่านโค้ดครบทุกไฟล์ใน `src/NtcWT.Core/`, `src/NtcWT.Desktop/`, `tests/NtcWT.Tests/`, `packaging/linux/`, `.github/workflows/ci.yml`, `.gitattributes` | พบรายการต้องแก้ไขใหม่ 14 กลุ่ม (`F1–F14`) |
| ตรวจ line ending แพ็กเกจ Linux | อ่านไบต์จริงของ `packaging/linux/install.sh`, `make-tarball.sh`, `ntcwt.desktop` | พบ `CRLF=True` ทั้ง 3 ไฟล์ (`F10`) |

กติกาเดิมยังใช้ครบทุกข้อ: **เขียนเทสต์ให้ล้มก่อนแล้วจึงแก้** (โดยเฉพาะส่วน Core/Codec), ทุกการแก้ส่วน codec ต้องรัน `NTC_REQUIRE_SAMPLES=1` ให้ไฟล์ตัวอย่าง 10 ไฟล์ผ่าน byte-for-byte, ห้ามแตะ `PaiLung NtcWT/`, และเพิ่ม `<Version>` ใน `Directory.Build.props` เมื่อออกตัวติดตั้งใหม่

---

#### E.1 สำคัญมาก (High — ความถูกต้องของไฟล์เครื่องทอ / ฟีเจอร์หลักเสีย / เสี่ยงแครช)

##### F1. ลดจำนวน Feeder ใน Mode 1 (F2) ไม่ล้าง `KnitMasks`/`TuckMasks` ของ Feeder ที่ตัดทิ้ง → ไฟล์ที่บันทึกเปิดกลับมาตกเป็น `RawRows`

- **จุดที่พบ**: [Dialogs.cs:743–755](../src/NtcWT.Desktop/Dialogs.cs), [Dialogs.cs:861–866](../src/NtcWT.Desktop/Dialogs.cs), [MdCodec.cs:216–222](../src/NtcWT.Core/MdCodec.cs), [MdCodec.cs:301–305](../src/NtcWT.Core/MdCodec.cs)
- **อาการและสาเหตุ**:
  - เปิดลาย Mode 1 ที่มี 4 Feeder (`KnitMasks[0..3]` ไม่เป็น 0) → เข้า F2 เปลี่ยนจำนวน Feeder จาก `4` → `3` → บันทึก `.MD`
  - `MachineWindow` เปลี่ยนเฉพาะ `st.FeederCount = 3` (และล้าง `HeaderCField = 0`) แต่ไม่ล้าง `KnitMasks[3..23]` / `TuckMasks[3..23]`
  - `MdCodec.Compile` ขยายแถวแค่ 3 แถวต่อแถวลาย (`StorageHeight = LogicalHeight * 3`) แต่ `BuildHeader` เขียน mask ครบทั้ง 24 ช่อง (รวม `KnitMasks[3]` ที่ไม่เป็น 0)
  - เมื่อเปิดไฟล์นั้นกลับมา `ParseHeaderSettings` นับ `lastNonzeroF = 3` → ได้ `s.FeederCount = 4` → `LoadLogicalDesign` ตรวจ `(long)lh * 4 > raster.Height` ล้ม → ตกไปเปิดเป็น `RawRows = true` พร้อม `FeederCount = 4` (header ไม่สอดคล้องกับ payload และเสี่ยงให้เครื่องทอตีความผิด)
- **วิธีแก้**: เมื่อลด `FeederCount` ใน `MachineWindow` (และในปุ่มตั้งแบบ Jacquard มาตรฐานของ `FeederWindow`) ให้ล้าง `KnitMasks[i] = 0; TuckMasks[i] = 0;` สำหรับทุก `i >= f` (ไม่เปลี่ยนการเขียนไฟล์ที่ไม่ได้แก้เพื่อคง byte-for-byte)
- **เทสต์/ตรวจ**: เพิ่มเทสต์สร้างลาย Mode 1 แบบ 4 Feeder → ลดเป็น 3 Feeder + ล้าง mask เกินจำนวน → `Compile` → `PatternFile.Open` ต้องได้ `RawRows == false` และ `FeederCount == 3` และลายตรงทุกช่อง

##### F2. เลือก "ค่าสำเร็จรูป" (Machine Preset) ในหน้าต่าง F2 ไม่นำ `KnitMasks`/`TuckMasks` ไปใช้

- **จุดที่พบ**: [Dialogs.cs:681–693](../src/NtcWT.Desktop/Dialogs.cs), [Dialogs.cs:743–755](../src/NtcWT.Desktop/Dialogs.cs), [MdSettings.cs:120–135](../src/NtcWT.Core/MdSettings.cs)
- **อาการและสาเหตุ**: `MachinePreset.ApplyTo()` ไม่เคยถูกเรียกใน UI — `preset.SelectionChanged` กรอกเฉพาะ `mode`, `gaugeBox`, `needlesBox`, `feeders`, `fourWay`, `slv`, `slvValue` (และไม่รีเซ็ต `knitTran` เป็น 1) พอผู้ใช้กดตกลง `KnitMasks`/`TuckMasks` ยังเป็นค่าเก่า (เช่น เปลี่ยนจาก Mode 2 ที่ mask เป็น 0 มาเลือก Preset `WAC-3800 3C Jacquard` → ฟีดเดอร์ทั้ง 3 ตัวเป็น dead feeder ลายทั้งหมดคอมไพล์เป็น MISS; หรือจาก 3C เปลี่ยนเป็น `4C Jacquard` → F4 ไม่มี mask และ TuckMasks ค้างของ 3C)
- **วิธีแก้**: จำ `MachinePreset` ที่เลือกใน `MachineWindow` (รีเซ็ต `knitTran.SelectedIndex = 0` เมื่อเลือก Preset ด้วย) และตอนกดตกลงให้ apply mask จาก Preset (พร้อมล้าง `CTable` ที่เป็น 0 ทั้งหมดให้กลับเป็นค่าเริ่มต้นหากเปลี่ยนเข้า Mode 1) ก่อนทับด้วยค่าที่ผู้ใช้แก้ในช่องกรอก
- **หมายเหตุ**: ยังคงประเด็นใน `TODO.md` ระยะ 1 เรื่องถามโรงงานว่า TUCK ตั้งต้นของ 3C Jacquard ควรเป็น 0 หรือ 2,4,1

##### F3. เปิดไฟล์ `.WAC` แล้ว "บันทึกเป็น" `.MD` ยังเขียน Header Prefix เป็น `@HDR  3J`

- **จุดที่พบ**: [MdCodec.cs:256–268](../src/NtcWT.Core/MdCodec.cs), [PatternFile.cs:59](../src/NtcWT.Core/PatternFile.cs)
- **อาการและสาเหตุ**: ไฟล์ `.WAC` มี `RawPrefix8 = "@HDR  3J"` และ `WacFormat = true` เมื่อสั่ง Save As เป็น `.MD` (`s.WacFormat = false`) เงื่อนไข `bool keepHdrPrefix = s.RawPrefix8 is { Length: 8 } && s.RawPrefix8[0] == (byte)'@';` ยังเป็น `true` ทำให้ `BuildHeader` คัดลอก `"@HDR  3J"` ทับลงในไฟล์ `.MD` แทน `"m N\n"` หรือ `"@HDR  SC"`
- **วิธีแก้**: เก็บ `RawPrefix8` เฉพาะเมื่อไม่ใช่ `"@HDR  3J"` (เช่น `!s.RawPrefix8.AsSpan().SequenceEqual("@HDR  3J"u8)`) เพื่อยังคง `"@HDR  SC"` ของไฟล์ Mode 1 อย่าง `USER/0.MD` ได้ byte-for-byte เหมือนเดิม
- **เทสต์**: เพิ่มเทสต์บันทึกเป็น `.WAC` → เปิดกลับ → บันทึกเป็น `.MD` → ตรวจ prefix 8 ไบต์แรกต้องไม่ใช่ `"@HDR  3J"`

##### F4. `BitmapHelper` เสี่ยง `int` overflow เมื่อเปิด/นำเข้ารูปภาพหรือ PCX ขนาดใหญ่มาก

- **จุดที่พบ**: [BitmapHelper.cs:45–51](../src/NtcWT.Desktop/BitmapHelper.cs), [BitmapHelper.cs:120–141](../src/NtcWT.Desktop/BitmapHelper.cs), [MainWindow.axaml.cs:1311–1313](../src/NtcWT.Desktop/MainWindow.axaml.cs)
- **อาการและสาเหตุ**: `DecodePcx` รับได้ถึง `16,384 × 65,535` (~1.07 พันล้านจุด) แต่ `BitmapHelper.DecodePicture` คำนวณ `new byte[pcx.Width * pcx.Height * 4]` ด้วย `int` (ล้นทันทีเมื่อเกิน ~536 ล้านพิกเซล) และ `CopyBgra` คำนวณ `new byte[w * h * 4]` ด้วย `int` เช่นกัน — ถ้าล้นแล้ว wrap เป็นค่าบวกเล็กๆ จะโยน `IndexOutOfRangeException` ซึ่งไม่อยู่ใน `catch` ของ `OpenPathAsync`/`OnImportImage` ทำให้หลุดไป crash handler
- **วิธีแก้**: คำนวณ `(long)w * h * 4` และตรวจขอบเขต (`w <= MdCodec.MaxWidth`, `h <= MdCodec.MaxHeight`, `bytes <= Array.MaxLength` หรือ `MaxExportPixels`) ก่อนจอง buffer พร้อมโยน `MdFormatException`

##### F5. `PatternCanvas.StartMove` เสี่ยง `NullReferenceException` ถ้า Selection ถูกล้างขณะกดเมาส์ค้างก่อนเริ่มลาก

- **จุดที่พบ**: [PatternCanvas.cs:301–315](../src/NtcWT.Desktop/PatternCanvas.cs), [PatternCanvas.cs:803–823](../src/NtcWT.Desktop/PatternCanvas.cs)
- **อาการและสาเหตุ**: กดปุ่มซ้ายค้างในกรอบ Selection (`pendingMove` ถูกตั้งค่า) → กด `Ctrl+D` หรือ `Esc` ก่อนขยับเมาส์ (`Editor.Selection` เป็น `null` แต่ `pendingMove` ไม่ได้ถูกล้างใน `CancelPlacement()` หรือ `OnKey`) → ขยับเมาส์ 1 เข็ม → `StartMove` เรียก `var block = Editor.LiftSelection()!;` ได้ `null` แล้วส่งเข้า `BeginPlacePicture` → `Render()` โยน `NullReferenceException`
- **วิธีแก้**: ล้าง `pendingMove = null` ใน `CancelPlacement()` และตรวจ `if (Editor.LiftSelection() is not { } block) { ReleaseCapture(); return; }` ใน `StartMove`

---

#### E.2 ปานกลาง (Medium — UX/Session, Cross-platform Linux, ประสิทธิภาพ/หน่วยความจำ, Validator)

##### F6. กู้คืน Session ตอนเปิดโปรแกรมทำค่า Zoom/Pan (`CamX`/`CamY`/`Zoom`) ของแท็บหาย

- **จุดที่พบ**: [MainWindow.Tabs.cs:372–386](../src/NtcWT.Desktop/MainWindow.Tabs.cs), [MainWindow.axaml.cs:367–373](../src/NtcWT.Desktop/MainWindow.axaml.cs)
- **อาการและสาเหตุ**: `RestoreSession()` โหลด `CamX`/`CamY`/`Zoom` เข้า `tabs` แล้วเรียก `SwitchToTab` (เมื่อ `ActiveIndex != 0`) และ `SaveSession()` ซึ่งทั้งคู่เรียก `RememberView(ActiveDoc)` เขียนทับค่าที่เพิ่งกู้คืนด้วยค่าเริ่มต้นของ `canvas` (`0, 0, 12`) ก่อนที่ `OnLoaded` จะเรียก `ApplyView(ActiveDoc)`
- **วิธีแก้**: ห้ามเรียก `RememberView` ระหว่าง `RestoreSession()` (หรือส่งธง `rememberCurrent: false` ให้ `SwitchToTab` และ `CaptureSessionSnapshot` ตอนกู้คืนเริ่มต้น)

##### F7. ปุ่มลัด `Ctrl+*` ทั้งหมด (และ `Ctrl+C` ใน `Msg`) ไม่มี fallback เป็น `e.Key` เมื่อ `PhysicalKey` เป็น `None`

- **จุดที่พบ**: [MainWindow.axaml.cs:1932–1971](../src/NtcWT.Desktop/MainWindow.axaml.cs), [Msg.cs:153](../src/NtcWT.Desktop/Msg.cs)
- **อาการและสาเหตุ**: ปุ่มลัดแบบไม่กด Ctrl มี `HandleLogicalKeyShortcut(e.Key, shift)` รองรับ Wayland/remote X11 ที่ไม่ส่ง `PhysicalKey` แต่บล็อก `if (ctrl)` และ `Msg.cs` ตรวจเฉพาะ `e.PhysicalKey` (ยกเว้น `Key.Tab`) ทำให้ `Ctrl+S/Z/Y/O/N/C/V/W/A/D/I` ไม่ทำงานเมื่อ `PhysicalKey == PhysicalKey.None`
- **วิธีแก้**: เพิ่ม fallback เทียบ `e.Key` เมื่อ `e.PhysicalKey` ไม่ตรง/เป็น `None` ในทั้งสองจุด

##### F8. ยกเลิก Save As ที่หน้า Pre-flight ยังทิ้งชื่อ Header ใหม่และสถานะ `Dirty` ค้างในเอกสาร (Undo ไม่ได้)

- **จุดที่พบ**: [MainWindow.axaml.cs:1416–1422](../src/NtcWT.Desktop/MainWindow.axaml.cs), [MainWindow.axaml.cs:1462–1467](../src/NtcWT.Desktop/MainWindow.axaml.cs)
- **อาการและสาเหตุ**: `SaveAsync` เรียก `SetHeaderName(nameDlg.HeaderName)` ก่อน `SaveMachineFileAsync` (ซึ่งเปิด `PreflightWindow`) หากผู้ใช้กดยกเลิกใน Pre-flight เอกสารเดิมถูกเปลี่ยน `PatternName` + `Dirty = true` ค้างไปแล้ว และเพราะ `SetHeaderName` ไม่เรียก `PushUndo()` จึงกด `Ctrl+Z` ย้อนไม่ได้และทำ `cleanStateId` หาย
- **วิธีแก้**: ส่ง `headerName` ที่เลือกเป็นพารามิเตอร์เข้า `SaveMachineFileAsync` แล้วค่อย commit ลง `editor` หลังบันทึกสำเร็จ; ส่วนการแก้ชื่อโดยตรง (`OnEditHeaderNameQuick`/Preflight) ให้ผ่าน `editor.ChangeSettings(...)` เพื่อให้ Undo ได้

##### F9. กดบันทึก (`Ctrl+S`), ส่งออก, Redo หรือปิดโปรแกรมระหว่างกำลังลากย้ายบล็อก (`LiftSelection`) จะบันทึกรูโหว่ลงไฟล์/Session

- **จุดที่พบ**: [MainWindow.axaml.cs:1429](../src/NtcWT.Desktop/MainWindow.axaml.cs), [MainWindow.axaml.cs:1639–1658](../src/NtcWT.Desktop/MainWindow.axaml.cs), [MainWindow.axaml.cs:1684](../src/NtcWT.Desktop/MainWindow.axaml.cs)
- **อาการและสาเหตุ**: `LiftSelection()` ลบพื้นที่เดิมเป็น `EraseCode` ระหว่างที่บล็อกลอยอยู่ แต่ `SaveAsync`, `OnExport`, `OnRedo`, `OnClosing` ไม่ได้เรียก `canvas.CancelPlacement()` ก่อน ทำให้บันทึกหรือเก็บ session ออกไปเป็นรูโหว่และบล็อกที่ยกอยู่สูญหาย
- **วิธีแก้**: เรียก `canvas.CancelPlacement()` ที่ต้น `SaveAsync`, `OnExport`, `OnRedo`, `OnClosing` (และคำสั่งแก้ไขทั้งผืนอย่าง `OnShiftHalf`/`OnFlipH`/`OnFlipV`/`OnResize`/`OnClear`)

##### F10. แพ็กเกจ Linux: สคริปต์ `install.sh`, `make-tarball.sh`, `ntcwt.desktop` มี Line Ending เป็น CRLF

- **จุดที่พบ**: [.gitattributes](../.gitattributes), [packaging/linux/install.sh](../packaging/linux/install.sh), [packaging/linux/make-tarball.sh](../packaging/linux/make-tarball.sh), [packaging/linux/ntcwt.desktop](../packaging/linux/ntcwt.desktop)
- **อาการและสาเหตุ**: `.gitattributes` มีแค่ `* text=auto` ทำให้บน Windows ไฟล์ `.sh` ถูก checkout เป็น CRLF — ถ้าแพ็ก `tar.gz` จาก Windows/WSL แล้วนำไปรัน `./install.sh` บน Debian จะล้มด้วย `#!/bin/sh^M: bad interpreter`
- **วิธีแก้**: เพิ่ม `*.sh text eol=lf` และ `*.desktop text eol=lf` ใน `.gitattributes` และแปลงไฟล์ใน `packaging/linux/` เป็น LF (พร้อม quote `Exec="@BIN@" %f` ใน `ntcwt.desktop` เผื่อ `$HOME` มีช่องว่าง)

##### F11. รายละเอียด Linux USB Detection & `SafeFile`

- **Linux Live USB / SD-card boot** ([RemovableDrives.cs:29–31, 86–105](../src/NtcWT.Core/RemovableDrives.cs)): ถ้า `/` อยู่บนอุปกรณ์ที่ `/sys/block/<dev>/removable == 1` `ParseRemovableMounts` จะรวม `"/"` เข้ามา ทำให้ `IsRemovablePath` คืน `true` สำหรับทุกไฟล์ทั้งระบบ — ควรข้าม `"/"`, `"/boot"`, `"/boot/efi"`, `"/cdrom"` (+ เพิ่มเทสต์)
- **เงื่อนไขแปลงชื่อตัวพิมพ์ใหญ่บน USB Linux** ([MainWindow.axaml.cs:1456](../src/NtcWT.Desktop/MainWindow.axaml.cs)): `if (!File.Exists(upperPath) || File.Exists(path))` บน USB ที่สนตัวพิมพ์ (ext4) ที่มีทั้ง `foo.md` และ `FOO.MD` จะเปลี่ยนปลายทางจาก `foo.md` ไปเขียนทับ `FOO.MD` เงียบๆ — ปรับเงื่อนไขให้ปลอดภัยขึ้นและตรวจเติม `.MD` หาก picker Linux ไม่เติมนามสกุลให้
- **ส่งออก `.WAC` ลง USB** ([MainWindow.axaml.cs:1592](../src/NtcWT.Desktop/MainWindow.axaml.cs)): ข้าม `ConfirmUsbFileNameAsync` และกฎชื่อตัวพิมพ์ใหญ่บน USB Linux ทั้งที่ `.WAC` เป็นไฟล์เครื่องทอเช่นกัน
- **`SafeFile.WriteDurably`** ([SafeFile.cs:15–31](../src/NtcWT.Core/SafeFile.cs)): ใช้ชื่อตายตัว `path + ".tmp"` เสี่ยงชนกันเมื่อเปิดหลายหน้าต่างเขียน `settings.json`/`fill-patterns.json` พร้อมกัน (ควรใส่ PID/GUID ต่อท้าย) และบน Linux ยังไม่เรียก `SyncDirectory(dir)` หลัง `File.Move` ทำให้การรับประกันกันไฟดับของ `SessionStore` บน ext4 ยังไม่สมบูรณ์

##### F12. ประสิทธิภาพและหน่วยความจำบนลายใหญ่ / `WriteableBitmap` / Background Task

- **โคลน `Cells` ทั้งผืนทุก mouse move** ([PatternCanvas.cs:753](../src/NtcWT.Desktop/PatternCanvas.cs)): `PreviewCells = (byte[])Editor.D.Cells.Clone()` บนลายใหญ่ (5,000×5,000 = 25 MB, สูงสุด 16,384×65,535 = ~1 GB) ทำให้เกิด LOH GC หนักหรือ `OutOfMemoryException` — ควร reuse buffer หรือวาด shape preview แบบไม่โคลนทั้งผืน
- **`PatternBrowser.Cache` โตไม่จำกัดและไม่ Dispose `WriteableBitmap`** ([PatternBrowser.cs:29](../src/NtcWT.Desktop/PatternBrowser.cs)): ควรจำกัดจำนวนรายการ (LRU) และจัดการ lifetime ของ bitmap
- **โหลด Thumbnail ไม่หยุดเมื่อปิดหน้าต่างเปิดไฟล์** ([PatternBrowser.cs:250–271](../src/NtcWT.Desktop/PatternBrowser.cs)): ควรเพิ่ม `folderGeneration` ใน `DetachedFromVisualTree` เพื่อยกเลิกงานอ่าน USB ที่ค้างอยู่; และย้ายการตรวจ `IsPatternFile` ของไฟล์ไม่มีนามสกุลออกจาก UI thread
- **`ImportImageDialog` และ `BuildTileStrip`** ([Dialogs.cs:488–518](../src/NtcWT.Desktop/Dialogs.cs), [MainWindow.axaml.cs:694–752](../src/NtcWT.Desktop/MainWindow.axaml.cs)): หยุด `previewTimer` ใน `Closed` และ Dispose `WriteableBitmap` เก่าเมื่อสร้างใหม่
- **ลูปไม้บรรทัดตอนซูมออกสุด** ([RulerControl.cs:64, 109](../src/NtcWT.Desktop/RulerControl.cs)): วน `nx++` ทีละ 1 เข็ม (~30,000 รอบต่อการขยับเมาส์ 1 ครั้งที่ซูม 1/16) — เปลี่ยนให้ก้าวทีละ `minorStep` (หรือ `step` เมื่อ `pxPerStitch < 3`)

##### F13. ช่องว่างการตรวจสอบใน `Validator`

- **จุดที่พบ**: [Validator.cs:36–47, 79–80](../src/NtcWT.Core/Validator.cs)
- **อาการและสาเหตุ**:
  1. ยังไม่ตรวจ `d.Width > MdCodec.MaxWidth` (ถ้า `s.Needles == 0` จะผ่าน Pre-flight แล้วไปล้มตอน `MdCodec.Compile`)
  2. ยังไม่ตรวจ `s.FeederCount > MdSettings.MaxFeeders` (24) ใน Mode 1 (header มีช่อง mask แค่ 24 ฟีดเดอร์)
  3. บรรทัด 79–80 ใช้ `d.Width` แทน `widthForCoords` (เสี่ยง `DivideByZeroException` ถ้าเรียก `Validate` กับ `Design` ที่กว้าง 0 แต่มี `Cells` ไม่ว่าง)
- **วิธีแก้**: เพิ่มการตรวจทั้ง 2 ข้อ + ใช้ `widthForCoords` และเพิ่มเทสต์ใน `tests/NtcWT.Tests`

---

#### E.3 เล็กน้อยและความเรียบร้อย (F14 — Low / Polish)

- **กัน re-entrancy ใน `App.OnUiUnhandledException`** ([App.axaml.cs:30–44](../src/NtcWT.Desktop/App.axaml.cs)): เพิ่มธงกันกล่อง error เด้งวนไม่รู้จบหาก exception เกิดใน `Render()` หรือ `DispatcherTimer`
- **คลิกไฟล์ล่าสุดบนหน้าแรกที่เปิดอยู่ในแท็บปัจจุบัน** ([MainWindow.axaml.cs:1357–1361](../src/NtcWT.Desktop/MainWindow.axaml.cs)): เรียก `HideHome()` ใน `if (ActivateTabFor(path))` ด้วย (กรณีเป็นแท็บปัจจุบันอยู่แล้ว `SwitchToTab` return ทันทีโดยไม่ยิง `DesignReplaced`)
- **`compileError` ค้างข้ามแท็บ** ([MainWindow.axaml.cs:202](../src/NtcWT.Desktop/MainWindow.axaml.cs), [MainWindow.Tabs.cs:235](../src/NtcWT.Desktop/MainWindow.Tabs.cs)): ล้าง `compileError = null` ทุกจุดที่ตั้ง `compiled = null`
- **ปุ่ม `Space`/`Shift` ค้างเมื่อ Alt+Tab ออก** ([MainWindow.axaml.cs:1919–1923](../src/NtcWT.Desktop/MainWindow.axaml.cs)): รีเซ็ต `canvas.SetSpace(false)` และ `canvas.SetShift(false)` ใน `Deactivated`
- **หัวตาราง `FeederWindow` เมื่อ `c_table` เป็น `0xFF` ทั้งหมด** ([Dialogs.cs:785–786](../src/NtcWT.Desktop/Dialogs.cs)): แก้เป็น `bool mapped = cTable[b] != 0 && cTable[b] != 0xff && code < 16;` (ไม่ให้ขึ้น `C0` แทน `b0..b6`)
- **กดตกลงใน F2/F3 โดยไม่แก้อะไร** ([Dialogs.cs:743, 885](../src/NtcWT.Desktop/Dialogs.cs)): ไม่ควร push Undo และตั้ง `Dirty = true` เมื่อไม่มีค่าใดเปลี่ยนจริง
- **`Msg.ShowAsync`** ([Msg.cs:170–171](../src/NtcWT.Desktop/Msg.cs)): เปลี่ยนจาก `ContinueWith(..., TaskScheduler.FromCurrentSynchronizationContext())` เป็น `async/await` ตรงๆ กัน `InvalidOperationException` เมื่อ `SynchronizationContext.Current == null`
- **เคอร์เซอร์มุมบน Linux** ([HandCursors.cs:23–24](../src/NtcWT.Desktop/HandCursors.cs)): แยกมุมล่างขวา (`BottomRightCorner`) และล่างซ้าย (`BottomLeftCorner`) จากมุมบน
- **CI Trigger & async fire-and-forget**: [.github/workflows/ci.yml](../.github/workflows/ci.yml) รันเฉพาะ branch `main` (ควรพิจารณาเพิ่ม branch พัฒนาหรือเปิด PR เพื่อตรวจ CI บน Ubuntu) และหลายจุดใน `MainWindow`/`MainWindow.Tabs` ใช้ `_ = ...Async()` ที่กลืน exception แทนที่จะส่งถึง `CrashLog`

---

#### E.4 ลำดับการทำแนะนำสำหรับผู้รับงานต่อ

1. **ชุดเร่งด่วน (`F1–F5` + `F13`)**: แก้ความถูกต้องของไฟล์ `.MD`/`.WAC`, Preset F2, overflow และ NRE พร้อมเขียนเทสต์ใน `tests/NtcWT.Tests` (รัน `NTC_REQUIRE_SAMPLES=1` เมื่อมีโฟลเดอร์ `PaiLung NtcWT/`)
2. **ชุด UX / Cross-platform (`F6–F11`)**: แก้กู้คืนมุมมอง session, `Ctrl+*` fallback, Save As/LiftSelection, CRLF ของสคริปต์ Linux และ Linux USB/`SafeFile`
3. **ชุดประสิทธิภาพ + Polish + เทสต์ UI (`F12`, `F14`, `R1`, `R5`)**: ลด LOH/bitmap leak, สร้าง `tests/NtcWT.Desktop.Tests` รันบน CI ทั้ง Windows และ Ubuntu
4. **ตรวจรับจริง (`L5/R6` + ระยะ 1)**: ลองบน Linux จริง + USB จริง และ**ทดสอบโหลดไฟล์เข้าเครื่องทอ PaiLung จริง** (ความเสี่ยงสูงสุดของโปรเจกต์)
