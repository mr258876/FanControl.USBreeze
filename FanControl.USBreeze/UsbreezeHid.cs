using HidLibrary;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace FanControl.USBreezePlugin
{
    public static class UsbreezeHid
    {
        // === 依据 README 的“建议 Report ID” ===
        public const byte RID_FAN_INFO = 0x01;
        public const byte RID_FAN_RPM = 0x02; // Feature R/W: offset/in_packet + rpms[]
        public const byte RID_TEMP_SENSOR = 0x03; // Feature R/W: offset/in_packet + temps[]
        public const byte RID_FAN_CONTROL_VALUE = 0x04; // Feature R/W: offset/in_packet + values[]

        // 可选：如果你也实现了曲线读写：
        public const byte RID_FAN_CURVE_CFG = 0x05;
        public const byte RID_FAN_CURVE_POINTS = 0x06;

        public const ushort USAGE_PAGE_USBREEZE = 0xFF60;
        public const ushort USAGE_TOPLEVEL = 0x0001;

        public class FanInfo
        {
            public ushort FwBcd;
            public uint Serial;
            public byte FanCount;
            public byte FanCaps;
            public byte PwmMaxPct;
            public byte TempCount;
            public byte TempCaps;
            public byte CurvePtsMax;
            public ushort RpmPollMinMs;
        }

        public static HidDevice Open(int vid, int pid)
        {
            // 先按 VID/PID 找，再用 UsagePage/Usage 过滤
            var dev = HidDevices.Enumerate(vid, pid).FirstOrDefault();

            if (dev == null) throw new Exception("USBreeze HID device not found.");

            if (!dev.IsOpen) dev.OpenDevice();
            return dev;
        }

        // --- Feature: 写 ---
        public static void WriteFeature(HidDevice dev, byte reportId, ArraySegment<byte> payload)
        {
            // HidLibrary 要求第0字节是 ReportID
            var buf = new byte[1 + payload.Count];
            buf[0] = reportId;
            Buffer.BlockCopy(payload.Array, payload.Offset, buf, 1, payload.Count);
            if (!dev.WriteFeatureData(buf))
                throw new Exception($"WriteFeatureData failed (RID=0x{reportId:X2}).");
        }

        public static void WriteFeature(HidDevice dev, byte reportId, byte[] payload) =>
            WriteFeature(dev, reportId, new ArraySegment<byte>(payload));

        // --- Feature: 读，返回实际长度缓冲 ---
        public static byte[] ReadFeature(HidDevice dev, byte reportId)
        {
            // 有的主机栈需要给出足够大的缓冲；HidLibrary 提供 ReadFeatureData(out data, reportId)
            if (!dev.ReadFeatureData(out var data, reportId))
                throw new Exception($"ReadFeatureData failed (RID=0x{reportId:X2}).");

            // data[0] 是 ReportID，截掉
            if (data == null || data.Length < 1)
                throw new Exception("Empty feature response.");
            var payload = data.Skip(1).ToArray();

            return payload;
        }

        // 读取一片 RPM：从 idOffset 开始
        private static uint[] ReadFanRpmChunk(HidDevice dev, byte idOffset)
        {
            // SET: [id_offset, in_packet(want)]
            byte[] set = new byte[18];
            set[0] = idOffset;
            UsbreezeHid.WriteFeature(dev, UsbreezeHid.RID_FAN_RPM, set);

            // GET: [id_offset, in_packet(N), rpms(N * u16)]
            // 预期最短长度：2 字节头
            var pay = UsbreezeHid.ReadFeature(dev, UsbreezeHid.RID_FAN_RPM);
            byte start = pay[0];
            byte n = pay[1];

            var rpms = new uint[n];
            int off = 2;
            for (int i = 0; i < n; i++, off += 4)
                rpms[i] = UsbreezeHid.LEU32(pay, off);

            // 可选：校验 start==idOffset
            return rpms;
        }

        // 读取所有风扇 RPM（自动循环分片）
        public static List<uint> ReadAllFanRpms(HidDevice dev, int fanCount, int chunk = 4)
        {
            var res = new List<uint>(fanCount);
            for (int i = 0; i < fanCount; i += chunk)
            {
                byte off = (byte)i;
                var part = ReadFanRpmChunk(dev, off);
                res.AddRange(part);
            }
            return res;
        }

        // 从 idOffset 开始写入 values[]（每个值0~100），一次写 N 个
        public static void WriteFanPwmChunk(this HidDevice dev, byte idOffset, IReadOnlyList<ushort> values)
        {
            if (values == null || values.Count == 0) return;
            int n = values.Count;
            var buf = new byte[2 + n * 2]; // [id_offset, in_packet, values...]
            buf[0] = idOffset;
            buf[1] = (byte)n;
            for (int i = 0; i < n; i++) WLEU16(buf, 2 + i * 2, values[i]);

            UsbreezeHid.WriteFeature(dev, UsbreezeHid.RID_FAN_CONTROL_VALUE, buf);
        }

        // 写入风扇 PWM
        public static void SetAllFanPwms(this HidDevice dev, IReadOnlyList<ushort> vals, int fanCount, int chunk = 8)
        {
            for (int i = 0; i < fanCount; i += chunk)
            {
                byte off = (byte)i;
                dev.WriteFanPwmChunk(off, vals);
            }
        }

        // 读取一片 RPM：从 idOffset 开始
        private static short[] ReadTempChunk(HidDevice dev, byte idOffset)
        {
            // SET: [id_offset, in_packet(want)]
            byte[] set = new byte[18];
            set[0] = idOffset;
            UsbreezeHid.WriteFeature(dev, UsbreezeHid.RID_TEMP_SENSOR, set);

            // GET: [id_offset, in_packet(N), temps(N * s16)]
            // 预期最短长度：2 字节头
            var pay = UsbreezeHid.ReadFeature(dev, UsbreezeHid.RID_TEMP_SENSOR);
            byte start = pay[0];
            byte n = pay[1];

            var rpms = new short[n];
            int off = 2;
            for (int i = 0; i < n; i++, off += 2)
                rpms[i] = UsbreezeHid.LE16(pay, off);

            // 可选：校验 start==idOffset
            return rpms;
        }

        // 读取所有传感器温度
        public static List<short> ReadAllTemps(HidDevice dev, int fanCount, int chunk = 8)
        {
            var res = new List<short>(fanCount);
            for (int i = 0; i < fanCount; i += chunk)
            {
                byte off = (byte)i;
                var part = ReadTempChunk(dev, off);
                res.AddRange(part);
            }
            return res;
        }

        // 小端帮助
        public static short LE16(byte[] a, int off) =>
            (short)(a[off] | (a[off + 1] << 8));

        public static void WLE16(byte[] a, int off, short v)
        {
            ushort uv = (ushort)v;
            a[off] = (byte)uv;
            a[off + 1] = (byte)(uv >> 8);
        }

        public static ushort LEU16(byte[] a, int off) =>
            (ushort)(a[off] | (a[off + 1] << 8));

        public static void WLEU16(byte[] a, int off, ushort v)
        {
            a[off] = (byte)v;
            a[off + 1] = (byte)(v >> 8);
        }

        public static int LE32(byte[] a, int off)
        {
            uint u = (uint)a[off]
                    | ((uint)a[off + 1] << 8)
                    | ((uint)a[off + 2] << 16)
                    | ((uint)a[off + 3] << 24);
            return unchecked((int)u);
        }

        public static void WLE32(byte[] a, int off, int v)
        {
            uint u = unchecked((uint)v);
            a[off] = (byte)u;
            a[off + 1] = (byte)(u >> 8);
            a[off + 2] = (byte)(u >> 16);
            a[off + 3] = (byte)(u >> 24);
        }

        public static uint LEU32(byte[] a, int off)
        {
            return (uint)a[off]
                  | ((uint)a[off + 1] << 8)
                  | ((uint)a[off + 2] << 16)
                  | ((uint)a[off + 3] << 24);
        }

        public static void WLEU32(byte[] a, int off, uint v)
        {
            a[off] = (byte)v;
            a[off + 1] = (byte)(v >> 8);
            a[off + 2] = (byte)(v >> 16);
            a[off + 3] = (byte)(v >> 24);
        }
    }
}