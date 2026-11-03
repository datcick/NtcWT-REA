# NtcWT

เครื่องมืออ่าน/เขียน/คอมไพล์ไฟล์ลาย NTC `.MD` และเอกสาร reverse engineering เพื่อพัฒนาเว็บแอปออกแบบลายและส่งออกไฟล์ไปใช้ผ่าน USB

## สถานะปัจจุบัน (อัปเดตล่าสุด)

1. **ถอดรหัสโครงสร้างไฟล์และอัลกอริทึมครบถ้วน 100%**:
   - พิสูจน์โครงสร้าง Header 1,024 ไบต์, อัลกอริทึมบีบอัด `1B`/`1C`/`1D`/`1E`/`1F`, ตารางแปลงสี `COLOR_TABLE`/`RECOLOR_TABLE` (`Wt_dvc.dat`), ตารางควบคุม `0x200..0x2B3`, และการคอมไพล์ Mode 1 / Mode 2 / Mode 3 ด้วย REA/Ghidra
   - ทดสอบ re-encode ไฟล์ตัวอย่าง `.MD` มาตรฐาน (`@SUBPTKF`) ทั้ง 10 ไฟล์ใน `USER/` และ `WAC/` ได้ตรงกับต้นฉบับ **100% byte-for-byte** (ทั้ง Header และ Payload) ทั้งบน Python และ JavaScript Engine
   - Unit tests ผ่าน 11/11 รายการ (`test_codec.py`) และ 14/14 รายการ (`test_extension_parity.js`; 4 รายการ byte-for-byte ต้องมีโฟลเดอร์ไฟล์ตัวอย่าง `PaiLung NtcWT` หรือตั้ง `NTC_LEGACY_DIR`)

2. **ปรับปรุง UI ใหม่ให้ตรงตามโปรแกรมเดิม PaiLung NTC (`NtcMach.exe`)**:
   - **คืนพื้นที่ทำงานเต็มหน้าจอ (>90%)**: ยกเลิกการแบ่งหน้าจอครึ่งต่อครึ่ง (Split Screen) ให้กระดานวาดขยายเต็มจอ
   - **พรีวิวต่อลาย Seamless 3×3 / 5×5 แบบ Floating PIP**: ย้ายไปเป็นหน้าต่างลอยขนาดกะทัดรัดที่มุมขวาล่าง สามารถคลิกลากย้ายตำแหน่ง หรือกดปุ่ม `🧩 พรีวิว 3×3` เพื่อซ่อน/แสดงได้ตลอดเวลา
   - **หน้าจอ Fixed 100vh ไม่ต้อง Scroll**: เครื่องมือทั้งหมดจัดอยู่ในแถบด้านซ้าย 2 คอลัมน์ เข้าถึงได้ทันทีโดยไม่ต้องเลื่อนหน้าจอ
   - **แถบสี Knit & Tuck ตามต้นฉบับ**: แถบสี Knit 0..8 และ Tuck G..O อยู่ด้านบนขวา พร้อมกล่องแสดงสีคู่ Dual Color Swatch (สีวาด และสีลอยเข็ม MISS)
   - **เส้นตารางเข็มสมจริง (Authentic NTC Grid)**: เส้นตารางย่อยรอบแต่ละเข็มเป็นสีเขียว และเส้นตารางหลักทุก 10 เข็มเป็นสีเหลือง/ส้ม ตรงตามภาพหน้าจอจริงของเครื่องเดิม
   - **หน้าต่างลอยสไตล์ "MacChild window"**:
     - หน้าต่างตั้งค่าพารามิเตอร์เครื่องทอ (`Mode 1/2`, `Gauge`, `Needles`, `Feeder Count`, `File Name`)
     - หน้าต่างตาราง **Feeder KNIT / TUCK Matrix** (12 Feeders × 7 Colors)
     - หน้าต่างจัดการแฟลชไดรฟ์ **USB (DIRLOAD / DIRSAVE)** เชื่อมต่อไดรฟ์ของระบบโดยตรง

3. **ส่วนขยายสำหรับ LibreSprite & Aseprite (วาดด้วยเครื่องมือพิกเซลระดับมืออาชีพ)**:
   - จานสีมาตรฐาน `PaiLung_NTC.gpl` 16 สีตรงตามเครื่องทอ (`Wt_dvc.dat`)
   - เมนูสคริปต์ `File > Scripts > ntc_import` สำหรับเปิดไฟล์ `.MD` / `.WAC` เดิมเข้ามาแก้ไข
   - เมนูสคริปต์ `File > Scripts > ntc_export` สำหรับตรวจสอบ Pre-Flight Safety Gate และคอมไพล์ลง USB
   - ติดตั้งอัตโนมัติในคลิกเดียวผ่าน `tools/libresprite-extension/install_extension.bat`

4. **รองรับการใช้งานทั้งแบบ Desktop App และ Web App**:
   - ดับเบิลคลิก `Launch-NtcWT-Desktop.bat` เพื่อเปิดในโหมด Desktop ไร้กรอบผ่าน Microsoft Edge App Mode พร้อม Native File Bridge อ่าน/เขียนไฟล์ลง USB ได้ทันที
   - หรือเปิด `webapp/index.html` บนเบราว์เซอร์ใดก็ได้โดยไม่ต้องติดตั้งโปรแกรมเพิ่ม

---

## วิธีเปิดใช้งาน

### 0. โปรแกรม Windows (ใหม่ แนะนำ)
ดับเบิลคลิก `windows-app\dist\NtcWT.exe` — โปรแกรม native ไฟล์เดียว ไม่ต้องลงอะไรเพิ่ม (รายละเอียด: [windows-app/README.md](windows-app/README.md))

### 1. เปิดใช้งานแบบ Desktop App (แนะนำสำหรับใช้งานกับ USB)
ดับเบิลคลิกไฟล์:
```cmd
Launch-NtcWT-Desktop.bat
```

### 2. ติดตั้งและใช้งาน LibreSprite & Aseprite Extension
ดับเบิลคลิกไฟล์:
```cmd
tools\libresprite-extension\install_extension.bat
```
จากนั้นเปิดโปรแกรม LibreSprite หรือ Aseprite จะพบจานสี `PaiLung NTC` และเมนูใน `File > Scripts` ทันที

### 3. เปิดใช้งานผ่านเว็บเบราว์เซอร์โดยตรง
เปิดไฟล์ `webapp/index.html` บน Google Chrome หรือ Microsoft Edge ได้ทันที หรือรัน Local Server:
```powershell
python -m http.server 8080 --directory webapp
```

### 4. รันชุดทดสอบความถูกต้อง (Python และ Node.js)
```powershell
python -m unittest discover -s tools/md-exporter -v
node tools/libresprite-extension/tests/test_extension_parity.js
```

---

## เอกสารอ้างอิง

- [คู่มือส่วนขยาย LibreSprite & Aseprite Extension](tools/libresprite-extension/README.md)
- [แผนการพัฒนา LibreSprite Extension (.MD/.WAC)](LIBRESPRITE-INTEGRATION-PLAN.md)
- [เครื่องมือส่งออกและวิธีทดสอบ](tools/md-exporter/README.md)
- [แผน reverse engineering](reverse-engineering/REVERSE-ENGINEERING-PLAN.md)
- [โครงสร้าง MD/WAC ที่ตรวจพบ](reverse-engineering/pattern-layout-notes.md)
- [แผนผังค่าตั้งค่าเครื่องและการแปลงลาย](reverse-engineering/machine-settings-map.md)
- [ผลทดสอบเปิดลายจากผู้ใช้](reverse-engineering/trial-01-acceptance.md)
- [ขอบเขตไฟล์ที่นำขึ้น repository](UPLOAD-POLICY.md)
