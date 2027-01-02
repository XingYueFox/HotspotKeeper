using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("HotspotKeeper")]
[assembly: AssemblyDescription("Lightweight Windows Mobile Hotspot keeper in the system tray")]
[assembly: AssemblyCompany("XingYueFox")]
[assembly: AssemblyProduct("HotspotKeeper")]
[assembly: AssemblyCopyright("Copyright (c) 2026 XingYueFox. Licensed under Apache-2.0.")]
[assembly: AssemblyVersion("0.9.1.0")]
[assembly: AssemblyFileVersion("0.9.1.0")]

namespace HotspotKeeper
{
    /// <summary>Win11 风格菜单主题：跟随系统深浅色、圆角选中高亮、原生 DWM 窗口圆角（Win10 安全回退为直角）。</summary>
    internal static class MenuThemeHelper
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

        public static bool IsDarkMode()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val != null) return Convert.ToInt32(val) == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool ApplyWindowTheme(IntPtr hwnd, bool dark)
        {
            if (hwnd == IntPtr.Zero) return false;
            bool rounded = false;
            try
            {
                // DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2（仅 Win11 支持，Win10 返回非 0 忽略）
                int pref = 2;
                rounded = DwmSetWindowAttribute(hwnd, 33, ref pref, 4) == 0;
                // DWMWA_USE_IMMERSIVE_DARK_MODE = 20（让 DWM 外框颜色匹配深浅色主题）
                int darkAttr = dark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, 20, ref darkAttr, 4);
            }
            catch { }
            return rounded;
        }
    }

    internal sealed class MenuThemeRenderer : ToolStripRenderer
    {
        private bool _dark;
        private Color _bg, _border, _text, _textDisabled, _hoverBg, _pressedBg, _separator, _accent;
        private readonly HashSet<IntPtr> _roundedHandles = new HashSet<IntPtr>();

        public bool Dark { get { return _dark; } }

        public MenuThemeRenderer(bool dark)
        {
            _dark = dark;
            ApplyColors();
        }

        public void SetDark(bool dark)
        {
            _dark = dark;
            ApplyColors();
        }

        public void MarkRounded(IntPtr hwnd, bool rounded)
        {
            lock (_roundedHandles)
            {
                if (rounded) _roundedHandles.Add(hwnd);
                else _roundedHandles.Remove(hwnd);
            }
        }

        private void ApplyColors()
        {
            if (_dark)
            {
                _bg = Color.FromArgb(0x20, 0x20, 0x20);          // #202020 Win11 深色浮出层
                _border = Color.FromArgb(0x40, 0x40, 0x40);
                _text = Color.FromArgb(0xF3, 0xF3, 0xF3);
                _textDisabled = Color.FromArgb(0x85, 0x85, 0x85);
                _hoverBg = Color.FromArgb(0x38, 0x38, 0x38);
                _pressedBg = Color.FromArgb(0x48, 0x48, 0x48);
                _separator = Color.FromArgb(0x48, 0x48, 0x48);
                _accent = Color.FromArgb(0x4C, 0xC2, 0xFF);
            }
            else
            {
                _bg = Color.FromArgb(0xF9, 0xF9, 0xF9);          // #F9F9F9 Win11 浅色浮出层
                _border = Color.FromArgb(0xD8, 0xD8, 0xD8);
                _text = Color.FromArgb(0x1A, 0x1A, 0x1A);
                _textDisabled = Color.FromArgb(0x88, 0x88, 0x88);
                _hoverBg = Color.FromArgb(0xE8, 0xE8, 0xE8);
                _pressedBg = Color.FromArgb(0xDC, 0xDC, 0xDC);
                _separator = Color.FromArgb(0xDC, 0xDC, 0xDC);
                _accent = Color.FromArgb(0x00, 0x67, 0xC0);
            }
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(_bg))
                e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.ToolStrip.Size));
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            bool rounded = false;
            lock (_roundedHandles) rounded = _roundedHandles.Contains(e.ToolStrip.Handle);
            if (rounded) return; // DWM 原生圆角负责外框，不再画直角边框
            using (Pen p = new Pen(_border, 1f))
                e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(_bg))
                e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Enabled) return;
            bool highlight = e.Item.Selected || e.Item.Pressed;
            if (!highlight) return;

            Color c = e.Item.Pressed ? _pressedBg : _hoverBg;
            Rectangle r = new Rectangle(3, 1, e.Item.Width - 6, e.Item.Height - 2);
            SmoothingMode old = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = RoundedRect(r, 4))
            using (SolidBrush b = new SolidBrush(c))
                e.Graphics.FillPath(b, path);
            e.Graphics.SmoothingMode = old;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            Color color = !e.Item.Enabled ? _textDisabled : _text;
            TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            if (e.Item.RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.RightToLeft;
            TextRenderer.DrawText(e.Graphics, e.Text, e.Item.Font, e.TextRectangle, color, flags);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            ToolStripMenuItem mi = e.Item as ToolStripMenuItem;
            if (mi == null || !mi.Checked) return;

            int gutter = Math.Max(24, e.Item.ContentRectangle.X);
            int box = 14;
            int x = (gutter - box) / 2;
            int y = (e.Item.Height - box) / 2;

            SmoothingMode old = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(mi.Enabled ? _accent : _textDisabled, 1.8f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                PointF[] pts = new PointF[]
                {
                    new PointF(x + 2f, y + 7.5f),
                    new PointF(x + 5.8f, y + 11f),
                    new PointF(x + 12f, y + 3f)
                };
                e.Graphics.DrawLines(p, pts);
            }
            e.Graphics.SmoothingMode = old;
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            Color c = e.Item.Enabled ? _text : _textDisabled;
            float cx = e.ArrowRectangle.X + e.ArrowRectangle.Width / 2f;
            float cy = e.ArrowRectangle.Y + e.ArrowRectangle.Height / 2f;
            SmoothingMode old = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(c, 1.5f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                e.Graphics.DrawLines(p, new PointF[]
                {
                    new PointF(cx - 2.5f, cy - 4.5f),
                    new PointF(cx + 2f, cy),
                    new PointF(cx - 2.5f, cy + 4.5f)
                });
            }
            e.Graphics.SmoothingMode = old;
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            SmoothingMode old = e.Graphics.SmoothingMode;
            e.Graphics.SmoothingMode = SmoothingMode.None;
            using (Pen p = new Pen(_separator, 1f))
                e.Graphics.DrawLine(p, 34, e.Item.Height / 2, Math.Max(34, e.Item.Width - 12), e.Item.Height / 2);
            e.Graphics.SmoothingMode = old;
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d <= 0) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        private static void Main()
        {
            bool createdNew;
            _mutex = new Mutex(true, @"Local\HotspotKeeper.SingleInstance", out createdNew);
            if (!createdNew)
            {
                if (ModernDialog.ShowAlreadyRunning())
                {
                    try
                    {
                        using (EventWaitHandle ext = EventWaitHandle.OpenExisting(KeeperContext.ExternalEventName))
                            ext.Set();
                    }
                    catch { }
                }
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new KeeperContext());
            GC.KeepAlive(_mutex);
        }
    }

    /// <summary>使用系统原生 comctl32 v6 TaskDialog（资源管理器同款现代对话框），仅重复启动时调用一次。</summary>
    internal static class ModernDialog
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct TASKDIALOGCONFIG
        {
            public int cbSize;
            public IntPtr hwndParent;
            public IntPtr hInstance;
            public int dwFlags;
            public int dwCommonButtons;
            [MarshalAs(UnmanagedType.LPWStr)] public string pszWindowTitle;
            public IntPtr mainIcon;
            [MarshalAs(UnmanagedType.LPWStr)] public string pszMainInstruction;
            [MarshalAs(UnmanagedType.LPWStr)] public string pszContent;
            public uint cButtons;
            public IntPtr pButtons;
            public int nDefaultButton;
            public uint cRadioButtons;
            public IntPtr pRadioButtons;
            public int nDefaultRadioButton;
            [MarshalAs(UnmanagedType.LPWStr)] public string pszVerificationText;
            [MarshalAs(UnmanagedType.LPWStr)] public string pszExpandedInformation;
            [MarshalAs(UnmanagedType.LPWStr)] public string pszExpandedControlText;
            [MarshalAs(UnmanagedType.LPWStr)] public string pszCollapsedControlText;
            public IntPtr footerIcon;
            [MarshalAs(UnmanagedType.LPWStr)] public string pszFooter;
            public IntPtr pfCallback;
            public IntPtr lpCallbackData;
            public uint cxWidth;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct TASKDIALOG_BUTTON
        {
            public int nButtonID;
            [MarshalAs(UnmanagedType.LPWStr)] public string pszButtonText;
        }

        [DllImport("comctl32.dll", CharSet = CharSet.Unicode)]
        private static extern int TaskDialogIndirect(
            ref TASKDIALOGCONFIG pTaskConfig,
            out int pnButton,
            out int pnRadioButton,
            out int pfVerificationFlagChecked);

        public static bool ShowAlreadyRunning()
        {
            const int BtnOn = 1001, BtnClose = 1002;
            IntPtr buttonsPtr = IntPtr.Zero;
            try
            {
                TASKDIALOG_BUTTON[] buttons = new TASKDIALOG_BUTTON[]
                {
                    new TASKDIALOG_BUTTON { nButtonID = BtnOn, pszButtonText = Strings.T("menu.turnOn") },
                    new TASKDIALOG_BUTTON { nButtonID = BtnClose, pszButtonText = Strings.T("dlg.close") }
                };
                int itemSize = Marshal.SizeOf(typeof(TASKDIALOG_BUTTON));
                buttonsPtr = Marshal.AllocHGlobal(itemSize * buttons.Length);
                for (int i = 0; i < buttons.Length; i++)
                    Marshal.StructureToPtr(buttons[i], IntPtr.Add(buttonsPtr, i * itemSize), false);

                TASKDIALOGCONFIG cfg = new TASKDIALOGCONFIG();
                cfg.cbSize = Marshal.SizeOf(typeof(TASKDIALOGCONFIG));
                cfg.dwFlags = 0x0004; // TDF_ALLOW_DIALOG_CANCELLATION（支持 Esc 关闭）
                cfg.pszWindowTitle = Strings.T("app.title");
                cfg.mainIcon = new IntPtr(100); // TD_INFORMATION_ICON 系统蓝色信息图标
                cfg.pszMainInstruction = null;
                cfg.pszContent = Strings.T("msg.alreadyRunning");
                cfg.cButtons = (uint)buttons.Length;
                cfg.pButtons = buttonsPtr;
                cfg.nDefaultButton = BtnOn;

                int button, radio, verified;
                int hr = TaskDialogIndirect(ref cfg, out button, out radio, out verified);
                if (hr < 0)
                {
                    // 极少数系统异常时回退标准弹窗
                    MessageBox.Show(Strings.T("msg.alreadyRunning"), Strings.T("app.title"),
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return false;
                }
                return button == BtnOn;
            }
            catch
            {
                MessageBox.Show(Strings.T("msg.alreadyRunning"), Strings.T("app.title"),
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            finally
            {
                if (buttonsPtr != IntPtr.Zero)
                {
                    int itemSize = Marshal.SizeOf(typeof(TASKDIALOG_BUTTON));
                    for (int i = 0; i < 2; i++)
                        Marshal.DestroyStructure(IntPtr.Add(buttonsPtr, i * itemSize), typeof(TASKDIALOG_BUTTON));
                    Marshal.FreeHGlobal(buttonsPtr);
                }
            }
        }
    }

    /// <summary>热点状态查询结果：显示文本 + 是否确实处于 On（颜色判断不依赖文案）。</summary>
    internal sealed class HsStatus
    {
        public readonly string Text;
        public readonly bool On;
        public HsStatus(string text, bool on) { Text = text; On = on; }
    }

    /// <summary>内置多语言文案字典（零外部文件依赖）。</summary>
    internal static class Strings
    {
        public static string Lang = DetectSystemLang();

        public static readonly string[] Codes = new string[] { "zh-CN", "zh-TW", "ru", "en", "ja" };
        public static readonly string[] NativeNames = new string[] { "简体中文", "繁體中文", "Русский", "English", "日本語" };

        private static readonly Dictionary<string, Dictionary<string, string>> Dicts =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
        {
            {
                "zh-CN", new Dictionary<string, string>
                {
                    { "app.title", "热点守护" },
                    { "dlg.close", "关闭" },
                    { "msg.alreadyRunning", "HotspotKeeper 已在运行，请在系统托盘中查看。" },
                    { "menu.statusPrefix", "状态：" },
                    { "menu.auto", "自动保活" },
                    { "menu.turnOn", "立即打开热点" },
                    { "menu.turnOffPause", "关闭热点并暂停保活" },
                    { "menu.autostart", "开机自动启动" },
                    { "menu.language", "语言" },
                    { "menu.openLog", "打开日志文件夹" },
                    { "menu.exit", "退出" },
                    { "suffix.paused", "（保活已暂停）" },
                    { "suffix.guarding", " · 守护中" },
                    { "status.init", "正在初始化..." },
                    { "status.turningOn", "正在打开热点..." },
                    { "status.turningOff", "正在关闭热点..." },
                    { "status.errorPrefix", "异常：" },
                    { "hs.on", "已开启" },
                    { "hs.onClients", "已开启，已连接 {0} 台设备" },
                    { "hs.off", "已关闭" },
                    { "hs.noProfile", "未找到已连接的网络" },
                    { "hs.transition", "正在切换状态..." },
                    { "hs.stateOther", "状态: {0}" },
                    { "hs.unavailable", "不可用（{0}）" },
                    { "hs.wifiOff", "开启失败：WiFi 无线开关未打开" },
                    { "hs.startFailed", "开启未成功（{0}）" },
                    { "err.autostartFailed", "设置开机自启失败：" },
                }
            },
            {
                "zh-TW", new Dictionary<string, string>
                {
                    { "app.title", "熱點守護" },
                    { "dlg.close", "關閉" },
                    { "msg.alreadyRunning", "HotspotKeeper 已在執行，請在系統匣中查看。" },
                    { "menu.statusPrefix", "狀態：" },
                    { "menu.auto", "自動保持開啟" },
                    { "menu.turnOn", "立即開啟熱點" },
                    { "menu.turnOffPause", "關閉熱點並暫停自動保持" },
                    { "menu.autostart", "開機自動啟動" },
                    { "menu.language", "語言" },
                    { "menu.openLog", "開啟記錄檔資料夾" },
                    { "menu.exit", "結束" },
                    { "suffix.paused", "（自動保持已暫停）" },
                    { "suffix.guarding", " · 守護中" },
                    { "status.init", "正在初始化..." },
                    { "status.turningOn", "正在開啟熱點..." },
                    { "status.turningOff", "正在關閉熱點..." },
                    { "status.errorPrefix", "異常：" },
                    { "hs.on", "已開啟" },
                    { "hs.onClients", "已開啟，已連接 {0} 台裝置" },
                    { "hs.off", "已關閉" },
                    { "hs.noProfile", "找不到已連線的網路" },
                    { "hs.transition", "正在切換狀態..." },
                    { "hs.stateOther", "狀態: {0}" },
                    { "hs.unavailable", "無法使用（{0}）" },
                    { "hs.wifiOff", "開啟失敗：WiFi 無線開關未開啟" },
                    { "hs.startFailed", "開啟未成功（{0}）" },
                    { "err.autostartFailed", "設定開機自動啟動失敗：" },
                }
            },
            {
                "ru", new Dictionary<string, string>
                {
                    { "app.title", "Точка доступа" },
                    { "dlg.close", "Закрыть" },
                    { "msg.alreadyRunning", "HotspotKeeper уже запущен. Проверьте значок в области уведомлений." },
                    { "menu.statusPrefix", "Статус: " },
                    { "menu.auto", "Автоудержание" },
                    { "menu.turnOn", "Включить сейчас" },
                    { "menu.turnOffPause", "Выключить и приостановить" },
                    { "menu.autostart", "Запуск при входе" },
                    { "menu.language", "Язык" },
                    { "menu.openLog", "Открыть папку журнала" },
                    { "menu.exit", "Выход" },
                    { "suffix.paused", " (автоудержание пауза)" },
                    { "suffix.guarding", " · слежение" },
                    { "status.init", "Инициализация..." },
                    { "status.turningOn", "Включение точки доступа..." },
                    { "status.turningOff", "Выключение точки доступа..." },
                    { "status.errorPrefix", "Ошибка: " },
                    { "hs.on", "Включена" },
                    { "hs.onClients", "Включена (устройств: {0})" },
                    { "hs.off", "Выключена" },
                    { "hs.noProfile", "Нет подключённой сети" },
                    { "hs.transition", "Переключение..." },
                    { "hs.stateOther", "Состояние: {0}" },
                    { "hs.unavailable", "Недоступно ({0})" },
                    { "hs.wifiOff", "Не удалось: Wi-Fi выключен" },
                    { "hs.startFailed", "Ошибка запуска ({0})" },
                    { "err.autostartFailed", "Не удалось изменить автозапуск: " },
                }
            },
            {
                "en", new Dictionary<string, string>
                {
                    { "app.title", "Hotspot Keeper" },
                    { "dlg.close", "Close" },
                    { "msg.alreadyRunning", "HotspotKeeper is already running. Check its icon in the system tray." },
                    { "menu.statusPrefix", "Status: " },
                    { "menu.auto", "Keep on (auto)" },
                    { "menu.turnOn", "Turn on now" },
                    { "menu.turnOffPause", "Turn off & pause keep-on" },
                    { "menu.autostart", "Start at sign-in" },
                    { "menu.language", "Language" },
                    { "menu.openLog", "Open log folder" },
                    { "menu.exit", "Exit" },
                    { "suffix.paused", " (keep-on paused)" },
                    { "suffix.guarding", " · guarding" },
                    { "status.init", "Initializing..." },
                    { "status.turningOn", "Turning hotspot on..." },
                    { "status.turningOff", "Turning hotspot off..." },
                    { "status.errorPrefix", "Error: " },
                    { "hs.on", "On" },
                    { "hs.onClients", "On ({0} connected)" },
                    { "hs.off", "Off" },
                    { "hs.noProfile", "No connected network found" },
                    { "hs.transition", "Switching state..." },
                    { "hs.stateOther", "State: {0}" },
                    { "hs.unavailable", "Unavailable ({0})" },
                    { "hs.wifiOff", "Failed to turn on: Wi-Fi is off" },
                    { "hs.startFailed", "Start failed ({0})" },
                    { "err.autostartFailed", "Failed to update startup setting: " },
                }
            },
            {
                "ja", new Dictionary<string, string>
                {
                    { "app.title", "ホットスポットキーパー" },
                    { "dlg.close", "閉じる" },
                    { "msg.alreadyRunning", "HotspotKeeper は既に起動しています。タスクトレイでアイコンを確認してください。" },
                    { "menu.statusPrefix", "状態: " },
                    { "menu.auto", "自動維持" },
                    { "menu.turnOn", "今すぐオンにする" },
                    { "menu.turnOffPause", "オフにして自動維持を一時停止" },
                    { "menu.autostart", "サインイン時に起動" },
                    { "menu.language", "言語" },
                    { "menu.openLog", "ログフォルダーを開く" },
                    { "menu.exit", "終了" },
                    { "suffix.paused", "（自動維持は一時停止中）" },
                    { "suffix.guarding", "・監視中" },
                    { "status.init", "初期化中..." },
                    { "status.turningOn", "オンにしています..." },
                    { "status.turningOff", "オフにしています..." },
                    { "status.errorPrefix", "エラー: " },
                    { "hs.on", "オン" },
                    { "hs.onClients", "オン（接続: {0} 台）" },
                    { "hs.off", "オフ" },
                    { "hs.noProfile", "接続されたネットワークがありません" },
                    { "hs.transition", "状態を切り替え中..." },
                    { "hs.stateOther", "状態: {0}" },
                    { "hs.unavailable", "利用不可（{0}）" },
                    { "hs.wifiOff", "オンにできません：Wi-Fi がオフです" },
                    { "hs.startFailed", "開始に失敗（{0}）" },
                    { "err.autostartFailed", "自動起動の設定に失敗：" },
                }
            }
        };

        public static bool IsSupported(string code)
        {
            return !string.IsNullOrEmpty(code) && Dicts.ContainsKey(code.Trim());
        }

        public static string DetectSystemLang()
        {
            string n = CultureInfo.CurrentUICulture.Name;
            if (n.StartsWith("zh-Hant", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase)) return "zh-TW";
            if (n.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) return "zh-CN";
            if (n.StartsWith("ru", StringComparison.OrdinalIgnoreCase)) return "ru";
            if (n.StartsWith("ja", StringComparison.OrdinalIgnoreCase)) return "ja";
            return "en";
        }

        public static string T(string key)
        {
            Dictionary<string, string> d;
            if (Dicts.TryGetValue(Lang, out d) && d.ContainsKey(key)) return d[key];
            if (Dicts["en"].ContainsKey(key)) return Dicts["en"][key];
            return key;
        }

        public static string Format(string key, object arg0)
        {
            return string.Format(T(key), arg0);
        }
    }

    /// <summary>通过反射在运行时调用 WinRT，不需要 Windows SDK / winmd 编译期引用。</summary>
    internal static class WinRt
    {
        private static readonly object Sync = new object();
        private static MethodInfo _asTaskGeneric;
        private static Type _tetherOpResultType;
        private static Type _netInfoType;
        private static Type _tetherMgrType;

        private static Type ResolveWinRt(string fullName, string assemblyPart)
        {
            Type t = Type.GetType(fullName + ", " + assemblyPart + ", ContentType=WindowsRuntime", false);
            if (t == null)
            {
                Assembly asm = Assembly.Load(assemblyPart + ", ContentType=WindowsRuntime");
                t = asm.GetType(fullName, true);
            }
            return t;
        }

        private static void EnsureInit()
        {
            if (_asTaskGeneric != null) return;
            lock (Sync)
            {
                if (_asTaskGeneric != null) return;
                Assembly rtAsm = Assembly.Load(
                    "System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
                Type extType = rtAsm.GetType("System.WindowsRuntimeSystemExtensions", true);
                foreach (MethodInfo m in extType.GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (m.Name != "AsTask" || !m.IsGenericMethodDefinition) continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 1 && ps[0].ParameterType.Name == "IAsyncOperation`1")
                    {
                        _asTaskGeneric = m;
                        break;
                    }
                }
                if (_asTaskGeneric == null) throw new Exception("未找到 WinRT AsTask 转换方法");

                _tetherOpResultType = ResolveWinRt(
                    "Windows.Networking.NetworkOperators.NetworkOperatorTetheringOperationResult",
                    "Windows.Networking.NetworkOperators");
                _netInfoType = ResolveWinRt(
                    "Windows.Networking.Connectivity.NetworkInformation",
                    "Windows.Networking.Connectivity");
                _tetherMgrType = ResolveWinRt(
                    "Windows.Networking.NetworkOperators.NetworkOperatorTetheringManager",
                    "Windows.Networking.NetworkOperators");
            }
        }

        private static object Await(object asyncOp, int timeoutMs)
        {
            try
            {
                object taskObj = _asTaskGeneric.MakeGenericMethod(_tetherOpResultType)
                    .Invoke(null, new object[] { asyncOp });
                Task task = (Task)taskObj;
                if (!task.Wait(timeoutMs))
                    throw new TimeoutException("等待热点接口响应超时");
                PropertyInfo prop = task.GetType().GetProperty("Result");
                return prop.GetValue(task, null);
            }
            catch (TargetInvocationException ex)
            {
                throw new Exception(Innermost(ex).Message, ex);
            }
            catch (AggregateException ex)
            {
                throw new Exception(Innermost(ex).Message, ex);
            }
        }

        private static Exception Innermost(Exception ex)
        {
            while ((ex is TargetInvocationException || ex is AggregateException) && ex.InnerException != null)
                ex = ex.InnerException;
            return ex;
        }

        private static MethodInfo FindMethod(Type type, string name, int paramCount)
        {
            foreach (MethodInfo m in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
            {
                if (m.Name == name && m.GetParameters().Length == paramCount) return m;
            }
            throw new Exception("未找到方法 " + name);
        }

        // IANA interface types: 6=Ethernet, 71=Wi-Fi (802.11), 243=Wi-Fi Direct（热点自身的虚拟网卡，不能作为共享源）
        private const uint IfTypeWiFi = 71;
        private const uint IfTypeWiFiDirect = 243;

        private static Type _cpType;
        private static Type _naType;
        private static PropertyInfo _pProfileName, _pNetworkAdapter, _pIanaType, _pAdapterId;
        private static MethodInfo _mGetConnectivityLevel;

        private static void EnsureProfileTypes()
        {
            EnsureInit();
            if (_cpType != null) return;
            _cpType = ResolveWinRt("Windows.Networking.Connectivity.ConnectionProfile", "Windows.Networking.Connectivity");
            _naType = ResolveWinRt("Windows.Networking.Connectivity.NetworkAdapter", "Windows.Networking.Connectivity");
            _pProfileName = _cpType.GetProperty("ProfileName");
            _pNetworkAdapter = _cpType.GetProperty("NetworkAdapter");
            _mGetConnectivityLevel = _cpType.GetMethod("GetNetworkConnectivityLevel");
            if (_naType != null)
            {
                _pIanaType = _naType.GetProperty("IanaInterfaceType");
                _pAdapterId = _naType.GetProperty("NetworkAdapterId");
            }
        }

        private static object GetInternetProfile()
        {
            try { return FindMethod(_netInfoType, "GetInternetConnectionProfile", 0).Invoke(null, null); }
            catch { return null; }
        }

        private static string ProfileNameOf(object profile)
        {
            try { return Convert.ToString(_pProfileName.GetValue(profile, null)); }
            catch { return "?"; }
        }

        private static uint IanaTypeOf(object profile)
        {
            try
            {
                object na = _pNetworkAdapter.GetValue(profile, null);
                if (na == null || _pIanaType == null) return 0;
                return Convert.ToUInt32(_pIanaType.GetValue(na, null));
            }
            catch { return 0; }
        }

        private static bool IsConnectedProfile(object profile)
        {
            // NetworkConnectivityLevel: None=0, LocalAccess=1（门户认证前就属于 LocalAccess）, InternetAccess=2
            // 只排除 None（未连接的历史配置），LocalAccess 也视为已连接，否则校园网/门户网永远被误判为未联网
            try
            {
                object level = _mGetConnectivityLevel.Invoke(profile, null);
                return Convert.ToInt32(level) != 0;
            }
            catch { return false; }
        }

        private static string ProfileKeyOf(object profile)
        {
            try
            {
                object na = _pNetworkAdapter.GetValue(profile, null);
                if (na != null && _pAdapterId != null)
                    return "na:" + ((Guid)_pAdapterId.GetValue(na, null)).ToString();
            }
            catch { }
            return "name:" + ProfileNameOf(profile);
        }

        /// <summary>
        /// 按优先级返回当前已连接的候选共享源配置：
        /// 1) Windows 认定的互联网配置（GetInternetConnectionProfile 非 null 时）；
        /// 2) 已连接的 Wi-Fi 配置（不要求 NCSI 互联网验证通过，兼容校园网/酒店门户）；
        /// 3) 已连接的其他非热点自身虚拟网卡配置（如有线网卡共享热点）。
        /// 绝不返回未连接的历史保存配置（Level == None），也绝不缓存跨轮次的旧对象。
        /// </summary>
        internal static List<object> GetCandidateProfiles()
        {
            EnsureProfileTypes();
            return BuildCandidates(GetInternetProfile());
        }

        // 独立出来便于测试：模拟门户认证网络下 GetInternetConnectionProfile() 返回 null 的情况
        internal static List<object> BuildCandidates(object net)
        {
            EnsureProfileTypes();
            List<object> internetTier = new List<object>();
            List<object> wifiTier = new List<object>();
            List<object> otherTier = new List<object>();
            HashSet<string> seen = new HashSet<string>();
            if (net != null && IanaTypeOf(net) != IfTypeWiFiDirect && IsConnectedProfile(net))
            {
                seen.Add(ProfileKeyOf(net));
                internetTier.Add(net);
            }

            try
            {
                object profilesObj = FindMethod(_netInfoType, "GetConnectionProfiles", 0).Invoke(null, null);
                System.Collections.IEnumerable en = profilesObj as System.Collections.IEnumerable;
                if (en != null)
                {
                    foreach (object p in en)
                    {
                        if (p == null || !IsConnectedProfile(p)) continue;
                        uint iana = IanaTypeOf(p);
                        if (iana == IfTypeWiFiDirect) continue;
                        string key = ProfileKeyOf(p);
                        if (seen.Contains(key)) continue;
                        seen.Add(key);
                        if (iana == IfTypeWiFi) wifiTier.Add(p);
                        else otherTier.Add(p);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("枚举网络配置失败: " + ShortError(ex));
            }

            List<object> result = new List<object>(internetTier.Count + wifiTier.Count + otherTier.Count);
            result.AddRange(internetTier);
            result.AddRange(wifiTier);
            result.AddRange(otherTier);
            return result;
        }

        private static object CreateManagerFor(object profile)
        {
            EnsureInit();
            return FindMethod(_tetherMgrType, "CreateFromConnectionProfile", 1).Invoke(null, new object[] { profile });
        }

        private static string StateOf(object mgr)
        {
            object val = ((dynamic)mgr).TetheringOperationalState;
            return val == null ? "Unknown" : val.ToString();
        }

        private static HsStatus StatusFromManager(object mgr)
        {
            string state = StateOf(mgr);
            if (state == "On")
            {
                string text = Strings.T("hs.on");
                try
                {
                    object cc = ((dynamic)mgr).ClientCount;
                    text = Strings.Format("hs.onClients", cc);
                }
                catch { }
                return new HsStatus(text, true);
            }
            if (state == "InTransition") return new HsStatus(Strings.T("hs.transition"), false);
            if (state == "Off") return new HsStatus(Strings.T("hs.off"), false);
            return new HsStatus(Strings.Format("hs.stateOther", state), false);
        }

        private static string _lastErrorSignature = null;
        private static readonly object LogLock = new object();

        private static void LogFailureOnce(string signature, string detail)
        {
            lock (LogLock)
            {
                if (_lastErrorSignature == signature) return;
                _lastErrorSignature = signature;
                Logger.Error(detail);
            }
        }

        private static void LogRecovered(string message)
        {
            lock (LogLock)
            {
                if (_lastErrorSignature == null) return;
                _lastErrorSignature = null;
                Logger.Info(message);
            }
        }

        public static HsStatus ReadStatus()
        {
            try
            {
                List<object> candidates = GetCandidateProfiles();
                if (candidates.Count == 0)
                    return new HsStatus(Strings.T("hs.noProfile"), false);

                HsStatus firstStatus = null;
                int tried = 0;
                foreach (object profile in candidates)
                {
                    if (tried++ >= 5) break;
                    try
                    {
                        object mgr = CreateManagerFor(profile);
                        HsStatus s = StatusFromManager(mgr);
                        if (s.On) return s;
                        if (firstStatus == null) firstStatus = s;
                    }
                    catch (Exception ex)
                    {
                        if (firstStatus == null)
                            firstStatus = new HsStatus(Strings.Format("hs.unavailable", ShortError(ex)), false);
                    }
                }
                return firstStatus ?? new HsStatus(Strings.T("hs.noProfile"), false);
            }
            catch (Exception ex)
            {
                return new HsStatus(Strings.Format("hs.unavailable", ShortError(ex)), false);
            }
        }

        public static HsStatus EnsureOn()
        {
            EnsureInit();
            List<object> candidates = GetCandidateProfiles();
            if (candidates.Count == 0)
            {
                string sig = "noprofile";
                LogFailureOnce(sig, "保活开启失败：当前没有已连接的网络配置（将在网络恢复后自动重试）");
                return new HsStatus(Strings.T("hs.noProfile"), false);
            }

            string lastStatusCode = "Unknown";
            List<string> attempts = new List<string>();
            foreach (object profile in candidates)
            {
                string pname = ProfileNameOf(profile);
                try
                {
                    object mgr = CreateManagerFor(profile);
                    string state = StateOf(mgr);
                    if (state == "On")
                    {
                        LogRecovered("热点当前已开启（" + pname + "），保活正常");
                        return StatusFromManager(mgr);
                    }
                    if (state == "InTransition")
                        return new HsStatus(Strings.T("hs.transition"), false);

                    dynamic d = mgr;
                    object result = Await(d.StartTetheringAsync(), 20000);
                    string status = ((dynamic)result).Status.ToString();
                    if (status == "Success")
                    {
                        Thread.Sleep(500);
                        LogRecovered("热点自动开启成功，来源网络配置: " + pname);
                        return StatusFromManager(mgr);
                    }

                    string addErr = "";
                    try { addErr = Convert.ToString(((dynamic)result).AdditionalErrorMessage); } catch { }
                    lastStatusCode = status;
                    string failItem = "配置 [" + pname + "] 返回 " + status +
                        (string.IsNullOrEmpty(addErr) ? "" : " (" + addErr + ")");
                    attempts.Add(failItem);

                    // Wi-Fi 射频未打开时所有配置都开不了，直接返回提示
                    if (status == "WiFiDeviceOff")
                    {
                        LogFailureOnce("wifiOff", "开启热点失败：Wi-Fi 无线开关未打开");
                        return new HsStatus(Strings.T("hs.wifiOff"), false);
                    }

                    // 其他失败（如 NoNetworkConnectivity / NetworkBlocked）继续尝试下一个已连接候选配置
                }
                catch (Exception ex)
                {
                    lastStatusCode = ShortError(ex);
                    attempts.Add("配置 [" + pname + "] 调用异常: " + ex.Message);
                }
            }

            string lastDetail = string.Join("; ", attempts.ToArray());
            LogFailureOnce(lastStatusCode + "|" + lastDetail, "自动开启热点暂未成功，将按周期和网络变化继续重试。详情: " + lastDetail);
            return new HsStatus(Strings.Format("hs.startFailed", lastStatusCode), false);
        }

        public static HsStatus EnsureOff()
        {
            EnsureInit();
            List<object> candidates = GetCandidateProfiles();
            if (candidates.Count == 0)
                return new HsStatus(Strings.T("hs.noProfile"), false);

            string lastErr = "";
            foreach (object profile in candidates)
            {
                try
                {
                    object mgr = CreateManagerFor(profile);
                    string state = StateOf(mgr);
                    if (state == "Off") return StatusFromManager(mgr);
                    if (state == "InTransition") return new HsStatus(Strings.T("hs.transition"), false);

                    dynamic d = mgr;
                    Await(d.StopTetheringAsync(), 20000);
                    Thread.Sleep(500);
                    return StatusFromManager(mgr);
                }
                catch (Exception ex)
                {
                    lastErr = ShortError(ex);
                }
            }
            throw new Exception("关闭热点失败: " + lastErr);
        }

        public static string ShortError(Exception ex)
        {
            string msg = ex.Message;
            if (string.IsNullOrEmpty(msg)) return ex.GetType().Name;
            if (msg.Length > 60) msg = msg.Substring(0, 60) + "...";
            return msg;
        }
    }

    internal sealed class KeeperContext : ApplicationContext
    {
        private enum ActionKind { None, TurnOnOnce, TurnOffAndPause }

        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _menu;
        private readonly MenuThemeRenderer _themeRenderer;
        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _guardItem;
        private readonly ToolStripMenuItem _onNowItem;
        private readonly ToolStripMenuItem _offNowItem;
        private readonly ToolStripMenuItem _autostartItem;
        private readonly ToolStripMenuItem _langItem;
        private readonly ToolStripMenuItem _openLogItem;
        private readonly ToolStripMenuItem _exitItem;
        private readonly ToolStripMenuItem[] _langSubItems;
        private readonly Form _uiHost;
        private readonly AutoResetEvent _wake = new AutoResetEvent(false);
        private readonly AutoResetEvent _netWake = new AutoResetEvent(false);
        private readonly EventWaitHandle _externalWake;
        public const string ExternalEventName = @"Local\HotspotKeeper.ExternalOn";
        private readonly Queue<ActionKind> _actions = new Queue<ActionKind>();
        private readonly object _queueLock = new object();
        private Thread _worker;
        private volatile bool _guardEnabled = true;
        private volatile bool _stopping = false;
        private string _statusBody;
        private bool _statusOn;
        private bool _statusUseSuffix = true;
        private readonly int _intervalSeconds;

        private static readonly Color ActiveColor = Color.FromArgb(0x00, 0x80, 0xFF);
        private static readonly Color WarnColor = Color.FromArgb(220, 140, 20);
        private static readonly Color IdleColor = Color.FromArgb(130, 130, 130);
        private Icon _iconActive, _iconWarn, _iconIdle;
        private int _iconSize;

        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "HotspotKeeper";

        public KeeperContext()
        {
            _intervalSeconds = LoadConfig();
            Logger.Info("程序启动，巡检间隔 " + _intervalSeconds + " 秒，语言 " + Strings.Lang);

            bool extCreated;
            _externalWake = new EventWaitHandle(false, EventResetMode.AutoReset, ExternalEventName, out extCreated);

            _uiHost = new Form();
            _uiHost.ShowInTaskbar = false;
            _uiHost.WindowState = FormWindowState.Minimized;
            IntPtr forceHandle = _uiHost.Handle;

            _menu = new ContextMenuStrip();
            _themeRenderer = new MenuThemeRenderer(MenuThemeHelper.IsDarkMode());
            HookMenuWindow(_menu);
            _statusItem = new ToolStripMenuItem("") { Enabled = false };
            _guardItem = new ToolStripMenuItem("") { CheckOnClick = true, Checked = true };
            _guardItem.Click += delegate
            {
                _guardEnabled = _guardItem.Checked;
                Logger.Info(_guardEnabled ? "用户开启自动保活" : "用户暂停自动保活");
                ApplyHsStatus(WinRt.ReadStatus(), true);
                WakeWorker();
            };
            _onNowItem = new ToolStripMenuItem("");
            _onNowItem.Click += delegate { Enqueue(ActionKind.TurnOnOnce); };
            _offNowItem = new ToolStripMenuItem("");
            _offNowItem.Click += delegate { Enqueue(ActionKind.TurnOffAndPause); };
            _autostartItem = new ToolStripMenuItem("") { CheckOnClick = true, Checked = IsAutostartEnabled() };
            _autostartItem.Click += delegate
            {
                SetAutostartEnabled(_autostartItem.Checked);
                _autostartItem.Checked = IsAutostartEnabled();
            };

            _langItem = new ToolStripMenuItem("");
            _langSubItems = new ToolStripMenuItem[Strings.Codes.Length];
            for (int i = 0; i < Strings.Codes.Length; i++)
            {
                string code = Strings.Codes[i];
                ToolStripMenuItem sub = new ToolStripMenuItem(Strings.NativeNames[i]);
                sub.Tag = code;
                sub.Click += delegate
                {
                    Strings.Lang = (string)sub.Tag;
                    SaveLangToIni(Strings.Lang);
                    RefreshLocalizedUi();
                    WakeWorker();
                };
                _langSubItems[i] = sub;
                _langItem.DropDownItems.Add(sub);
            }
            HookMenuWindow(_langItem.DropDown);

            _openLogItem = new ToolStripMenuItem("");
            _openLogItem.Click += delegate
            {
                try { System.Diagnostics.Process.Start("explorer.exe", Logger.LogDir); } catch { }
            };
            _exitItem = new ToolStripMenuItem("");
            _exitItem.Click += delegate { ExitApp(); };

            _menu.Items.Add(_statusItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_guardItem);
            _menu.Items.Add(_onNowItem);
            _menu.Items.Add(_offNowItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_autostartItem);
            _menu.Items.Add(_langItem);
            _menu.Items.Add(_openLogItem);
            _menu.Items.Add(_exitItem);

            _menu.Opening += delegate
            {
                _guardItem.Checked = _guardEnabled;
                _autostartItem.Checked = IsAutostartEnabled();
                foreach (ToolStripMenuItem sub in _langSubItems)
                    sub.Checked = string.Equals((string)sub.Tag, Strings.Lang, StringComparison.OrdinalIgnoreCase);
            };

            EnsureIcons();
            _tray = new NotifyIcon();
            _tray.Icon = _iconWarn;
            _tray.Text = Strings.T("app.title");
            _tray.Visible = true;
            _tray.ContextMenuStrip = _menu;
            _tray.DoubleClick += delegate { Enqueue(ActionKind.TurnOnOnce); };

            ApplyHsStatus(WinRt.ReadStatus(), _guardEnabled);
            RefreshLocalizedUi();

            Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
            System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged += OnNetworkChanged;

            _worker = new Thread(WorkerLoop);
            _worker.IsBackground = true;
            _worker.Name = "HotspotKeeperWorker";
            _worker.Start();
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                Logger.Info("检测到系统从睡眠唤醒，立即检查热点");
                WakeWorker();
            }
        }

        private void OnNetworkChanged(object sender, EventArgs e)
        {
            if (_stopping) return;
            try { _netWake.Set(); } catch { }
        }

        private static string IniPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.ini");
        }

        private int LoadConfig()
        {
            int sec = 60;
            try
            {
                string ini = IniPath();
                if (File.Exists(ini))
                {
                    foreach (string raw in File.ReadAllLines(ini))
                    {
                        string line = raw.Trim();
                        if (line.StartsWith("interval=", StringComparison.OrdinalIgnoreCase))
                        {
                            int v;
                            if (int.TryParse(line.Substring(9).Trim(), out v))
                                sec = Math.Max(10, Math.Min(3600, v));
                        }
                        else if (line.StartsWith("lang=", StringComparison.OrdinalIgnoreCase))
                        {
                            string code = line.Substring(5).Trim();
                            if (Strings.IsSupported(code)) Strings.Lang = code;
                        }
                    }
                }
            }
            catch { }
            return sec;
        }

        private static void SaveLangToIni(string lang)
        {
            try
            {
                string path = IniPath();
                List<string> lines = File.Exists(path)
                    ? new List<string>(File.ReadAllLines(path))
                    : new List<string>();
                bool found = false;
                for (int i = 0; i < lines.Count; i++)
                {
                    if (lines[i].Trim().StartsWith("lang=", StringComparison.OrdinalIgnoreCase))
                    {
                        lines[i] = "lang=" + lang;
                        found = true;
                    }
                }
                if (!found) lines.Add("lang=" + lang);
                File.WriteAllLines(path, lines.ToArray(), new System.Text.UTF8Encoding(true));
            }
            catch { }
        }

        private void HookMenuWindow(ToolStripDropDown dd)
        {
            dd.Renderer = _themeRenderer;
            dd.Padding = new Padding(4, 4, 4, 4);
            dd.HandleCreated += delegate { ApplyWindowThemeTo(dd); };
            dd.Opening += delegate { ApplyWindowThemeTo(dd); };
        }

        private void ApplyWindowThemeTo(ToolStripDropDown dd)
        {
            if (_themeRenderer == null || _stopping) return;
            bool rounded = MenuThemeHelper.ApplyWindowTheme(dd.Handle, _themeRenderer.Dark);
            _themeRenderer.MarkRounded(dd.Handle, rounded);
            dd.Invalidate();
        }

        private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            bool dark = MenuThemeHelper.IsDarkMode();
            if (_themeRenderer.Dark == dark || _stopping) return;
            _themeRenderer.SetDark(dark);
            try
            {
                if (_menu.IsHandleCreated && !_menu.IsDisposed) _menu.Invalidate();
                ToolStripDropDown sub = _langItem.DropDown;
                if (sub != null && sub.IsHandleCreated && !sub.IsDisposed) sub.Invalidate();
            }
            catch { }
        }

        private void ApplyMenuFont()
        {
            string fontName = "Microsoft YaHei UI";
            if (Strings.Lang == "ja") fontName = "Meiryo UI";
            else if (Strings.Lang == "ru" || Strings.Lang == "en") fontName = "Segoe UI";
            try { _menu.Font = new Font(fontName, 9f, FontStyle.Regular); }
            catch
            {
                try { _menu.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular); } catch { }
            }
            if (_langItem != null)
            {
                try { _langItem.DropDown.Font = _menu.Font; } catch { }
            }
        }

        private void RefreshLocalizedUi()
        {
            _statusItem.Text = Strings.T("menu.statusPrefix") + (_statusBody ?? Strings.T("status.init"));
            _guardItem.Text = Strings.T("menu.auto");
            _onNowItem.Text = Strings.T("menu.turnOn");
            _offNowItem.Text = Strings.T("menu.turnOffPause");
            _autostartItem.Text = Strings.T("menu.autostart");
            _langItem.Text = Strings.T("menu.language");
            _openLogItem.Text = Strings.T("menu.openLog");
            _exitItem.Text = Strings.T("menu.exit");
            foreach (ToolStripMenuItem sub in _langSubItems)
                sub.Checked = string.Equals((string)sub.Tag, Strings.Lang, StringComparison.OrdinalIgnoreCase);
            ApplyMenuFont();

            EnsureIcons();
            _tray.Icon = !_guardEnabled ? _iconIdle : (_statusOn ? _iconActive : _iconWarn);
            string tip = Strings.T("app.title") + ": " + (_statusBody ?? "");
            if (tip.Length > 127) tip = tip.Substring(0, 127);
            _tray.Text = tip;
        }

        private void Enqueue(ActionKind kind)
        {
            lock (_queueLock) { _actions.Enqueue(kind); }
            WakeWorker();
        }

        private void WakeWorker()
        {
            try { _wake.Set(); } catch { }
        }

        private void WorkerLoop()
        {
            while (!_stopping)
            {
                int signaled = WaitHandle.WaitAny(new WaitHandle[] { _wake, _externalWake, _netWake }, _intervalSeconds * 1000);
                if (_stopping) break;
                ActionKind action = ActionKind.None;
                if (signaled == 1)
                {
                    Logger.Info("收到外部实例发来的立即打开热点请求");
                    action = ActionKind.TurnOnOnce;
                }
                lock (_queueLock)
                {
                    if (_actions.Count > 0) action = _actions.Dequeue();
                }

                if (signaled == 2 && action == ActionKind.None)
                {
                    // 网络重连 / 门户认证获得 IP 后给 3 秒稳定时间，然后立刻检查热点，不必干等下个周期
                    Thread.Sleep(3000);
                    if (_stopping) break;
                    Logger.Info("检测到网络地址变化，提前触发一次热点检查");
                }

                try
                {
                    if (action == ActionKind.TurnOnOnce)
                    {
                        ApplyHsStatus(new HsStatus(Strings.T("status.turningOn"), false), false);
                        ApplyHsStatus(WinRt.EnsureOn(), true);
                    }
                    else if (action == ActionKind.TurnOffAndPause)
                    {
                        _guardEnabled = false;
                        ApplyHsStatus(new HsStatus(Strings.T("status.turningOff"), false), true);
                        ApplyHsStatus(WinRt.EnsureOff(), true);
                    }
                    else if (_guardEnabled)
                    {
                        ApplyHsStatus(WinRt.EnsureOn(), true);
                    }
                    else
                    {
                        ApplyHsStatus(WinRt.ReadStatus(), true);
                    }
                }
                catch (Exception ex)
                {
                    string err = WinRt.ShortError(ex);
                    Logger.Error("检查/操作异常: " + ex.Message);
                    _statusOn = false;
                    _statusBody = Strings.T("status.errorPrefix") + err;
                    _statusUseSuffix = false;
                    PostUiRefresh();
                }

            }
        }

        private void ApplyHsStatus(HsStatus hs, bool useSuffix)
        {
            _statusBody = hs.Text;
            _statusOn = hs.On;
            _statusUseSuffix = useSuffix;
            PostUiRefresh();
        }

        private void PostUiRefresh()
        {
            if (_stopping) return;
            try
            {
                if (_uiHost.IsHandleCreated)
                {
                    _uiHost.BeginInvoke(new Action(delegate
                    {
                        if (_stopping) return;
                        string suffix = !_statusUseSuffix ? "" :
                            Strings.T(_guardEnabled ? "suffix.guarding" : "suffix.paused");
                        _statusItem.Text = Strings.T("menu.statusPrefix") + (_statusBody ?? "") + suffix;
                        EnsureIcons();
                        _tray.Icon = !_guardEnabled ? _iconIdle : (_statusOn ? _iconActive : _iconWarn);
                        string tip = Strings.T("app.title") + ": " + (_statusBody ?? "");
                        if (tip.Length > 127) tip = tip.Substring(0, 127);
                        _tray.Text = tip;
                    }));
                }
            }
            catch { }
        }

        private bool IsAutostartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(RunValueName);
                    return val != null && val.ToString().Length > 0;
                }
            }
            catch { return false; }
        }

        private void SetAutostartEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        key.SetValue(RunValueName, "\"" + Application.ExecutablePath + "\"", RegistryValueKind.String);
                        Logger.Info("已开启开机自启: " + Application.ExecutablePath);
                    }
                    else
                    {
                        key.DeleteValue(RunValueName, false);
                        Logger.Info("已取消开机自启");
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error("修改开机自启失败: " + ex.Message);
                MessageBox.Show(Strings.T("err.autostartFailed") + WinRt.ShortError(ex), Strings.T("app.title"));
            }
        }

        private void ExitApp()
        {
            if (_stopping) return;
            _stopping = true;
            Logger.Info("用户退出程序（守护彻底停止）");
            UnsubscribeEvents();
            try { _wake.Set(); } catch { }
            try { _netWake.Set(); } catch { }
            _tray.Visible = false;
            _tray.Dispose();
            ExitThread();
        }

        private void UnsubscribeEvents()
        {
            try { Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged; } catch { }
            try { Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged; } catch { }
            try { System.Net.NetworkInformation.NetworkChange.NetworkAddressChanged -= OnNetworkChanged; } catch { }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                UnsubscribeEvents();
                _tray.Dispose();
                _menu.Dispose();
                _uiHost.Dispose();
                if (_externalWake != null) _externalWake.Dispose();
            }
            base.Dispose(disposing);
        }

        // Material Symbols: wifi-tethering-rounded (viewBox 0 0 24 24)
        private const string WifiTetheringPath =
            "M5.825 19.525q-.3.3-.725.3t-.7-.325q-1.125-1.325-1.763-2.975T2 13q0-2.075.788-3.9t2.137-3.175T8.1 3.788T12 3t3.9.788t3.175 2.137T21.213 9.1T22 13q0 1.875-.638 3.525T19.6 19.5q-.275.325-.687.338t-.713-.288q-.275-.275-.275-.7t.275-.75q.85-1.05 1.325-2.35T20 13q0-3.35-2.325-5.675T12 5T6.325 7.325T4 13q0 1.45.475 2.738t1.35 2.337q.275.325.287.738t-.287.712M8.65 16.7q-.3.3-.725.313t-.675-.338q-.575-.775-.913-1.7T6 13q0-2.5 1.75-4.25T12 7t4.25 1.75T18 13q0 1.05-.337 1.988t-.913 1.687q-.25.325-.675.338t-.725-.288q-.275-.275-.287-.7t.237-.775q.325-.5.513-1.062T16 13q0-1.65-1.175-2.825T12 9t-2.825 1.175T8 13q0 .65.188 1.2t.512 1.05q.25.35.238.763t-.288.687m1.938-2.287Q10 13.825 10 13t.588-1.412T12 11t1.413.588T14 13t-.587 1.413T12 15t-1.412-.587";

        private void EnsureIcons()
        {
            int size = SystemInformation.SmallIconSize.Width;
            if (_iconActive != null && _iconSize == size) return;
            _iconActive = MakeWifiIcon(ActiveColor, size);
            _iconWarn = MakeWifiIcon(WarnColor, size);
            _iconIdle = MakeWifiIcon(IdleColor, size);
            _iconSize = size;
        }

        private static Icon MakeWifiIcon(Color color, int size)
        {
            if (size < 16) size = 16;
            using (GraphicsPath path = BuildSvgPath(WifiTetheringPath))
            using (Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    g.Clear(Color.Transparent);
                    float scale = size / 24f;
                    g.ScaleTransform(scale, scale);
                    using (Brush brush = new SolidBrush(color))
                        g.FillPath(brush, path);
                }
                // 直接以原生 PNG 字节创建 HICON，保留完整 alpha 透明通道，边缘锐利干净
                using (MemoryStream pngStream = new MemoryStream())
                {
                    bmp.Save(pngStream, ImageFormat.Png);
                    byte[] png = pngStream.ToArray();
                    IntPtr hIcon = CreateIconFromResourceEx(png, (uint)png.Length, true, 0x00030000u, size, size, 0u);
                    if (hIcon == IntPtr.Zero)
                    {
                        hIcon = bmp.GetHicon();
                    }
                    using (Icon tmp = Icon.FromHandle(hIcon))
                    {
                        Icon result = (Icon)tmp.Clone();
                        DestroyIcon(hIcon);
                        return result;
                    }
                }
            }
        }

        private static GraphicsPath BuildSvgPath(string d)
        {
            GraphicsPath path = new GraphicsPath(FillMode.Alternate);
            int pos = 0;
            char cmd = '\0';
            float cx = 0f, cy = 0f, startX = 0f, startY = 0f, lastQx = 0f, lastQy = 0f;
            bool hasLastQ = false;

            while (true)
            {
                SkipSep(d, ref pos);
                if (pos >= d.Length) break;
                char ch = d[pos];
                if ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z'))
                {
                    cmd = ch;
                    pos++;
                }
                else if (cmd == 'M') cmd = 'L';
                else if (cmd == 'm') cmd = 'l';

                if (cmd == 'Z' || cmd == 'z')
                {
                    path.CloseFigure();
                    cx = startX; cy = startY;
                    hasLastQ = false;
                    continue;
                }

                switch (cmd)
                {
                    case 'M':
                    case 'm':
                        {
                            float x = ReadNum(d, ref pos), y = ReadNum(d, ref pos);
                            if (cmd == 'm') { x += cx; y += cy; }
                            cx = x; cy = y; startX = x; startY = y;
                            hasLastQ = false;
                            break;
                        }
                    case 'L':
                    case 'l':
                        {
                            float x = ReadNum(d, ref pos), y = ReadNum(d, ref pos);
                            if (cmd == 'l') { x += cx; y += cy; }
                            path.AddLine(cx, cy, x, y);
                            cx = x; cy = y;
                            hasLastQ = false;
                            break;
                        }
                    case 'H':
                    case 'h':
                        {
                            float x = ReadNum(d, ref pos);
                            if (cmd == 'h') x += cx;
                            path.AddLine(cx, cy, x, cy);
                            cx = x;
                            hasLastQ = false;
                            break;
                        }
                    case 'V':
                    case 'v':
                        {
                            float y = ReadNum(d, ref pos);
                            if (cmd == 'v') y += cy;
                            path.AddLine(cx, cy, cx, y);
                            cy = y;
                            hasLastQ = false;
                            break;
                        }
                    case 'Q':
                    case 'q':
                        {
                            float qx = ReadNum(d, ref pos), qy = ReadNum(d, ref pos);
                            float x = ReadNum(d, ref pos), y = ReadNum(d, ref pos);
                            if (cmd == 'q') { qx += cx; qy += cy; x += cx; y += cy; }
                            AddQuad(path, cx, cy, qx, qy, x, y);
                            cx = x; cy = y; lastQx = qx; lastQy = qy;
                            hasLastQ = true;
                            break;
                        }
                    case 'T':
                    case 't':
                        {
                            float x = ReadNum(d, ref pos), y = ReadNum(d, ref pos);
                            if (cmd == 't') { x += cx; y += cy; }
                            float qx = hasLastQ ? 2 * cx - lastQx : cx;
                            float qy = hasLastQ ? 2 * cy - lastQy : cy;
                            AddQuad(path, cx, cy, qx, qy, x, y);
                            cx = x; cy = y; lastQx = qx; lastQy = qy;
                            hasLastQ = true;
                            break;
                        }
                    default:
                        throw new Exception("SVG 路径包含未支持的命令: " + cmd);
                }
            }
            return path;
        }

        private static void AddQuad(GraphicsPath path, float x0, float y0, float qx, float qy, float x2, float y2)
        {
            float c1x = x0 + 2f / 3f * (qx - x0), c1y = y0 + 2f / 3f * (qy - y0);
            float c2x = x2 + 2f / 3f * (qx - x2), c2y = y2 + 2f / 3f * (qy - y2);
            path.AddBezier(x0, y0, c1x, c1y, c2x, c2y, x2, y2);
        }

        private static void SkipSep(string s, ref int pos)
        {
            while (pos < s.Length && (s[pos] == ' ' || s[pos] == ',' || s[pos] == '\t' || s[pos] == '\n' || s[pos] == '\r'))
                pos++;
        }

        private static float ReadNum(string s, ref int pos)
        {
            SkipSep(s, ref pos);
            int start = pos;
            bool seenDot = false;
            if (pos < s.Length && (s[pos] == '+' || s[pos] == '-')) pos++;
            while (pos < s.Length)
            {
                char c = s[pos];
                if (c >= '0' && c <= '9') { pos++; continue; }
                if (c == '.' && !seenDot) { seenDot = true; pos++; continue; }
                break;
            }
            return float.Parse(s.Substring(start, pos - start), CultureInfo.InvariantCulture);
        }

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr handle);

        [DllImport("user32.dll")]
        private static extern IntPtr CreateIconFromResourceEx(byte[] presbits, uint dwSize, bool fIcon, uint dwVer, int cxDesired, int cyDesired, uint uFlags);
    }

    internal static class Logger
    {
        public static readonly string LogDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HotspotKeeper");

        public static void Info(string msg) { Write("INFO", msg); }
        public static void Error(string msg) { Write("ERROR", msg); }

        private static void Write(string level, string msg)
        {
            try
            {
                Directory.CreateDirectory(LogDir);
                string file = Path.Combine(LogDir, "log.txt");
                if (File.Exists(file) && new FileInfo(file).Length > 512 * 1024)
                    File.Delete(file);
                File.AppendAllText(file,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " [" + level + "] " + msg + Environment.NewLine);
            }
            catch { }
        }
    }
}
