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
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace HotspotKeeper
{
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

        private static object GetInternetProfile()
        {
            return FindMethod(_netInfoType, "GetInternetConnectionProfile", 0).Invoke(null, null);
        }

        private static object FindFallbackProfile()
        {
            try
            {
                object profiles = FindMethod(_netInfoType, "GetConnectionProfiles", 0).Invoke(null, null);
                dynamic p = profiles;
                int size = Convert.ToInt32(p.Size);
                for (int i = 0; i < size && i < 20; i++)
                {
                    dynamic item = p.GetAt(i);
                    if (item != null) return (object)item;
                }
            }
            catch { }
            return null;
        }

        private static object CreateManager()
        {
            EnsureInit();
            object profile = GetInternetProfile();
            if (profile == null) profile = FindFallbackProfile();
            if (profile == null) throw new Exception("找不到可分享的网络连接（电脑可能尚未联网）");
            return FindMethod(_tetherMgrType, "CreateFromConnectionProfile", 1).Invoke(null, new object[] { profile });
        }

        private static string StateOf(object mgr)
        {
            object val = ((dynamic)mgr).TetheringOperationalState;
            return val == null ? "Unknown" : val.ToString();
        }

        public static HsStatus ReadStatus()
        {
            try
            {
                object mgr = CreateManager();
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
            catch (Exception ex)
            {
                return new HsStatus(Strings.Format("hs.unavailable", ShortError(ex)), false);
            }
        }

        public static HsStatus EnsureOn()
        {
            object mgr = CreateManager();
            string state = StateOf(mgr);
            if (state == "On") return ReadStatus();
            if (state == "InTransition") return new HsStatus(Strings.T("hs.transition"), false);

            dynamic d = mgr;
            object result = Await(d.StartTetheringAsync(), 20000);
            string status = ((dynamic)result).Status.ToString();
            if (status != "Success")
            {
                if (status == "WiFiDeviceOff") return new HsStatus(Strings.T("hs.wifiOff"), false);
                return new HsStatus(Strings.Format("hs.startFailed", status), false);
            }
            Thread.Sleep(500);
            return ReadStatus();
        }

        public static HsStatus EnsureOff()
        {
            object mgr = CreateManager();
            string state = StateOf(mgr);
            if (state == "Off") return ReadStatus();
            if (state == "InTransition") return new HsStatus(Strings.T("hs.transition"), false);

            dynamic d = mgr;
            Await(d.StopTetheringAsync(), 20000);
            Thread.Sleep(500);
            return ReadStatus();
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
                int signaled = WaitHandle.WaitAny(new WaitHandle[] { _wake, _externalWake }, _intervalSeconds * 1000);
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
            Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            try { _wake.Set(); } catch { }
            _tray.Visible = false;
            _tray.Dispose();
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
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
