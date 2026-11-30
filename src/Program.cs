// AttackSharkTray — индикатор заряда мыши Attack Shark R1 в системном трее Windows.
// Читает HID-отчёт телеметрии (Report ID 0x03) с 2.4 ГГц донгла и ничего не пишет в устройство.
//
// Сборка: см. build.ps1 (csc.exe из .NET Framework 4.8, C# 5).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]
[assembly: AssemblyInformationalVersion("1.2.0")]

namespace AttackSharkTray
{
    // =====================================================================
    //  Лог
    // =====================================================================
    internal static class Log
    {
        private const long MaxBytes = 512 * 1024;

        private static readonly object Sync = new object();
        private static string _path;
        private static long _size = -1;

        public static void Write(string message)
        {
            try
            {
                lock (Sync)
                {
                    if (_path == null)
                    {
                        string dir = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                            "AttackSharkTray");
                        Directory.CreateDirectory(dir);
                        _path = Path.Combine(dir, "log.txt");
                    }

                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message +
                                  Environment.NewLine;
                    byte[] bytes = Encoding.UTF8.GetBytes(line);

                    if (_size < 0)
                        _size = File.Exists(_path) ? new FileInfo(_path).Length : 0;

                    if (_size + bytes.Length > MaxBytes)
                    {
                        try
                        {
                            File.Delete(_path);
                        }
                        catch
                        {
                        }
                        _size = 0;
                    }

                    using (FileStream stream = new FileStream(_path, FileMode.Append, FileAccess.Write,
                        FileShare.ReadWrite))
                    {
                        stream.Write(bytes, 0, bytes.Length);
                    }
                    _size += bytes.Length;
                }
            }
            catch
            {
                // логирование не должно ронять приложение
            }
        }
    }

    // =====================================================================
    //  Win32
    // =====================================================================
    internal static class Native
    {
        public const int GENERIC_READ = unchecked((int)0x80000000);
        public const uint FILE_SHARE_READ = 0x00000001;
        public const uint FILE_SHARE_WRITE = 0x00000002;
        public const uint OPEN_EXISTING = 3;
        public const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        public const int ERROR_IO_PENDING = 997;
        public const uint WAIT_OBJECT_0 = 0;
        public const int SM_CXSMICON = 49;
        public const uint CM_GET_DEVICE_INTERFACE_LIST_PRESENT = 0;
        public const int HIDP_STATUS_SUCCESS = 0x00110000;

        [StructLayout(LayoutKind.Sequential)]
        public struct OVERLAPPED
        {
            public IntPtr Internal;
            public IntPtr InternalHigh;
            public uint Offset;
            public uint OffsetHigh;
            public IntPtr hEvent;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr CreateFileW(string fileName, int desiredAccess, uint shareMode,
            IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(IntPtr file, byte[] buffer, int toRead,
            IntPtr bytesRead, ref OVERLAPPED overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(IntPtr file, ref OVERLAPPED overlapped,
            out int transferred, bool wait);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr CreateEventW(IntPtr eventAttributes, bool manualReset,
            bool initialState, IntPtr name);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ResetEvent(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIoEx(IntPtr file, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CloseHandle(IntPtr handle);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetPreparsedData(IntPtr device, out IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern int HidP_GetCaps(IntPtr preparsedData, IntPtr capabilities);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        public static extern int CM_Get_Device_Interface_List_SizeW(out uint length,
            ref Guid interfaceClassGuid, string deviceId, uint flags);

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        public static extern int CM_Get_Device_Interface_ListW(ref Guid interfaceClassGuid,
            string deviceId, [Out] char[] buffer, uint bufferLength, uint flags);

        [DllImport("user32.dll")]
        public static extern int GetSystemMetrics(int index);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr handle);
    }

    // =====================================================================
    //  Поиск HID-устройства
    // =====================================================================
    internal static class HidEnumerator
    {
        private static readonly Guid HidInterfaceGuid = new Guid("4d1e55b2-f16f-11cf-88cb-001111000030");

        // Возвращает пути HID-интерфейсов Attack Shark, лучший кандидат первым.
        public static List<string> FindCandidates()
        {
            List<string> result = new List<string>();
            try
            {
                Guid guid = HidInterfaceGuid;
                uint length;
                int status = Native.CM_Get_Device_Interface_List_SizeW(
                    out length, ref guid, null, Native.CM_GET_DEVICE_INTERFACE_LIST_PRESENT);
                if (status != 0 || length < 2)
                    return result;

                char[] buffer = new char[length];
                status = Native.CM_Get_Device_Interface_ListW(ref guid, null, buffer, length,
                    Native.CM_GET_DEVICE_INTERFACE_LIST_PRESENT);
                if (status != 0)
                    return result;

                string all = new string(buffer);
                string[] parts = all.Split(new char[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string path in parts)
                {
                    string upper = path.ToUpperInvariant();
                    if (upper.IndexOf("VID_1D57", StringComparison.Ordinal) < 0)
                        continue;
                    if (upper.IndexOf("PID_FA60", StringComparison.Ordinal) < 0 &&
                        upper.IndexOf("PID_FA61", StringComparison.Ordinal) < 0)
                        continue;
                    result.Add(path);
                }
                result.Sort(delegate(string a, string b) { return Score(b).CompareTo(Score(a)); });
            }
            catch (Exception ex)
            {
                Log.Write("FindCandidates: " + ex.Message);
            }
            return result;
        }

        private static int Score(string path)
        {
            string upper = path.ToUpperInvariant();
            int score = 0;
            if (upper.IndexOf("PID_FA60", StringComparison.Ordinal) >= 0) score += 10; // беспроводной донгл
            if (upper.IndexOf("MI_02", StringComparison.Ordinal) >= 0) score += 5;    // нужный интерфейс
            if (upper.IndexOf("COL03", StringComparison.Ordinal) >= 0) score += 3;    // vendor-коллекция
            return score;
        }
    }

    // =====================================================================
    //  Открытое HID-устройство (только чтение, overlapped I/O)
    // =====================================================================
    internal sealed class HidDevice : IDisposable
    {
        private IntPtr _handle;
        private IntPtr _event;
        private Native.OVERLAPPED _overlapped;
        private bool _pending;
        private bool _disposed;

        public readonly byte[] Buffer;
        public readonly string Path;

        private HidDevice(IntPtr handle, IntPtr evt, byte[] buffer, string path)
        {
            _handle = handle;
            _event = evt;
            Buffer = buffer;
            Path = path;
        }

        public static HidDevice Open(string path)
        {
            IntPtr handle = Native.CreateFileW(path, Native.GENERIC_READ,
                Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING,
                Native.FILE_FLAG_OVERLAPPED, IntPtr.Zero);
            if (handle == IntPtr.Zero || handle == new IntPtr(-1))
                return null;

            int reportLength = 0;
            IntPtr preparsed = IntPtr.Zero;
            try
            {
                if (!Native.HidD_GetPreparsedData(handle, out preparsed))
                {
                    Native.CloseHandle(handle);
                    return null;
                }
                IntPtr caps = Marshal.AllocHGlobal(512);
                try
                {
                    if (Native.HidP_GetCaps(preparsed, caps) == Native.HIDP_STATUS_SUCCESS)
                        reportLength = (ushort)Marshal.ReadInt16(caps, 4); // InputReportByteLength
                }
                finally
                {
                    Marshal.FreeHGlobal(caps);
                }
            }
            finally
            {
                if (preparsed != IntPtr.Zero)
                    Native.HidD_FreePreparsedData(preparsed);
            }

            if (reportLength < 5 || reportLength > 512)
            {
                Native.CloseHandle(handle);
                return null;
            }

            IntPtr evt = Native.CreateEventW(IntPtr.Zero, true, false, IntPtr.Zero);
            if (evt == IntPtr.Zero)
            {
                Native.CloseHandle(handle);
                return null;
            }

            byte[] buffer = new byte[Math.Max(reportLength, 8)];
            return new HidDevice(handle, evt, buffer, path);
        }

        // Возвращает: >0 — число байт в Buffer, 0 — таймаут (чтение продолжается), -1 — ошибка.
        public int Read(int timeoutMs, out int error)
        {
            error = 0;
            if (!_pending)
            {
                Native.ResetEvent(_event);
                _overlapped = new Native.OVERLAPPED();
                _overlapped.hEvent = _event;

                bool ok = Native.ReadFile(_handle, Buffer, Buffer.Length, IntPtr.Zero, ref _overlapped);
                if (ok)
                {
                    int done;
                    if (Native.GetOverlappedResult(_handle, ref _overlapped, out done, false))
                        return done;
                    error = Marshal.GetLastWin32Error();
                    return -1;
                }

                int code = Marshal.GetLastWin32Error();
                if (code != Native.ERROR_IO_PENDING)
                {
                    error = code;
                    return -1;
                }
                _pending = true;
            }

            uint wait = Native.WaitForSingleObject(_event, (uint)timeoutMs);
            if (wait != Native.WAIT_OBJECT_0)
                return 0;

            int transferred;
            bool completed = Native.GetOverlappedResult(_handle, ref _overlapped, out transferred, false);
            _pending = false;
            if (!completed)
            {
                error = Marshal.GetLastWin32Error();
                return -1;
            }
            return transferred;
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;

            try
            {
                if (_pending)
                {
                    Native.CancelIoEx(_handle, IntPtr.Zero);
                    int transferred;
                    Native.GetOverlappedResult(_handle, ref _overlapped, out transferred, true);
                    _pending = false;
                }
            }
            catch
            {
            }

            if (_event != IntPtr.Zero)
            {
                Native.CloseHandle(_event);
                _event = IntPtr.Zero;
            }
            if (_handle != IntPtr.Zero)
            {
                Native.CloseHandle(_handle);
                _handle = IntPtr.Zero;
            }
        }
    }

    // =====================================================================
    //  Разбор пакета телеметрии: 03 10 40 <flags> <charge>
    // =====================================================================
    internal static class Packet
    {
        public static bool TryParse(byte[] data, int length, out int percent, out bool charging,
            out string chargeText)
        {
            percent = -1;
            charging = false;
            chargeText = string.Empty;

            if (data == null || length < 5)
                return false;
            if (data[0] != 0x03)              // Report ID
                return false;
            if (data[1] == 0x00)              // ID устройства
                return false;
            if (data[2] != 0x40 && data[2] != 0x41) // пакет телеметрии
                return false;

            byte flags = data[3];
            charging = flags == 0x02 || flags == 0x03 || flags == 0x80;
            if (flags == 0x02) chargeText = "зарядка (кабель)";
            else if (flags == 0x03) chargeText = "зарядка";
            else if (flags == 0x80) chargeText = "зарядка (док)";
            else chargeText = "разряд";

            // При зарядке мышь присылает постоянное 0x0A вместо реального уровня
            // (проверено: 4 минуты зарядки — 121 пакет, байт не изменился),
            // поэтому уровень в этот момент считается неизвестным.
            if (charging)
            {
                percent = -1;
                return true;
            }

            int raw = data[4];
            // Мышь отдаёт десятые доли (0..10) либо сразу проценты (0..100).
            percent = raw <= 10 ? Math.Min(raw * 10, 100) : Math.Min(raw, 100);
            return true;
        }
    }

    // =====================================================================
    //  Общее состояние (пишет поток HID, читает UI-таймер)
    // =====================================================================
    internal sealed class MouseState
    {
        private readonly object _sync = new object();
        private int _percent = -1;
        private bool _charging;
        private string _chargeText = string.Empty;
        private DateTime _lastPacket = DateTime.MinValue;
        private bool _hasData;
        private bool _hasLink;

        public void Set(int percent, bool charging, string chargeText, DateTime when)
        {
            lock (_sync)
            {
                // percent < 0 — уровень неизвестен (идёт зарядка): сохраняем последний известный.
                if (percent >= 0)
                    _percent = percent;
                _charging = charging;
                _chargeText = chargeText;
                _lastPacket = when;
                _hasData = true;
            }
        }

        // false — донгл физически отсутствует (выдернут / не найден)
        public void SetLink(bool value)
        {
            lock (_sync)
            {
                _hasLink = value;
            }
        }

        public void Snapshot(out int percent, out bool charging, out string chargeText,
            out DateTime lastPacket, out bool hasData, out bool hasLink)
        {
            lock (_sync)
            {
                percent = _percent;
                charging = _charging;
                chargeText = _chargeText;
                lastPacket = _lastPacket;
                hasData = _hasData;
                hasLink = _hasLink;
            }
        }
    }

    // =====================================================================
    //  Рисование иконки
    // =====================================================================
    internal enum IconGlyph
    {
        None,
        Text,
        MouseCharging,
        NoData
    }

    internal static class IconFactory
    {
        private const string FinResource = "AttackSharkTray.fin.png";
        private static Bitmap _fin;

        public static Icon Create(int size, string text, Color gaugeColor, IconGlyph glyph)
        {
            using (Bitmap bitmap = CreateBitmap(size, text, gaugeColor, glyph))
            {
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(handle))
                        return (Icon)temp.Clone();
                }
                finally
                {
                    Native.DestroyIcon(handle);
                }
            }
        }

        // Отдельно от Icon — чтобы можно было рисовать значки для документации
        // и проверок без потери альфа-канала (Icon.ToBitmap его теряет).
        internal static Bitmap CreateBitmap(int size, string text, Color gaugeColor, IconGlyph glyph)
        {
            Bitmap bitmap = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                // Плавник Attack Shark — как иконка программы-драйвера.
                // Уменьшен и прижат к верхнему краю, чтобы освободить место батарейке.
                Bitmap fin = LoadFin();
                if (fin != null)
                {
                    float finSize = size * 0.75f;
                    g.DrawImage(fin, new RectangleF((size - finSize) / 2f, -size * 0.01f,
                        finSize, finSize));
                }

                // Индикатор заряда — горизонтальная батарейка во всю ширину,
                // прижатая к низу иконки, поверх плавника. Без цифр.
                int level = 0;
                if (!string.IsNullOrEmpty(text))
                    int.TryParse(text, out level);

                if (glyph == IconGlyph.MouseCharging)
                    DrawChargeBolt(g, size);
                else
                    DrawBattery(g, size, level, glyph == IconGlyph.NoData, gaugeColor);
            }
            return bitmap;
        }

        private static GraphicsPath RoundedRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        // Плавник встроен в exe ресурсом (fin.png), поэтому рядом с программой
        // никаких дополнительных файлов не нужно.
        private static Bitmap LoadFin()
        {
            if (_fin == null)
            {
                try
                {
                    using (Stream stream = Assembly.GetExecutingAssembly()
                        .GetManifestResourceStream(FinResource))
                    {
                        if (stream != null)
                        {
                            using (Bitmap temp = new Bitmap(stream))
                                _fin = new Bitmap(temp);
                        }
                    }
                }
                catch
                {
                    _fin = null;
                }
            }
            return _fin;
        }

        // Горизонтальная батарейка во всю ширину, прижата к низу.
        // Ступени шкалы: 100 % — полная; 70–90 % — 3/4; 40–60 % — 1/2;
        // 20–30 % — 1/2; 10 % — полная красная; 0 % — пусто.
        // При 30 % и ниже шкала красная, при 40 % и выше — белая.
        // Нет данных — полная серая шкала.
        private static void DrawBattery(Graphics g, int size, int level, bool noData, Color gaugeColor)
        {
            float s = size;

            RectangleF body = new RectangleF(s * 0.02f, s * 0.555f, s * 0.86f, s * 0.425f);
            RectangleF nub = new RectangleF(s * 0.885f, s * 0.70f, s * 0.095f, s * 0.125f);

            Color border = noData
                ? Color.FromArgb(0x8C, 0x91, 0x99)
                : Color.FromArgb(0xD8, 0xD8, 0xD8);
            Color track = Color.FromArgb(0x14, 0x14, 0x14);

            using (GraphicsPath path = RoundedRect(body, s * 0.06f))
            {
                using (SolidBrush brush = new SolidBrush(track))
                    g.FillPath(brush, path);
                using (Pen pen = new Pen(border, Math.Max(0.5f, s * 0.035f)))
                    g.DrawPath(pen, path);
            }

            using (GraphicsPath path = RoundedRect(nub, s * 0.02f))
            {
                using (SolidBrush brush = new SolidBrush(noData
                    ? Color.FromArgb(0x8C, 0x91, 0x99) : track))
                    g.FillPath(brush, path);
                using (Pen pen = new Pen(border, Math.Max(0.4f, s * 0.03f)))
                    g.DrawPath(pen, path);
            }

            float inset = s * 0.04f;
            float innerWidth = body.Width - inset * 2f;
            float innerHeight = body.Height - inset * 2f;
            RectangleF inner = new RectangleF(body.X + inset, body.Y + inset,
                innerWidth, innerHeight);

            if (noData)
            {
                using (GraphicsPath path = RoundedRect(inner, s * 0.025f))
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(0x8C, 0x91, 0x99)))
                    g.FillPath(brush, path);
                return;
            }

            int filled = level;
            if (filled < 0)
                filled = 0;
            if (filled > 10)
                filled = 10;

            float fraction;
            switch (filled)
            {
                case 10: fraction = 1f; break;
                case 9:
                case 8:
                case 7: fraction = 3f / 4f; break;
                case 6:
                case 5:
                case 4: fraction = 1f / 2f; break;
                case 3:
                case 2: fraction = 1f / 2f; break;
                case 1: fraction = 1f; break;
                default: fraction = 0f; break;
            }

            if (fraction <= 0f)
                return;

            float barWidth = innerWidth * fraction;
            RectangleF bar = new RectangleF(inner.X, inner.Y, barWidth, innerHeight);
            using (GraphicsPath path = RoundedRect(bar, s * 0.02f))
            using (SolidBrush brush = new SolidBrush(gaugeColor))
                g.FillPath(brush, path);
        }

        // Горизонтальная молния внизу: белая с тёмным контуром,
        // не закрывает плавник и читается на нём.
        private static void DrawChargeBolt(Graphics g, int size)
        {
            float s = size;
            float x0 = s * 0.06f, y0 = s * 0.54f;
            float w = s * 0.88f, h = s * 0.42f;

            float[] xs = { 0.98f, 0.48f, 0.48f, 0.02f, 0.56f, 0.56f };
            float[] ys = { 0.62f, 0.12f, 0.40f, 0.28f, 0.88f, 0.58f };

            PointF[] bolt = new PointF[6];
            for (int i = 0; i < bolt.Length; i++)
                bolt[i] = new PointF(x0 + xs[i] * w, y0 + ys[i] * h);

            using (Pen pen = new Pen(Color.FromArgb(0x1A, 0x1A, 0x1A), Math.Max(1f, s * 0.065f)))
            {
                pen.LineJoin = LineJoin.Round;
                g.DrawPolygon(pen, bolt);
            }

            using (SolidBrush brush = new SolidBrush(Color.FromArgb(0xF7, 0xF7, 0xF7)))
                g.FillPolygon(brush, bolt);
        }
    }

    // =====================================================================
    //  Приложение
    // =====================================================================
    internal sealed class TrayContext : ApplicationContext
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValue = "AttackSharkTray";
        private const string SettingsKey = @"Software\AttackSharkTray";
        private const double StaleMinutes = 10.0;

        private readonly NotifyIcon _notifyIcon;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _headerItem;
        private readonly ToolStripMenuItem _autoStartItem;
        private readonly ToolStripMenuItem _alertItem;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly MouseState _state = new MouseState();
        private readonly Thread _worker;
        private readonly int _iconSize;

        private volatile bool _stop;
        private volatile bool _reconnectRequested;
        private bool _exiting;

        private Icon _currentIcon;
        private Icon _retiredIcon;
        private int _lastKey = int.MinValue;
        private string _lastTip;
        private string _lastHeader;
        private bool _lowAlerted;
        private bool _welcomeShown;
        private bool _lowAlertEnabled;
        private DateTime _lastPresenceCheck = DateTime.MinValue;

        public TrayContext()
        {
            _iconSize = Math.Max(16, Native.GetSystemMetrics(Native.SM_CXSMICON));
            _lowAlertEnabled = ReadDword(SettingsKey, "LowBatteryAlert", 1) != 0;

            _headerItem = new ToolStripMenuItem("Attack Shark R1 — поиск устройства…");
            _headerItem.Enabled = false;

            ToolStripMenuItem refreshItem = new ToolStripMenuItem("Обновить");
            refreshItem.Click += delegate { _reconnectRequested = true; };

            _autoStartItem = new ToolStripMenuItem("Запускать с Windows");
            _autoStartItem.Click += OnAutoStartClick;

            _alertItem = new ToolStripMenuItem("Предупреждать о низком заряде (20%)");
            _alertItem.Click += OnAlertClick;

            ToolStripMenuItem folderItem = new ToolStripMenuItem("Открыть папку программы");
            folderItem.Click += delegate
            {
                try
                {
                    Process.Start("explorer.exe",
                        "\"" + AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\') + "\"");
                }
                catch
                {
                }
            };

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Выход");
            exitItem.Click += delegate { ExitApp(); };

            _menu = new ContextMenuStrip();
            _menu.Items.Add(_headerItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(refreshItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_autoStartItem);
            _menu.Items.Add(_alertItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(folderItem);
            _menu.Items.Add(exitItem);
            _menu.Opening += OnMenuOpening;

            _notifyIcon = new NotifyIcon();
            _notifyIcon.ContextMenuStrip = _menu;
            _notifyIcon.DoubleClick += OnIconDoubleClick;
            _notifyIcon.Visible = true;

            RefreshDisplay(true);

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 500;
            _timer.Tick += OnTick;
            _timer.Start();

            _worker = new Thread(WorkerLoop);
            _worker.IsBackground = true;
            _worker.Name = "AttackSharkHid";
            _worker.Start();
        }

        // ----------------------------------------------------------------
        //  Поток чтения HID
        // ----------------------------------------------------------------
        private void WorkerLoop()
        {
            Log.Write("start, pid=" + Process.GetCurrentProcess().Id);
            while (!_stop)
            {
                DateTime cycleStart = DateTime.UtcNow;
                try
                {
                    ConnectAndRead();
                }
                catch (Exception ex)
                {
                    Log.Write("worker: " + ex);
                }

                if (_stop)
                    break;

                // Страховка от «горячего» цикла переподключений.
                double elapsed = (DateTime.UtcNow - cycleStart).TotalMilliseconds;
                if (elapsed < 1000.0)
                    SleepInterruptible(1000 - (int)elapsed);
            }
            Log.Write("stop");
        }

        private bool ConnectAndRead()
        {
            _reconnectRequested = false;

            List<string> paths = HidEnumerator.FindCandidates();
            if (paths.Count == 0)
            {
                _state.SetLink(false);
                return false;
            }

            bool openedAny = false;
            for (int i = 0; i < paths.Count; i++)
            {
                if (_stop)
                    return true;

                HidDevice device = HidDevice.Open(paths[i]);
                if (device == null)
                    continue;

                openedAny = true;
                _state.SetLink(true);
                LogOpen(paths[i]);
                if (Pump(device, 2500))
                    return true;

                // Данных нет — возможно, мышь спит. Держим этот интерфейс и ждём пробуждения.
                HidDevice waiting = HidDevice.Open(paths[i]);
                if (waiting == null)
                    return false;
                Pump(waiting, -1);
                return true;
            }

            if (!openedAny)
                _state.SetLink(false);
            return false;
        }

        private string _lastOpenLogged;
        private DateTime _lastOpenLoggedAt;

        private void LogOpen(string path)
        {
            DateTime now = DateTime.UtcNow;
            if (path == _lastOpenLogged && (now - _lastOpenLoggedAt).TotalSeconds < 60)
                return;
            _lastOpenLogged = path;
            _lastOpenLoggedAt = now;
            Log.Write("open " + path);
        }

        // Читает пакеты, пока устройство не отвалится / не попросят переподключиться.
        // handshakeMs < 0 — ждать без ограничения (мышь может спать).
        private bool Pump(HidDevice device, int handshakeMs)
        {
            DateTime started = DateTime.UtcNow;
            DateTime lastValid = DateTime.MinValue;

            try
            {
                while (!_stop && !_reconnectRequested)
                {
                    int error;
                    int received = device.Read(500, out error);

                    if (received < 0)
                    {
                        Log.Write("read error " + error + " (" + device.Path + ")");
                        _state.SetLink(false);
                        break;
                    }

                    if (received > 0)
                    {
                        int percent;
                        bool charging;
                        string chargeText;
                        if (Packet.TryParse(device.Buffer, received, out percent, out charging, out chargeText))
                        {
                            _state.Set(percent, charging, chargeText, DateTime.UtcNow);
                            lastValid = DateTime.UtcNow;
                        }
                        continue;
                    }

                    // таймаут чтения
                    if (lastValid == DateTime.MinValue)
                    {
                        if (handshakeMs >= 0 &&
                            (DateTime.UtcNow - started).TotalMilliseconds > handshakeMs)
                            break;
                    }
                    else if ((DateTime.UtcNow - lastValid).TotalMinutes >= StaleMinutes)
                    {
                        Log.Write("no data for " + StaleMinutes + " min, reconnecting");
                        break;
                    }
                }
            }
            finally
            {
                device.Dispose();
            }

            return lastValid != DateTime.MinValue;
        }

        private void SleepInterruptible(int milliseconds)
        {
            int left = milliseconds;
            while (left > 0 && !_stop)
            {
                int slice = Math.Min(left, 100);
                Thread.Sleep(slice);
                left -= slice;
            }
        }

        // ----------------------------------------------------------------
        //  Интерфейс
        // ----------------------------------------------------------------
        private void OnTick(object sender, EventArgs e)
        {
            if (_exiting)
                return;

            // Раз в 5 секунд проверяем, что донгл физически на месте: если его выдернули,
            // значок должен посереть сразу, а не через 10 минут (10 минут — порог для спящей мыши).
            DateTime now = DateTime.UtcNow;
            if ((now - _lastPresenceCheck).TotalSeconds >= 5.0)
            {
                _lastPresenceCheck = now;
                bool present = HidEnumerator.FindCandidates().Count > 0;
                _state.SetLink(present);
                if (!present)
                    _reconnectRequested = true;
            }

            RefreshDisplay(false);
        }

        private void RefreshDisplay(bool force)
        {
            int percent;
            bool charging;
            string chargeText;
            DateTime lastPacket;
            bool hasData;
            bool hasLink;
            _state.Snapshot(out percent, out charging, out chargeText, out lastPacket, out hasData,
                out hasLink);

            bool stale = hasData && (DateTime.UtcNow - lastPacket).TotalMinutes >= StaleMinutes;
            bool unknown = !hasData;
            bool levelKnown = percent >= 0;

            // Мышь отдаёт заряд десятыми долями, поэтому на значке показываем
            // уровень 0..10 (9 = 90 %); DrawBattery переводит его в ступени шкалы.
            // Точный процент остаётся в подсказке и меню.
            int level = 0;
            if (levelKnown)
            {
                level = (percent + 5) / 10;
                if (level < 0)
                    level = 0;
                if (level > 10)
                    level = 10;
            }

            int key;
            string iconText;
            Color gaugeColor;
            string tip;
            string header;
            IconGlyph glyph = IconGlyph.Text;

            if (unknown)
            {
                key = -2;
                iconText = null;
                glyph = IconGlyph.NoData;
                gaugeColor = Color.FromArgb(0x8C, 0x91, 0x99);
                tip = hasLink ? "Attack Shark R1: ожидание данных…" : "Attack Shark R1: донгл не найден";
                header = "Attack Shark R1 — " + (hasLink ? "ожидание данных…" : "донгл не найден");
            }
            else if (!hasLink || stale)
            {
                key = -1000 - level;
                iconText = null;
                glyph = IconGlyph.NoData;
                gaugeColor = Color.FromArgb(0x8C, 0x91, 0x99);
                tip = levelKnown
                    ? "Attack Shark R1: нет связи · последнее " + percent + "%"
                    : "Attack Shark R1: нет связи";
                header = levelKnown
                    ? "Attack Shark R1 — нет связи (последнее " + percent + "%)"
                    : "Attack Shark R1 — нет связи";
            }
            else if (charging)
            {
                // При зарядке мышь не передаёт уровень, поэтому на значке —
                // молния, а не шкала заряда.
                key = 20000 + level;
                iconText = levelKnown ? level.ToString() : null;
                glyph = IconGlyph.MouseCharging;
                gaugeColor = Color.FromArgb(0x8C, 0x91, 0x99);
                tip = levelKnown
                    ? "Attack Shark R1: зарядка · было " + percent + "%"
                    : "Attack Shark R1: зарядка · уровень не передаётся";
                header = levelKnown
                    ? "Attack Shark R1 — зарядка (было " + percent + "%)"
                    : "Attack Shark R1 — зарядка";
            }
            else
            {
                // В ключ входит не только уровень, но и цвет: при 30 % и ниже
                // шкала красная, поэтому переход 31 % → 30 % должен перерисовать значок.
                key = level * 2 + (percent <= 30 ? 1 : 0);
                iconText = level.ToString();
                gaugeColor = GaugeColor(percent);
                tip = "Attack Shark R1: " + percent + "% · " + chargeText;
                header = "Attack Shark R1 — " + percent + "% · " + chargeText;
            }

            if (force || key != _lastKey)
            {
                _lastKey = key;
                SetIcon(iconText, gaugeColor, glyph);
            }

            if (force || tip != _lastTip)
            {
                _lastTip = tip;
                _notifyIcon.Text = Trim(tip, 63);
            }

            if (force || header != _lastHeader)
            {
                _lastHeader = header;
                _headerItem.Text = header;
            }

            if (!unknown && hasLink && !stale)
            {
                if (!_welcomeShown)
                {
                    _welcomeShown = true;
                    ShowBalloon("Мышь подключена",
                        levelKnown ? "Заряд: " + percent + "%" : "Идёт зарядка",
                        ToolTipIcon.Info);
                }

                if (charging || (levelKnown && percent > 25))
                    _lowAlerted = false;

                if (_lowAlertEnabled && !charging && levelKnown && percent <= 20 && !_lowAlerted)
                {
                    _lowAlerted = true;
                    ShowBalloon("Низкий заряд мыши",
                        percent + "% — пора подключить кабель.", ToolTipIcon.Warning);
                }
            }
        }

        private static Color GaugeColor(int percent)
        {
            if (percent <= 30)
                return Color.FromArgb(0xFF, 0x3B, 0x30); // красный
            return Color.FromArgb(0xFF, 0xFF, 0xFF);     // белый
        }

        private void SetIcon(string text, Color gaugeColor, IconGlyph glyph)
        {
            Icon next = IconFactory.Create(_iconSize, text, gaugeColor, glyph);
            Icon previous = _currentIcon;
            _currentIcon = next;
            _notifyIcon.Icon = next;

            if (_retiredIcon != null)
                _retiredIcon.Dispose();
            _retiredIcon = previous;
        }

        private void ShowBalloon(string title, string text, ToolTipIcon icon)
        {
            try
            {
                _notifyIcon.ShowBalloonTip(8000, title, text, icon);
            }
            catch
            {
            }
        }

        private void OnIconDoubleClick(object sender, EventArgs e)
        {
            int percent;
            bool charging;
            string chargeText;
            DateTime lastPacket;
            bool hasData;
            bool hasLink;
            _state.Snapshot(out percent, out charging, out chargeText, out lastPacket, out hasData,
                out hasLink);

            if (!hasData)
                ShowBalloon("Attack Shark R1", "Устройство не найдено. Проверьте донгл.", ToolTipIcon.Info);
            else if (!hasLink)
                ShowBalloon("Attack Shark R1",
                    "Донгл отключён. Последнее значение: " + percent + "%", ToolTipIcon.Info);
            else if ((DateTime.UtcNow - lastPacket).TotalMinutes >= StaleMinutes)
                ShowBalloon("Attack Shark R1",
                    "Нет связи. Последнее значение: " + percent + "%", ToolTipIcon.Info);
            else if (percent < 0)
                ShowBalloon("Attack Shark R1",
                    "Идёт зарядка. Во время зарядки мышь не передаёт уровень.",
                    ToolTipIcon.None);
            else
                ShowBalloon("Attack Shark R1",
                    percent + "% · " + chargeText + "\nОбновлено: " +
                    lastPacket.ToLocalTime().ToString("HH:mm:ss"), ToolTipIcon.None);
        }

        private void OnMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _autoStartItem.Checked = IsAutoStartEnabled();
            _alertItem.Checked = _lowAlertEnabled;
        }

        private void OnAutoStartClick(object sender, EventArgs e)
        {
            bool enable = !IsAutoStartEnabled();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (key == null)
                        return;
                    if (enable)
                        key.SetValue(RunValue, "\"" + Application.ExecutablePath + "\"");
                    else
                        key.DeleteValue(RunValue, false);
                }
                _autoStartItem.Checked = enable;
            }
            catch (Exception ex)
            {
                Log.Write("autostart: " + ex.Message);
                ShowBalloon("Attack Shark R1", "Не удалось изменить автозапуск.", ToolTipIcon.Warning);
            }
        }

        private void OnAlertClick(object sender, EventArgs e)
        {
            _lowAlertEnabled = !_lowAlertEnabled;
            _alertItem.Checked = _lowAlertEnabled;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsKey))
                {
                    if (key != null)
                        key.SetValue("LowBatteryAlert", _lowAlertEnabled ? 1 : 0, RegistryValueKind.DWord);
                }
            }
            catch (Exception ex)
            {
                Log.Write("settings: " + ex.Message);
            }
            if (_lowAlertEnabled)
                _lowAlerted = false;
        }

        private static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key != null && key.GetValue(RunValue) != null;
            }
            catch
            {
                return false;
            }
        }

        private static int ReadDword(string path, string name, int fallback)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(path))
                {
                    if (key == null)
                        return fallback;
                    object value = key.GetValue(name);
                    if (value is int)
                        return (int)value;
                }
            }
            catch
            {
            }
            return fallback;
        }

        private static string Trim(string text, int max)
        {
            if (text == null)
                return string.Empty;
            return text.Length <= max ? text : text.Substring(0, max);
        }

        private void ExitApp()
        {
            if (_exiting)
                return;
            _exiting = true;
            _stop = true;
            _timer.Stop();

            _notifyIcon.Visible = false;
            try
            {
                _worker.Join(1500);
            }
            catch
            {
            }

            _notifyIcon.Dispose();
            _menu.Dispose();
            if (_currentIcon != null)
            {
                _currentIcon.Dispose();
                _currentIcon = null;
            }
            if (_retiredIcon != null)
            {
                _retiredIcon.Dispose();
                _retiredIcon = null;
            }

            ExitThread();
        }
    }

    // =====================================================================
    //  Точка входа
    // =====================================================================
    internal static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        private static void Main()
        {
            bool created;
            _mutex = new Mutex(true, "AttackSharkTray_SingleInstance", out created);
            if (!created)
            {
                MessageBox.Show("Attack Shark Tray уже запущен — ищите иконку в области уведомлений.",
                    "Attack Shark Tray", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                Native.SetProcessDPIAware();
            }
            catch
            {
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new TrayContext());

            GC.KeepAlive(_mutex);
        }
    }
}
