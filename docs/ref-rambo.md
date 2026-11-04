# โปรแกรมอ้างอิง: RAMBO Paint System 3.20c

บันทึกวันที่ 2026-11-04 — วิเคราะห์แบบ static (อ่านไฟล์อย่างเดียว ไม่ได้รันโปรแกรม)

RAMBO เป็นโปรแกรมเขียนลาย jacquard อีกตัวที่ใหม่กว่า NTC DESIGN SYSTEM, export เป็น `.WAC` ได้ และ**หน้าต่างเปิดไฟล์แสดงพรีวิวไฟล์ `.MD` เป็นรูป** ซึ่งช่วยหาไฟล์ลายได้มาก — เป็นต้นแบบของฟีเจอร์ "พรีวิวตอนเปิดไฟล์" ใน TODO

## 1. ไฟล์โปรแกรม (ไม่อยู่ใน git)

ไฟล์ของ vendor ไม่ถูก commit (ดู [UPLOAD-POLICY.md](UPLOAD-POLICY.md)) เครื่องที่ clone repo ไปจะไม่มีโฟลเดอร์นี้ ถ้าต้องการวิเคราะห์ต่อ ให้ขอไฟล์ชุดนี้จากเจ้าของโปรเจกต์ แล้ววางที่ `ref/RAMBO3.20c/` (ชื่อตรงตามนี้) และตรวจ SHA-256 ให้ตรงก่อนเทียบ address ในเอกสารนี้:

| ไฟล์ | ขนาด (bytes) | SHA-256 |
| --- | ---: | --- |
| `RAMBO.exe` | 54,001,152 | `71c20027c173d12720dbe80949c6f67442e9c3d6321c97bf6ff96a96c639fa39` |
| `RAMBO.ENG` | 1,585,664 | `46a5fdabc35aa44e7a68f477b2998fe825c16daa4cf941be23cfda92f32942cc` |
| `Pattern Design Software Specification of Rambo Knitting Jacquard.pdf` | 10,810,913 | `41edf05defefc012874c72265eec3f360fb97981e77edfdac416eb106de65bb7` |
| `RAMBO software installation tutorial.mp4` | 10,570,170 | `3a979ae102b80a1aa8071e4a45a0b3973c3ade067c04bab3706864c6543f7909` |
| `Software Registration Tutorial.mp4` | 57,374,311 | `136e6cd7d3cb95edf0e145f1143bf86d67ae25adaccb91f48b8113f6a13085c3` |

- `RAMBO.exe`: PE32 x86 GUI, สร้างด้วย Embarcadero C++Builder (VCL) + DevExpress (ribbon/dock) + **ImageEn** (ไลบรารีภาพ: `TOpenImageEnDialog`, `TImageEnFolderMView`, `TImageEnView`), image base `0x400000`
- `RAMBO.ENG`: DLL ทรัพยากรภาษาอังกฤษ (ฟอร์ม DFM + ข้อความเมนู) — ดูชื่อปุ่ม/ฟอร์มได้จากไฟล์นี้
- ชื่อหน้าต่างหลัก: "RAMBO Paint System" (`TForm_Main`)
- **อย่ารันจากในโฟลเดอร์ `ref/`** และระวังว่าโปรแกรมติดต่ออินเทอร์เน็ต: มีสตริง `https://api-ipv4.ip.sb/ip`, `http://www.rambo-gd.com/…` และระบบลงทะเบียน (registration) — ถ้าจะลองใช้ ให้ก๊อปไปรันที่อื่น

## 2. พรีวิว .MD ในหน้าต่างเปิดไฟล์ทำงานอย่างไร

ไม่ใช่ shell extension ของ Windows (โปรแกรมไม่ได้ติดตั้ง DLL thumbnail handler) — **โปรแกรมถอดรหัส .MD เองแล้วแสดงเป็นรูป**:

1. หน้าต่างเปิดไฟล์คือ `TOpenImageEnDialog` (หน้าต่างเปิดไฟล์มาตรฐานของ Windows ที่ ImageEn เพิ่มช่องพรีวิวด้านข้าง)
2. เมื่อเลือกไฟล์ในหน้าต่าง → event `OpenImageEnDialog1PreviewFile` (`0x4526bc`) → `0x452728`
3. `0x452728` เรียกตัวตรวจ `0x45d758` ("เป็นไฟล์ NTC ไหม") ถ้าใช่ → เรียกตัวแปลง `0x45dbd0` → ได้ `Src.bmp` (ลาย) และ `Fj.bmp` (ลายแยก feeder) ในโฟลเดอร์ชั่วคราว → โหลด `Src.bmp` มาแสดงในช่องพรีวิว
4. ปุ่มเปิดไฟล์ (`dxBarLargeButton_OpenFileClick` `0x442004`), แทรกรูป (`dxBarLargeButton_InsertImageClick` `0x450a24`), ต่อรูป (`dxBarLargeButton_AppendImageClick` `0x450c7c`) ใช้ตัวตรวจ/ตัวแปลงชุดเดียวกันผ่าน `0x440e24`

นอกจากนี้หน้าต่างหลักมีแผง "Pattern Expoler" (`TImageEnFolderMView`) แสดงไฟล์ในโฟลเดอร์เป็นภาพย่อย และแผง "Preview" (`TImageEnView`)

### ตัวตรวจไฟล์ `0x45d758`

ตรวจจากเนื้อไฟล์ ไม่ใช่นามสกุลอย่างเดียว:

- เปิดไฟล์แบบ `rb`; ไฟล์ต้องยาว ≥ `0x400` (1,024) bytes
- อ่าน 4 bytes แรก: ถ้าเป็น `@HDR` → ต้องมีนามสกุล `md` (เทียบผ่าน `0x45d9b4`)
- ถ้าไม่ขึ้นต้นด้วย `@HDR` → อ่าน 16 bytes ที่ `0x3F0`; ถ้าเป็นศูนย์ทั้งหมด → ถือว่าเป็นไฟล์ NTC (ครอบคลุมไฟล์ prefix `m N\n` และแบบอื่น)

### ตัวแปลง `0x45dbd0` อ่าน header ตำแหน่งไหน

ลำดับ `fseek`/`fread` (ทุกค่าเป็น offset จากต้นไฟล์):

| offset | ขนาดที่อ่าน | ความหมายในเอกสารเรา |
| --- | --- | --- |
| `0x000` | 1 byte | prefix |
| `0x034` / `0x036` | 2 / 2 | ความกว้าง / สูงของ storage |
| `0x200`, `0x202`, `0x208` | 2 ละ | ตารางควบคุม 0x200 |
| `0x1B2` / `0x1B4` | 2 / 2 | logical width / height (ตรงกับ `MdCodec.ParseHeaderSettings`) |
| `0x200` | 5 bytes | ตารางควบคุม |
| `0x400…` | ที่เหลือ | payload ลาย |

ตำแหน่งทั้งหมดตรงกับ codec ของเรา ([HANDOFF.md §4](HANDOFF.md), [machine-settings-map.md](machine-settings-map.md)) — เป็นหลักฐานยืนยันเพิ่มจากโปรแกรมของผู้ผลิตอีกราย ไม่พบ field ใหม่ที่เรายังไม่รู้จัก

### การเขียน .WAC / .MD

ใกล้กันมีแม่แบบ header แบบเดียวกับ NTC: `@HDR  SC`, `%02d%02d%02d` (วันที่), `%-8.8s%-3.3s` (ชื่อ 8+3), `wac` และสตริงผู้สร้าง `WacDesignerForWindows` — โค้ดที่อ้างถึงอยู่แถว `0x4624ba`–`0x4628d8` (ยังไม่ได้ถอดละเอียด) ตัวกรองไฟล์ที่พบ: `WacFile(*.wac)`, `BmpFile(*.bmp)`, ไฟล์งานของ RAMBO เอง `RMBFile(*.rmb)`, `MUBBFile(*.mbb)`, `MBLFile(*.mbl;*.mbl.zip)`

## 3. วิธีที่ใช้หา (ทำซ้ำได้)

1. ค้นสตริง ASCII/UTF-16 ใน `RAMBO.exe` และ `RAMBO.ENG` (เช่น `@HDR`, `.wac`, `Preview`)
2. แปลง file offset ของสตริงเป็น VA (section `.data`: raw `0x18ae400` → VA `0x18af000`, +image base) แล้วหา `push imm32` ที่อ้างถึง
3. disassemble รอบจุดนั้นด้วย capstone (x86-32) และไล่ `call rel32` ขึ้นไปหาผู้เรียก
4. ชื่อ event handler ได้จากตาราง published method ของ C++Builder: `<word ขนาด><dword address><byte ยาว><ชื่อ>`

REA + Ghidra 12.1.4 เปิดไฟล์ได้ แต่วิเคราะห์ทั้งไฟล์ (54 MB) ไม่เสร็จใน 330 วินาที (`provider_timeout`) — ถ้าจะ decompile ทั้งฟังก์ชันต้องเพิ่ม `ghidra.startup_timeout_ms` (ผ่าน `update_analysis_settings`) หรือปิด analyzer ที่ช้า แล้วเก็บ snapshot ไว้ใช้ซ้ำ (snapshot อยู่ local ไม่ commit)

## 4. นำมาใช้กับโปรเจกต์เรา

- **ฟีเจอร์พรีวิวตอนเปิดไฟล์** (ดู [TODO.md](../TODO.md)): `NtcWT.Core` ถอดรหัส .MD เป็นภาพได้อยู่แล้ว (`PatternFile.Open` + palette) — สิ่งที่ต้องเพิ่มคือหน้าต่างเปิดไฟล์ที่มีภาพย่อย/ช่องพรีวิว ตรวจไฟล์ด้วยเนื้อไฟล์แบบเดียวกับข้อ 2 ไม่ใช่นามสกุลอย่างเดียว
- ทางเลือกที่ใหญ่กว่า: thumbnail handler ของ Windows (`IThumbnailProvider`) ให้ Explorer ทั่วไปแสดงภาพ .MD — ต้องลงทะเบียน COM ในเครื่อง จึงยังไม่แนะนำเป็นอันดับแรก
