# เอกสาร reverse engineering

เอกสารในโฟลเดอร์นี้เป็นแผนงานและข้อค้นพบที่เขียนขึ้นสำหรับโครงการ:

- [แผนพัฒนาต่อ](REVERSE-ENGINEERING-PLAN.md)
- [MD/WAC layout](pattern-layout-notes.md)
- [แผนผังค่าตั้งค่า](machine-settings-map.md)
- [ผลจากผู้ใช้](trial-01-acceptance.md)

เอกสารกล่าวถึงคู่มือ ตัวอย่างลาย raw REA Evidence และ pseudocode ที่เก็บ local เพื่ออ้างอิง ไม่ได้แนบข้อมูลเหล่านั้นใน repository ไฟล์ภาพผลทดสอบและ paths ใน workspace ของผู้ใช้ไม่ถูกนำขึ้น repo

REA/Ghidra เป็นเครื่องมือภายนอกสำหรับตรวจ binary ไม่ใช่ dependency ที่ต้องใช้เพื่อรัน unit tests ของ codec
