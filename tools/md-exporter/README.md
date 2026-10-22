# เครื่องมือส่งออกและคอมไพล์ไฟล์ NTC MD (`md-exporter`)

เครื่องมือนี้ประกอบด้วยโมดูล `md_codec.py` และ CLI `export_md.py` สำหรับอ่าน ถอดรหัส คอมไพล์ และสร้างไฟล์ `.MD` ของโปรแกรม NTC พร้อมรองรับการตั้งค่าพารามิเตอร์เครื่อง (Mode 1 / Mode 2, Gauge, จำนวนเข็ม, จำนวน Feeder, KNIT/TUCK bitmasks, และการทำซ้ำช่วงขอบ `knit_tran`)

## คำสั่งใช้งาน (`export_md.py`)

ต้องใช้ Python 3.10 ขึ้นไป ไม่ต้องติดตั้ง package เพิ่ม:

### 1. สร้างไฟล์ `.MD` ใหม่พร้อมกำหนดพารามิเตอร์เครื่อง (`build`)

```powershell
python .\tools\md-exporter\export_md.py build `
  --output .\output\custom\MYPAT.MD `
  --pattern stripes `
  --name MYPAT.MD `
  --mode 1 `
  --gauge 20 `
  --needles 1920 `
  --feeders 3 `
  --width 72 `
  --height 60 `
  --knit-masks 1,2,4 `
  --tuck-masks 0,0,0 `
  --knit-tran 1 `
  --preview
```

### 2. ตรวจสอบข้อมูลและค่าตั้งค่าเครื่องในไฟล์ `.MD` (`inspect`)

```powershell
python .\tools\md-exporter\export_md.py inspect ".\output\export-tests\trial-01\LTEST.MD"
```

### 3. สร้างชุดทดสอบอ้างอิงจาก `H-13A.MD` (`generate`)

```powershell
python .\tools\md-exporter\export_md.py generate
```

## ผลการตรวจสอบด้วย Unit Tests (`test_codec.py`)

รันชุดทดสอบทั้งหมด (11 test cases):

```powershell
python -m unittest discover -s tools/md-exporter -v
```

สิ่งที่ยืนยันแล้วด้วยชุดทดสอบอัตโนมัติ:
- **100% Byte-for-Byte Header Reconstruction:** `build_header(parse_header_settings(header))` สร้าง Header 1,024 ไบต์ตรงกับไฟล์ `.MD` มาตรฐาน (`@SUBPTKF`) ทั้ง 10 ไฟล์ใน `USER/` และ `WAC/` ทุกไบต์ (`0` diff)
- **100% Byte-for-Byte Payload Encoding:** `encode_payload` รองรับ token ทั้ง 5 ชนิด (`1B`, `1C`, `1D`, `1E`, `1F`) และการ escape ค่า `0x1B..0x1F` ตามลูปของ `FUN_1000a200` / `FUN_1000ac90` ทำให้บีบอัดข้อมูลกลับได้ตรงกับไฟล์ต้นฉบับทั้ง 10 ไฟล์ทุกไบต์ (`0` diff)
- **100% Byte-for-Byte Mode 1 Round-Trip Compilation:** `load_logical_mode1` (`put_wac`) -> `compile_mode1` (`FUN_1000a200`) คอมไพล์ลายจากตารางออกแบบพร้อม KNIT/TUCK masks (`0x40..0xFF`) และ `c_table` (`0x140..0x15F`) ได้ตรงกับ `USER/0.MD` (143,872 เซลล์) และ `WAC/A.MD` (531,456 เซลล์) ทุกไบต์
- **การเปิดด้วยโปรแกรมจริง:** ผู้ใช้ยืนยันว่าชุดไฟล์ `trial-01` เปิดอ่านลายในโปรแกรม NTC เดิมได้ถูกต้อง (`reverse-engineering/trial-01-acceptance.md`)
- **การนำไฟล์ไปใช้ในเครื่องถักจริงผ่าน USB:** ยังต้องทดสอบแยกตามรุ่นเครื่องและโหมดที่ใช้งานจริง

## หลักฐาน REA ที่ใช้สร้าง Codec

| โมดูล / ฟังก์ชัน | หน้าที่ที่พิสูจน์แล้ว | Evidence ID |
| --- | --- | --- |
| `NTCDLLM` `DMachine_f05` (`0x10001160`) | ตัวจ่ายงานบันทึกไฟล์ตาม `wpi[0]` (Mode 1 vs Mode 2/3) | `ev_e41fd8e73ec903ab8855911d58c0c379359c58f46309d8d95984e3d129deecc1` |
| `NTCDLLM` `FUN_10008710` (`0x10008710`) | `NTC_SaveWac`: ขยายแถว feeder และแปลงสีลง work canvas | `ev_ee45e8715dea07c43da4e41240187e3637ba35e8801fbaec61c7ec249cf27592` |
| `NTCDLLM` `put_wac3` (`0x10008ce0`) | โหลดไฟล์ Mode 3 พร้อมคอลัมน์ควบคุม `SLV` | `ev_77b49a324dcaf82695604fe63738dc22031123d67ce4a9d61c786ffa4d93b08f` |
| `NTCDLLM` `put_wac` (`0x10008eb0`) | โหลดไฟล์ Mode 1/2 รวมชุดแถว feeder และกลับแนวนอน | `ev_539de67fb2b2026d02066338331ac9490d7eaf92cdeecb71d1fef3a3a7fe0a06` |
| `NTCDLLM` `FUN_10009100` (`0x10009100`) | `load_wac`: อ่าน header และถอดรหัส token `1B`/`1C`/`1D`/`1E`/`1F` | `ev_62fce0eda609789a56e2f5f86a50da5d0bb60550eede1b7a724dee77b9b61001` |
| `NTCDLLM` `FUN_1000a200` (`0x1000a200`) | `save_wac1`: คอมไพล์ Mode 1 จาก KNIT/TUCK masks และบีบอัด payload | `ev_8f2d49ee9f5942daf6062abb819a96cceafe2eab4082661c22bcc9c5bc361666` |
| `NTCDLLM` `FUN_1000ac90` (`0x1000ac90`) | `save_wac`: คอมไพล์ Mode 2/3 และบีบอัด payload | `ev_66e276b70dfccfe95deadb6d421612e124dda88bd64861e352a563af90fd00bc` |
| `NtcMach` `FUN_00420ee0` (`0x00420ee0`) | โหลดตารางสี `dbc734` / `dbc738` จาก `Wt_dvc.dat` | `ev_bc136e577e831415fc3341f791b9279651814adbb3dea5ff1431456e8cb81aa3` |
| `NtcMach` `FUN_00432790` (`0x00432790`) | สร้างตารางควบคุม 30 เรคคอร์ดที่ Header `0x200..0x2B3` | `ev_b830d769e162e8d45643d26e87590ef9df4533064fe0d8bbe9b6a071359d788a` |
