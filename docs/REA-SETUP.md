# ติดตั้ง REA บนเครื่องใหม่

REA ([morluto/rea](https://github.com/morluto/rea)) คือเครื่องมือ reverse engineering ที่ใช้วิเคราะห์โปรแกรมของ vendor (เช่น `NtcMach.exe` และโปรแกรมใน `ref/`) มันติดตั้งแยกในแต่ละเครื่อง **ไม่มากับ repo** — clone แล้วต้องทำตามคู่มือนี้

ไม่จำเป็นต้องลง REA ถ้าจะแค่อ่านเอกสารหรือพัฒนา/ทดสอบโปรแกรม (`dotnet test` ไม่ใช้ REA) — ลงเฉพาะเมื่อจะวิเคราะห์ binary ต่อ

รุ่นที่ใช้ล่าสุดบนเครื่องหลัก (2026-11-04):

| ส่วน | รุ่น |
| --- | --- |
| Node.js | 24.22.1 (REA 6.8.0 ต้องการ `^22.23.4 \|\| ^24.22.1 \|\| >=26.12.1`) |
| REA (`rea-agents`) | 6.8.0 — สกิล `reverse-engineer-anything` version 49 |
| Ghidra | 12.1.4 |
| JDK | Eclipse Temurin 21.0.12.1+1 (64-bit full JDK) |

## 1. Node.js

```powershell
node --version
```

ถ้าต่ำกว่าที่ตารางระบุ:

```powershell
winget upgrade --id OpenJS.NodeJS.LTS --version 24.22.1 --exact
```

(หรือ `winget install` ถ้ายังไม่มี) จะขอสิทธิ์ admin หนึ่งครั้ง — เปิด terminal ใหม่หลังติดตั้ง

## 2. REA

```powershell
npm install --global rea-agents
rea --version
```

ภายหลังอัปเดตด้วย `rea update`

## 3. Ghidra + JDK (สำหรับวิเคราะห์ .exe)

ดาวน์โหลดจากหน้า release ทางการ แล้วตรวจ SHA-256 ก่อนแตกไฟล์:

| ไฟล์ | แหล่ง | SHA-256 ของ archive ที่ใช้บนเครื่องหลัก |
| --- | --- | --- |
| Ghidra 12.1.4 (zip) | [NationalSecurityAgency/ghidra — Ghidra_12.1.4_build](https://github.com/NationalSecurityAgency/ghidra/releases/tag/Ghidra_12.1.4_build) | `ddac49f903da9d5bac833e5cc79395098b9c33cfd3279be5f31bd00387d2d4db` |
| Temurin JDK 21.0.12.1+1, Windows x64, **JDK** zip | [adoptium/temurin21-binaries — jdk-21.0.12.1+1](https://github.com/adoptium/temurin21-binaries/releases/tag/jdk-21.0.12.1%2B1) | `f9d6e191ab098c0d416e7d588a24420a8621cd2f4720dab2459b8b7b2d2d8b4e` |

```powershell
Get-FileHash .\<ไฟล์ที่ดาวน์โหลด>.zip -Algorithm SHA256
```

แตกไฟล์ไว้ที่ (ตำแหน่งเดียวกับเครื่องหลัก — ไม่บังคับ แต่ช่วยให้คำสั่งข้างล่างใช้ได้ทันที):

```
%LOCALAPPDATA%\REA\ghidra_12.1.4_PUBLIC
%LOCALAPPDATA%\REA\jdk-21.0.12.1+1
```

ต้องเป็นโฟลเดอร์บนไดรฟ์ NTFS ในเครื่อง (REA บน Windows ไม่รับ network drive)

## 4. ผูก REA กับ Claude Code

```powershell
rea setup --client claude_code --dry-run   # ดูก่อนว่าจะแก้อะไร
rea setup --client claude_code --yes
```

คำสั่งนี้:
- ติดตั้งสกิลที่ `%USERPROFILE%\.claude\skills\reverse-engineer-anything`
- เพิ่ม MCP server `rea` ใน `%USERPROFILE%\.claude.json` (สำรองไฟล์เดิมเป็น `.claude.json.rea.backup`)

**แต่ไม่ใส่ path ของ Ghidra/JDK ให้** — ต้องเพิ่มเอง ไม่งั้นวิเคราะห์ .exe ไม่ได้ (`GHIDRA_INSTALL_DIR is not set`) ปิด Claude Code ก่อน แล้วรัน:

```powershell
node -e "const fs=require('fs'),p=require('path');const f=p.join(process.env.USERPROFILE,'.claude.json');const c=JSON.parse(fs.readFileSync(f,'utf8'));const b=p.join(process.env.LOCALAPPDATA,'REA');c.mcpServers.rea.env=Object.assign({},c.mcpServers.rea.env,{GHIDRA_INSTALL_DIR:p.join(b,'ghidra_12.1.4_PUBLIC'),JAVA_HOME:p.join(b,'jdk-21.0.12.1+1')});fs.writeFileSync(f+'.tmp',JSON.stringify(c,null,2));fs.renameSync(f+'.tmp',f);console.log(c.mcpServers.rea)"
```

(ถ้าแตกไฟล์ไว้ที่อื่น แก้ path สองตัวในคำสั่ง)

ถ้าใช้ Codex ด้วย: `rea setup --client codex --yes` แล้วเพิ่มใน `%USERPROFILE%\.codex\config.toml`:

```toml
[mcp_servers.rea.env]
GHIDRA_INSTALL_DIR = "C:\\Users\\<ชื่อผู้ใช้>\\AppData\\Local\\REA\\ghidra_12.1.4_PUBLIC"
JAVA_HOME = "C:\\Users\\<ชื่อผู้ใช้>\\AppData\\Local\\REA\\jdk-21.0.12.1+1"
```

## 5. ตรวจ

```powershell
$env:GHIDRA_INSTALL_DIR = "$env:LOCALAPPDATA\REA\ghidra_12.1.4_PUBLIC"
$env:JAVA_HOME = "$env:LOCALAPPDATA\REA\jdk-21.0.12.1+1"
rea doctor --client claude_code --provider ghidra --format json
```

ดูค่า `healthy: true` และ `scope_checks` ทุกข้อ `ok: true` (ค่า `environment_healthy: false` เป็นเรื่องปกติ — มันนับเครื่องมือ/client อื่นที่ไม่ได้ลงด้วย)

จากนั้น **ปิดแล้วเปิด Claude Code ใหม่** — สกิล `reverse-engineer-anything` และเครื่องมือ `mcp__rea__*` จะขึ้นมา ลองถาม Claude ให้เรียก `binary_session` ควรรายงาน REA รุ่นที่ลงและ Ghidra `available`

## 6. ข้อควรรู้ตอนใช้

- binary ใหญ่ (เช่น `RAMBO.exe` 54 MB) Ghidra วิเคราะห์ทั้งไฟล์ไม่เสร็จใน 330 วินาที — เพิ่ม `ghidra.startup_timeout_ms` ด้วย `update_analysis_settings` ก่อนเปิดไฟล์ หรือใช้วิธีไล่เฉพาะจุดที่บันทึกไว้ใน [ref-rambo.md §3](ref-rambo.md#3-วิธีที่ใช้หา-ทำซ้ำได้)
- ไฟล์โปรแกรมที่วิเคราะห์ (`PaiLung NtcWT/`, `ref/`) และหลักฐานดิบจาก REA (`docs/*.json`, `docs/*.c`) อยู่ local เท่านั้น — ดู [UPLOAD-POLICY.md](UPLOAD-POLICY.md)
- บันทึกเฉพาะเครื่อง (path จริง ผลทดสอบ) เขียนใน `docs/REA-SETUP.local.md` ซึ่ง git ignore
