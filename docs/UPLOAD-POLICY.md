# ไฟล์ที่นำขึ้น repository

ตรวจและเตรียม commit วันที่ 12 ตุลาคม 2026

| ประเภท | การจัดการ | เหตุผล |
| --- | --- | --- |
| ซอร์สโปรแกรม Windows (C# `src/`) | Commit | ซอร์สที่เขียนขึ้นสำหรับโครงการ |
| ชุดทดสอบ (`tests/`) | Commit | รันทดสอบ codec ได้; การทดสอบกับไฟล์ต้นฉบับใช้ข้อมูล local แบบ optional |
| `NtcWT.exe` ที่ build แล้ว (`dist/`) | Local | สร้างซ้ำได้ด้วย `dotnet publish` |
| แผนงาน ข้อค้นพบโครงสร้าง และสรุปการทดสอบ | Commit | เอกสารของโครงการ ไม่มีการแนบไฟล์ต้นฉบับหรือ path ส่วนตัว |
| `.gitignore` / `.gitattributes` | Commit | กำหนดขอบเขตและรูปแบบไฟล์ของ repo |
| โปรแกรมเก่า EXE/DLL และไดรเวอร์ SYS/INF | Local | เป็นข้อมูลต้นฉบับที่ใช้วิเคราะห์ ไม่จำเป็นต่อการเผยแพร่ซอร์สเครื่องมือ |
| โปรแกรมอ้างอิงอื่น (`ref/<ชื่อโปรแกรม>/`) | Local | โปรแกรม/ไฟล์ของ vendor อื่นที่ใช้เทียบหรือวิเคราะห์ด้วย REA — ห้าม commit, ห้ามรันจากในโฟลเดอร์นี้ (ก๊อปไปรันที่อื่น) |
| Instructions.pdf และ manual-text.txt | Local | คู่มือ vendor และข้อความที่ดึงจากคู่มือ |
| ไฟล์ลายเดิม MD/WAC/DAT/SET และข้อมูล TBL/BMP | Local | corpus/ทรัพยากรต้นฉบับ เก็บในโฟลเดอร์ legacy ที่ ignore |
| ชุดผลลัพธ์ MD/ZIP/PNG และ manifest | Local | สร้างซ้ำได้ และบางไฟล์มี header/data ที่คัดจากต้นฉบับ |
| ภาพทดสอบจากผู้ใช้ | Local | หลักฐานเฉพาะการทดสอบ ไม่จำเป็นต่อซอร์ส repo |
| Raw REA JSON/snapshot/pseudocode C | Local | มีข้อมูลจาก binary และ path/environment เฉพาะเครื่อง |
| MCP/doctor reports, REA.ps1 และ analysis seeds | Local | การติดตั้งและสภาพแวดล้อมเครื่องผู้ใช้ |
| Cache, log, secrets และ environment files | Ignore | ไม่ใช่ซอร์สและไม่ควร commit |

เอกสารอาจระบุชื่อไฟล์, hash, offset และ Evidence ID เพื่ออ้างอิงผลวิเคราะห์ ส่วนไฟล์หลักฐานจริงไม่รวมใน repo ไม่มีการเลือก license ของโครงการแทนเจ้าของ

repo ครอบทั้งโฟลเดอร์ `Drawing(PaiLung NtcWT)` ไฟล์ที่เป็น Local ด้านบนอยู่ในโฟลเดอร์เดียวกัน (`PaiLung NtcWT/`, `ref/`, `Instructions.pdf`, `output/`, `.local/`, หลักฐานดิบใน `docs/`) และถูกกันไว้ด้วย `.gitignore` — ก่อน commit ให้ตรวจ `git status` ว่าไม่มีไฟล์เหล่านี้หลุดเข้ามา
