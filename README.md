# NtcWT

เครื่องมือทดลองอ่าน/เขียนไฟล์ลาย NTC MD และเอกสาร reverse engineering เพื่อพัฒนาเว็บแอปออกแบบลายและส่งออกไฟล์ไปใช้ผ่าน USB

ปัจจุบันอ่าน/เขียน storage codec และสร้างชุดลายทดสอบได้ ผู้ใช้ยืนยันว่าลายทดลองเปิดในโปรแกรมเดิมได้ การส่งออกพร้อมพารามิเตอร์สำหรับเครื่องถักยังอยู่ระหว่างถอดและตรวจสอบ ไม่ถือว่าผ่านการผลิตจริง

## เริ่มใช้งาน

ใช้ Python 3.10 ขึ้นไป ไม่ต้องติดตั้ง package เพิ่ม:

```powershell
python -m unittest discover -s tools/md-exporter -v
python tools/md-exporter/export_md.py generate
```

คำสั่ง generate ต้องมีไฟล์ต้นแบบ H-13A.MD ของผู้ใช้เอง เก็บโปรแกรมเก่าไว้ใน `.local/legacy/PaiLung NtcWT` หรือระบุโฟลเดอร์ที่มี USER/PCX/WAC ผ่าน environment:

```powershell
$env:NTC_LEGACY_DIR = 'D:\local-data\PaiLung NtcWT'
python tools/md-exporter/export_md.py generate
```

หากมีโฟลเดอร์ `PaiLung NtcWT` อยู่ใน repo หรือข้าง repo ใน workspace เดิม เครื่องมือจะตรวจพบได้เอง ผลที่สร้างอยู่ใต้ `output/export-tests` และไม่ถูก commit

Tests ที่ใช้ตัวอย่างโปรแกรมเก่าจะ skip เมื่อไม่มีไฟล์ ส่วน tests ของ token/encoding/error handling รันได้โดยไม่มีข้อมูลเก่า

## เอกสาร

- [เครื่องมือส่งออกและวิธีทดสอบ](tools/md-exporter/README.md)
- [แผน reverse engineering](reverse-engineering/REVERSE-ENGINEERING-PLAN.md)
- [โครงสร้าง MD/WAC ที่ตรวจพบ](reverse-engineering/pattern-layout-notes.md)
- [แผนผังค่าตั้งค่าเครื่อง](reverse-engineering/machine-settings-map.md)
- [ผลทดสอบเปิดลายจากผู้ใช้](reverse-engineering/trial-01-acceptance.md)
- [ขอบเขตไฟล์ที่นำขึ้น repository](UPLOAD-POLICY.md)

## ข้อมูลที่เก็บ local

Repository มีซอร์สโค้ดและเอกสารที่เขียนขึ้นสำหรับโครงการนี้ ไฟล์โปรแกรมเดิม ไดรเวอร์ คู่มือ vendor ไฟล์ลายต้นฉบับ ภาพจากผู้ใช้ และ raw REA evidence เก็บไว้ local ตาม `.gitignore`
