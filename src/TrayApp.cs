using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Crc16
{
    // CRC-16/XMODEM over the full 64-byte report with CRC field zeroed.
    public static ushort Xmodem(byte[] data)
    {
        ushort c = 0;
        for (int i = 0; i < data.Length; i++)
        {
            c ^= (ushort)(data[i] << 8);
            for (int b = 0; b < 8; b++)
                c = (ushort)(((c & 0x8000) != 0) ? ((c << 1) ^ 0x1021) : (c << 1));
        }
        return c;
    }
}

internal static class NativeHid
{
    public static readonly Guid HidGuid = new Guid("4D1E55B2-F16F-11CF-88CB-001111000030");

    public const uint DIGCF_PRESENT = 0x2;
    public const uint DIGCF_DEVICEINTERFACE = 0x10;
    public const uint GENERIC_READ = 0x80000000;
    public const uint GENERIC_WRITE = 0x40000000;
    public const uint FILE_SHARE_READ = 0x1;
    public const uint FILE_SHARE_WRITE = 0x2;
    public const uint OPEN_EXISTING = 3;
    public const uint FILE_FLAG_OVERLAPPED = 0x40000000;

    [StructLayout(LayoutKind.Sequential)]
    public struct SP_DEVICE_INTERFACE_DATA
    {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    public struct SP_DEVICE_INTERFACE_DETAIL_DATA
    {
        public int cbSize;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string DevicePath;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HIDD_ATTRIBUTES
    {
        public int Size;
        public ushort VendorID;
        public ushort ProductID;
        public ushort VersionNumber;
    }

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData, ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
    public static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, ref SP_DEVICE_INTERFACE_DETAIL_DATA deviceInterfaceDetailData, int deviceInterfaceDetailDataSize, out int requiredSize, IntPtr deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    public static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    [DllImport("hid.dll", SetLastError = true)]
    public static extern bool HidD_GetAttributes(IntPtr hidDeviceObject, ref HIDD_ATTRIBUTES attributes);

    [DllImport("hid.dll", SetLastError = true)]
    public static extern bool HidD_GetPreparsedData(IntPtr hidDeviceObject, out IntPtr preparsedData);

    [DllImport("hid.dll", SetLastError = true)]
    public static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

    [DllImport("hid.dll", SetLastError = true)]
    public static extern uint HidP_GetCaps(IntPtr preparsedData, out HIDP_CAPS capabilities);

    [StructLayout(LayoutKind.Sequential)]
    public struct HIDP_CAPS
    {
        public ushort Usage;
        public ushort UsagePage;
        public ushort InputReportByteLength;
        public ushort OutputReportByteLength;
        public ushort FeatureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
        public ushort[] Reserved;
        public ushort NumberLinkCollectionNodes;
        public ushort NumberInputButtonCaps;
        public ushort NumberInputValueCaps;
        public ushort NumberInputDataIndices;
        public ushort NumberOutputButtonCaps;
        public ushort NumberOutputValueCaps;
        public ushort NumberOutputDataIndices;
        public ushort NumberFeatureButtonCaps;
        public ushort NumberFeatureValueCaps;
        public ushort NumberFeatureDataIndices;
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    public static extern IntPtr CreateFile(string lpFileName, uint dwDesiredAccess, uint dwShareMode, IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool ReadFile(IntPtr hFile, byte[] lpBuffer, int nNumberOfBytesToRead, out int lpNumberOfBytesRead, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool WriteFile(IntPtr hFile, byte[] lpBuffer, int nNumberOfBytesToWrite, out int lpNumberOfBytesWritten, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool CancelIoEx(IntPtr hFile, IntPtr lpOverlapped);

    public static IEnumerable<string> EnumerateHidPaths()
    {
        var guid = HidGuid;
        IntPtr set = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
        if (set == IntPtr.Zero || set == new IntPtr(-1)) yield break;
        try
        {
            for (uint i = 0; ; i++)
            {
                var ifData = new SP_DEVICE_INTERFACE_DATA { cbSize = Marshal.SizeOf(typeof(SP_DEVICE_INTERFACE_DATA)) };
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, i, ref ifData)) yield break;
                var detail = new SP_DEVICE_INTERFACE_DETAIL_DATA();
                detail.cbSize = IntPtr.Size == 8 ? 8 : (4 + Marshal.SystemDefaultCharSize);
                int needed;
                if (!SetupDiGetDeviceInterfaceDetail(set, ref ifData, ref detail, Marshal.SizeOf(detail), out needed, IntPtr.Zero))
                    continue;
                if (!string.IsNullOrEmpty(detail.DevicePath))
                    yield return detail.DevicePath;
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(set);
        }
    }
}

/// <summary>
/// Reads G435 headset battery millivolts over vendor HID (no Logitech DLL).
/// </summary>
internal sealed class BatteryReader : IDisposable
{
    const ushort Vid = 0x046D;
    const ushort Pid = 0x0ADF;
    const ushort UsagePageVendor = 0xFF00;

    readonly object _gate = new object();
    IntPtr _readHandle = IntPtr.Zero;
    IntPtr _writeHandle = IntPtr.Zero;
    Thread _reader;
    volatile bool _stop;
    readonly List<byte[]> _inbox = new List<byte[]>();
    int _seq = 1;

    public void Dispose()
    {
        Close();
    }

    void Close()
    {
        _stop = true;
        if (_readHandle != IntPtr.Zero)
        {
            try { NativeHid.CancelIoEx(_readHandle, IntPtr.Zero); } catch { }
        }
        if (_reader != null)
        {
            try { _reader.Join(800); } catch { }
            _reader = null;
        }
        if (_readHandle != IntPtr.Zero)
        {
            NativeHid.CloseHandle(_readHandle);
            _readHandle = IntPtr.Zero;
        }
        if (_writeHandle != IntPtr.Zero)
        {
            NativeHid.CloseHandle(_writeHandle);
            _writeHandle = IntPtr.Zero;
        }
        lock (_inbox) _inbox.Clear();
    }

    static IntPtr OpenPath(string path)
    {
        return NativeHid.CreateFile(path,
            NativeHid.GENERIC_READ | NativeHid.GENERIC_WRITE,
            NativeHid.FILE_SHARE_READ | NativeHid.FILE_SHARE_WRITE,
            IntPtr.Zero, NativeHid.OPEN_EXISTING, 0, IntPtr.Zero);
    }

    bool Open()
    {
        Close();
        _stop = false;
        foreach (var path in NativeHid.EnumerateHidPaths())
        {
            IntPtr probe = OpenPath(path);
            if (probe == IntPtr.Zero || probe == new IntPtr(-1)) continue;
            try
            {
                var attr = new NativeHid.HIDD_ATTRIBUTES { Size = Marshal.SizeOf(typeof(NativeHid.HIDD_ATTRIBUTES)) };
                if (!NativeHid.HidD_GetAttributes(probe, ref attr) || attr.VendorID != Vid || attr.ProductID != Pid)
                {
                    NativeHid.CloseHandle(probe);
                    continue;
                }
                IntPtr preparsed;
                if (!NativeHid.HidD_GetPreparsedData(probe, out preparsed))
                {
                    NativeHid.CloseHandle(probe);
                    continue;
                }
                NativeHid.HIDP_CAPS caps;
                NativeHid.HidP_GetCaps(preparsed, out caps);
                NativeHid.HidD_FreePreparsedData(preparsed);
                if (caps.UsagePage != UsagePageVendor)
                {
                    NativeHid.CloseHandle(probe);
                    continue;
                }

                // Separate read/write handles avoid sync ReadFile blocking WriteFile.
                IntPtr wr = OpenPath(path);
                if (wr == IntPtr.Zero || wr == new IntPtr(-1))
                {
                    NativeHid.CloseHandle(probe);
                    continue;
                }
                _readHandle = probe;
                _writeHandle = wr;
                _reader = new Thread(ReadLoop) { IsBackground = true, Name = "G435HidRead" };
                _reader.Start();
                Thread.Sleep(50);
                return true;
            }
            catch
            {
                try { NativeHid.CloseHandle(probe); } catch { }
            }
        }
        return false;
    }

    void ReadLoop()
    {
        var buf = new byte[65];
        while (!_stop && _readHandle != IntPtr.Zero)
        {
            int read;
            if (NativeHid.ReadFile(_readHandle, buf, buf.Length, out read, IntPtr.Zero) && read > 0)
            {
                byte[] payload = new byte[64];
                if (read >= 65)
                    Buffer.BlockCopy(buf, 1, payload, 0, 64);
                else if (read == 64)
                    Buffer.BlockCopy(buf, 0, payload, 0, 64);
                else
                    continue;
                lock (_inbox) _inbox.Add(payload);
            }
            else
            {
                if (_stop) break;
                Thread.Sleep(5);
            }
        }
    }

    static byte[] Frame(byte cmd, byte[] body)
    {
        var z = new byte[64];
        z[0] = cmd;
        z[1] = (byte)body.Length;
        Buffer.BlockCopy(body, 0, z, 4, body.Length);
        ushort crc = Crc16.Xmodem(z);
        z[2] = (byte)(crc & 0xFF);
        z[3] = (byte)(crc >> 8);
        return z;
    }

    int NextSeq()
    {
        int s = _seq;
        _seq = (_seq % 127) + 1;
        return s;
    }

    byte[] BuildPa(byte cat, byte lengthField, byte[] payload)
    {
        var body = new byte[5 + payload.Length];
        body[0] = 0x50;
        body[1] = 0x41;
        body[2] = cat;
        body[3] = (byte)NextSeq();
        body[4] = lengthField;
        Buffer.BlockCopy(payload, 0, body, 5, payload.Length);
        return Frame(0x80, body);
    }

    void WriteReport(byte[] pkt64)
    {
        // Prefix report ID 0 so the HID stack does not eat pkt[0].
        var outBuf = new byte[65];
        outBuf[0] = 0;
        Buffer.BlockCopy(pkt64, 0, outBuf, 1, 64);
        int written;
        if (!NativeHid.WriteFile(_writeHandle, outBuf, outBuf.Length, out written, IntPtr.Zero))
            throw new IOException("HID write failed (" + Marshal.GetLastWin32Error() + ")");
    }

    List<byte[]> Transact(byte[] pkt64, int waitMs)
    {
        int before;
        lock (_inbox) before = _inbox.Count;
        WriteReport(pkt64);
        Thread.Sleep(waitMs);
        var got = new List<byte[]>();
        lock (_inbox)
        {
            for (int i = before; i < _inbox.Count; i++)
                got.Add(_inbox[i]);
        }
        return got;
    }

    static int ParseMilliVolts(IEnumerable<byte[]> packets)
    {
        foreach (var g in packets)
        {
            // Pattern: 00 07 00 06 xx 00 mvL mvH
            for (int i = 0; i + 7 < g.Length; i++)
            {
                if (g[i] == 0x00 && g[i + 1] == 0x07 && g[i + 2] == 0x00 && g[i + 3] == 0x06 && g[i + 5] == 0x00)
                {
                    int mv = g[i + 6] | (g[i + 7] << 8);
                    if (mv >= 2500 && mv <= 4500) return mv;
                }
            }
        }
        return -1;
    }

    public bool TryRead(out int milliVolts, out int percent, out string error)
    {
        milliVolts = -1;
        percent = -1;
        error = null;
        lock (_gate)
        {
            try
            {
                if (_readHandle == IntPtr.Zero && !Open())
                {
                    error = "G435 dongle not found";
                    return false;
                }

                lock (_inbox) _inbox.Clear();
                _seq = 1;

                Transact(Frame(0x84, new byte[] { 0x01 }), 50);
                Transact(Frame(0x85, new byte[] { 0x01 }), 50);
                // Session init (exact body from capture; embeds seq=1)
                Transact(Frame(0x80, Hex("504106010d002534125a5a01000000f0000000")), 450);
                _seq = 2;
                // Ensure remote mode 0x01 so battery targets the headset
                Transact(BuildPa(0x0E, 0x01, new byte[] { 0xE0 }), 120);
                Transact(BuildPa(0x0E, 0x02, new byte[] { 0xE1, 0x01 }), 120);
                Transact(BuildPa(0x0E, 0x01, new byte[] { 0xE0 }), 120);
                // OTA GET_BATTERY (cmd 0x0031); length field is payload_len - 1
                var batPkts = Transact(BuildPa(0x06, 0x01, new byte[] { 0x00, 0x31 }), 250);
                try { Transact(Frame(0x85, new byte[] { 0x02 }), 50); } catch { }

                milliVolts = ParseMilliVolts(batPkts);
                if (milliVolts < 0)
                {
                    // One reconnect + retry
                    Close();
                    if (!Open())
                    {
                        error = "no battery reply";
                        return false;
                    }
                    lock (_inbox) _inbox.Clear();
                    _seq = 1;
                    Transact(Frame(0x84, new byte[] { 0x01 }), 50);
                    Transact(Frame(0x85, new byte[] { 0x01 }), 50);
                    Transact(Frame(0x80, Hex("504106010d002534125a5a01000000f0000000")), 450);
                    _seq = 2;
                    Transact(BuildPa(0x0E, 0x01, new byte[] { 0xE0 }), 120);
                    Transact(BuildPa(0x0E, 0x02, new byte[] { 0xE1, 0x01 }), 120);
                    Transact(BuildPa(0x0E, 0x01, new byte[] { 0xE0 }), 120);
                    batPkts = Transact(BuildPa(0x06, 0x01, new byte[] { 0x00, 0x31 }), 250);
                    milliVolts = ParseMilliVolts(batPkts);
                }

                if (milliVolts < 0)
                {
                    error = "no battery reply";
                    Close();
                    return false;
                }

                percent = MilliVoltsToPercent(milliVolts);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetBaseException().Message;
                Close();
                return false;
            }
        }
    }

    static byte[] Hex(string hex)
    {
        var b = new byte[hex.Length / 2];
        for (int i = 0; i < b.Length; i++)
            b[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        return b;
    }

    public static int MilliVoltsToPercent(int mv)
    {
        int[] volts = { 4200, 4150, 4100, 4050, 4000, 3950, 3900, 3850, 3800, 3750, 3700, 3650, 3600, 3550, 3500, 3400 };
        int[] pcts = { 100, 95, 90, 85, 80, 75, 70, 62, 55, 45, 35, 25, 15, 10, 5, 0 };
        if (mv >= volts[0]) return 100;
        if (mv <= volts[volts.Length - 1]) return 0;
        for (int i = 0; i < volts.Length - 1; i++)
        {
            if (mv <= volts[i] && mv >= volts[i + 1])
            {
                double t = (mv - volts[i + 1]) / (double)(volts[i] - volts[i + 1]);
                return (int)Math.Round(pcts[i + 1] + t * (pcts[i] - pcts[i + 1]));
            }
        }
        return -1;
    }
}

internal static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "G435BatteryTray";

    public static string ExePath
    {
        get { return "\"" + Application.ExecutablePath + "\""; }
    }

    public static bool IsEnabled()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey, false))
        {
            if (key == null) return false;
            var val = key.GetValue(ValueName) as string;
            if (string.IsNullOrEmpty(val)) return false;
            return val.IndexOf(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) >= 0
                || string.Equals(val.Trim('"'), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void SetEnabled(bool enabled)
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey, true))
        {
            if (key == null) return;
            if (enabled) key.SetValue(ValueName, ExePath + " --startup");
            else key.DeleteValue(ValueName, false);
        }
    }
}

internal sealed class TrayApp : ApplicationContext
{
    readonly NotifyIcon _tray;
    readonly System.Windows.Forms.Timer _timer;
    readonly ToolStripMenuItem _startupItem;
    readonly BatteryReader _battery = new BatteryReader();
    int _bootAttemptsLeft;
    System.Windows.Forms.Timer _bootRetry;

    public TrayApp(bool launchedAtStartup)
    {
        _tray = new NotifyIcon
        {
            Visible = true,
            Text = "G435: …",
            Icon = MakeBatteryIcon(-1)
        };

        _startupItem = new ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true,
            Checked = Startup.IsEnabled()
        };
        _startupItem.CheckedChanged += (s, e) =>
        {
            try { Startup.SetEnabled(_startupItem.Checked); }
            catch (Exception ex)
            {
                MessageBox.Show("Could not change startup setting: " + ex.Message, "G435 Battery Tray",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _startupItem.Checked = Startup.IsEnabled();
            }
        };

        var menu = new ContextMenuStrip();
        menu.Items.Add("Refresh", null, (s, e) => Refresh());
        menu.Items.Add(_startupItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (s, e) => Exit());
        menu.Opening += (s, e) => { _startupItem.Checked = Startup.IsEnabled(); };
        _tray.ContextMenuStrip = menu;
        _tray.DoubleClick += (s, e) => Refresh();

        _timer = new System.Windows.Forms.Timer { Interval = 5 * 60 * 1000 };
        _timer.Tick += (s, e) => Refresh();
        _timer.Start();

        // Dongle / vendor HID often not ready at logon — delay + a few retries.
        _bootAttemptsLeft = launchedAtStartup ? 8 : 4;
        var bootDelay = launchedAtStartup ? 12000 : 2000;
        var boot = new System.Windows.Forms.Timer { Interval = bootDelay };
        boot.Tick += (s, e) =>
        {
            boot.Stop();
            boot.Dispose();
            Refresh();
            if (_bootAttemptsLeft > 0)
                ScheduleBootRetry();
        };
        boot.Start();
    }

    void ScheduleBootRetry()
    {
        if (_bootRetry != null) return;
        _bootRetry = new System.Windows.Forms.Timer { Interval = 8000 };
        _bootRetry.Tick += (s, e) =>
        {
            if (_bootAttemptsLeft <= 0)
            {
                StopBootRetry();
                return;
            }
            _bootAttemptsLeft--;
            Refresh();
        };
        _bootRetry.Start();
    }

    void StopBootRetry()
    {
        if (_bootRetry == null) return;
        _bootRetry.Stop();
        _bootRetry.Dispose();
        _bootRetry = null;
    }

    void Refresh()
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            int mv, pct;
            string err;
            bool ok = _battery.TryRead(out mv, out pct, out err);
            Action apply = () =>
            {
                Apply(ok, mv, pct, err);
                if (ok)
                {
                    _bootAttemptsLeft = 0;
                    StopBootRetry();
                }
            };
            if (_tray.ContextMenuStrip != null && _tray.ContextMenuStrip.IsHandleCreated)
                _tray.ContextMenuStrip.BeginInvoke(apply);
            else
                try { apply(); } catch { }
        });
    }

    void Apply(bool ok, int mv, int pct, string err)
    {
        var old = _tray.Icon;
        if (!ok)
        {
            _tray.Icon = MakeBatteryIcon(-1);
            _tray.Text = Truncate("G435: unavailable — " + ShortError(err));
        }
        else
        {
            _tray.Icon = MakeBatteryIcon(pct);
            _tray.Text = Truncate("G435: " + pct + "%  (" + mv + " mV)");
        }
        if (old != null) old.Dispose();
    }

    static string ShortError(string err)
    {
        if (string.IsNullOrWhiteSpace(err)) return "?";
        if (err.IndexOf("not found", StringComparison.OrdinalIgnoreCase) >= 0)
            return "dongle not found";
        if (err.IndexOf("no battery", StringComparison.OrdinalIgnoreCase) >= 0)
            return "no reply";
        return err.Length <= 40 ? err : err.Substring(0, 39) + "...";
    }

    static string Truncate(string text)
    {
        if (text == null) return string.Empty;
        const int max = 127;
        return text.Length <= max ? text : text.Substring(0, max - 1) + "...";
    }

    static Icon MakeBatteryIcon(int percent)
    {
        const int size = 16;
        using (var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.None;
            g.Clear(Color.Transparent);

            var body = new Rectangle(1, 4, 12, 8);
            var tip = new Rectangle(13, 6, 2, 4);

            using (var outline = new Pen(Color.FromArgb(220, 220, 220)))
            using (var tipBrush = new SolidBrush(Color.Gray))
            {
                g.DrawRectangle(outline, body);
                g.FillRectangle(tipBrush, tip);
            }

            if (percent >= 0)
            {
                int clamped = percent;
                if (clamped > 100) clamped = 100;
                int fillWidth = (int)Math.Round((body.Width - 2) * (clamped / 100.0));
                if (fillWidth > 0)
                {
                    using (var brush = new SolidBrush(ColorFor(clamped)))
                        g.FillRectangle(brush, body.X + 1, body.Y + 1, fillWidth, body.Height - 1);
                }
            }
            else
            {
                using (var brush = new SolidBrush(Color.FromArgb(120, 120, 120)))
                    g.FillRectangle(brush, body.X + 1, body.Y + 1, body.Width - 2, body.Height - 1);
            }

            IntPtr hIcon = bmp.GetHicon();
            using (var icon = Icon.FromHandle(hIcon))
            {
                var clone = (Icon)icon.Clone();
                NativeDestroy(hIcon);
                return clone;
            }
        }
    }

    static Color ColorFor(int percent)
    {
        if (percent <= 20) return Color.FromArgb(220, 60, 60);
        if (percent <= 50) return Color.FromArgb(230, 150, 40);
        return Color.FromArgb(70, 180, 80);
    }

    [DllImport("user32.dll", EntryPoint = "DestroyIcon")]
    static extern bool NativeDestroy(IntPtr hIcon);

    void Exit()
    {
        _bootAttemptsLeft = 0;
        StopBootRetry();
        _timer.Stop();
        _battery.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopBootRetry();
            _timer.Dispose();
            _battery.Dispose();
            _tray.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal static class Program
{
#if !HIDTEST
    [STAThread]
    static void Main(string[] args)
    {
        bool launchedAtStartup = false;
        if (args != null)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--startup", StringComparison.OrdinalIgnoreCase))
                {
                    launchedAtStartup = true;
                    break;
                }
            }
        }

        bool created;
        using (var mutex = new Mutex(true, @"Local\G435BatteryTray", out created))
        {
            if (!created) return;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TrayApp(launchedAtStartup));
            GC.KeepAlive(mutex);
        }
    }
#endif
}

#if HIDTEST
internal static class HidTest
{
    static void Main()
    {
        using (var b = new BatteryReader())
        {
            int mv, pct;
            string err;
            bool ok = b.TryRead(out mv, out pct, out err);
            if (ok) Console.WriteLine("ok mv=" + mv + " pct=" + pct);
            else Console.WriteLine("fail " + err);
        }
    }
}
#endif
