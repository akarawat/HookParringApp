// Services/ConfigManager.cs
// Hook Parring v2 — INI Config Manager

using System;
using System.IO;
using HookParringApp.Models;

namespace HookParringApp.Services
{
    public class ConfigManager
    {
        private readonly string _path;

        public ConfigManager(string path = "config.ini") => _path = path;

        // ─────────────────────────────────────────────────────
        //  Load
        // ─────────────────────────────────────────────────────

        public AppConfig Load()
        {
            var cfg = BuildDefault();
            if (!File.Exists(_path)) { Save(cfg); return cfg; }

            try   { ParseIni(cfg, File.ReadAllLines(_path)); }
            catch { Save(cfg); }

            return cfg;
        }

        // ─────────────────────────────────────────────────────
        //  Save
        // ─────────────────────────────────────────────────────

        public void Save(AppConfig cfg)
        {
            using var w = new StreamWriter(_path, false, System.Text.Encoding.UTF8);

            w.WriteLine("; ============================================================");
            w.WriteLine(";  Hook Parring — Configuration File");
            w.WriteLine(";  Gateway Receiver → COM3 → App");
            w.WriteLine($";  Saved: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            w.WriteLine("; ============================================================");
            w.WriteLine();

            w.WriteLine("[API]");
            w.WriteLine($"BodyUrl={cfg.BodyUrl}");
            w.WriteLine($"GuidewayUrl={cfg.GuidewayUrl}");
            w.WriteLine();

            w.WriteLine("[SerialPort]");
            w.WriteLine($"ComPort={cfg.Port.ComPort}");
            w.WriteLine($"BaudRate={cfg.Port.BaudRate}");
            w.WriteLine($"Parity={cfg.Port.Parity}");
            w.WriteLine($"DataBits={cfg.Port.DataBits}");
            w.WriteLine($"StopBits={cfg.Port.StopBits}");
            w.WriteLine($"FlowControl={cfg.Port.FlowControl}");
            w.WriteLine();

            w.WriteLine("[Settings]");
            w.WriteLine($"AutoSend={(cfg.AutoSend ? "1" : "0")}");
            w.WriteLine($"TargetApi={cfg.TargetApi}");
            w.WriteLine($"ExitPassword={cfg.ExitPassword}");
            w.WriteLine();

            for (int i = 0; i < 4; i++)
            {
                var s = cfg.Slots[i];
                w.WriteLine($"[Device{i + 1}]");
                w.WriteLine($"; Axis: {s.AxisName}");
                w.WriteLine($"Enabled={(s.Enabled ? "1" : "0")}");
                w.WriteLine($"DeviceId={s.DeviceId}");
                w.WriteLine();
            }
        }

        // ─────────────────────────────────────────────────────
        //  Private helpers
        // ─────────────────────────────────────────────────────

        private static AppConfig BuildDefault()
        {
            var cfg = new AppConfig { Slots = new DeviceSlotConfig[4] };
            string[] ids = { "DT10002", "DT10000", "DT10001", "" };

            for (int i = 0; i < 4; i++)
                cfg.Slots[i] = new DeviceSlotConfig
                {
                    SlotIndex = i + 1,
                    Enabled   = i < 3,   // Device1,2,3 on by default
                    DeviceId  = ids[i]
                };
            return cfg;
        }

        private static void ParseIni(AppConfig cfg, string[] lines)
        {
            string sec = "";

            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.StartsWith(';') || line.StartsWith('#') || line.Length == 0) continue;

                if (line.StartsWith('[') && line.EndsWith(']'))
                {
                    sec = line[1..^1].Trim();
                    continue;
                }

                var eq = line.IndexOf('=');
                if (eq < 0) continue;

                var key = line[..eq].Trim();
                var val = line[(eq + 1)..].Trim();

                switch (sec)
                {
                    case "API":
                        if (key == "BodyUrl"    ) cfg.BodyUrl     = val;
                        if (key == "GuidewayUrl") cfg.GuidewayUrl = val;
                        break;

                    case "SerialPort":
                        if (key == "ComPort"    ) cfg.Port.ComPort     = val;
                        if (key == "BaudRate"   && int.TryParse(val, out int b)) cfg.Port.BaudRate = b;
                        if (key == "Parity"     ) cfg.Port.Parity      = val;
                        if (key == "DataBits"   && int.TryParse(val, out int d)) cfg.Port.DataBits = d;
                        if (key == "StopBits"   ) cfg.Port.StopBits    = val;
                        if (key == "FlowControl") cfg.Port.FlowControl  = val;
                        break;

                    case "Settings":
                        if (key == "AutoSend" ) cfg.AutoSend     = val == "1";
                        if (key == "TargetApi") cfg.TargetApi    = val.ToLower();
                        if (key == "ExitPassword") cfg.ExitPassword = val;
                        break;

                    default:
                        for (int i = 1; i <= 4; i++)
                        {
                            if (sec != $"Device{i}") continue;
                            cfg.Slots[i - 1].SlotIndex = i;
                            if (key == "Enabled" ) cfg.Slots[i - 1].Enabled  = val == "1";
                            if (key == "DeviceId") cfg.Slots[i - 1].DeviceId = val;
                            break;
                        }
                        break;
                }
            }
        }
    }
}
