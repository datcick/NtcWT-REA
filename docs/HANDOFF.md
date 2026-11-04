# ส่งต่องาน: NtcWT Pattern Studio (Windows native)

เอกสารนี้สำหรับผู้พัฒนา (คนหรือ AI) ที่จะรับงานต่อ อ่านไฟล์นี้ก่อนแก้โค้ด
สถานะ ณ 2026-11-04: merge `windows-app` เข้า **`main`** แล้ว (fast-forward, ผู้ใช้อนุมัติ) — ทั้งสอง branch มีแต่ตัว Windows native; remote คือ `origin` = github.com/datcick/NtcWT — ตรวจ `git status` ว่า branch ตรงกับ origin หรือยัง

> โครงสร้างเก่า (webapp + LibreSprite + Python/JS) ถูกลบแล้ว ดูย้อนหลังได้ที่ commit `4bab2b3` (`0.1`) ในประวัติ git
> `main` คือ branch หลัก; `windows-app` ยังอยู่บน remote (ชี้ที่ commit เดียวกันตอน merge) — แตก branch ใหม่จาก `main` สำหรับงานใหม่ และ commit/push เฉพาะเมื่อผู้ใช้สั่ง

---

## 1. โปรเจกต์นี้คืออะไร

โปรแกรม Windows สำหรับออกแบบลายผ้าและบันทึกเป็นไฟล์ `.MD` / `.WAC` ให้เครื่องทอวงกลม PaiLung NTC อ่านจาก USB
แทนโปรแกรมเดิมของผู้ผลิต (`NtcMach.exe`) ที่เก่ามาก รูปแบบไฟล์ได้มาจากการ reverse engineer (`NtcMach.exe`, `NTCDLLM.DLL`, `Wt_dvc.dat`) — รายละเอียดใน [pattern-layout-notes.md](pattern-layout-notes.md) และ [machine-settings-map.md](machine-settings-map.md)

- ภาษา/เฟรมเวิร์ก: C# 12, .NET 8, WPF — ไม่มี NuGet package ภายนอกเลย
- ผลลัพธ์: `dist\NtcWT.exe` ไฟล์เดียว (self-contained ~70 MB) ไม่ต้องลงอะไรที่เครื่องปลายทาง
- ผู้ใช้เป็นคนไทย: ข้อความใน UI เป็นภาษาไทยทั้งหมด คอมเมนต์ในโค้ดเป็นภาษาอังกฤษ

**หลักสำคัญที่สุด:** ไฟล์ที่เขียนออกไปต้องถูกต้องระดับไบต์ ไฟล์ผิดหนึ่งไบต์อาจทำให้เครื่องทอถักผิดหรือผ้าเสียทั้งม้วน
ทุกการแก้ส่วน codec ต้องให้ชุดทดสอบกับไฟล์ต้นฉบับ 10 ไฟล์ผ่านแบบ byte-for-byte เสมอ

---

## 2. Build / ทดสอบ / รัน

ต้องมี .NET 8 SDK (ติดตั้งแล้วที่ `C:\Program Files\dotnet`) — ถ้าใช้ Git Bash ต้อง `export PATH="/c/Program Files/dotnet:$PATH"` ก่อน เพราะไม่อยู่ใน PATH ของ bash

```powershell
dotnet run --project tests/NtcWT.Tests      # ชุดทดสอบ 33 รายการ ต้องได้ "33 passed, 0 failed, 0 skipped"
dotnet run --project src/NtcWT.App          # รันแบบ debug
dotnet publish src/NtcWT.App -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o dist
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
  Validator.cs         Pre-flight check + UsableCodes
  Palette.cs           จานสี 16 สี + Nearest
  ImageCodecs.cs       BMP 24/8-bit, PCX, แปลงภาพ BGRA เป็นรหัสสี
src/NtcWT.App/         WPF
  MainWindow.xaml(.cs) หน้าต่างหลัก, เมนู, ปุ่มลัด (OnKey), เปิด/บันทึก/ส่งออก, Pre-flight dialog
  Editor.cs            เอกสารที่เปิดอยู่ + undo/redo + เครื่องมือวาดทุกแบบ (ไม่มีโค้ด UI)
  PatternCanvas.cs     กระดานวาด: render (WriteableBitmap), เมาส์, การวางรูปทรงแบบคลิก 2 ครั้ง, เลื่อนจอที่ขอบ
  PreviewPane.cs       หน้าต่างพรีวิวลอย (ต่อลาย 3×3/5×5 หรือแถวเครื่อง)
  Dialogs.cs           SizeDialog, ListDialog, MachineWindow (F2), FeederWindow (F3) — สร้างด้วยโค้ด ไม่ใช้ XAML
  UsbWindow.cs         DIRLOAD/DIRSAVE (F5)
  PreflightWindow.cs   ผลตรวจสอบก่อนส่งเครื่อง (F4 และก่อนบันทึก) — รายการปัญหาคลิกแล้วกระโดดไปจุดนั้น + ตารางสี
  RulerControl.cs      ไม้บรรทัดเลขเข็ม/แถวรอบกระดาน
  AutoSaveManager.cs   สำรอง/กู้งานอัตโนมัติ (ใช้ PatternSnapshot)
  AppSettings.cs       ไฟล์ล่าสุด, โฟลเดอร์ USB ล่าสุด (%LOCALAPPDATA%\NtcWT\settings.json)
  App.xaml             สไตล์แบบ Windows คลาสสิก (สีเทา #D4D0C8) ให้เหมือนโปรแกรมเดิม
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
| USB / ส่งออก .WAC | เป็น "สำเนา" (`asCopy: true`) ไม่เปลี่ยน `FilePath` / Dirty | Ctrl+S ต้องยังบันทึกลงไฟล์งานในเครื่อง |
| Undo | เก็บเฉพาะ snapshot ของลาย (ไม่รวมค่าเครื่อง), ล้างเมื่อเปิดเอกสารใหม่ | กัน undo ข้ามเอกสาร |
| รูปทรง | คลิกจุดแรก → เลื่อน/ซูมอิสระ → คลิกจุดที่สอง (ลากปล่อยก็ได้) | ผู้ใช้ขอ — แม่นยำกว่ากับลายใหญ่ |
| วงรี/ข้าวหลามตัด | วาดจากมุมถึงมุม (bounding box) ขอบหนา 1 เข็ม | สอดคล้องกับสี่เหลี่ยม |
| นำเข้ารูป Mode 1 | map เฉพาะสีที่ใช้ได้จริง (`Validator.UsableCodes`) | ไม่ให้ได้สีที่จะหายตอนคอมไพล์ |
| สีที่จะหาย (จานสี/Pre-flight) | ใช้ `PatternFile.SurvivingCodes(doc)` / `DropsCodes(doc)` ไม่ใช่ `Validator.UsableCodes` ตรงๆ | ไฟล์ RawRows บันทึกตามที่วาดทุกโหมด ไม่มีสีหาย (12C.MD เคยถูกเตือนผิด) |
| Autosave | เก็บ `PatternSnapshot` (JSON: ทุกช่อง + settings + RawRows) ใน `%LOCALAPPDATA%\NtcWT\autosave.json` เขียนผ่าน temp file; กู้คืนเป็นลาย **ยังไม่มีชื่อไฟล์** | .MD ที่คอมไพล์แล้วทำสี Mode 1 หาย และการผูกกับไฟล์เดิมทำให้ Ctrl+S เขียนทับต้นฉบับ |
| ถาดสี / MISS | MISS (9) เป็นปุ่มแยก `MissChip` ไม่อยู่ในถาด `ColorStrip`; ถาดแสดงเฉพาะ `SurvivingCodes(doc)` (Mode 1 = 8 สีด้าย); `PickCodeKey` ไม่ยอมเลือกสีที่ถูกซ่อน; `UpdateSwatches` เปลี่ยนสีวาด/สีลบที่ใช้ไม่ได้ให้อัตโนมัติ | ผู้ใช้สับสนเมื่อ 8 จาก 16 สีให้ผลเป็น MISS เหมือนกัน |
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

1. **จานสีตาม Mode**: ใน Mode 1 ช่องสีที่จะกลายเป็น MISS ถูกปรับให้จาง (Opacity 35%) และแสดง tooltip เตือนชัดเจน
2. **ชื่อในเครื่องทอ (header name)**: เพิ่ม `HeaderNameDialog` ให้ตรวจสอบและแก้ไขชื่อในเครื่องทอก่อนบันทึกเสมอ และมีปุ่มแก้ชื่อด่วนในแผงข้อมูลลาย
3. **Drag & Drop + เมนูไฟล์ล่าสุด + จำโฟลเดอร์ USB**: ลากไฟล์มาวางบนหน้าต่างเพื่อเปิดได้ทันที, เมนู "ไฟล์ล่าสุด" บันทึกลง `%LOCALAPPDATA%\NtcWT\settings.json`, และ `UsbWindow` จำโฟลเดอร์ USB ล่าสุดข้ามการปิดโปรแกรม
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

ยังไม่ได้แก้ (เล็กน้อย): ไม้บรรทัดนับเลขหลังรอยต่อแปลก (เช่นกว้าง 48: …40, [0], 2, 12…) และทำเส้นรอยต่อเฉพาะรอยแรก; % ซูมคิดจากฐาน 12 px; เปิด 2 หน้าต่างใช้ไฟล์ autosave ร่วมกัน

**การจัดโครงสร้าง**: ลบ `webapp/`, `tools/` (LibreSprite/Aseprite extension, Python exporter, LibreSprite native fork), `desktop_server.py`, launcher `.bat`; ย้าย `windows-app/*` ขึ้น root และ `reverse-engineering/` → `docs/`

**ย้าย repo ขึ้นหนึ่งระดับ** (หลัง `f572c3e`): repo root คือโฟลเดอร์ `Drawing(PaiLung NtcWT)` ทั้งโฟลเดอร์ (เดิมเป็นโฟลเดอร์ย่อย `NtcWT`) ไฟล์ vendor (`PaiLung NtcWT/`, `Instructions.pdf`), ผลทดสอบเก่า (`output/`), หลักฐาน REA ดิบใน `docs/` และ `.local/` อยู่ในโฟลเดอร์เดียวกันแต่ git ignore ไว้ — ดู [UPLOAD-POLICY.md](UPLOAD-POLICY.md)

---

## 7. สิ่งที่ยังไม่ได้ยืนยัน (สำคัญ)

- **ยังไม่เคยโหลดไฟล์ที่โปรแกรมนี้สร้างเข้าเครื่องทอจริงเลย** — byte-identical กับไฟล์เดิมยืนยันแล้ว แต่ไฟล์ลายใหม่ (โดยเฉพาะ Mode 3, Knit Tran 2, SLV, หลายขนาด) ยังไม่ผ่านเครื่องจริง
- **ไฟล์ `.WAC` จริงไม่มีตัวอย่าง** — ไฟล์ใน `WAC\` เป็น `.MD` ทั้งหมด; การส่งออก `.WAC` (prefix `"@HDR  3J"`) มาจากโค้ดเก่า ยังไม่ได้พิสูจน์
- RawRows ที่ถูก **ปรับขนาด**: ค่า logical width/height ใน header เดาจากขนาดใหม่ (`PatternFile.CompileRawRows`) ยังไม่มีไฟล์จริงยืนยัน
- การบันทึกสำเนาลง USB จริง, การขยับเมาส์เฉยๆ ระหว่างวางรูปทรง, การเลื่อนจอที่ขอบระหว่างวางรูปทรง — ยังไม่ได้ลองด้วยมือ

## 8. ข้อจำกัดที่รู้อยู่ (ยังไม่ใช่บั๊กที่ต้องแก้ทันที)

- Undo ไม่ครอบคลุมการเปลี่ยนค่าเครื่อง (F2) และตาราง Feeder (F3)
- คลิปบอร์ดคัดลอก/วางเป็นของภายในโปรแกรม ไม่ใช่ Windows clipboard
- คอมไพล์อัตโนมัติเฉพาะลาย ≤ 400,000 ช่อง (`MainWindow.AutoCompileMaxCells`) ลายใหญ่กว่านั้นคอมไพล์ตอนบันทึก
- `App.OnUnhandled` จับ exception ทุกตัวแล้วแสดงข้อความ — สถานะโปรแกรมหลัง error อาจไม่สมบูรณ์
- เกณฑ์ "ด้ายลอยยาว" ตายตัวที่ 16 เข็ม (`Validator.Validate(maxFloat)`)
- พิกัดในแถบสถานะเริ่มจาก 0

## 9. กับดักตอนพัฒนา/ทดสอบ

- เครื่องนี้ใช้ **แป้นพิมพ์ภาษาไทย** — ปุ่มลัดอ่านจาก `Key` (virtual key) จึงทำงานทั้งสองภาษา; ตัวเลขรับทั้ง KeyDown และ `PreviewTextInput` (`OnTextInput`) อย่าลบอันใดอันหนึ่ง
- ถ้าใช้เครื่องมือควบคุมหน้าจออัตโนมัติ: การขยับเมาส์โดยไม่กดปุ่ม **อาจไม่ส่ง mouse-move เข้า WPF** ทำให้ดูเหมือนรูปไม่ตามเมาส์ — ใช้ลากหรือ scroll ทดสอบแทน ไม่ใช่บั๊กของโปรแกรม
- `PatternCanvas` คำนวณเป็น **device pixel** (`Dpi`) — ระวังเวลาแก้การแปลงพิกัดเมาส์
- บรรทัดใหม่: repo ใช้ `* text=auto` — git จะเตือน LF→CRLF เป็นปกติ
- `dist/`, `bin/`, `obj/`, `*.exe` ถูก ignore — อย่า commit exe

## 10. งานต่อไป

ดู [TODO.md](../TODO.md) — ลำดับที่แนะนำ:
1. ทดสอบไฟล์กับเครื่องทอจริง (ทั้งลายใหม่และไฟล์ที่เปิดมาแก้) — ถ้าเครื่องปฏิเสธไฟล์ ให้เทียบ header กับไฟล์ต้นฉบับที่ใกล้เคียงที่สุดก่อนแก้ codec
2. เรื่องเล็กที่ยังค้าง (ไม้บรรทัดหลังรอยต่อ, % ซูม, autosave ร่วมกันเมื่อเปิด 2 หน้าต่าง) — UX ข้อ 1–10 และการ merge เข้า `main` เสร็จแล้ว
3. ฟีเจอร์พรีวิวลายตอนเปิดไฟล์ (TODO ข้อ 4) — ดูวิธีที่โปรแกรม RAMBO ทำใน [ref-rambo.md](ref-rambo.md)

โปรแกรมอ้างอิงของ vendor อื่นอยู่ที่ `ref/<ชื่อ>/` บนเครื่องเดิมเท่านั้น (git ignore) — เอกสารของแต่ละตัว (`docs/ref-*.md`) บอก SHA-256 ของไฟล์ไว้ ถ้าเครื่องใหม่ไม่มีโฟลเดอร์ `ref/` ก็อ่านข้อค้นพบจากเอกสารได้เลย ไม่ต้องใช้ไฟล์โปรแกรม — ถ้าจะวิเคราะห์ binary ต่อ ต้องลง REA + Ghidra เองตาม [REA-SETUP.md](REA-SETUP.md) (ไม่มากับ repo)

กติกาเวลาแก้ codec: เพิ่มเทสต์ก่อน → รัน `tests/NtcWT.Tests` ต้องผ่านครบทั้ง 10 ไฟล์ตัวอย่าง → ถ้าต้องเปลี่ยนการเขียน header ต้องมีหลักฐานจากไฟล์ต้นฉบับหรือเอกสารใน `docs/` ไม่เดา
