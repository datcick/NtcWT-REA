# แผนผังค่าตั้งค่าเดิมไปยัง MD header

สถานะ: ถอดจากตาราง UI และ pseudocode ไม่ใช่การยืนยันว่า exporter ใหม่สร้างไฟล์สำหรับเครื่องครบแล้ว

## หลักฐาน

- `PaiLung NtcWT/chi/WT/MD_EDIT.TBL` ใช้ offset ใน header โดยตรง และมีชื่อ mode, gauge, needle, knit/tran, SLV, KNIT/TUCK
- `ntcdllm-save-mode1.c` (FUN_1000a200) และ `ntcdllm-save.c` (FUN_1000ac90) เขียนค่าตั้งค่าและสร้าง payload ตามโหมด
- FUN_100085e0 เขียน uint16 แบบ big-endian: byte แรกคือ value >> 8 และ byte ถัดไปคือ value; REA Evidence `ev_8cb46579811224bf70cfb50b42a747207baaeb0beea0aa7bb76292d44c0c9acb`

## ช่วงที่ถอดได้

| Offset | ชนิด/ขนาด | หน้าที่ที่พบ | ความแน่นอน/ข้อจำกัด |
| --- | --- | --- | --- |
| 0x08 และ 0x108 | uint16 big-endian | ค่า needle จาก wpi+4 เขียนซ้ำในหัวหลัก/หัวรอง | ยืนยันโดย function และ save caller |
| 0x1E..0x27 | ข้อความ | gauge ตามด้วย G | ยืนยันจาก wsprintf; ต้องทำให้สอดคล้องกับค่า numeric |
| 0x28..0x31 | ข้อความ | จำนวนกลุ่มที่บันทึกตามด้วย C | loader ใช้ค่านี้หารจำนวนแถว; ไม่ใช่ label ที่เปลี่ยนได้อิสระ |
| 0x34 | uint16 little-endian | ความกว้าง storage | ยืนยันแล้ว มี padding/alignment ใน writer |
| 0x36 | uint16 little-endian | จำนวนแถว storage ลบหนึ่ง | ยืนยันแล้ว อาจขึ้นกับ feeder/mode |
| 0x40..0xFF | 24 คู่ uint32 little-endian | mask KNIT และ TUCK ของแต่ละ feeder | UI ระบุ KNIT/TUCK และ writer อ่านเป็นคู่; ต้องตรวจ mapping bit กับ code/color ร่วมกัน |
| 0x140..0x15F | 32 bytes | ตาราง code/color ที่ copy จากข้อมูลในโปรแกรม | ช่อง UI c0..c15 ยืนยัน offset; ความหมายครบของ 32 entries ต้องตรวจเพิ่ม |
| 0x160 | byte flags | mode | writer อ่าน low3 bits: 1→mode1, 2→mode2, 4→mode3; bits อื่นต้องรักษา |
| 0x161 | byte | ตัวเลือกที่ UI เรียก 3f/4f | มี label; enum และผลต่อ conversion ต้องยืนยันเพิ่ม |
| 0x162 | int16 little-endian | gauge | writer อ่านค่า word จาก wpi+2 ไปสร้าง label |
| 0x164 | uint16 little-endian | needle | writer อ่าน wpi+4 และเขียน packed needle อีกสองตำแหน่ง |
| 0x166 | byte | knit/tran | label ใน UI; enum/bit ยังไม่ยืนยันครบ |
| 0x168 | byte | SLV option | label ใน UI; writer มีเส้นทางพิเศษตาม flags ด้วย |
| 0x16A | คาดว่า word | ตัวเลข SLV | มาจากตาราง input; ต้องยืนยัน getter/store ก่อนเขียน |
| 0x1B1 | byte | export mode ที่ writer บันทึกแยก | อย่าใช้แทน 0x160 โดยไม่ดูการสร้าง header |
| 0x1B2/0x1B4 | uint16 little-endian | ขนาดลายก่อน padding/แปลง | writer เขียน; loader อาจมี table override |
| 0x1B8/0x1BA | uint16 little-endian | ขนาดลายอีกชุดที่ใช้ในบางเส้นทาง | ความหมายแยกของชุดแรก/ชุดหลังยังต้องเทียบโหมด |
| 0x200..0x2B3 | 180 bytes | ตาราง pattern/ช่วง repeat/คำสั่งบางชนิด | UI มี length/start/end; loader อ่าน 6 bytes ต่อ record และ sentinel |

ใน trial-01 เราเก็บ header ต้นแบบเดิมทั้งก้อน จึงยังไม่ได้ทดสอบการสร้างช่วงเหล่านี้จากตัวเลือกใหม่

## การแปลงที่ห้ามข้าม

ใน FUN_1000a200 สำหรับ mode1 writer ทำงานกับลายหนึ่งแถว แล้ววน feeder แต่ละกลุ่มก่อนบีบอัด หาก bit สีไม่ได้อยู่ใน KNIT mask แต่มีใน TUCK mask จะเปลี่ยนรหัสตามเงื่อนไขของโค้ด หากไม่มีทั้งคู่จะได้ code9 พร้อมกลับทิศแนวนอนและเติม padding

ดังนั้นการเปลี่ยนจำนวน feeder หรือ mode เฉพาะใน header แล้วใช้ payload เดิมอาจทำให้การตีความจำนวนแถวและงานถักไม่ตรงกัน ต้องสร้าง payload จาก settings เดียวกับ header

## แบบตัวเลือกที่จะรองรับ

- ผู้ใช้เลือก mode และค่าของเครื่องเอง ไม่ล็อกชื่อรุ่น
- แสดง gauge/จำนวนเข็ม/feeder/assignment ของสีตามข้อมูลที่ตรวจได้
- เก็บ profile เพื่อเรียกใช้หลายเครื่องหรือหลายงาน; profile เป็นค่าที่ผู้ใช้กำหนด ไม่ใช่การเดาเครื่องจากไฟล์ภาพ
- แสดง preview หลัง conversion แยกจากภาพลายออกแบบ
- ระบุสถานะของแต่ละรูปแบบว่าผ่านการเทียบกับโปรแกรมเดิมหรือยัง

ต้องเพิ่มคู่ไฟล์จากการ export จริงในโปรแกรมเดิมพร้อมค่าหน้าตั้งค่าก่อนใช้แผนผังนี้เป็นสเปก production
