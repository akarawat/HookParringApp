// Services/MeasurementSession.cs
// Hook Parring v2 — Measurement Session Manager
//
// Logic:
//   1. Packet มาจาก COM3 → ดู DeviceId → หา slot ที่ตรงกัน
//   2. ถ้า slot นั้น Enabled และยังไม่มีค่าในรอบนี้ → บันทึก
//   3. เมื่อ Enabled slots ทุกตัวมีค่าครบ → raise SessionComplete
//   4. Reset รอรอบถัดไป

using System;
using System.Linq;
using HookParringApp.Models;

namespace HookParringApp.Services
{
    // ─────────────────────────────────────────────────────────
    //  Event Args
    // ─────────────────────────────────────────────────────────

    public class SlotUpdatedEventArgs : EventArgs
    {
        public int         SlotIndex { get; init; }   // 0-based
        public SlotState   State     { get; init; } = null!;
    }

    public class SessionCompleteEventArgs : EventArgs
    {
        public MeasurementPayload Payload { get; init; } = null!;
        public SlotState[]        States  { get; init; } = null!;
    }

    // ─────────────────────────────────────────────────────────
    //  Session Manager
    // ─────────────────────────────────────────────────────────

    public sealed class MeasurementSession
    {
        private readonly SlotState[] _states;
        private readonly AppConfig   _cfg;
        private readonly object      _lock = new();

        /// <summary>เรียกทุกครั้งที่ slot ได้รับค่า</summary>
        public event EventHandler<SlotUpdatedEventArgs>?   SlotUpdated;

        /// <summary>เรียกเมื่อ Enabled slots ทุกตัวมีค่าครบ</summary>
        public event EventHandler<SessionCompleteEventArgs>? SessionComplete;

        public SlotState[] States => _states;

        public MeasurementSession(AppConfig cfg)
        {
            _cfg    = cfg;
            _states = new SlotState[4];

            for (int i = 0; i < 4; i++)
            {
                _states[i] = new SlotState
                {
                    SlotIndex = i,
                    IsEnabled = cfg.Slots[i].Enabled,
                    DeviceId  = cfg.Slots[i].DeviceId
                };
            }
        }

        // ─────────────────────────────────────────────────────
        //  Process Incoming Packet
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// เรียกทุกครั้งที่ COM port ได้รับ packet
        /// คืนค่า true ถ้า packet นี้ match กับ slot ที่รอ
        /// </summary>
        public bool ProcessReading(DeviceReading reading)
        {
            lock (_lock)
            {
                // หา slot ที่ DeviceId ตรงกับ packet
                int slotIdx = FindSlot(reading.DeviceId);
                if (slotIdx < 0) return false;  // DeviceId นี้ไม่ได้กำหนดในระบบ

                var state = _states[slotIdx];
                if (!state.IsEnabled)  return false;  // Slot นี้ disabled
                if (state.HasReading)  return false;  // รอบนี้ได้ค่าไปแล้ว (ใช้ค่าแรก)

                // บันทึกค่า
                state.HasReading = true;
                state.Value      = reading.Value;
                state.DeviceId   = reading.DeviceId;
                state.ReadTime   = reading.Timestamp;

                SlotUpdated?.Invoke(this, new SlotUpdatedEventArgs
                {
                    SlotIndex = slotIdx,
                    State     = state
                });

                // ตรวจว่า Enabled slots ทุกตัวมีค่าครบหรือยัง
                if (IsSessionComplete())
                {
                    var payload = BuildPayload();
                    var snapshot = SnapshotStates();
                    ResetSession();

                    SessionComplete?.Invoke(this, new SessionCompleteEventArgs
                    {
                        Payload = payload,
                        States  = snapshot
                    });
                }

                return true;
            }
        }

        // ─────────────────────────────────────────────────────
        //  Manual Reset (กดปุ่ม reset รอบใหม่)
        // ─────────────────────────────────────────────────────

        public void Reset()
        {
            lock (_lock) { ResetSession(); }
        }

        // ─────────────────────────────────────────────────────
        //  Update config (หลัง Settings saved)
        // ─────────────────────────────────────────────────────

        public void UpdateConfig(AppConfig cfg)
        {
            lock (_lock)
            {
                for (int i = 0; i < 4; i++)
                {
                    _states[i].IsEnabled = cfg.Slots[i].Enabled;
                    _states[i].DeviceId  = cfg.Slots[i].DeviceId;
                }
                ResetSession();
            }
        }

        // ─────────────────────────────────────────────────────
        //  Build Payload from current session readings
        // ─────────────────────────────────────────────────────

        public MeasurementPayload BuildPayload()
        {
            var pay   = new MeasurementPayload();
            var parts = new[] { "-", "-", "-", "-" };

            for (int i = 0; i < 4; i++)
            {
                var st = _states[i];
                if (!st.IsEnabled) continue;

                parts[i]  = st.DeviceId;
                switch (i)
                {
                    case 0: pay.A1Axis = st.Value; break;
                    case 1: pay.A2Axis = st.Value; break;
                    case 2: pay.Z1Axis = st.Value; break;
                    case 3: pay.X1Axis = st.Value; break;
                }
            }

            pay.MacSn = string.Join(",", parts);
            return pay;
        }

        // ─────────────────────────────────────────────────────
        //  Private helpers
        // ─────────────────────────────────────────────────────

        /// <summary>หา slot index (0-based) ที่ DeviceId match</summary>
        private int FindSlot(string deviceId)
        {
            if (string.IsNullOrWhiteSpace(deviceId)) return -1;

            for (int i = 0; i < 4; i++)
            {
                var cfg = _cfg.Slots[i];
                // Match ด้วย config DeviceId
                if (!string.IsNullOrEmpty(cfg.DeviceId) &&
                    cfg.DeviceId.Equals(deviceId, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        private bool IsSessionComplete() =>
            _states.All(s => !s.IsEnabled || s.HasReading);

        private void ResetSession()
        {
            foreach (var s in _states) s.Reset();
        }

        private SlotState[] SnapshotStates() =>
            _states.Select(s => new SlotState
            {
                SlotIndex  = s.SlotIndex,
                IsEnabled  = s.IsEnabled,
                HasReading = s.HasReading,
                Value      = s.Value,
                DeviceId   = s.DeviceId,
                ReadTime   = s.ReadTime
            }).ToArray();
    }
}
