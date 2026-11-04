# เอกสาร reverse engineering

เอกสารในโฟลเดอร์นี้เป็นแผนงานและข้อค้นพบที่เขียนขึ้นสำหรับโครงการ:

- [**ส่งต่องาน (อ่านก่อน)**](HANDOFF.md)
- [แผนพัฒนาต่อ](REVERSE-ENGINEERING-PLAN.md)
- [MD/WAC layout](pattern-layout-notes.md)
- [แผนผังค่าตั้งค่า](machine-settings-map.md)
- [ผลจากผู้ใช้](trial-01-acceptance.md)
- [โปรแกรมอ้างอิง RAMBO 3.20c (พรีวิว .MD, การอ่าน header)](ref-rambo.md)
- [ขอบเขตไฟล์ที่นำขึ้น repository](UPLOAD-POLICY.md)
- [ติดตั้ง REA บนเครื่องใหม่](REA-SETUP.md)

หลักฐาน REA ดิบ (`*.json`, pseudocode `*.c`, `manual-text.txt`, `user-evidence/`) และบันทึกการติดตั้ง REA/Ghidra (`REA-SETUP.local.md`) อยู่ในโฟลเดอร์นี้บนเครื่องเดิมเท่านั้น git ไม่เก็บ

เอกสารบางส่วนอ้างถึงเครื่องมือรุ่นเก่า (`tools/md-exporter`, webapp) ซึ่งถูกนำออกแล้ว ตัวเข้ารหัสปัจจุบันอยู่ที่ `src/NtcWT.Core` ส่วนโค้ดเก่าดูได้ใน git ที่ commit `9edd792`

เอกสารกล่าวถึงคู่มือ ตัวอย่างลาย raw REA Evidence และ pseudocode ที่เก็บ local เพื่ออ้างอิง ไม่ได้แนบข้อมูลเหล่านั้นใน repository ไฟล์ภาพผลทดสอบและ paths ใน workspace ของผู้ใช้ไม่ถูกนำขึ้น repo

REA/Ghidra เป็นเครื่องมือภายนอกสำหรับตรวจ binary ไม่ใช่ dependency ที่ต้องใช้เพื่อรันชุดทดสอบ (`tests/NtcWT.Tests`)
