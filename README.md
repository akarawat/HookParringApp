# Hook Parring v2 — Gateway COM Port Measurement System
### C# .NET 8 · Windows Forms · Mitutoyo U-WAVE-R → Single COM3

---

## 📐 Architecture

```
 Vernier DT10002 ┐
 Vernier DT10000 ├──► U-WAVE-R Gateway ──► COM3 ──► HookParringApp ──► API
 Vernier DT10001 ┘     (Wireless)         (USB)
```

- **COM Port เดียว (COM3)** รับ packet จาก Vernier ทุกเครื่อง
- แต่ละ packet มี **Device ID** ระบุว่ามาจากเครื่องใด
- App จับ packet → จัดลงใน **Slot** ตาม DeviceId ที่กำหนดใน config
- เมื่อ **Enabled slots ครบทุกตัว** → ส่ง API อัตโนมัติ (หรือรอกดปุ่ม)

---

## 📋 รูปแบบ Packet

```
DT10002+00000008.56M
│       │          │
│       │          └─ M = Millimeter
│       └──────────── ค่าที่วัดได้ (signed decimal)
└──────────────────── Device ID (ต้อง match กับ config)
```

---

## ⚙️ config.ini

```ini
[SerialPort]
ComPort=COM3          ; COM port ที่เสียบ Gateway USB
BaudRate=57600        ; ค่าเริ่มต้นของ U-WAVE-R
Parity=None
DataBits=8
StopBits=1
FlowControl=RTS/CTS

[Device1]             ; → A1Axis
Enabled=1             ; 1 = วัด, 0 = ข้าม (ส่งค่า 0)
DeviceId=DT10002      ; ต้องตรงกับ ID ใน packet

[Device2]             ; → A2Axis
Enabled=1
DeviceId=DT10000

[Device3]             ; → Z1Axis
Enabled=1
DeviceId=DT10001

[Device4]             ; → X1Axis
Enabled=0
DeviceId=

[Settings]
AutoSend=1            ; 1 = ส่งอัตโนมัติ, 0 = รอกดปุ่ม
TargetApi=body        ; body หรือ guideway (default)
```

---

## 🔄 Logic การรวบรวมค่า (Session)

```
Packet มาจาก COM3
    │
    ├─ ดู DeviceId → match slot ใด?
    │
    ├─ Slot Enabled=1 และยังไม่มีค่ารอบนี้?
    │       YES → บันทึกค่า, แสดงผล ✔ Ready
    │       NO  → ข้าม (slot disabled หรือมีค่าแล้ว)
    │
    └─ Enabled slots ทุกตัวครบ?
            YES → สร้าง payload → ส่ง API → Reset รอบใหม่
            NO  → รอต่อ
```

---

## 📤 JSON Payload ที่ส่ง API

```json
{
  "A1Axis": 8.560,
  "A2Axis": 15.010,
  "Z1Axis": 33.480,
  "X1Axis": 0,
  "MacSn":  "DT10002,DT10000,DT10001,-",
  "WoNo":   "-",
  "BoxNo":  "-",
  "OprNo":  "-"
}
```

---

## 🚀 Build & Run

```bash
cd HookParringApp
dotnet build -c Release
dotnet run
```

**Publish เป็น .exe ไฟล์เดียว:**
```bash
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

---

## 🖥 UI Description

| ส่วน | คำอธิบาย |
|------|---------|
| Port Panel | แสดง COM port ที่ใช้ + สถานะ Connected/Disconnected |
| Device Cards (4 ใบ) | แต่ละ card แสดง Axis, Device ID, สถานะ (Waiting/Ready/Disabled), ค่าล่าสุด |
| Progress Bar | XX / YY slots ready ในรอบปัจจุบัน |
| ▶ Connect | เปิด COM port |
| ↺ Reset Session | ล้างค่าทุก slot รอวัดใหม่ |
| 📤 BODY / GUIDEWAY | ส่งค่าปัจจุบันไปยัง API นั้นๆ ทันที |
| Auto Send ✓ | เมื่อครบ → ส่งอัตโนมัติไปยัง Target API |
| Activity Log | แสดง packet ที่ได้รับ, JSON ที่ส่ง, HTTP response |
