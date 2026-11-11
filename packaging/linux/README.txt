NtcWT Pattern Studio — Linux (Debian / Ubuntu x64)

ติดตั้ง (ไม่ต้องใช้ sudo):   ./install.sh
ลบออก:                      ./install.sh --uninstall
รันโดยไม่ติดตั้ง:             ./NtcWT

ถ้าเปิดไม่ขึ้น ให้รัน  ./NtcWT --screenshot test.png  ในเทอร์มินัลเพื่อดูข้อความ error
(เครื่องที่ลงแบบไม่มีหน้าจอ/ขั้นต่ำอาจต้อง: sudo apt install libfontconfig1 libice6 libsm6 libx11-6)

แฟลชไดรฟ์ (USB): โปรแกรมนับเป็น USB เมื่อ mount อยู่ใต้ /media/<ชื่อผู้ใช้>/ หรือ /run/media/<ชื่อผู้ใช้>/
(ระบบเปิดให้เองเมื่อเสียบ) หรือที่อื่นที่ระบบรายงานว่าถอดได้ — USB hard disk บางรุ่นที่ mount เองใต้ /mnt
จะไม่ถูกนับเป็น USB (ไม่เตือนชื่อไฟล์ยาว) ก่อนดึง USB ออกให้กด Eject ในตัวจัดการไฟล์ทุกครั้ง

งานและการตั้งค่าเก็บที่ ~/.local/share/NtcWT
