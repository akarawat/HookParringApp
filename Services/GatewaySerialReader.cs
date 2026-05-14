// Services/GatewaySerialReader.cs
// Hook Parring v2 — Single COM Port (U-WAVE-R Gateway)
//
// ข้อมูลจาก Gateway ส่งมาทาง COM3 พอร์ตเดียว
// แต่ละ packet มี Device ID ระบุว่ามาจาก Vernier เครื่องใด
// Format: DT10002+00000008.56M

using System;
using System.IO.Ports;
using System.Text;
using HookParringApp.Models;

namespace HookParringApp.Services
{
    // ─────────────────────────────────────────────────────────
    //  Event Args
    // ─────────────────────────────────────────────────────────

    public class PacketReceivedEventArgs : EventArgs
    {
        public DeviceReading Reading { get; init; } = null!;
    }

    public class PortStatusEventArgs : EventArgs
    {
        public bool   Connected { get; init; }
        public string Message   { get; init; } = string.Empty;
    }

    // ─────────────────────────────────────────────────────────
    //  Gateway Serial Reader
    // ─────────────────────────────────────────────────────────

    /// <summary>
    /// อ่านข้อมูลจาก COM port เดียว (U-WAVE-R Gateway)
    /// ทุก packet จาก Vernier ทุกเครื่องผ่านมาที่นี่
    /// </summary>
    public sealed class GatewaySerialReader : IDisposable
    {
        private SerialPort?     _port;
        private readonly StringBuilder _buf = new(512);
        private bool _disposed;

        public bool IsConnected => _port?.IsOpen ?? false;

        /// <summary>เรียกทุกครั้งที่ parse packet ได้สำเร็จ</summary>
        public event EventHandler<PacketReceivedEventArgs>? PacketReceived;

        /// <summary>เรียกเมื่อ connect/disconnect หรือเกิด error</summary>
        public event EventHandler<PortStatusEventArgs>?     StatusChanged;

        // ─── Connect ─────────────────────────────────────────

        public bool Connect(SerialPortConfig cfg)
        {
            try
            {
                Disconnect();

                _port = new SerialPort(
                    cfg.ComPort,
                    cfg.BaudRate,
                    ParseParity(cfg.Parity),
                    cfg.DataBits,
                    ParseStopBits(cfg.StopBits)
                )
                {
                    Handshake            = ParseHandshake(cfg.FlowControl),
                    ReadTimeout          = SerialPort.InfiniteTimeout,
                    WriteTimeout         = 2000,
                    ReceivedBytesThreshold = 1
                };

                _port.DataReceived  += OnData;
                _port.ErrorReceived += OnPortError;
                _port.Open();
                _buf.Clear();

                RaiseStatus(true, $"Connected on {cfg.ComPort} @ {cfg.BaudRate} bps");
                return true;
            }
            catch (Exception ex)
            {
                RaiseStatus(false, $"Cannot open {cfg.ComPort}: {ex.Message}");
                return false;
            }
        }

        // ─── Disconnect ───────────────────────────────────────

        public void Disconnect()
        {
            if (_port is null) return;
            _port.DataReceived  -= OnData;
            _port.ErrorReceived -= OnPortError;
            try { if (_port.IsOpen) _port.Close(); } catch { }
            _port.Dispose();
            _port = null;
            RaiseStatus(false, "Disconnected");
        }

        // ─── Raw data handler ────────────────────────────────

        private void OnData(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                if (_port is null || !_port.IsOpen) return;

                _buf.Append(_port.ReadExisting());

                // Process all complete lines in buffer
                string text = _buf.ToString();
                int end;
                while ((end = IndexOfNewline(text)) >= 0)
                {
                    var line = text[..end].Trim('\r', '\n', ' ');
                    text     = text[(end + 1)..].TrimStart('\r', '\n');
                    _buf.Clear();
                    _buf.Append(text);

                    if (!string.IsNullOrWhiteSpace(line))
                        TryParsePacket(line);
                }
            }
            catch (Exception ex)
            {
                RaiseStatus(false, $"Read error: {ex.Message}");
            }
        }

        private void OnPortError(object sender, SerialErrorReceivedEventArgs e)
        {
            RaiseStatus(IsConnected, $"Port error: {e.EventType}");
        }

        // ─── Packet Parser ───────────────────────────────────
        //
        //  Format: DT10002+00000008.56M
        //          ^^^^^^^ = Device ID  (ก่อน + หรือ -)
        //                  ^^^^^^^^^^^^ = signed value (หลัง sign, ลบ 'M' ท้าย)

        private void TryParsePacket(string line)
        {
            // หา + หรือ - เป็น separator ระหว่าง DeviceId กับค่า
            int signIdx = -1;
            for (int i = 1; i < line.Length; i++)   // เริ่มจาก 1 เผื่อ DeviceId ขึ้นต้น '-'
            {
                if (line[i] == '+' || line[i] == '-') { signIdx = i; break; }
            }
            if (signIdx < 1) return;

            var deviceId  = line[..signIdx].Trim();
            var valuePart = line[signIdx..].TrimEnd('M', 'm', ' ');

            if (string.IsNullOrEmpty(deviceId)) return;
            if (!double.TryParse(
                    valuePart,
                    System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture,
                    out double value))
                return;

            PacketReceived?.Invoke(this, new PacketReceivedEventArgs
            {
                Reading = new DeviceReading
                {
                    DeviceId  = deviceId,
                    Value     = value,
                    Timestamp = DateTime.Now,
                    RawLine   = line
                }
            });
        }

        // ─── Helpers ─────────────────────────────────────────

        private void RaiseStatus(bool connected, string msg) =>
            StatusChanged?.Invoke(this, new PortStatusEventArgs { Connected = connected, Message = msg });

        private static int IndexOfNewline(string s)
        {
            for (int i = 0; i < s.Length; i++)
                if (s[i] == '\n' || s[i] == '\r') return i;
            return -1;
        }

        private static Parity ParseParity(string s) => s.ToLowerInvariant() switch
        {
            "odd"   => Parity.Odd,
            "even"  => Parity.Even,
            "mark"  => Parity.Mark,
            "space" => Parity.Space,
            _       => Parity.None
        };

        private static StopBits ParseStopBits(string s) => s switch
        {
            "1.5" => StopBits.OnePointFive,
            "2"   => StopBits.Two,
            _     => StopBits.One
        };

        private static Handshake ParseHandshake(string s) => s.ToUpperInvariant() switch
        {
            "RTS/CTS"  => Handshake.RequestToSend,
            "XON/XOFF" => Handshake.XOnXOff,
            "BOTH"     => Handshake.RequestToSendXOnXOff,
            _          => Handshake.None
        };

        // ─── IDisposable ─────────────────────────────────────

        public void Dispose()
        {
            if (_disposed) return;
            Disconnect();
            _disposed = true;
        }
    }
}
