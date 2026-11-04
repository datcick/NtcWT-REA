# บันทึกการแก้ไขและการปรับปรุงระบบ (Change & Audit Log)

เอกสารนี้รวบรวมรายละเอียดการปรับปรุงระบบทั้งหมดตามที่ระบุในคำสั่งต้นฉบับเดิม เพื่อใช้เป็นหลักฐานในการตรวจสอบ (Audit) ตรวจทานโค้ด (Code Review) และการรับส่งต่องาน

---

## 1. ไฟล์คำสั่งและงานที่ได้รับมอบหมายต้นฉบับเดิม (Original Instructions)

อ้างอิงจากไฟล์ [TODO.md](TODO.md) และ [docs/HANDOFF.md](docs/HANDOFF.md) รายการงาน UX/UI ทั้ง 10 ข้อที่มีการระบุไว้เดิมก่อนการแก้ไข:

```markdown
## 2. UX/UI (เรียงตามความคุ้ม)

1. [ ] จานสีตาม Mode — ใน Mode 1 ทำสีที่จะกลายเป็น MISS (0, 8, 11–15 หรือสีที่ไม่มีบิตใน c_table) ให้จางหรือมีเครื่องหมายเตือน ตอนนี้เตือนแค่ตอน Pre-flight
2. [ ] ชื่อในเครื่องทอ (header name) — แสดงและให้แก้ได้ตอนบันทึก เพราะเครื่องแสดงชื่อนี้ ไม่ได้แสดงชื่อไฟล์
3. [ ] ลากไฟล์มาวางบนหน้าต่าง + เมนูไฟล์ล่าสุด + จำโฟลเดอร์ USB ล่าสุด (ข้ามการปิดโปรแกรม)
4. [ ] สำรองอัตโนมัติ (autosave) — กู้งานคืนได้ถ้าโปรแกรมปิดไปเอง
5. [ ] ไม้บรรทัดเลขเข็ม/แถวรอบกระดาน + แสดงระดับซูม
6. [ ] นำเข้ารูป — ถามขนาด (จำนวนเข็ม × แถว) และสีที่จะใช้ก่อนแปลง
7. [ ] ผล Pre-flight เป็นแผงรายการ — คลิกแล้วกระโดดไปยังจุดที่มีปัญหา แทนกล่องข้อความ
8. [ ] หน้าต่างตั้งค่าเครื่อง — แยกส่วนขนาดลายออกจากค่าเครื่อง และเตือนเมื่อเปลี่ยน Mode ว่าความหมายของแถวเปลี่ยน
9. [ ] แถบสีมุมขวาบนถูกตัดเมื่อหน้าต่างแคบ — ย้ายลงใต้แถบเครื่องมือหรือให้ตัดบรรทัดได้
10. [ ] ปุ่มเครื่องมือ — ชื่อบางอันถูกตัด (เช่น "ข้าวหลาม…") เปลี่ยนเป็นไอคอน
```

---

## 2. รายละเอียดการแก้ไขทีละรายการ (Detailed Implementation)

### รายการที่ 1: จานสีตาม Mode (Mode-Aware Palette)

> **เปลี่ยนภายหลัง (ข้อ 5.2)**: สีที่ใช้ไม่ได้ใน Mode 1 ถูก**ซ่อน**จากถาดสีแทนการทำให้จาง และ MISS แยกเป็นปุ่มของตัวเอง — ด้านล่างคือสิ่งที่ทำในรอบแรก

* **คำสั่งต้นฉบับ**: *"ใน Mode 1 ทำสีที่จะกลายเป็น MISS (0, 8, 11–15 หรือสีที่ไม่มีบิตใน c_table) ให้จางหรือมีเครื่องหมายเตือน ตอนนี้เตือนแค่ตอน Pre-flight"*
* **ปัญหาเดิม**: ผู้ใช้วาดลายใน Mode 1 ด้วยสี 0, 8 (TUCK) หรือ 11–15 ได้อย่างอิสระ แต่เมื่อคอมไพล์ สีเหล่านี้จะถูกแปลงเป็น MISS (รหัส 9) ทั้งหมดโดยไม่มีการเตือนล่วงหน้าจนกว่าจะกด F4 หรือบันทึกไฟล์
* **สิ่งที่แก้ไข**:
  1. ใน [`MainWindow.xaml.cs`](src/NtcWT.App/MainWindow.xaml.cs) ฟังก์ชัน `UpdateSwatches()` ดึงชุดรหัสสีที่ใช้งานได้จริงจาก [`Validator.UsableCodes(editor.Doc.Settings)`](src/NtcWT.Core/Validator.cs)
  2. หากอยู่ใน Mode 1 และรหัสสีนั้นไม่ถูกจับคู่ใน `c_table` (รวมถึงสี 0, 8, 11–15):
     - ปรับความโปร่งแสงของช่องสี (`Border.Opacity`) ให้เหลือ `0.35` เพื่อให้เห็นว่าจางลงชัดเจน
     - เพิ่มข้อความเตือนใน Tooltip: `⚠ ใน Mode 1 สีนี้จะกลายเป็น MISS (ลอยเข็ม) เพราะไม่มีบิตในตาราง Feeder`
  3. หากผู้ใช้คลิกเลือกสีนั้นเป็นสีวาด โปรแกรมจะส่งข้อความเตือนผ่าน `StatusMessage` ทันที
  4. เพิ่มแบนเนอร์แจ้งเตือน `PaletteModeNote` ทางขวาของแถบสี: *"⚠ Mode 1: สีที่จางจะกลายเป็น MISS (ลอยเข็ม)"*
* **ไฟล์ที่เกี่ยวข้อง**:
  - [`src/NtcWT.App/MainWindow.xaml.cs`](src/NtcWT.App/MainWindow.xaml.cs) (`UpdateSwatches`, `PickCodeKey`)
  - [`src/NtcWT.App/MainWindow.xaml`](src/NtcWT.App/MainWindow.xaml) (`PaletteModeNote`)
  - [`src/NtcWT.Core/Validator.cs`](src/NtcWT.Core/Validator.cs) (`UsableCodes`)

---

### รายการที่ 2: ชื่อในเครื่องทอ (Header Name)

* **คำสั่งต้นฉบับ**: *"แสดงและให้แก้ได้ตอนบันทึก เพราะเครื่องแสดงชื่อนี้ ไม่ได้แสดงชื่อไฟล์"*
* **ปัญหาเดิม**: เครื่องทอ PaiLung แสดงชื่อลายจาก Header ภายในไฟล์ (ไบต์ 0x0A..0x14, ขนาด 11 ตัวอักษร) ไม่ได้แสดงชื่อไฟล์ที่บันทึกบนแฟลชไดรฟ์ USB (ตัวอย่างเช่น ไฟล์ `BC.MD` ข้างในเก็บชื่อ `1C.MD`) ทำให้ผู้ใช้อาจตั้งชื่อไฟล์ใหม่ แต่หน้าจอเครื่องยังคงแสดงชื่อเดิม
* **สิ่งที่แก้ไข**:
  1. สร้างคลาสหน้าต่าง [`HeaderNameDialog`](src/NtcWT.App/Dialogs.cs) ใน [`Dialogs.cs`](src/NtcWT.App/Dialogs.cs) มีช่องให้ระบุชื่อในเครื่องทอ (จำกัด 11 ตัวอักษร, ภาษาอังกฤษ/ตัวเลข, ปรับเป็นตัวพิมพ์ใหญ่อัตโนมัติ) พร้อมคำอธิบาย
  2. ใน `MainWindow.Save()`: เมื่อผู้ใช้กด "บันทึกเป็น..." (Save As) หรือบันทึกลายใหม่เป็นครั้งแรก หลังจากเลือกโฟลเดอร์และชื่อไฟล์แล้ว จะมีหน้าต่าง `HeaderNameDialog` ปรากฏขึ้นมาให้ตรวจและแก้ไขชื่อในเครื่องทอทันทีก่อนการบันทึก
  3. เพิ่มปุ่ม **"✏ แก้ไขชื่อในเครื่อง..."** ในแผงข้อมูลลายด้านซ้ายของหน้าต่างหลัก และในหน้าต่าง `PreflightWindow` เพื่อให้กดเปลี่ยนชื่อใน Header ได้ตลอดเวลา
* **ไฟล์ที่เกี่ยวข้อง**:
  - [`src/NtcWT.App/Dialogs.cs`](src/NtcWT.App/Dialogs.cs) (คลาส `HeaderNameDialog`)
  - [`src/NtcWT.App/MainWindow.xaml.cs`](src/NtcWT.App/MainWindow.xaml.cs) (`Save`, `OnEditHeaderNameQuick`, `GetDisplayFileName`)
  - [`src/NtcWT.App/MainWindow.xaml`](src/NtcWT.App/MainWindow.xaml)

---

### รายการที่ 3: Drag & Drop + เมนูไฟล์ล่าสุด + จำโฟลเดอร์ USB ล่าสุด

* **คำสั่งต้นฉบับ**: *"ลากไฟล์มาวางบนหน้าต่าง + เมนูไฟล์ล่าสุด + จำโฟลเดอร์ USB ล่าสุด (ข้ามการปิดโปรแกรม)"*
* **ปัญหาเดิม**:
  - ไม่สามารถลากไฟล์มาวางในหน้าต่างโปรแกรมได้
  - เมนูไฟล์ไม่มีประวัติ Recent Files
  - ใน `UsbWindow` โฟลเดอร์ล่าสุดที่เปิดบันทึกไว้ในตัวแปร in-memory ทำให้หายไปเมื่อปิดโปรแกรม
* **สิ่งที่แก้ไข**:
  1. **Drag & Drop**: กำหนด `AllowDrop="True"` ใน `MainWindow.xaml` พร้อมเมธอด `OnWindowDragOver` และ `OnWindowDrop` รองรับไฟล์ `.MD`, `.WAC`, `.BMP`, `.PCX`, `.PNG`, `.JPG` (ตรวจสอบการบันทึกงานค้าง `ConfirmDiscard` ก่อนเปิดไฟล์ใหม่)
  2. **เมนูไฟล์ล่าสุด (Recent Files)**: สร้าง [`AppSettings`](src/NtcWT.App/AppSettings.cs) บันทึกประวัติไฟล์ล่าสุดสูงสุด 10 ไฟล์ลง `%LOCALAPPDATA%\NtcWT\settings.json` มีเมนู `ไฟล์ > ไฟล์ล่าสุด` แสดงรายการไฟล์พร้อมปุ่มล้างประวัติ
  3. **จำโฟลเดอร์ USB**: ปรับ [`UsbWindow.cs`](src/NtcWT.App/UsbWindow.cs) ให้บันทึกและอ่าน `LastUsbFolder` ผ่าน `AppSettings` ข้ามการเปิด-ปิดโปรแกรม
* **ไฟล์ที่เกี่ยวข้อง**:
  - [`src/NtcWT.App/AppSettings.cs`](src/NtcWT.App/AppSettings.cs) (สร้างขึ้นใหม่)
  - [`src/NtcWT.App/MainWindow.xaml`](src/NtcWT.App/MainWindow.xaml) (`MenuRecentFiles`, Event Handlers Drop)
  - [`src/NtcWT.App/MainWindow.xaml.cs`](src/NtcWT.App/MainWindow.xaml.cs) (`OnWindowDrop`, `OnWindowDragOver`, `OnRecentFilesSubmenuOpened`)
  - [`src/NtcWT.App/UsbWindow.cs`](src/NtcWT.App/UsbWindow.cs)

---

### รายการที่ 4: สำรองอัตโนมัติ (Autosave & Recovery)

> **เปลี่ยนภายหลัง (ข้อ 5.1 #1)**: เก็บเป็น `autosave.json` (`PatternSnapshot` ไม่สูญเสียข้อมูล) แทน `autosave.md` + `autosave_meta.json` และกู้คืนเป็นลายยังไม่มีชื่อไฟล์ — ด้านล่างคือสิ่งที่ทำในรอบแรก

* **คำสั่งต้นฉบับ**: *"สำรองอัตโนมัติ (autosave) — กู้งานคืนได้ถ้าโปรแกรมปิดไปเอง"*
* **ปัญหาเดิม**: หากเครื่องคอมพิวเตอร์ดับ ไฟตก หรือโปรแกรมปิดตัวลงโดยไม่ได้กดบันทึก งานที่วาดไว้จะสูญหาย
* **สิ่งที่แก้ไข**:
  1. สร้างโมดูล [`AutoSaveManager`](src/NtcWT.App/AutoSaveManager.cs) ทำการจัดเก็บข้อมูลลายฉุกเฉิน (`autosave.md`) และข้อมูลกำกับ (`autosave_meta.json`) ไว้ใน `%LOCALAPPDATA%\NtcWT\`
  2. ตั้งตัวจับเวลา `autoSaveTimer` ใน `MainWindow` ให้ทำงานเบื้องหลังทุก 60 วินาที หากเอกสารมีการแก้ไข (`Dirty = true`) จะทำการ Compile และบันทึกไฟล์สำรองอัตโนมัติ
  3. เมื่อเปิดโปรแกรมใหม่ หากพบว่ามีไฟล์สำรองค้างอยู่ โปรแกรมจะแสดงกล่องข้อความถามผู้ใช้ว่าต้องการกู้งานคืนหรือไม่ หากตอบตกลงจะโหลดลายที่สำรองไว้กลับขึ้นมาทันที
  4. เมื่อผู้ใช้กดบันทึกงานปกติ หรือปิดโปรแกรมโดยตั้งใจ ไฟล์สำรองจะถูกเคลียร์ออกโดยอัตโนมัติ
* **ไฟล์ที่เกี่ยวข้อง**:
  - [`src/NtcWT.App/AutoSaveManager.cs`](src/NtcWT.App/AutoSaveManager.cs) (สร้างขึ้นใหม่)
  - [`src/NtcWT.App/MainWindow.xaml.cs`](src/NtcWT.App/MainWindow.xaml.cs) (`autoSaveTimer`, `OnAutoSaveTick`, `OnLoaded`, `OnClosing`)

---

### รายการที่ 5: ไม้บรรทัดเลขเข็ม/แถวรอบกระดาน + แสดงระดับซูม

* **คำสั่งต้นฉบับ**: *"ไม้บรรทัดเลขเข็ม/แถวรอบกระดาน + แสดงระดับซูม"*
* **ปัญหาเดิม**: บนกระดานมีเพียงเส้นตาราง แต่ไม่มีตัวเลขเข็มกำกับที่ขอบจอ ทำให้ยากต่อการนับว่าจุดที่ชี้อยู่ตรงกับเข็มที่เท่าใด และไม่มีการแสดงสัดส่วนเปอร์เซ็นต์การซูมที่ชัดเจน
* **สิ่งที่แก้ไข**:
  1. สร้างคอนโทรล [`RulerControl`](src/NtcWT.App/RulerControl.cs) รองรับทั้งแนวนอน (Top Ruler แสดงเลขเข็ม X) และแนวตั้ง (Left Ruler แสดงเลขแถว Y)
     - ปรับระยะสเกลตัวเลขอัตโนมัติตามระดับการซูม
     - วาดเส้นขอบลายผืนหลัก (Master boundary) ด้วยสีน้ำเงินเข้ม
     - มีขีดมาร์กเกอร์สีแดงขยับตามตำแหน่งเคอร์เซอร์เมาส์แบบเรียลไทม์
     - กล่องมุมบนซ้าย (Corner Box) คลิกเพื่อสั่งจัดกึ่งกลางและพอดีหน้าจอ (`FitView`) ได้ทันที
  2. ในแถบสถานะ (Status Bar) เพิ่มกล่อง `StatusZoom` แสดงระดับพิกเซลต่อเข็มและเปอร์เซ็นต์ เช่น `ซูม: 12 px (100%)`
  3. สามารถเปิด/ปิดไม้บรรทัดได้ผ่านเมนู `มุมมอง > ไม้บรรทัดเข็ม/แถว` (จำค่าลงในการตั้งค่า)
* **ไฟล์ที่เกี่ยวข้อง**:
  - [`src/NtcWT.App/RulerControl.cs`](src/NtcWT.App/RulerControl.cs) (สร้างขึ้นใหม่)
  - [`src/NtcWT.App/PatternCanvas.cs`](src/NtcWT.App/PatternCanvas.cs) (`ViewChanged`, `HasHover`)
  - [`src/NtcWT.App/MainWindow.xaml`](src/NtcWT.App/MainWindow.xaml) (`TopRulerHost`, `LeftRulerHost`, `RulerCorner`, `StatusZoom`)
  - [`src/NtcWT.App/MainWindow.xaml.cs`](src/NtcWT.App/MainWindow.xaml.cs) (`ApplyViewOptions`, `OnRulerCornerClick`)

---

### รายการที่ 6: นำเข้ารูปภาพ (Interactive Image Import Dialog)

* **คำสั่งต้นฉบับ**: *"นำเข้ารูป — ถามขนาด (จำนวนเข็ม × แถว) และสีที่จะใช้ก่อนแปลง"*
* **ปัญหาเดิม**: เมื่อเปิดไฟล์รูปภาพภายนอก (.PNG, .BMP, .PCX, .JPG) โปรแกรมจะแปลงพิกเซลแบบ 1:1 ทันที ทำให้รูปขนาดใหญ่สร้างลายที่เกินความจุเครื่อง และไม่สามารถเลือกจับคู่เฉพาะสีที่ต้องการได้
* **สิ่งที่แก้ไข**:
  1. เพิ่มฟังก์ชันการย่อ/ขยายพิกเซล [`ImageCodecs.ResizeBgra`](src/NtcWT.Core/ImageCodecs.cs) รองรับทั้งการเกลี่ยภาพเรียบเนียน (Bilinear) สำหรับภาพถ่าย และแบบพิกเซลคมชัด (Nearest Neighbor) สำหรับ Pixel Art
  2. สร้างหน้าต่าง [`ImportImageDialog`](src/NtcWT.App/Dialogs.cs) เมื่อผู้ใช้เปิดไฟล์รูปภาพ:
     - แสดงขนาดภาพต้นฉบับ (Pixels)
     - ให้กำหนดความกว้าง (เข็ม) และความสูง (แถว) ที่ต้องการ พร้อมตัวเลือก **"คงอัตราส่วนเดิม"** (คำนวณอัตโนมัติ) และปุ่ม **"พอดีจำนวนเข็มเครื่อง"**
     - เลือกระบบการเกลี่ยภาพ (Bilinear / Nearest)
     - แผงเลือกสี NTC 16 สีพร้อมเช็คบ็อกซ์, ตัวอย่างสี และปุ่มลัด: *"ทุกสี (16)", "เฉพาะสี Mode 1", "ขาว-ดำ (2 สี)"*
* **ไฟล์ที่เกี่ยวข้อง**:
  - [`src/NtcWT.Core/ImageCodecs.cs`](src/NtcWT.Core/ImageCodecs.cs) (`ResizeBgra`)
  - [`src/NtcWT.App/Dialogs.cs`](src/NtcWT.App/Dialogs.cs) (คลาส `ImportImageDialog`)
  - [`src/NtcWT.App/MainWindow.xaml.cs`](src/NtcWT.App/MainWindow.xaml.cs) (`OpenPath`)
  - [`tests/NtcWT.Tests/Program.cs`](tests/NtcWT.Tests/Program.cs) (เพิ่ม Unit Test สำหรับ `ResizeBgra`)

---

### รายการที่ 7: ผล Pre-flight เป็นแผงรายการ (Preflight Window with Jump-to)

* **คำสั่งต้นฉบับ**: *"ผล Pre-flight เป็นแผงรายการ — คลิกแล้วกระโดดไปยังจุดที่มีปัญหา แทนกล่องข้อความ"*
* **ปัญหาเดิม**: ผลตรวจสอบแสดงใน `MessageBox` ธรรมดา มีเพียงข้อความยาวๆ ผู้ใช้ต้องจำพิกัดแล้วปิดกล่องข้อความเพื่อไปเลื่อนหาจุดผิดพลาดเอง
* **สิ่งที่แก้ไข**:
  1. ปรับปรุง [`Validator.cs`](src/NtcWT.Core/Validator.cs) ให้เก็บบันทึกพิกัด `(X, Y)` ในเรคคอร์ด `ValidationIssue` สำหรับข้อผิดพลาดสีไม่ถูกต้อง (`ERR_INVALID_PIXEL`), ด้ายลอยยาว (`WARN_LONG_FLOAT`), สีที่ไม่มีฟีดเดอร์ (`WARN_ORPHAN_COLOR`) และสีที่กลายเป็น MISS (`WARN_CODE_DROPPED`)
  2. สร้างหน้าต่าง [`PreflightWindow`](src/NtcWT.App/PreflightWindow.cs) ประกอบด้วย:
     - แบนเนอร์สถานะ (เขียว = ผ่าน, ส้ม = มีคำเตือน, แดง = พบข้อผิดพลาด)
     - แถบแสดงและแก้ไขชื่อในเครื่องทอ
     - แท็บ **"รายการตรวจสอบ"**: ตารางแยกประเภท ข้อความ และตำแหน่งพิกัด ดับเบิลคลิกหรือกดปุ่ม **"🎯 ไปยังจุดที่เลือกบนกระดาน"** โปรแกรมจะสั่ง `JumpTo(x, y)` เลื่อนจอไปกึ่งกลางพิกัดนั้นทันที
     - ใน [`PatternCanvas`](src/NtcWT.App/PatternCanvas.cs) เพิ่มฟังก์ชัน `HighlightPoint(x, y)` แสดงวงแหวนสีแดงกระพริบชี้ตำแหน่งบนกระดานชัดเจน
     - แท็บ **"ตารางการใช้สี"**: แสดงรหัสสี ตัวอย่างสี จำนวนจุด (Stitch count) เปอร์เซ็นต์ และสถานะความพร้อมในเครื่องทอ
* **ไฟล์ที่เกี่ยวข้อง**:
  - [`src/NtcWT.Core/Validator.cs`](src/NtcWT.Core/Validator.cs) (`ValidationIssue`, `Validate`)
  - [`src/NtcWT.App/PreflightWindow.cs`](src/NtcWT.App/PreflightWindow.cs) (สร้างขึ้นใหม่)
  - [`src/NtcWT.App/PatternCanvas.cs`](src/NtcWT.App/PatternCanvas.cs) (`CenterOn`, `HighlightPoint`)
  - [`src/NtcWT.App/MainWindow.xaml.cs`](src/NtcWT.App/MainWindow.xaml.cs) (`JumpTo`, `RunPreflight`, `OnValidate`)

---

### รายการที่ 8: หน้าต่างตั้งค่าเครื่อง (Grouped Machine Settings & Mode Alert)

* **คำสั่งต้นฉบับ**: *"หน้าต่างตั้งค่าเครื่อง — แยกส่วนขนาดลายออกจากค่าเครื่อง และเตือนเมื่อเปลี่ยน Mode ว่าความหมายของแถวเปลี่ยน"*
* **ปัญหาเดิม**: ค่าขนาดลาย (กว้าง, สูง, ชื่อลาย) ปะปนอยู่กับค่าพารามิเตอร์เครื่องทอ (Gauge, Needles, Feeder, SLV) ในฟอร์มแถวเดียว และเมื่อผู้ใช้เปลี่ยน Mode ไม่มีการอธิบายผลกระทบของการเปลี่ยนแปลง
* **สิ่งที่แก้ไข**:
  1. ปรับดีไซน์ [`MachineWindow`](src/NtcWT.App/Dialogs.cs) แยกเป็น 2 กลุ่มอย่างชัดเจน:
     - GroupBox **"ข้อมูลลาย (Pattern)"**: ชื่อลายในเครื่องทอ, ความกว้างลาย, ความสูงลาย
     - GroupBox **"การตั้งค่าเครื่องทอ (Knitting Machine Settings)"**: ค่าสำเร็จรูป, โหมดคอมไพล์, Gauge, จำนวนเข็ม, จำนวน Feeder, Knit Tran, ขอบ, SLV
  2. เพิ่มแบนเนอร์แจ้งเตือนแบบไดนามิกด้านล่างฟอร์ม:
     - อธิบายการทำงานของแต่ละ Mode อย่างละเอียด (Mode 1 ขยายแถวตาม Feeder, Mode 2 และ 3 แถวตรงตามที่วาด)
     - หากผู้ใช้เปลี่ยนตัวเลือก Mode แบนเนอร์จะเปลี่ยนเป็นสีส้ม/แดงเตือนทันที: *"⚠ โหมดเปลี่ยนจาก Mode X → Mode Y! ความหมายของแถวในไฟล์จะเปลี่ยนไป"*
* **ไฟล์ที่เกี่ยวข้อง**:
  - [`src/NtcWT.App/Dialogs.cs`](src/NtcWT.App/Dialogs.cs) (คลาส `MachineWindow`)

---

### รายการที่ 9: แถบสีไม่ถูกตัดเมื่อหน้าต่างแคบ (2-Row Dedicated Toolbar)

* **คำสั่งต้นฉบับ**: *"แถบสีมุมขวาบนถูกตัดเมื่อหน้าต่างแคบ — ย้ายลงใต้แถบเครื่องมือหรือให้ตัดบรรทัดได้"*
* **ปัญหาเดิม**: แถบปุ่มเครื่องมือด้านบนและกล่องจานสีด้านขวาแชร์บรรทัดเดียวกันใน `DockPanel` เมื่อย่อหน้าต่างให้แคบลง แถบจานสีจะถูกบีบและล้นหายไปทางขวา
* **สิ่งที่แก้ไข**:
  1. ปรับโครงสร้าง Toolbar ใน [`MainWindow.xaml`](src/NtcWT.App/MainWindow.xaml) เป็น 2 แถวอิสระจากกัน:
     - **แถวบน**: แถบปุ่มการทำงานหลัก (ใหม่, เปิด, บันทึก, USB, Undo, Redo, ซูม, ตั้งค่า, Feeder, ตรวจสอบ)
     - **แถวล่าง**: แถบจานสี NTC โดยเฉพาะ จัดวางช่องสีวาด/สีลบ, ปุ่มสลับสี (⇄), ช่องสีรหัส 0..15 ครบทั้ง 16 สี และข้อความเตือน Mode
  2. รองรับขนาดหน้าต่างตั้งแต่ 800px ขึ้นไปโดยไม่มีการทับซ้อนหรือตกขอบ
* **ไฟล์ที่เกี่ยวข้อง**:
  - [`src/NtcWT.App/MainWindow.xaml`](src/NtcWT.App/MainWindow.xaml)
  - [`src/NtcWT.App/MainWindow.xaml.cs`](src/NtcWT.App/MainWindow.xaml.cs) (`BuildColorStrip`, `UpdateSwatches`)

---

### รายการที่ 10: ปุ่มเครื่องมือด้านซ้ายไม่ถูกตัดข้อความ

* **คำสั่งต้นฉบับ**: *"ปุ่มเครื่องมือ — ชื่อบางอันถูกตัด (เช่น "ข้าวหลาม…") เปลี่ยนเป็นไอคอน"*
* **ปัญหาเดิม**: ปุ่มในแผงเครื่องมือด้านซ้ายใช้ข้อความยาวรวมกับปุ่มลัดในพื้นที่จำกัด ทำให้ข้อความภาษาไทยที่มีสระบนล่างยาวๆ ถูกตัดคำเป็นเครื่องหมาย `…` เช่น "ข้าวหลาม…", "สี่เหลี่ยม…"
* **สิ่งที่แก้ไข**:
  1. ขยายความกว้างของแถบเครื่องมือซ้ายจาก `226` เป็น `238` DIP
  2. ปรับโครงสร้างปุ่มใน `BuildToolButtons` เป็น 3 ส่วน:
     - ไอคอนด้านซ้าย (ตัวหนา เด่นชัด)
     - ชื่อเครื่องมือสั้นกระชับ (เช่น "ดินสอ", "ยางลบ", "สี่เหลี่ยม", "ทึบ", "วงรี", "ข้าวหลาม", "เลือก", "Dither", "เลื่อนจอ")
     - ป้ายคีย์ลัดชิดขวา (สีเทา เช่น `B`, `E`, `⇧R`, `K`)
  3. กำหนด `TextTrimming = TextTrimming.None` และแสดงชื่อเต็มและวิธีใช้งานทั้งหมดใน Tooltip เมื่อชี้เมาส์
* **ไฟล์ที่เกี่ยวข้อง**:
  - [`src/NtcWT.App/MainWindow.xaml`](src/NtcWT.App/MainWindow.xaml)
  - [`src/NtcWT.App/MainWindow.xaml.cs`](src/NtcWT.App/MainWindow.xaml.cs) (`Tools`, `BuildToolButtons`)

---

## 3. สรุปรายการไฟล์ทั้งหมด (File Manifest)

### ไฟล์ที่สร้างขึ้นใหม่:
| ไฟล์ | หน้าที่การทำงาน |
|---|---|
| [`src/NtcWT.App/AppSettings.cs`](src/NtcWT.App/AppSettings.cs) | จัดเก็บการตั้งค่าผู้ใช้, ประวัติไฟล์ล่าสุด (Recent Files), โฟลเดอร์ USB ล่าสุด |
| [`src/NtcWT.App/AutoSaveManager.cs`](src/NtcWT.App/AutoSaveManager.cs) | ระบบสำรองข้อมูลลายฉุกเฉินอัตโนมัติและกู้งานเมื่อเปิดโปรแกรม |
| [`src/NtcWT.App/PreflightWindow.cs`](src/NtcWT.App/PreflightWindow.cs) | หน้าต่างรายงานผลตรวจสอบ Pre-flight ตารางรายการปัญหา, ปุ่มกระโดดไปพิกัด, และตารางสถิติสี |
| [`src/NtcWT.App/RulerControl.cs`](src/NtcWT.App/RulerControl.cs) | คอนโทรลไม้บรรทัดเลขเข็ม (X) และเลขแถว (Y) พร้อมมาร์กเกอร์เคอร์เซอร์สีแดง |
| [`CHANGELOG.md`](CHANGELOG.md) | เอกสารสรุปการแก้ไขและตรวจสอบการเปลี่ยนแปลง (ไฟล์นี้) |

### ไฟล์เดิมที่ได้รับการแก้ไข:
| ไฟล์ | ส่วนที่แก้ไข |
|---|---|
| [`src/NtcWT.Core/ImageCodecs.cs`](src/NtcWT.Core/ImageCodecs.cs) | เพิ่มฟังก์ชัน `ResizeBgra` (Bilinear และ Nearest scaling) |
| [`src/NtcWT.Core/Validator.cs`](src/NtcWT.Core/Validator.cs) | เพิ่มพิกัด `(X, Y)` ให้กับ `ValidationIssue` สำหรับจุดที่มีปัญหา |
| [`src/NtcWT.App/Dialogs.cs`](src/NtcWT.App/Dialogs.cs) | เพิ่ม `HeaderNameDialog`, `ImportImageDialog` และปรับปรุง `MachineWindow` |
| [`src/NtcWT.App/MainWindow.xaml`](src/NtcWT.App/MainWindow.xaml) | โครงสร้าง Toolbar 2 แถว, Drag & Drop, เมนูไฟล์ล่าสุด, ไม้บรรทัด, ปรับขนาดแผงเครื่องมือ |
| [`src/NtcWT.App/MainWindow.xaml.cs`](src/NtcWT.App/MainWindow.xaml.cs) | เชื่อมโยงระบบ Autosave, Recent files, Preflight jump, ปุ่มลัด, ปรับสีตามโหมด |
| [`src/NtcWT.App/PatternCanvas.cs`](src/NtcWT.App/PatternCanvas.cs) | เพิ่ม `CenterOn`, `HighlightPoint` วงแหวนกระพริบ, และอีเวนต์ `ViewChanged` |
| [`src/NtcWT.App/UsbWindow.cs`](src/NtcWT.App/UsbWindow.cs) | เชื่อมโยงการจำโฟลเดอร์ USB ล่าสุดผ่าน `AppSettings` |
| [`tests/NtcWT.Tests/Program.cs`](tests/NtcWT.Tests/Program.cs) | เพิ่ม Unit Test สำหรับ `ResizeBgra` และการระบุพิกัดใน `Validator` |
| [`TODO.md`](TODO.md) | อัปเดตสถานะงานทั้ง 10 ข้อว่าเสร็จสิ้นแล้ว |
| [`docs/HANDOFF.md`](docs/HANDOFF.md) | เพิ่มบันทึกประวัติการพัฒนาของชุดงาน UX/UI |

---

## 4. ผลการทดสอบ (Verification & Testing)

1. **ชุดทดสอบอัตโนมัติ (Automated Tests)**:
   ```powershell
   dotnet run --project tests/NtcWT.Tests
   ```
   **ผลลัพธ์**: ผ่านครบ **35 รายการ** (`35 passed, 0 failed, 0 skipped`) ไฟล์ตัวอย่างจริงทั้ง 10 ไฟล์ในโฟลเดอร์ PaiLung ผ่านการถอดรหัสและเข้ารหัสซ้ำตรงกันแบบไบต์ต่อไบต์ (byte-for-byte) 100%

2. **การคอมไพล์โปรแกรมสำหรับใช้งาน (Release Publish)**:
   ```powershell
   dotnet publish src/NtcWT.App -c Release -r win-x64 --self-contained true `
     -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
     -p:EnableCompressionInSingleFile=true -o dist
   ```
   **ผลลัพธ์**: สร้างไฟล์ [`dist/NtcWT.exe`](dist/NtcWT.exe) ขนาด ~71.7 MB แบบ Single-file สำหรับเครื่องปลายทางเรียบร้อยแล้ว

---

## 5. รอบรีวิวและแก้ไขหลังงาน UX/UI (2026-11-04)

### 5.1 แก้บั๊กที่พบจากการรีวิว

| # | ปัญหา | วิธีแก้ | ไฟล์หลัก | ตรวจอย่างไร |
|---|---|---|---|---|
| 1 | Autosave เก็บเป็น .MD ที่คอมไพล์แล้ว ทำให้สีใน Mode 1 ที่ไม่มี Feeder ถัก และสี 0/8/11–15 หายตอนกู้คืน; กู้คืนแล้วผูกกับไฟล์ต้นฉบับ Ctrl+S เขียนทับ | เก็บ `PatternSnapshot` (ทุกช่อง + ค่าเครื่อง + สถานะแถวเครื่อง) เป็น `autosave.json` เขียนผ่าน temp file; กู้คืนเป็นลายยังไม่มีชื่อไฟล์ | `PatternSnapshot.cs`, `AutoSaveManager.cs`, `MainWindow.xaml.cs` | เทสต์ + ลองจริง: วาดสี 5 → รอสำรอง → ปิดแบบ crash → กู้คืน ได้ครบ 26 จุด |
| 2 | ไฟล์แบบแถวเครื่อง (เช่น 12C.MD) ถูกเตือนผิดว่าสีจะกลายเป็น MISS และจานสีจางเกือบทั้งหมด | `PatternFile.DropsCodes` / `SurvivingCodes` ใช้กับจานสี คำเตือน และ Pre-flight; คำอธิบาย F2 ของไฟล์แถวเครื่องกลับมา | `PatternFile.cs`, `MainWindow.xaml.cs`, `PreflightWindow.cs`, `Dialogs.cs` | เทสต์ + ลองจริงกับ 12C.MD |
| 3 | บันทึกเป็นลายใหม่ ชื่อในเครื่องตั้งต้นเป็น "NEW.MD"/ชื่อลายตัวอย่าง | `Editor.HeaderNameExplicit`: ลายที่ยังไม่เคยตั้งชื่อใช้ชื่อไฟล์ | `Editor.cs`, `MainWindow.xaml.cs` | ลองจริง: บันทึกเป็น FLOWER.MD ได้ชื่อ FLOWER.MD |
| 4 | แก้ชื่อในเครื่องจาก Pre-flight ไม่ขึ้นสถานะยังไม่บันทึก | ทุกจุดแก้ชื่อผ่าน `SetHeaderName` | `MainWindow.xaml.cs`, `PreflightWindow.cs`, `Dialogs.cs` | อ่านโค้ด |
| 5 | ปุ่ม "ขาว-ดำ (2 สี)" ตอนนำเข้ารูปเลือกรหัส 0 (Control) + 1 | เปลี่ยนเป็น "2 สี (พื้น MISS + ด้าย C1)" = รหัส 9 + 1 | `Dialogs.cs` | อ่านโค้ด |

### 5.2 ปรับตามคำขอผู้ใช้

1. **Mode 1 แสดงเฉพาะสีที่ถักได้** — ซ่อนสี 0, 8, 11–15 (เดิมแค่จาง) กดเลขสีนั้นไม่ได้ กด 8 แล้วขึ้นข้อความให้ตั้ง TUCK ที่ตาราง Feeder (F3); Mode 2/3 และไฟล์แถวเครื่องยังแสดงทุกสี
2. **ปุ่ม MISS แยกจากถาดสี** — ปุ่ม "MISS ลอยเข็ม" อยู่ระหว่างปุ่มสลับสีกับถาด "สีด้าย" คลิกซ้าย = วาด MISS, คลิกขวา = สีลบ
3. **ดูดสีแล้วกลับไปเครื่องมือเดิม** — กด I แล้วคลิกสี 1 ครั้ง โปรแกรมกลับไปใช้เครื่องมือก่อนหน้าทันที

### 5.3 ผลการทดสอบ

- ชุดทดสอบผ่าน **37 รายการ** (`37 passed, 0 failed, 0 skipped`) — เพิ่ม 2 รายการ: autosave snapshot ไม่สูญเสียข้อมูล และกฎสีของไฟล์แถวเครื่อง
- `dist/NtcWT.exe` build ใหม่หลังการแก้ทั้งหมด

---

## 6. รอบพัฒนาต่อ (2026-11-04, หลัง commit `d29bac7`)

รายละเอียดเชิงเทคนิคของแต่ละข้ออยู่ใน [docs/HANDOFF.md](docs/HANDOFF.md) §6; งานที่เหลืออยู่ใน [TODO.md](TODO.md)

| # | งาน | ที่มา | สรุป |
|---|---|---|---|
| 1 | พรีวิวลายตอนเปิดไฟล์ | แผนระยะ 3 | Ctrl+O เป็นหน้าต่างภาพย่อยทุกไฟล์ลาย + ภาพใหญ่/รายละเอียด, ไฟล์ไม่มีนามสกุลตรวจจากเนื้อไฟล์, ไฟล์เสียเป็นช่อง ⚠ (`PatternThumbnail`, `PatternBrowser`, `PatternOpenWindow`) |
| 2 | ตัวเลือกตามเครื่องมือ + ขนาดแปรงพิมพ์เอง | ผู้ใช้ขอ | แสดงเฉพาะตัวเลือกของเครื่องมือที่เลือก; ขนาดแปรง 1–99 พิมพ์ได้, ขนาดคู่ได้ N×N จริง (`Editor.BrushReach`) |
| 3 | เอาปุ่ม/หน้าต่าง USB ออก | ผู้ใช้ขอ | เปิดจาก USB = Ctrl+O เลือกไดรฟ์ USB, บันทึกลง USB = บันทึกเป็น (ผ่าน Pre-flight เสมอ) + เตือนชื่อไฟล์ยาว/ไม่ใช่ภาษาอังกฤษบนไดรฟ์ถอดได้; ลบ `UsbWindow` |
| 4 | ธีมมืด + จัดหน้าจอแบบโปรแกรมวาดรายใหญ่ | ผู้ใช้ขอ (เลือกธีมมืด) | สีใน `Theme.cs`, สไตล์ทุก control ใน `App.xaml`, ไอคอนวาดเอง `Icons.cs`; แถบไอคอนเครื่องมือซ้าย, แถบตัวเลือกบน, แผงขวา (พรีวิว/สีด้าย/ข้อมูลลาย/มุมมอง), แถบสถานะมีแถบซูม + สถานะบันทึก, หน้าต่างย่อยเป็นธีมมืด |
| 5 | ลวดลายสำหรับเทสี | ผู้ใช้ขอ | เลือกพื้นที่ → + บันทึกเป็นลวดลาย (เก็บข้ามการปิดโปรแกรม) → แถบภาพย่อยด้านบน → เทแบบพื้นที่ติดกัน/ทั้งผืน (`PatternTile`, `TileFill`, `PatternTileLibrary`) |
| 6 | ยุบแถบเครื่องมือ 14 → 11 ปุ่ม | ผู้ใช้ขอ | สี่เหลี่ยม/วงรี รวมขอบ+ทึบ, เทสีรวมกับแทนที่สี — เลือกแบบที่แถบตัวเลือก ปุ่มลัดเดิมใช้ได้ |

### 6.1 บั๊กที่รู้แล้ว (ยังไม่แก้)

- **ส่วนที่เลือกค้างหลังบันทึกเป็นลวดลาย** — เลือกพื้นที่ใหม่เพื่อสร้างลวดลายแบบถัดไปไม่ได้ (ผู้ใช้แจ้ง, ขอให้จดไว้ทำทีหลัง) — ดู [docs/HANDOFF.md](docs/HANDOFF.md) §7.1

### 6.2 ผลการทดสอบ

- ชุดทดสอบ `27 passed, 0 failed, 1 skipped` (ข้าม = เครื่องนี้ไม่มีโฟลเดอร์ไฟล์ตัวอย่าง `PaiLung NtcWT\` จึงยังไม่ได้รันเทสต์ byte-for-byte) — เพิ่ม 6 รายการ: ภาพย่อย, ตรวจเนื้อไฟล์, เทลวดลาย 3 รายการ, คลังลวดลาย
- build ไม่มี warning; ตรวจหน้าจอด้วยการ render นอกจอ (หน้าจอหลัก, เมนู, F2, F3, F4, เปิดไฟล์, ชื่อในเครื่อง, เทลวดลาย)
- **ยังไม่ได้ลองด้วยมือ**: hover/คลิก/คีย์บอร์ดทุกจุดของหน้าจอใหม่, USB จริง, บันทึกลง USB
