# PaiLung NTC (.MD / .WAC) LibreSprite & Aseprite Extension

ส่วนขยาย (Extension) สำหรับโปรแกรมออกแบบพิกเซล **LibreSprite** และ **Aseprite** เพื่อใช้ออกแบบ ตรวจสอบความปลอดภัยระดับเครื่องจักรอุตสาหกรรม (Pre-Flight Validation) และคอมไพล์ไฟล์ลายผ้าสำหรับเครื่องทอวงกลม **PaiLung NTC** (`.MD` และ `.WAC`) รองรับการทำงานแบบไป-กลับครบวงจร (Bidirectional: Import ⇄ Edit ⇄ Validate ⇄ Compile ⇄ Export to USB) ด้วยมาตรฐาน **100% Byte-for-Byte Exact Parity** ที่พิสูจน์แล้วจาก REA / Ghidra Reverse Engineering

---

## 1. จุดเด่นของส่วนขยาย (Key Features)

1. **Bidirectional Workflow (ทำงานไป-กลับสมบูรณ์):**
   - **Import (`ntc_import`):** เปิดไฟล์ `.MD` หรือ `.WAC` เดิมจากเครื่องทอหรือแฟลชไดรฟ์ USB เข้ามาแก้ไขใน LibreSprite / Aseprite พร้อมจำลอง Header 1,024 ไบต์เดิมไว้ใน Sidecar Metadata (`.ntc.json`) เพื่อการันตี Zero-Diff เมื่อบันทึกกลับ
   - **Export (`ntc_export`):** ตรวจสอบพิกเซล รวมเลเยอร์ที่เปิดตา (Visible Layers) และคอมไพล์เป็นไฟล์ `.MD` พร้อมไฟล์พรีวิว `.BMP` 24-bit อัตโนมัติ
2. **จานสีมาตรฐาน PaiLung NTC (`PaiLung_NTC.gpl`):**
   - กำหนดดัชนีสี `0..15` ตรงกับตารางแปลงสีของเครื่องทอผ้า (`COLOR_TABLE` / `Wt_dvc.dat`) 100%
   - สีพื้นหลังเริ่มต้น Index `9` (`MISS / WELT`) สะดวกต่อการเว้นช่องว่าง
3. **ระบบตรวจสอบความปลอดภัยของเครื่องจักร (Pre-Flight Safety Gate):**
   - **Boundary Check:** ตรวจสอบความกว้างของลายเทียบกับจำนวนเข็มในกระบอกสูบ (`logical_width <= needles`)
   - **Seam Alignment:** แจ้งเตือนเมื่อขนาดลายหารจำนวนเข็มไม่ลงตัว (`needles % width != 0`)
   - **Invalid Pixel Scan:** ตรวจจับสีแปลกปลอมหรือค่า Alpha กึ่งโปร่งใส พร้อมระบุพิกัด `(X, Y)` แรกที่พบ
   - **Orphan Color Check:** แจ้งเตือนเมื่อมีการวาดสีด้ายที่ไม่มี Feeder ใดเปิด `KNIT` หรือ `TUCK`
   - **Long Float Warning:** แจ้งเตือนการลอยเข็ม (`MISS`) ติดต่อกันยาวเกินกำหนด เพื่อป้องกันด้ายเกี่ยวขาด
4. **รองรับทั้ง 3 โหมดของเครื่องจักร PaiLung:**
   - **Mode 1 (Feeder Mask Compilation):** คำนวณ Bitmask แยกแต่ละ Feeder อัตโนมัติ
   - **Mode 2 (Direct / Expanded Rows):** บันทึกแถวงานขยายสำหรับงานริ้วหรือ Striper
   - **Mode 3 (SLV Column Control):** รองรับระบบควบคุมลูกกลิ้งดึงผ้า `SLV`
5. **In-Memory Round-Trip Verification:**
   - ถอดรหัสไฟล์ที่เพิ่งคอมไพล์กลับในหน่วยความจำทันทีก่อนเขียนลงดิสก์ เพื่อยืนยันความถูกต้อง 100%

---

## 2. โครงสร้างไฟล์ในโครงการ

```text
tools/libresprite-extension/
├── core/
│   ├── ntc_codec_core.js       # UMD/CommonJS Pure JS Codec & Validator (ใช้ร่วมกันได้ทุกระบบ)
│   └── ntc_cli.js              # Command-Line Interface สำหรับนำเข้า/ส่งออก/ตรวจสอบผ่าน Terminal
├── libresprite/
│   ├── ntc_import.js           # สคริปต์นำเข้าไฟล์ .MD / .WAC สำหรับ LibreSprite
│   └── ntc_export.js           # สคริปต์ตรวจสอบและคอมไพล์ .MD สำหรับ LibreSprite
├── aseprite/
│   ├── ntc_import.lua          # สคริปต์ Lua นำเข้าไฟล์ .MD / .WAC สำหรับ Aseprite
│   └── ntc_export.lua          # สคริปต์ Lua ตรวจสอบและคอมไพล์ .MD สำหรับ Aseprite
├── palettes/
│   └── PaiLung_NTC.gpl         # ไฟล์จานสีมาตรฐาน 16 สี (GIMP/LibreSprite/Aseprite format)
├── tests/
│   └── test_extension_parity.js # ชุดทดสอบอัตโนมัติยืนยัน 100% Byte-for-Byte Parity
├── install_extension.bat       # ตัวติดตั้งอัตโนมัติในคลิกเดียวบน Windows
└── README.md                   # เอกสารฉบับนี้
```

---

## 3. วิธีการติดตั้ง (Installation)

### ติดตั้งแบบอัตโนมัติ (แนะนำ)
ดับเบิลคลิกที่ไฟล์:
```cmd
tools\libresprite-extension\install_extension.bat
```
สคริปต์จะค้นหาและติดตั้งไฟล์จานสีและสคริปต์ลงในโฟลเดอร์ของ **LibreSprite** (`%APPDATA%\LibreSprite`) และ **Aseprite** (`%APPDATA%\Aseprite`) ให้โดยอัตโนมัติ

### ติดตั้งด้วยตนเอง (Manual Installation)
คัดลอกไฟล์ไปยังโฟลเดอร์ปลายทางดังนี้:
1. **จานสี (Palettes):**  
   คัดลอก `palettes\PaiLung_NTC.gpl` ไปไว้ที่:  
   `%APPDATA%\LibreSprite\palettes\` (หรือ `%APPDATA%\Aseprite\palettes\`)
2. **สคริปต์ (Scripts):**  
   - สำหรับ LibreSprite: คัดลอก `libresprite\ntc_import.js` และ `libresprite\ntc_export.js` ไปที่ `%APPDATA%\LibreSprite\scripts\`
   - สำหรับ Aseprite: คัดลอก `aseprite\ntc_import.lua` และ `aseprite\ntc_export.lua` ไปที่ `%APPDATA%\Aseprite\scripts\`

---

## 4. ตารางรหัสสีและการจับคู่กับรหัสเข็มเครื่องทอ (Color Specification)

| Index ในจานสี | รหัสเข็มในไฟล์ `.MD` | ค่าสี Hex | ความหมายในงานทอผ้า PaiLung | บิตใน `c_table` (0x140) |
| :---: | :---: | :---: | :--- | :---: |
| **`0`** | `0` | `#0F172A` | รหัสควบคุม / พื้นหลัง 0 (`CTRL 0`) | - |
| **`1`** | `1` | `#E84954` | **ด้ายสีที่ 1 (`KNIT C1`)** | Bit 0 (`0x01`) |
| **`2`** | `2` | `#2792E6` | **ด้ายสีที่ 2 (`KNIT C2`)** | Bit 1 (`0x02`) |
| **`3`** | `3` | `#F5BB36` | **ด้ายสีที่ 3 (`KNIT C3`)** | Bit 2 (`0x04`) |
| **`4`** | `4` | `#46B178` | **ด้ายสีที่ 4 (`KNIT C4`)** | Bit 3 (`0x08`) |
| **`5`** | `5` | `#A26BD1` | **ด้ายสีที่ 5 (`KNIT C5`)** | Bit 4 (`0x10`) |
| **`6`** | `6` | `#2AB7C2` | **ด้ายสีที่ 6 (`KNIT C6`)** | Bit 5 (`0x20`) |
| **`7`** | `7` | `#EC8432` | **ด้ายสีที่ 7 (`KNIT C7`)** | Bit 6 (`0x40`) |
| **`8`** | `8` | `#64748B` | **คล้องห่วง (`TUCK`)** | - |
| **`9`** | `9` | `#1E293B` | **ลอยเข็ม / ไม่ถัก (`MISS / WELT`)** *(ค่าเริ่มต้นพื้นที่ว่าง)* | - |
| **`10`** | `10` | `#F43F5E` | **ด้ายสีที่ 8 / ด้ายเสริม (`KNIT C8`)** | Bit 7 (`0x80`) |
| **`11..15`** | `11..15` | หลากสี | รหัสสีระบบสำรอง | - |

> [!TIP]
> ควรสร้างภาพในโหมด **Indexed Color Mode** เสมอ เพื่อป้องกันปัญหาสีเกลี่ย (Anti-aliasing) หรือค่าความโปร่งใส (Alpha) กึ่งกลางที่เครื่องจักรไม่เข้าใจ

---

## 5. ขั้นตอนการใช้งานจริงทีละขั้นตอน (Step-by-Step Workflow)

### ขั้นตอนที่ 1: การนำเข้าไฟล์เดิมเพื่อแก้ไข (Import)
1. เปิดโปรแกรม LibreSprite หรือ Aseprite
2. ไปที่เมนู **File > Scripts > ntc_import**
3. ป้อนหรือเลือกที่อยู่ไฟล์ `.MD` หรือ `.WAC`
4. เลือก View Mode:
   - `logical`: รวมแถว Feeder กลับเป็นแถวออกแบบ (เหมาะสำหรับดูลายผ้าจริงใน Mode 1)
   - `machine`: แสดงแถวขยายราย Feeder จริง
5. กดปุ่ม **Import & Open** — โปรแกรมจะโหลดภาพขึ้นมาพร้อมตั้งจานสี `PaiLung_NTC` ให้อัตโนมัติ

### ขั้นตอนที่ 2: การออกแบบลายผ้า (Design & Edit)
- วาดลายโดยเลือกสีจากจานสี `PaiLung_NTC`
- สามารถใช้เครื่องมือของโปรแกรมได้อย่างอิสระ เช่น **Symmetry**, **Grid Settings**, **Tile Mode** (สำหรับดูลายต่อแบบไร้รอยต่อ)
- หากต้องการเว้นช่องว่าง ไม่ให้เข็มถัก ให้ใช้สี **Index 9 (`MISS`)** หรือยางลบ

### ขั้นตอนที่ 3: การตรวจสอบและส่งออกไฟล์ไปเครื่องทอ (Validate & Export)
1. ไปที่เมนู **File > Scripts > ntc_export**
2. ตั้งค่าพารามิเตอร์ของเครื่องจักร:
   - **Pattern Name:** ชื่อไฟล์ (ไม่เกิน 11 ตัวอักษร เช่น `JACQ3C.MD`)
   - **Output Directory:** ไดรฟ์ USB หรือโฟลเดอร์ที่ต้องการบันทึก (เช่น `E:\`)
   - **Compile Mode:** `1` (Jacquard Feeder Mask), `2` (Direct / Striper), `3` (SLV)
   - **Gauge:** ค่าความละเอียดเข็ม (เช่น `24` สำหรับ 24G)
   - **Needles:** จำนวนเข็มของกระบอกสูบ (เช่น `1872`, `1920`, `2640`)
   - **Feeders:** จำนวน Feeder ที่ใช้งาน (เช่น `3` หรือ `4`)
3. กดปุ่ม **Validate & Export**
4. ระบบจะทำการตรวจสอบ Pre-Flight Checks:
   - หากพบลายกว้างเกินเข็ม หรือมีสีแปลกปลอม ระบบจะแจ้งเตือนพิกัดทันที
   - หากผ่านทุกเกณฑ์ ระบบจะสร้างไฟล์ `.MD` สำหรับเครื่องจักร และไฟล์ภาพ `.BMP` คู่เคียงสำหรับดูพรีวิว พร้อมแจ้งเตือนเมื่อเสร็จสมบูรณ์
5. นำแฟลชไดรฟ์ USB ไปเสียบเข้าตู้ควบคุมเครื่องทอผ้า PaiLung ใช้งานได้ทันที

---

## 6. การใช้งานผ่าน Command-Line Interface (`ntc_cli.js`)

สามารถสั่งการผ่าน Terminal หรือเขียนสคริปต์อัตโนมัติ (Batch Script) ได้:

```bash
# 1. นำเข้าไฟล์ .MD แปลงเป็น .BMP พร้อมสร้าง Sidecar Metadata
node tools/libresprite-extension/core/ntc_cli.js import "USER/H-13A.MD" preview.bmp

# 2. คอมไพล์ภาพ .BMP เป็นไฟล์ .MD สำหรับเครื่องจักรตาม Preset
node tools/libresprite-extension/core/ntc_cli.js export preview.bmp OUTPUT.MD --preset WAC_3C_JACQ

# 3. ตรวจสอบข้อมูล Header 1,024 ไบต์และสถิติการบีบอัด RLE ของไฟล์ .MD
node tools/libresprite-extension/core/ntc_cli.js inspect "WAC/A.MD"

# ตรวจสอบ Pre-Flight โดยไม่คอมไพล์ (รับได้ทั้ง .BMP และ .MD; exit code 1 เมื่อไม่ผ่าน)
node tools/libresprite-extension/core/ntc_cli.js validate preview.bmp --preset WAC_3C_JACQ
```

---

## 7. ผลการทดสอบความถูกต้อง (Test Results)

รันชุดทดสอบด้วยคำสั่ง:
```bash
node tools/libresprite-extension/tests/test_extension_parity.js
```

ผลการทดสอบ:
```text
=== Running NTC Extension Parity & Codec Tests ===

  ✓ Color and Recolor Tables are bijective
  ✓ Known RLE tokens (1B, 1C, 1D, 1E, 1F) decode exactly
  ✓ Writer boundaries and literal control escapes (0x1B..0x1F)
  ✓ Synthetic Mode 1 multi-feeder compile and loadLogicalDesign
  ✓ Pre-Flight Validator catches width exceeding cylinder needles
  ✓ Pre-Flight Validator catches invalid / unmapped pixels
  ✓ Pre-Flight Validator warns on orphan yarn colors without feeder masks
  ✓ Pre-Flight Validator warns on dead feeders and long yarn float runs
  ✓ BMP 24-bit encode and decode matches exact pattern cells
  ✓ Sidecar metadata serialization and deserialization

Found legacy corpus directory: ...\Drawing(PaiLung NtcWT)\PaiLung NtcWT
  ✓ 100% Byte-for-Byte exact re-encoding on WAC/A.MD
  ✓ 100% Byte-for-Byte exact re-encoding on WAC/Test00.md
  ✓ 100% Byte-for-Byte exact re-encoding on USER/A.MD

=== Summary: 13/13 tests passed ===
```
ยืนยันความถูกต้อง **100% Byte-for-Byte (Zero Diff)** ทั้ง Header และ Payload
