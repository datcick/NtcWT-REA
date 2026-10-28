# แผนการพัฒนา LibreSprite & Aseprite Extension สำหรับอ่าน/เขียนและคอมไพล์ไฟล์ลายผ้า PaiLung NTC (.MD / .WAC) — ฉบับรัดกุม (v2.0)

**สถานะ:** แผนปฏิบัติการเชิงวิศวกรรม (Engineering Specification — Ready for Implementation)  
**วันที่อัปเดต:** 28 ตุลาคม 2026  
**เป้าหมายหลัก:** นำโปรแกรมตกแต่งภาพพิกเซลระดับมืออาชีพ **LibreSprite** (และรองรับ **Aseprite**) มาใช้เป็นเครื่องมือออกแบบลายผ้าควบคู่กับชุด Codec ที่ผ่านการพิสูจน์ด้วย REA/Ghidra 100% Byte-for-Byte โดยรองรับการทำงาน **ครบวงจรแบบไป-กลับ (Bidirectional: Import ⇄ Edit ⇄ Validate ⇄ Compile ⇄ Export to USB)** พร้อมระบบป้องกันความผิดพลาดระดับเครื่องจักรอุตสาหกรรม (Industrial Fail-Safe Validation)

---

## 1. การวิเคราะห์ช่องว่างจากแผนเดิม และสิ่งที่ปรับปรุงให้รัดกุมขึ้น (Gap Analysis)

จากการทบทวนแผนร่างเดิม เทียบกับหลักฐานทางวิศวกรรมใน [`reverse-engineering/machine-settings-map.md`](file:///c:/Users/arunt/OneDrive/Desktop/Project%20webapp/NtcWT/reverse-engineering/machine-settings-map.md), [`tools/md-exporter/md_codec.py`](file:///c:/Users/arunt/OneDrive/Desktop/Project%20webapp/NtcWT/tools/md-exporter/md_codec.py) และ [`webapp/md_codec.js`](file:///c:/Users/arunt/OneDrive/Desktop/Project%20webapp/NtcWT/webapp/md_codec.js) พบจุดเปราะบาง 7 ประการที่ต้องอุดช่องโหว่ให้รัดกุมก่อนลงมือเขียนโค้ด:

| ลำดับ | ช่องโหว่ในแผนเดิม | แนวทางแก้ไขที่รัดกุมขึ้นในแผนใหม่ (v2.0) |
| :---: | :--- | :--- |
| **1** | **มีแค่ขาออก (Export-only) ไม่มีขาเข้า (Import)** | เพิ่มสคริปต์ **`ntc_import.js` / `.lua`** เพื่อเปิดไฟล์ `.MD` / `.WAC` เดิมจากเครื่องทอหรือ USB เข้ามาแก้ไขใน LibreSprite พร้อมจำค่า Header 1,024 ไบต์เดิมไว้ใน `storage` (Sidecar Metadata) เพื่อการันตี **Zero-Diff Round-Trip** |
| **2** | **ความคลาดเคลื่อนของโหมดภาพ (Indexed vs RGB) และตารางสี `COLOR_TABLE`** | บังคับมาตรฐาน **Indexed Color Mode (256 สี)** เป็นหลัก โดยจัดเรียง Palette Index `0..15` ใน `PaiLung_NTC.gpl` ให้ตรงกับรหัสสีผืนผ้าใบ `dbc734` / `dbc738` (`Wt_dvc.dat`) และตั้งค่า Index `9` (`MISS / WELT`) เป็นสีพื้นหลังเริ่มต้น |
| **3** | **ข้อจำกัดของ LibreSprite Scripting API (Duktape/V8 Sandbox)** | ระบุการประกาศสิทธิ์ `///permission fs.read` และ `///permission fs.write` ที่หัวไฟล์อย่างชัดเจน รองรับการส่งข้อมูล `Uint8Array` หรือ `base64` เข้า `fs.writeFile()` และใช้ `storage` API ผูกค่าพารามิเตอร์ไม่ให้หายเมื่อปิดหน้าต่าง |
| **4** | **การจัดการ Multi-Layer, Selection และ Animation Frame** | กำหนดกฎชัดเจน: ก่อนคอมไพล์ต้องอ่านจาก **Composite Visible Layers** (เฉพาะเลเยอร์ที่เปิดตาอยู่รวมกัน) โดยไม่ทำลายเลเยอร์ต้นฉบับของผู้ใช้ และรองรับการตั้งค่า **Frame 1 = Design View (Mode 1)** หรือ **Frame 2 = Expanded Feeder View (Mode 2)** |
| **5** | **พารามิเตอร์ Header 1,024 ไบต์ยังไม่ครบทุกฟิลด์ที่พิสูจน์แล้ว** | เพิ่มการควบคุมฟิลด์สำคัญที่ขาดไปในแผนเดิม ได้แก่ `three_four_way` (`3f`/`4f` สำหรับคำนวณขอบซ้ำ `s10 = 9` หรือ `12`), `c_table[0..31]` (`0x140`), `date_code` (`1YYMMD` + `\xC0\x08`), `header_c_field`, และ **Mode 3 (`SLV` column `0xFFCD`)** |
| **6** | **ไม่มีเกณฑ์ตรวจสอบความปลอดภัยของเข็มถัก (Machine Safety Gate)** | เพิ่มระบบ **Pre-Flight Check & Knitting Rules Validator** เช่น แจ้งเตือนเมื่อ `logical_width > needles`, ตรวจสอบ Feeder ที่ไม่มีทั้ง KNIT และ TUCK (Dead Feeder), และตรวจจับความยาวการลอยด้าย (Max Float Run) ที่อาจทำให้ด้ายเกี่ยวขาด |
| **7** | **การทดสอบ (Verification) พึ่งพาการกด UI ด้วยมืออย่างเดียว** | แยกโมดูล Core Codec ออกมาทดสอบด้วย Automated Test Runner (Node.js + Python `unittest` Cross-Check) และรองรับการรัน `libresprite --batch --script` เพื่อพิสูจน์ความถูกต้อง **100% Byte-for-Byte** กับไฟล์ตัวอย่างทั้ง 10 ไฟล์โดยอัตโนมัติ |

---

## 2. สถาปัตยกรรมระบบแบบครบวงจร (Bidirectional Architecture)

```mermaid
flowchart TD
    subgraph Input_Sources ["1. แหล่งข้อมูลขาเข้า (Input & Import)"]
        USB_IN["ไฟล์เดิมจาก USB (.MD / .WAC)"] --> IMP["สคริปต์ ntc_import.js / .lua"]
        NEW_PAT["สร้างไฟล์ใหม่จากเทมเพลต"] --> PAL["โหลดจานสี PaiLung_NTC.gpl (Indexed Mode)"]
        IMP -->|ถอดรหัส Header 1024B + RLE| META["บันทึก Sidecar Metadata (.ntc.json / storage)"]
        IMP -->|แปลง Storage -> Logical Canvas| SPRITE["สร้าง Sprite + ตั้งค่า Palette"]
        PAL --> SPRITE
    end

    subgraph LibreSprite_Studio ["2. พื้นที่ออกแบบ (LibreSprite / Aseprite Workspace)"]
        SPRITE --> EDIT["วาดลายด้วย Layers / Symmetry / Dithering / Tile Mode"]
        EDIT --> MENU_EXP["เรียกสคริปต์ ntc_export.js / .lua"]
    end

    subgraph Export_Engine ["3. ระบบตรวจสอบและคอมไพล์ (Validation & Compiler Engine)"]
        MENU_EXP --> DLG["หน้าต่างตั้งค่าพารามิเตอร์เครื่องทอ + โหลดค่าจาก META"]
        DLG --> FLAT["รวมภาพจาก Visible Layers (Non-Destructive Flatten)"]
        FLAT --> MAP["แปลงพิกเซลเป็น Knit Code (0..10) ตาม Index / Exact RGB"]
        MAP --> VAL{"Pre-Flight Validation"}
        VAL -- "ไม่ผ่าน (เช่น สีแปลกปลอม / กว้างเกินเข็ม)" --> ERR["แจ้งพิกัด (X,Y) และหยุดการส่งออกทันที"]
        VAL -- "ผ่านทุกเกณฑ์" --> COMP["คอมไพล์ตามโหมด (Mode 1 Mask / Mode 2 Direct / Mode 3 SLV)"]
        COMP --> HDR["สร้าง Header 1,024 ไบต์ (@SUBPTKF + Control Table 0x200)"]
        HDR --> RLE["บีบอัด Payload รายแถว (Tokens 1B, 1C, 1D, 1E, 1F)"]
    end

    subgraph Output_Targets ["4. ผลลัพธ์และการยืนยัน (Output & Self-Check)"]
        RLE --> VERIFY["Decode กลับในหน่วยความจำเพื่อยืนยัน Checksum & มิติภาพ"]
        VERIFY --> OUT_MD["บันทึกไฟล์ .MD / .WAC ลง USB โดยตรง"]
        VERIFY --> OUT_BMP["บันทึกไฟล์ .BMP 24-bit คู่กันสำหรับดูพรีวิว"]
        VERIFY --> OUT_JSON["บันทึกโปรไฟล์เครื่อง (.ntc.json) สำหรับแก้ไขรอบถัดไป"]
    end
```

---

## 3. ข้อกำหนดมาตรฐานสีและการจับคู่รหัสเข็ม (Strict Color & Pixel Mapping Contract)

เพื่อป้องกันปัญหาสีเพี้ยนจาก Anti-aliasing หรือ Opacity ที่ไม่เต็ม 100% สคริปต์จะบังคับใช้กฎการแปลงพิกเซล 2 ชั้นตามลำดับความสำคัญดังนี้:

### 3.1 ตารางจานสีมาตรฐาน (`PaiLung_NTC.gpl`)
อ้างอิงจาก `NtcMach.exe` (`FUN_00420ee0`) และไฟล์โปรไฟล์เครื่อง `Wt_dvc.dat` (`CFG[52..83]`):

| Palette Index (ใน LibreSprite) | รหัสเข็มในไฟล์ `.MD` (`code`) | รหัสสีบนจอเดิม (`COLOR_TABLE[code]`) | ค่าสีมาตรฐาน (Hex RGB) | ความหมายในเครื่องทอผ้า | ตำแหน่งบิตใน `c_table` (`0x140`) |
| :---: | :---: | :---: | :---: | :--- | :---: |
| **`0`** | `0` | `0` | `#0F172A` (15, 23, 42) | รหัสควบคุม / พื้นหลัง 0 (`CTRL 0`) | - |
| **`1`** | `1` | `8` | `#E84954` (232, 73, 84) | **ด้ายสีที่ 1 (`KNIT C1`)** | Bit 0 (`mask = 0x01`) |
| **`2`** | `2` | `4` | `#2792E6` (39, 146, 230) | **ด้ายสีที่ 2 (`KNIT C2`)** | Bit 1 (`mask = 0x02`) |
| **`3`** | `3` | `12` | `#F5BB36` (245, 187, 54) | **ด้ายสีที่ 3 (`KNIT C3`)** | Bit 2 (`mask = 0x04`) |
| **`4`** | `4` | `9` | `#46B178` (70, 177, 120) | **ด้ายสีที่ 4 (`KNIT C4`)** | Bit 3 (`mask = 0x08`) |
| **`5`** | `5` | `7` | `#A26BD1` (162, 107, 209) | **ด้ายสีที่ 5 (`KNIT C5`)** | Bit 4 (`mask = 0x10`) |
| **`6`** | `6` | `14` | `#2AB7C2` (42, 183, 194) | **ด้ายสีที่ 6 (`KNIT C6`)** | Bit 5 (`mask = 0x20`) |
| **`7`** | `7` | `3` | `#EC8432` (236, 132, 50) | **ด้ายสีที่ 7 (`KNIT C7`)** | Bit 6 (`mask = 0x40`) |
| **`8`** | `8` | `5` | `#64748B` (100, 116, 139) | **คล้องห่วง (`TUCK`)** | - |
| **`9`** | `9` | `2` | `#1E293B` (30, 41, 59) | **ลอยเข็ม / ไม่ถัก (`MISS / WELT`)** *(ค่าเริ่มต้นพื้นที่ว่าง)* | - |
| **`10`** | `10` | `1` | `#F43F5E` (244, 63, 94) | **ด้ายสีที่ 8 / เสริม (`KNIT C8`)** | Bit 7 (`mask = 0x80`) |
| **`11..15`** | `11..15` | `6, 10, 11, 13, 15` | สีสำรองระบบ | รหัสควบคุมพิเศษ (เช่น `0x0F` ใน Mode 3 SLV) | - |

### 3.2 กฎการอ่านค่าพิกเซลจากเลเยอร์ (Layer & Pixel Extraction Rules)
1. **กรณีภาพเป็น `Indexed Color Mode` (แนะนำเป็นค่าเริ่มต้น):**
   - อ่านค่าดัชนีสี `pixelIndex` (`0..255`) โดยตรง หากเป็นพิกเซลโปร่งใส (Transparent Index ของเลเยอร์) ในจังหวะรวมเลเยอร์ ให้เลเยอร์ล่างแสดงผลขึ้นมา หากโปร่งใสทะลุถึงพื้นหลังสุด ให้แปลงเป็นรหัส **`9` (`MISS / WELT`)** โดยอัตโนมัติ
2. **กรณีภาพเป็น `RGBA Color Mode`:**
   - ผสมเลเยอร์ที่เปิดการมองเห็น (Visible Layers) โดย **ไม่อนุญาตให้มีค่า Alpha กึ่งโปร่งใส (`1 <= Alpha <= 254`)** หากพบพิกเซลกึ่งโปร่งใสจากการเปิด Anti-alias ของแปรง สคริปต์จะแจ้งเตือนพิกัด `(x, y)` ทันที
   - พิกเซลที่ `Alpha == 0` จะถูกแปลงเป็นรหัส **`9` (`MISS`)**
   - พิกเซลที่ `Alpha == 255` จะจับคู่กับสีใน `PaiLung_NTC.gpl` แบบ **Strict Exact Match** เป็นค่าเริ่มต้น (จะยอมใช้ Nearest Euclidean RGB Distance ก็ต่อเมื่อผู้ใช้ติ๊กเปิด `Allow Nearest Color Quantization` ด้วยตนเองเท่านั้น เพื่อกันการส่งออกรหัสเข็มผิดโดยไม่รู้ตัว)

---

## 4. รายละเอียดสคริปต์และหน้าต่าง UI (Script & Dialog Specifications)

### 4.1 สคริปต์นำเข้าไฟล์ (`ntc_import.js` / `ntc_import.lua`)
ช่วยให้ช่างสามารถเปิดไฟล์ `.MD` หรือ `.WAC` ที่มีอยู่แล้วขึ้นมาตรวจสอบหรือแก้ไขต่อใน LibreSprite ได้ทันที:
1. เปิดหน้าต่างเลือกไฟล์ `.MD` หรือ `.WAC`
2. ถอดรหัสด้วย `MdCodec.inspectMdFile(bytes)` ดึงทั้ง `settings` (Header 1,024 ไบต์) และตารางเซลล์
3. ให้ผู้ใช้เลือกมุมมองการเปิดไฟล์:
   - **Logical Design View (ค่าเริ่มต้นสำหรับ Mode 1):** รวมชุดแถว Feeder กลับเป็นแถวออกแบบด้วยอัลกอริทึม `put_wac` (`loadLogicalMode1`) ขนาด `logical_width × logical_height`
   - **Expanded Machine View (สำหรับ Mode 2 / 3 หรือตรวจเช็กเข็มราย Feeder):** แสดงแถวที่ขยายตาม Feeder จริง (`logical_width × storage_height`)
4. บันทึกค่า Header ต้นฉบับทั้งหมด (รวมถึง `raw_date_8`, `raw_roll_80`, `c_table`, `knit_masks`, `tuck_masks`) ลงในไฟล์คู่เคียง `<filename>.ntc.json` และใน `storage` ของ LibreSprite เพื่อให้เมื่อกด Export กลับจะได้ไบต์ตรงกับต้นฉบับ **100%**

### 4.2 หน้าต่างตั้งค่าการส่งออก (`ntc_export.js` / `ntc_export.lua`)
เนื่องจากหน้าต่าง Dialog ของ LibreSprite (`app.createDialog()`) มีพื้นที่แนวตั้งจำกัด หากใส่ตาราง 24 Feeders × 8 สีไว้ในหน้าเดียวจะล้นหน้าจอ จึงออกแบบเป็น **Workflow Dialog 2 ส่วนที่กระชับและใช้งานง่าย**:

#### ส่วนที่ 1: หน้าต่างหลัก (Main Export & Machine Config Dialog)
- **Pattern Name (`0x0A`):** ช่องกรอกชื่อไฟล์ (จำกัดไม่เกิน 11 ตัวอักษร ASCII ตัวพิมพ์ใหญ่ เช่น `JACQ3C.MD`)
- **Machine Profile Preset (`addDropDown`):**
  - `Load from Imported Sidecar (.ntc.json)` *(เลือกอัตโนมัติหากเปิดมาจากไฟล์ .MD เดิม)*
  - `WAC-3800 / PaiLung 3C Jacquard (Mode 1, 3 Feeders)`
  - `WAC-3800 / PaiLung 4C Jacquard (Mode 1, 4 Feeders)`
  - `PaiLung Striper / Direct 2C (Mode 2, 2 Feeders)`
  - `Mode 3 SLV Pattern (Mode 3 with SLV Control)`
  - `Custom Configuration...`
- **Machine Hardware Settings:**
  - `Compile Mode (0x1B1)`: `Mode 1 (Feeder Mask)`, `Mode 2 (Direct / Expanded)`, `Mode 3 (SLV)`
  - `Gauge (0x1E)`: `14G`, `16G`, `18G`, `20G`, `22G`, `24G`, `28G` (และรองรับ `0G` สำหรับโปรไฟล์โรงงานบางรุ่นเช่น `WAC/A.MD`)
  - `Cylinder Needles (0x08)`: `1480`, `1656`, `1872`, `1920`, `2640` (หรือกรอกตัวเลขเองได้)
  - `Active Feeders (0x28)`: `1` ถึง `24`
- **Repeat & Control Table (`0x200..0x2B3`):**
  - `Knit Transfer / Repeat (knit_tran)`: `1 = Single Pass (ปกติ)` หรือ `2 = Rib Border + Repeat 30,000 รอบ`
  - `Feeder Grouping (three_four_way)`: `1 = 3-Way (s10 = 9 แถว)` หรือ `2 = 4-Way (s10 = 12 แถว)` (ใช้เมื่อ `knit_tran = 2`)
  - `SLV Value (Mode 3 เท่านั้น)`: ค่าเริ่มต้น `54` หรือ `70`
- **ปุ่ม `[Configure Feeder KNIT/TUCK Matrix...]`:** เปิดหน้าต่างย่อยสำหรับตั้งค่า Bitmask ของแต่ละ Feeder

#### ส่วนที่ 2: หน้าต่างตั้งค่า Feeder Matrix (Feeder Mask Configuration Sub-Dialog)
- รองรับการตั้งค่า `knit_mask` และ `tuck_mask` ของแต่ละ Feeder (`F1..F24`) สำหรับสีด้าย `C1..C8`:
  - แสดงและรับค่าในรูปแบบรหัสย่อที่ช่างคุ้นเคยต่อ 1 Feeder เช่น `F1: K=1, T=2` (Feeder 1 ถักนิตสี 1 และคล้องห่วงสี 2) หรือกดปุ่มสลับสถานะ `K` / `T` / `-`
  - แสดงค่า Hex Bitmask ที่คำนวณได้แบบเรียลไทม์ (เช่น `knit_mask[0] = 0x01, tuck_mask[0] = 0x02`) เพื่อเทียบกับตารางในคู่มือเครื่องจักรได้ทันที

---

## 5. ระบบตรวจสอบความถูกต้องและป้องกันความเสียหาย (Pre-Flight Validation & Safety Gate)

ก่อนที่สคริปต์จะเขียนไฟล์ `.MD` ลงแฟลชไดรฟ์ USB จะต้องผ่านการตรวจสอบ **6 ด่านบังคับ (Mandatory Safety Checks)**:

1. **Dimension & Storage Boundary Check:**
   - คำนวณ `storage_width = ((logical_width + 255) >> 8) << 8`
   - หาก `needles > 0` และ `logical_width > needles` จะแสดงคำเตือนระดับวิกฤตว่าความกว้างลายเกินจำนวนเข็มในกระบอกสูบ
   - หาก `needles > 0` และ `needles % logical_width != 0` จะแจ้งเตือนว่าลายอาจต่อรอบกระบอกสูบไม่ลงตัว (มีรอยต่อตะเข็บ) พร้อมบอกเศษเข็มที่เหลือ
2. **Mode & Height Divisibility Check:**
   - ใน `Mode 1`: ความสูงไฟล์ผลลัพธ์จะถูกคูณด้วยจำนวน Feeder (`storage_height = logical_height × feeder_count`) ต้องไม่เกินพิกัดสูงสุดของ Header (`uint16` = `65,535` แถว)
   - ใน `Mode 2` (กรณีวาดแบบ Expanded Rows): ตรวจสอบว่าจำนวนแถวหารด้วย `feeder_count` ลงตัวหรือไม่
3. **Unmapped / Invalid Pixel Check:**
   - สแกนทุกพิกเซลในภาพ หากพบสีที่ไม่อยู่ในตารางรหัส `0..15` (และไม่ได้เปิดโหมดปัดสีใกล้เคียง) จะหยุดทำงานและแจ้งพิกัด `(x, y)` แรกที่พบปัญหาทันที
4. **Orphan Color vs. Feeder Mask Check (เฉพาะ Mode 1):**
   - หากในภาพมีการวาดด้ายสี `C4` (Bit 3) แต่ในตาราง Feeder Matrix ไม่มี Feeder ใดเปิด `KNIT` หรือ `TUCK` สำหรับ `C4` เลย สคริปต์จะแจ้งเตือนทันทีว่า **"สี C4 ที่วาดไว้จะกลายเป็นลอยเข็ม (MISS) ทั้งหมดในไฟล์ผลลัพธ์"** เพื่อป้องกันช่างลืมตั้งค่า Feeder
5. **Long Yarn Float Warning (การเตือนด้ายลอยยาวเกินพิกัด):**
   - ตรวจสอบแถวที่คอมไพล์แล้วว่ามีการลอยเข็ม (`MISS = 9`) ติดต่อกันเกินค่าเฝ้าระวัง (เช่น > 12 เข็มติดต่อกันในแถวที่มีการถักสีนั้น) หรือไม่ หากพบจะแสดงเป็นคำแนะนำ (Advisory Warning) ว่าควรใส่จุด `TUCK (8)` คั่นเพื่อไม่ให้ด้ายด้านหลังยาวเกินไป
6. **In-Memory Round-Trip Verification (การตรวจทานไฟล์หลังบีบอัด):**
   - ทุกครั้งที่สร้างไบนารี `.MD` เสร็จ สคริปต์จะรัน `MdCodec.decodePayload()` ทดสอบอ่านไบนารีนั้นกลับในหน่วยความจำทันที เพื่อยืนยันว่าจำนวนเซลล์เท่ากับ `storage_width × storage_height` ทุกประการ และไม่มี Token บีบอัด (`1B..1F`) ที่เสียหายก่อนเขียนลงดิสก์

---

## 6. โครงสร้างไฟล์ที่จะพัฒนา (Project Deliverables)

จะจัดโครงสร้างในโฟลเดอร์ `tools/libresprite-extension/` ให้แยกส่วน Core Codec ออกจากส่วนติดต่อผู้ใช้ (UI Adapter) เพื่อให้ดูแลรักษาง่ายและทดสอบอัตโนมัติได้:

```text
tools/libresprite-extension/
├── core/
│   └── ntc_codec_core.js       # UMD/CommonJS Pure JS Codec & Validator (ใช้ร่วมกันได้ทั้ง LibreSprite, WebApp, และ Node.js Test)
├── libresprite/
│   ├── ntc_import.js           # สคริปต์เปิดไฟล์ .MD / .WAC เข้าสู่ LibreSprite (///permission fs.read, fs.write)
│   └── ntc_export.js           # สคริปต์ตั้งค่าพารามิเตอร์เครื่องจักรและส่งออก .MD / .WAC / .BMP
├── aseprite/
│   ├── ntc_import.lua          # สคริปต์ Lua สำหรับนำเข้าไฟล์ .MD / .WAC ใน Aseprite
│   └── ntc_export.lua          # สคริปต์ Lua สำหรับตั้งค่าและส่งออกไฟล์ .MD / .WAC ใน Aseprite
├── palettes/
│   └── PaiLung_NTC.gpl         # ไฟล์จานสีมาตรฐาน GIMP/LibreSprite/Aseprite (16 สีตรงตาม Wt_dvc.dat)
├── tests/
│   └── test_extension_parity.js # สคริปต์ทดสอบ Byte-for-Byte Parity เทียบกับไฟล์จริงทั้ง 10 ไฟล์และ Python Codec
├── install_extension.bat       # สคริปต์ติดตั้งไฟล์ลงโฟลเดอร์ AppData ของ LibreSprite / Aseprite อัตโนมัติบน Windows
└── README.md                   # คู่มือการติดตั้งและขั้นตอนการออกแบบลายผ้าทีละขั้นตอน
```

---

## 7. แผนการดำเนินงานและเกณฑ์ผ่านแต่ละระยะ (Phased Roadmap & Acceptance Criteria)

### ระยะที่ 1: สร้างจานสีมาตรฐานและแกนกลาง `ntc_codec_core.js` พร้อมระบบ Pre-Flight Validator
- **งานที่ทำ:**
  1. สร้างไฟล์จานสี `PaiLung_NTC.gpl` ที่กำหนด Index `0..15` ตรงกับ `COLOR_TABLE` / `RECOLOR_TABLE`
  2. พัฒนา `core/ntc_codec_core.js` โดยนำอัลกอริทึมจาก [`webapp/md_codec.js`](file:///c:/Users/arunt/OneDrive/Desktop/Project%20webapp/NtcWT/webapp/md_codec.js) มาเสริมฟังก์ชัน `validatePatternBeforeCompile()`, `encodeBmp24()`, และการจัดการ Sidecar JSON (`.ntc.json`)
  3. สร้างชุดทดสอบ `tests/test_extension_parity.js`
- **เกณฑ์ผ่าน (Acceptance Gate 1):**
  - รันทดสอบเทียบกับไฟล์ `.MD` มาตรฐานทั้ง 10 ไฟล์ใน `PaiLung NtcWT/USER/` และ `WAC/` ต้องได้ผลลัพธ์ตรงกับต้นฉบับ **100% Byte-for-Byte (0 byte diff)** ทั้ง Header 1,024 ไบต์และ Payload

### ระยะที่ 2: พัฒนาสคริปต์สำหรับ LibreSprite (`ntc_import.js` และ `ntc_export.js`)
- **งานที่ทำ:**
  1. เขียน `libresprite/ntc_import.js` รองรับการอ่านไฟล์ `.MD`/`.WAC` แปลงเป็น Sprite ในโหมด Indexed พร้อมผูก Palette และบันทึก Sidecar Metadata
  2. เขียน `libresprite/ntc_export.js` พร้อมหน้าต่าง `app.createDialog()` แยกส่วนตั้งค่าเครื่องจักรและตาราง Feeder Matrix รองรับการอ่านพิกเซลจาก Visible Layers และการเขียนไฟล์ลง USB ด้วย `fs.writeFile()`
- **เกณฑ์ผ่าน (Acceptance Gate 2):**
  - เปิดไฟล์ `.MD` ตัวอย่างด้วย `ntc_import.js` แล้วสั่งส่งออกทันทีด้วย `ntc_export.js` โดยไม่แก้ไขภาพ ได้ไฟล์ผลลัพธ์ที่มีค่า SHA-256 ตรงกับไฟล์ต้นฉบับทุกประการ
  - ทดสอบกรณีตั้งค่าผิดพลาด (เช่น ใช้สีนอกเหนือจากจานสี หรือตั้ง Feeder ว่าง) ระบบ Pre-Flight Validator ต้องดักจับและแจ้งเตือนได้อย่างแม่นยำ

### ระยะที่ 3: พัฒนาสคริปต์สำหรับ Aseprite (`ntc_import.lua` และ `ntc_export.lua`)
- **งานที่ทำ:**
  1. พอร์ตตรรกะการอ่าน/เขียนไบนารี `.MD` และหน้าต่าง `Dialog()` ไปยังภาษา Lua สำหรับผู้ใช้ที่มีโปรแกรม Aseprite
  2. รองรับการลงทะเบียนเป็น Custom File Format หรือเรียกผ่านเมนู `File > Scripts`
- **เกณฑ์ผ่าน (Acceptance Gate 3):**
  - ไฟล์ `.MD` ที่ส่งออกจากสคริปต์ Lua ใน Aseprite มีไบต์ตรงกับไฟล์ที่ส่งออกจาก LibreSprite และ Python `export_md.py` แบบ **100% Byte-for-Byte**

### ระยะที่ 4: ตัวติดตั้งอัตโนมัติและคู่มือปฏิบัติงานจริงสำหรับช่างทอผ้า
- **งานที่ทำ:**
  1. สร้างสคริปต์ `install_extension.bat` ที่ตรวจหาโฟลเดอร์ `%APPDATA%\LibreSprite\scripts` และ `%APPDATA%\LibreSprite\palettes` (รวมถึง Aseprite) แล้วคัดลอกไฟล์ทั้งหมดพร้อมใช้งานในคลิกเดียว
  2. เขียนคู่มือ `tools/libresprite-extension/README.md` อธิบายตั้งแต่การตั้งค่า Grid, Symmetry, Tile Mode ไปจนถึงการตั้งค่า Feeder Matrix และการนำไฟล์ใส่ USB ไปเข้าเครื่องทอ
- **เกณฑ์ผ่าน (Acceptance Gate 4):**
  - ผู้ใช้สามารถรัน `install_extension.bat` แล้วเปิด LibreSprite เห็นทั้งจานสี `PaiLung_NTC` และเมนูสคริปต์ `ntc_import` / `ntc_export` พร้อมใช้งานได้ทันทีโดยไม่ต้องก๊อปปี้ไฟล์เอง
