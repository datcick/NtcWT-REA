# แผนผังค่าตั้งค่าเครื่องและการแปลงลายไปยัง MD Header / Payload

สถานะ: พิสูจน์ครบทั้งโครงสร้าง Header 1,024 ไบต์, ตารางแปลงสี `COLOR_TABLE` / `RECOLOR_TABLE`, ตารางควบคุม `0x200..0x2B3`, และอัลกอริทึมคอมไพล์ Mode 1 / Mode 2 / Mode 3 ด้วย REA/Ghidra และยืนยันตรงกับไฟล์ตัวอย่าง `.MD` ทั้ง 10 ไฟล์แบบ 100% byte-for-byte (ยังต้องทดสอบการถักจริงบนเครื่องผ่าน USB แยกต่างหาก)

## หลักฐาน REA และข้อมูลอ้างอิง

| โมดูล / ฟังก์ชัน | ที่อยู่ | หน้าที่ที่พิสูจน์แล้ว | REA Evidence ID |
| --- | --- | --- | --- |
| `NTCDLLM` `DMachine_f05` | `0x10001160` | ตัวจ่ายงานบันทึกไฟล์: ตรวจ `wpi[0] & 1` เพื่อเลือก Mode 1 (`FUN_1000a200`) หรือ Mode 2/3 (`FUN_100099c0` -> `FUN_1000ac90`) | `ev_e41fd8e73ec903ab8855911d58c0c379359c58f46309d8d95984e3d129deecc1` |
| `NTCDLLM` `DMachine_f06` | `0x10001260` | ตัวจ่ายงานโหลดไฟล์ (`load_wac` / `load_wacA`) | `ev_25b2b3f216c2ab5f3117ec2b1167ee418dd4d512a3f6f594fd798e27de61be24` |
| `NTCDLLM` `DMachine_f07` | `0x10001300` | เรียก `NTC_SaveWac` (`FUN_10008710`) เพื่อคอมไพล์ลายลง work canvas | `ev_c17c60339a735e8c4db6ca5c1ffb5cde57662b84b21442611c619424d7844e61` |
| `NTCDLLM` `FUN_10008710` | `0x10008710` | `NTC_SaveWac`: ขยายแถวออกแบบตามจำนวน feeder และแปลงรหัสลง work canvas (`0x1e0`) | `ev_ee45e8715dea07c43da4e41240187e3637ba35e8801fbaec61c7ec249cf27592` |
| `NTCDLLM` `put_wac4` | `0x10008ad0` | โหลด storage codes ดิบเข้า work canvas โดยตรง | `ev_f323a4bbb811343166413c9e218a0b314329aedfb5ab0b9e152b1a6deb387a49` |
| `NTCDLLM` `put_wac3` | `0x10008ce0` | โหลดไฟล์ Mode 3 พร้อมจัดการคอลัมน์ควบคุม `SLV` และการเลื่อนแถว | `ev_77b49a324dcaf82695604fe63738dc22031123d67ce4a9d61c786ffa4d93b08f` |
| `NTCDLLM` `put_wac` | `0x10008eb0` | โหลดไฟล์ Mode 1/2: กลับทิศแนวนอนและรวมชุดแถว feeder เข้าเป็นแถวออกแบบ | `ev_539de67fb2b2026d02066338331ac9490d7eaf92cdeecb71d1fef3a3a7fe0a06` |
| `NTCDLLM` `FUN_10009100` | `0x10009100` | `load_wac`: อ่าน header 1,024 ไบต์ และถอดรหัส token `1B`/`1C`/`1D`/`1E`/`1F` | `ev_62fce0eda609789a56e2f5f86a50da5d0bb60550eede1b7a724dee77b9b61001` |
| `NTCDLLM` `FUN_100099e0` | `0x100099e0` | `load_wacA`: โหลดพร้อมคัดลอก header ทั้งก้อน (`0x40..0x2B3`) เข้าโครงสร้างเครื่อง | `ev_e9a21604eec0dd2990006f67579c6b00b6881fc2b172317175c67702637270b4` |
| `NTCDLLM` `FUN_1000a200` | `0x1000a200` | `save_wac1`: คอมไพล์และบันทึกไฟล์ Mode 1 จาก KNIT/TUCK masks (`0x40..0xFF`) และ `c_table` (`0x140..0x15F`) | `ev_8f2d49ee9f5942daf6062abb819a96cceafe2eab4082661c22bcc9c5bc361666` |
| `NTCDLLM` `FUN_1000ac90` | `0x1000ac90` | `save_wac`: คอมไพล์และบันทึกไฟล์ Mode 2 และ Mode 3 (รวม `SLV` และ `WcTab`) | `ev_66e276b70dfccfe95deadb6d421612e124dda88bd64861e352a563af90fd00bc` |
| `NtcMach` `FUN_00420ee0` | `0x00420ee0` | โหลดโปรไฟล์เครื่องจาก `Wt_dvc.dat` และสร้างตาราง `dbc734` (`code -> color`) / `dbc738` (`color -> code`) | `ev_bc136e577e831415fc3341f791b9279651814adbb3dea5ff1431456e8cb81aa3` |
| `NtcMach` `FUN_00432790` | `0x00432790` | สร้างตารางควบคุม 30 รายการที่ Header `0x200..0x2B3` (`init` handler `fun 816` ใน `MD_EDIT.TBL`) | `ev_b830d769e162e8d45643d26e87590ef9df4533064fe0d8bbe9b6a071359d788a` |

## แผนผังไบต์ใน Header 1,024 ไบต์ (`0x000..0x3FF`)

| Offset | ชนิด/ขนาด | หน้าที่ที่พิสูจน์แล้ว | รายละเอียดจากโค้ดและตัวอย่างจริง |
| --- | --- | --- | --- |
| `0x00..0x07` | 8 bytes | Magic prefix | `@HDR  SC` สำหรับ Mode 2/3; ส่วนใน `FUN_1000a200` (Mode 1) บรรทัด 131 เรียก `wsprintfA(&DAT_10024d80, "m %d\n", feeders - 1)` ทับ 5 ไบต์แรกหลังตั้ง `@HDR  SC` จึงได้ `m 2\n\0 SC` เมื่อมี 3 feeders |
| `0x08..0x09` | `uint16` big-endian | จำนวนเข็ม (`needles`) | เขียนจาก `wpi[3]` (`DAT_100251a8`): `[needles >> 8, needles & 0xFF]` เช่น `1480` = `05 C8`, `1920` = `07 80`, `2640` = `0A 50` |
| `0x0A..0x15` | 12 bytes | ชื่อไฟล์/ลาย (`pattern_name`) | `%-11.11s` เติม space 11 ตัวอักษร ตามด้วย `0x00` ที่ `0x15` |
| `0x16..0x1D` | 8 bytes | รหัสวันที่และแฟล็กคงที่ | `'1'` + `YYMMD` (5 ตัวอักษร) + `\xC0\x08` ที่ `0x1C..0x1D` |
| `0x1E..0x25` | 8 bytes | ค่า Gauge (`%dG`) | ข้อความ ASCII เช่น `'14G     '`, `'20G     '`, `'28G     '` เติม space จนครบ 8 ไบต์ |
| `0x26..0x31` | 12 bytes | จำนวน Feeder (`  %dC`) | ข้อความ ASCII เช่น `'  3C        '`, `'  2C        '`, `'  1C        '` |
| `0x32..0x33` | 2 bytes | ค่าคงที่ `0x80 0x00` | Little-endian `uint16` = `128` ในไฟล์ `@SUBPTKF` ทุกไฟล์ |
| `0x34..0x35` | `uint16` little-endian | `storage_width` | ความกว้างแถวในไฟล์ที่ปัดขึ้นเป็นทวีคูณของ 256: `((active_width + 255) >> 8) << 8` |
| `0x36..0x37` | `uint16` little-endian | `storage_height - 1` | จำนวนแถวทั้งหมดใน payload ลบ 1 |
| `0x40..0xFF` | 24 × `(uint32, uint32)` | `(knit_mask[f], tuck_mask[f])` | คู่ bitmask 32-bit ของแต่ละ feeder (`f = 0..23`) ใช้ตัดสิน KNIT / TUCK / MISS ใน Mode 1 |
| `0x100..0x107` | 8 bytes | Subheader signature | `@SUBPTKF` |
| `0x108..0x115` | 14 bytes | สำเนาข้อมูลเข็มและชื่อลาย | `memcpy` 14 ไบต์จาก `0x08..0x15` (`needles` big-endian + ชื่อลาย 12 ไบต์) |
| `0x116..0x13F` | 42 bytes | Reserved zeros | เป็น `0x00` ทั้งหมดในตัวอย่างมาตรฐาน |
| `0x140..0x15F` | 32 bytes | `c_table[0..31]` | ตารางจับคู่ bit index (`0..31`) กับสีบนผืนผ้าใบ (ค่าเริ่มต้น `[8, 4, 12, 9, 7, 14, 3, 1, 0xFF, ...]`) |
| `0x160..0x1AF` | 80 bytes | ตาราง Roll / WPI เสริม | เก็บค่าตั้งต้นของแถว/ม้วนผ้า (ส่วนใหญ่เป็น `0x00`) |
| `0x1B0..0x1B1` | 2 bytes | `[0x00, mode]` | `0x1B1` เก็บโหมดไฟล์ (`1`, `2`, หรือ `3`) |
| `0x1B2..0x1BB` | 5 × `uint16` LE | `(logical_w, logical_h, 0, logical_w, logical_h2)` | ขนาดลายออกแบบก่อนขยาย feeder; ใน Mode 3 ที่มีแถวซ้อน (`WAC/Test00.md`) `0x1B4` คือ `storage_height` (`2462`) และ `0x1BA` คือจำนวนแถวออกแบบจริง (`2384`) |
| `0x200..0x2B3` | 30 × `(uint16, uint16, uint16)` | ตารางลำดับการถักและคำสั่งควบคุม | สร้างโดย `FUN_00432790` (ดูรายละเอียดด้านล่าง) |

## ตารางแปลงสีและรหัสเข็ม (`COLOR_TABLE` / `RECOLOR_TABLE`)

พิสูจน์จาก `FUN_00420ee0` (`0x00420ee0`) ใน `NtcMach.exe` ซึ่งอ่านบล็อกโปรไฟล์เครื่องจาก `PaiLung NtcWT/data/Wt_dvc.dat` (ตั้งแต่ offset `0x200`, บล็อกละ 512 ไบต์, `CFG[52..83]`):
- โปรไฟล์เครื่องทั้ง 7 รุ่น (`WAC-3800`, `Pai Lung Striper 3C 4C`, `Pai Lung Striper 6C`, `Pai Lung Striper 3C-6C`, `Santec WAC-3800`, `Jiunn LONG WAC-3800`, `Santis WAC-3800`) ใช้ตารางเดียวกันทั้งหมด:

| รหัสในไฟล์ (`code`) | สีบนผืนผ้าใบ (`COLOR_TABLE[code]`) | ความหมายในงานถัก | ตำแหน่งเริ่มต้นใน `c_table` (`0x140`) |
| --- | --- | --- | --- |
| `0` | `0` | รหัสควบคุม / พื้นหลัง 0 | - |
| `1` | `8` | สีเส้นด้าย 1 (KNIT) | bit 0 (`mask = 0x01`) |
| `2` | `4` | สีเส้นด้าย 2 (KNIT) | bit 1 (`mask = 0x02`) |
| `3` | `12` | สีเส้นด้าย 3 (KNIT) | bit 2 (`mask = 0x04`) |
| `4` | `9` | สีเส้นด้าย 4 (KNIT) | bit 3 (`mask = 0x08`) |
| `5` | `7` | สีเส้นด้าย 5 (KNIT) | bit 4 (`mask = 0x10`) |
| `6` | `14` | สีเส้นด้าย 6 (KNIT) | bit 5 (`mask = 0x20`) |
| `7` | `3` | สีเส้นด้าย 7 (KNIT) | bit 6 (`mask = 0x40`) |
| `8` | `5` | **TUCK** (คล้องห่วง) | - |
| `9` | `2` | **MISS / WELT** (ลอยเข็ม / พื้นหลัง) | - |
| `10` | `1` | สีเส้นด้าย 8 / เสริม | bit 7 (`mask = 0x80`) |

## กฎการคอมไพล์แต่ละโหมด

1. **Mode 1 (`FUN_1000a200` / โหลดกลับด้วย `put_wac` ที่ `0x10008eb0`)**:
   - จำนวน `feeder_count` คำนวณจากดัชนี feeder สุดท้ายที่มี `knit_mask != 0` หรือ `tuck_mask != 0` บวก 1
   - จำนวนแถวในไฟล์ `storage_height = logical_height * feeder_count`
   - สำหรับแต่ละแถวออกแบบ `ly` (`0..logical_height-1`) และแต่ละ feeder `f` (`0..feeder_count-1`):
     - ตั้งค่าเริ่มต้นของแถว storage ความกว้าง `storage_width` เป็น `9` (MISS)
     - สำหรับแต่ละคอลัมน์ `lx` (`0..logical_width-1`): แปลงสีเป็น `code` แล้วหา `bit_idx` แรกใน `c_table[0..31]` ที่ตรงกับ `code` (`bit = 1 << bit_idx`)
     - ถ้า `(knit_mask[f] & bit) == 0`:
       - ถ้า `(tuck_mask[f] & bit) == 0` -> เปลี่ยนเป็น `code = 9` (MISS)
       - มิฉะนั้น (อยู่ใน `tuck_mask`) ถ้ารหัสอยู่ในช่วงสีปกติ (`code < 8` หรือ `code > 14`) -> เปลี่ยนเป็น `code = 8` (TUCK)
     - เขียนลงตำแหน่งกลับซ้าย-ขวา: `storage_row[(logical_width - 1) - lx] = code`
2. **Mode 2 (`FUN_10008710` `NTC_SaveWac` + `FUN_1000ac90` `save_wac`)**:
   - ขยายแถวออกแบบเป็นแถว feeder ใน work canvas (`storage_height = design_height * feeder_count`) หรือแก้ไขระดับแถว feeder โดยตรง (เช่น `USER/H-13A.MD`)
   - กลับทิศแนวนอนในช่วง `0..logical_width-1` และเติม `9` (MISS) จนครบ `storage_width`
3. **Mode 3 (`FUN_1000ac90` / โหลดกลับด้วย `put_wac3` ที่ `0x10008ce0`)**:
   - รองรับคอลัมน์ควบคุม `SLV` (มีเรคคอร์ด `(0xFFCD, slv_value, 0)` ในตาราง `0x200`)
   - มีไบต์ควบคุม 2 คอลัมน์ต่อท้ายพื้นที่ลาย โดยไบต์แรกกำหนดว่าแถวถัดไปเลื่อนพิกัด `y` (`0`) หรือซ้อนทับแถวเดิม (`1` / `0xF`)

## ตารางควบคุม `0x200..0x2B3` (`FUN_00432790` ใน `NtcMach.exe`)

ตารางขนาด 180 ไบต์ แบ่งเป็น 30 เรคคอร์ด เรคคอร์ดละ 6 ไบต์ (`<HHH`):
- **กรณี Mode 1 แบบตั้งค่าขอบ/ทำซ้ำ (`knit_tran == 2`)** เช่น `12C.MD`, `13C.MD`, `2C.MD`, `BC.MD`, `1C.MD`:
  - `s10 = 12` ถ้าเลือก `4f` (`three_four_way == 2`) หรือ `9` ถ้าเลือก `3f` (`three_four_way == 1`)
  - เรคคอร์ด 0: `(s10, 0, s10 - 1)`
  - คำนวณ `body_len = (storage_height - 1) - s10 + 1` และ `rep_val = 30000 - (30000 % body_len)`
  - เรคคอร์ด 1..26: `(rep_val, s10, storage_height - 1)`
  - เรคคอร์ด 27: `(0xFFE6, logical_width, 0)`
  - เรคคอร์ด 28: `(0xFFFF, 0xFFFF, 0xFFFF)`
- **กรณีปกติ (`knit_tran == 1` หรือ Mode 2 / Mode 3)** เช่น `0.MD`, `WAC/A.MD`, `H-13A.MD`, `USER/A.MD`, `WAC/Test00.md`:
  - เรคคอร์ด 0: `(storage_height, 0, storage_height - 1)`
  - (ถ้าเป็น Mode 3 และเปิด SLV): เรคคอร์ดถัดไปคือ `(0xFFCD, slv_value, 0)`
  - เรคคอร์ดถัดไป: `(0xFFE6, width_ffe6, 0)`
  - เรคคอร์ดปิดท้าย: `(0xFFFF, 0xFFFF, 0xFFFF)`
