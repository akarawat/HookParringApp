// Models/MeasurementModels.cs
// Hook Parring v2 — Single Gateway COM Port Architecture

using System;

namespace HookParringApp.Models
{
    // ─────────────────────────────────────────────────────────
    //  API Payload
    // ─────────────────────────────────────────────────────────

    /// <summary>
    /// JSON body ที่ส่งไป API
    /// ตัวอย่าง: { "A1Axis":8.56, "MacSn":"DT10002,DT10000,-,-", ... }
    /// </summary>
    public class MeasurementPayload
    {
        public double A1Axis { get; set; } = 0;
        public double A2Axis { get; set; } = 0;
        public double Z1Axis { get; set; } = 0;
        public double X1Axis { get; set; } = 0;

        /// <summary>Device IDs คั่น comma เช่น "DT10002,DT10000,-,-"</summary>
        public string MacSn  { get; set; } = "-,-,-,-";

        /// <summary>ส่งเป็น "-" เสมอ (ระบบหลังบ้านกำหนด)</summary>
        public string WoNo   { get; set; } = "-";
        public string BoxNo  { get; set; } = "-";
        public string OprNo  { get; set; } = "-";
    }

    // ─────────────────────────────────────────────────────────
    //  Device Slot Config (1 slot = 1 vernier เครื่อง)
    // ─────────────────────────────────────────────────────────

    /// <summary>
    /// การตั้งค่าของ Device slot แต่ละช่อง (Device1–4)
    /// ทุก slot อ่านจาก COM port เดียวกัน แยกด้วย DeviceId
    /// </summary>
    public class DeviceSlotConfig
    {
        /// <summary>1-4</summary>
        public int    SlotIndex { get; set; }

        /// <summary>Axis ที่ map กับ slot นี้</summary>
        public string AxisName  => SlotIndex switch
        {
            1 => "A1Axis",
            2 => "A2Axis",
            3 => "Z1Axis",
            4 => "X1Axis",
            _ => "Unknown"
        };

        /// <summary>true = วัดและส่งค่า | false = ข้าม, ส่ง 0</summary>
        public bool   Enabled   { get; set; }

        /// <summary>Device ID เช่น "DT10002" — กรอกเพื่อ match packet</summary>
        public string DeviceId  { get; set; } = string.Empty;
    }

    // ─────────────────────────────────────────────────────────
    //  Serial Port Config (เดียว สำหรับทั้งระบบ)
    // ─────────────────────────────────────────────────────────

    public class SerialPortConfig
    {
        public string ComPort     { get; set; } = "COM3";
        public int    BaudRate    { get; set; } = 57600;
        public string Parity      { get; set; } = "None";
        public int    DataBits    { get; set; } = 8;
        public string StopBits    { get; set; } = "1";
        public string FlowControl { get; set; } = "RTS/CTS";
    }

    // ─────────────────────────────────────────────────────────
    //  App Config
    // ─────────────────────────────────────────────────────────

    public class AppConfig
    {
        public string           BodyUrl     { get; set; } = "https://localhost:62661/api/measure/body";
        public string           GuidewayUrl { get; set; } = "https://localhost:62661/api/measure/guideway";
        public SerialPortConfig Port        { get; set; } = new();
        public DeviceSlotConfig[] Slots     { get; set; } = new DeviceSlotConfig[4];

        /// <summary>ส่ง API อัตโนมัติเมื่อ Enabled device ครบทุกตัว</summary>
        public bool             AutoSend    { get; set; } = true;

        /// <summary>รหัสผ่านสำหรับปิดโปรแกรม</summary>
        public string           ExitPassword { get; set; } = "admin1234";

        /// <summary>"body" หรือ "guideway"</summary>
        public string           TargetApi   { get; set; } = "body";
    }

    // ─────────────────────────────────────────────────────────
    //  Reading (packet ที่ parse ได้จาก COM port)
    // ─────────────────────────────────────────────────────────

    public class DeviceReading
    {
        public string   DeviceId  { get; set; } = string.Empty;
        public double   Value     { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public string   RawLine   { get; set; } = string.Empty;
    }

    // ─────────────────────────────────────────────────────────
    //  Session Slot (สถานะการวัดในรอบปัจจุบัน)
    // ─────────────────────────────────────────────────────────

    /// <summary>
    /// State ของแต่ละ slot ใน measurement session
    /// </summary>
    public class SlotState
    {
        public int     SlotIndex   { get; set; }   // 0-based
        public bool    IsEnabled   { get; set; }
        public bool    HasReading  { get; set; }   // ได้รับค่าแล้วในรอบนี้
        public double  Value       { get; set; }
        public string  DeviceId    { get; set; } = string.Empty;
        public DateTime? ReadTime  { get; set; }

        public void Reset()
        {
            HasReading = false;
            // ไม่ล้าง Value และ DeviceId
            // → manual send ยังใช้ค่าล่าสุดได้เสมอ
            ReadTime   = null;
        }
    }

    // ─────────────────────────────────────────────────────────
    //  API Result
    // ─────────────────────────────────────────────────────────

    public class ApiResult
    {
        public bool   Success  { get; set; }
        public int    HttpCode { get; set; }
        public string Message  { get; set; } = string.Empty;
    }
}
