using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace IdleKicker
{
    internal static class Program
    {
        // ---------- Win32: 窗口与托盘 ----------
        private const uint WM_APP = 0x8000;
        private const uint WM_TRAYICON = WM_APP + 1;
        private const uint WM_DESTROY = 0x0002;
        private const uint WM_LBUTTONDBLCLK = 0x0203;
        private const uint WM_RBUTTONUP = 0x0205;

        private const uint NIM_ADD = 0x00000000;
        private const uint NIM_MODIFY = 0x00000001;
        private const uint NIM_DELETE = 0x00000002;
        private const uint NIF_MESSAGE = 0x00000001;
        private const uint NIF_ICON = 0x00000002;
        private const uint NIF_TIP = 0x00000004;

        private const uint MF_STRING = 0x00000000;
        private const uint MF_CHECKED = 0x00000008;
        private const uint MF_UNCHECKED = 0x00000000;
        private const uint MF_SEPARATOR = 0x00000800;
        private const uint TPM_LEFTALIGN = 0x0000;
        private const uint TPM_RETURNCMD = 0x0100;

        private const int IDM_TOGGLE = 1;
        private const int IDM_INTERVAL_30S = 2;
        private const int IDM_INTERVAL_5M = 3;
        private const int IDM_INTERVAL_30M = 4;
        private const int IDM_EXIT = 5;

        private const uint CS_HREDRAW = 0x0002;
        private const uint CS_VREDRAW = 0x0001;
        private const uint IDI_APPLICATION = 32512;
        private const uint IDC_ARROW = 32512;
        private const uint COLOR_WINDOW = 5;
        private const int SW_HIDE = 0;

        // ---------- Win32: 输入 ----------
        private const uint INPUT_MOUSE = 0;
        private const uint MOUSEEVENTF_MOVE = 0x0001;

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUTUNION
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public INPUTUNION U;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEX
        {
            public uint cbSize;
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public string lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NOTIFYICONDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uID;
            public uint uFlags;
            public uint uCallbackMessage;
            public IntPtr hIcon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        // ---------- P/Invoke ----------
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, [In] INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("kernel32.dll")]
        private static extern uint GetLastError();

        [DllImport("kernel32.dll")]
        private static extern int GetTickCount();

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassEx(ref WNDCLASSEX wc);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowEx(uint dwExStyle, string lpClassName, string lpWindowName,
            uint dwStyle, int x, int y, int width, int height, IntPtr hWndParent, IntPtr hMenu,
            IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern void PostQuitMessage(int nExitCode);

        [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", ExactSpelling = true)]
        private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA pnid);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadIcon(IntPtr hInstance, IntPtr lpIconName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadCursor(IntPtr hInstance, IntPtr lpCursorName);

        // 从 exe 自身资源加载嵌入的图标；找不到则回退系统默认图标
        private static IntPtr LoadOwnIcon()
        {
            if (_hInstance != IntPtr.Zero)
            {
                IntPtr h = LoadIcon(_hInstance, new IntPtr(1));            // 常见资源 ID
                if (h != IntPtr.Zero) return h;
                h = LoadIcon(_hInstance, new IntPtr(IDI_APPLICATION));    // 标准 IDI
                if (h != IntPtr.Zero) return h;
            }
            return LoadIcon(IntPtr.Zero, new IntPtr(IDI_APPLICATION));     // 兜底
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetSysColorBrush(int nIndex);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreatePopupMenu();

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string lpNewItem);

        [DllImport("user32.dll")]
        private static extern uint TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved,
            IntPtr hWnd, IntPtr prcRect);

        [DllImport("user32.dll")]
        private static extern bool DestroyMenu(IntPtr hMenu);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        // ---------- 状态 ----------
        private static WndProcDelegate _wndProc;
        private static IntPtr _hwnd;
        private static IntPtr _hInstance;
        private static volatile bool _running = true;
        private static volatile bool _paused = false;
        private static volatile bool _trayActive = false;
        private static volatile int _intervalSec = 30;
        private static int _tickCount = 0;

        // ---------- 入口 ----------
        [STAThread]
        private static int Main(string[] args)
        {
            bool trayMode = true;
            bool testMode = false;
            int interval = 30;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "-test" || a == "--test") testMode = true;
                else if (a == "-notray" || a == "--no-tray") trayMode = false;
                else if ((a == "-i" || a == "--interval") && i + 1 < args.Length)
                {
                    if (int.TryParse(args[++i], out int parsed) && parsed >= 1 && parsed <= 3600)
                        interval = parsed;
                }
                else if (a == "-h" || a == "--help")
                {
                    Console.WriteLine("IdleKicker - 手柄玩游戏时的输入保活工具");
                    Console.WriteLine("用法: IdleKicker.exe [选项]");
                    Console.WriteLine("  -i N    保活间隔秒数(1-3600, 默认30)");
                    Console.WriteLine("  -test   自检模式: 验证空闲计时器能否被重置");
                    Console.WriteLine("  -notray 不显示托盘图标(仅命令行)");
                    Console.WriteLine("托盘右键菜单可暂停/改间隔/退出");
                    return 0;
                }
            }

            _intervalSec = interval;

            if (testMode) return RunSelfTest();
            if (trayMode) return RunWithTray();
            return RunConsole();
        }

        private static int RunSelfTest()
        {
            Console.WriteLine("=== IdleKicker 自检 ===");
            Console.WriteLine("等待 3 秒建立空闲计时器基准...");
            Thread.Sleep(3000);

            uint before = GetIdleMs();
            Console.WriteLine("注入前 IdleMs = " + before);

            SendZeroMouseMove();
            Console.WriteLine("已发送 1 次零位移鼠标输入");
            Thread.Sleep(300);

            uint after = GetIdleMs();
            Console.WriteLine("注入后 IdleMs = " + after);

            if (after < before)
            {
                Console.WriteLine("[成功] 空闲计时器被重置 (" + before + " -> " + after + ")。工具可有效保活。");
                return 0;
            }
            Console.WriteLine("[失败] 空闲计时器未重置。可能是权限或系统策略问题。");
            return 1;
        }

        private static int RunConsole()
        {
            Console.WriteLine("IdleKicker 已启动, 每 " + _intervalSec + " 秒发送一次零位移鼠标输入。按 Ctrl+C 退出。");
            Console.CancelKeyPress += (s, e) => { e.Cancel = true; _running = false; };
            while (_running)
            {
                SendZeroMouseMove();
                Thread.Sleep(_intervalSec * 1000);
            }
            Console.WriteLine("已退出。累计保活 " + _tickCount + " 次。");
            return 0;
        }

        private static int RunWithTray()
        {
            _wndProc = WndProc;
            _hInstance = GetModuleHandle(null);

            WNDCLASSEX wc = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                style = CS_HREDRAW | CS_VREDRAW,
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                hInstance = _hInstance,
                hIcon = LoadOwnIcon(),
                hCursor = LoadCursor(IntPtr.Zero, new IntPtr(IDC_ARROW)),
                hbrBackground = GetSysColorBrush((int)COLOR_WINDOW),
                lpszClassName = "IdleKickerWndClass"
            };

            ushort atom = RegisterClassEx(ref wc);
            if (atom == 0)
            {
                Console.WriteLine("注册窗口类失败, 错误码 " + GetLastError());
                return 1;
            }

            _hwnd = CreateWindowEx(0, "IdleKickerWndClass", "IdleKicker", 0,
                0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, _hInstance, IntPtr.Zero);
            if (_hwnd == IntPtr.Zero)
            {
                Console.WriteLine("创建窗口失败, 错误码 " + GetLastError());
                return 1;
            }

            ShowWindow(_hwnd, SW_HIDE);
            AddTrayIcon();
            _trayActive = true;

            Thread worker = new Thread(KeepAliveLoop);
            worker.IsBackground = true;
            worker.Start();

            MSG msg;
            while (GetMessage(out msg, IntPtr.Zero, 0, 0))
            {
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }

            _trayActive = false;
            RemoveTrayIcon();
            _running = false;
            return 0;
        }

        private static void KeepAliveLoop()
        {
            SendZeroMouseMove();
            while (_running)
            {
                Thread.Sleep(_intervalSec * 1000);
                if (_running && !_paused) SendZeroMouseMove();
            }
        }

        private static uint SendZeroMouseMove()
        {
            INPUT[] inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].U.mi.dwFlags = MOUSEEVENTF_MOVE;
            inputs[0].U.mi.dx = 0;
            inputs[0].U.mi.dy = 0;

            uint sent = SendInput(1, inputs, Marshal.SizeOf<INPUT>());
            if (sent == 1)
            {
                Interlocked.Increment(ref _tickCount);
                if (_trayActive) UpdateTrayTip();
            }
            return GetLastError();
        }

        private static uint GetIdleMs()
        {
            LASTINPUTINFO lii = new LASTINPUTINFO();
            lii.cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>();
            if (GetLastInputInfo(ref lii))
                return (uint)(GetTickCount() - (int)lii.dwTime);
            return 0;
        }

        // ---------- 托盘 ----------
        private static void AddTrayIcon()
        {
            NOTIFYICONDATA nid = new NOTIFYICONDATA
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwnd,
                uID = 1,
                uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
                uCallbackMessage = WM_TRAYICON,
                hIcon = LoadOwnIcon(),
                szTip = BuildTip()
            };
            Shell_NotifyIcon(NIM_ADD, ref nid);
        }

        private static void UpdateTrayTip()
        {
            NOTIFYICONDATA nid = new NOTIFYICONDATA
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwnd,
                uID = 1,
                uFlags = NIF_TIP,
                szTip = BuildTip()
            };
            Shell_NotifyIcon(NIM_MODIFY, ref nid);
        }

        private static string BuildTip()
        {
            string state = _paused ? "已暂停" : "运行中";
            string intervalText = _intervalSec >= 60
                ? (_intervalSec % 60 == 0 ? (_intervalSec / 60) + "分钟" : _intervalSec + "秒")
                : _intervalSec + "秒";
            string tip = "IdleKicker 输入保活 [" + state + "]\n间隔 " + intervalText + " | 已发送 " + _tickCount + " 次\n右键菜单";
            return tip.Length > 127 ? tip.Substring(0, 127) : tip;
        }

        private static void RemoveTrayIcon()
        {
            NOTIFYICONDATA nid = new NOTIFYICONDATA
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATA>(),
                hWnd = _hwnd,
                uID = 1
            };
            Shell_NotifyIcon(NIM_DELETE, ref nid);
        }

        private static void ShowTrayMenu()
        {
            IntPtr menu = CreatePopupMenu();
            if (menu == IntPtr.Zero) return;

            AppendMenu(menu, _paused ? MF_STRING | MF_UNCHECKED : MF_STRING | MF_CHECKED,
                new UIntPtr(IDM_TOGGLE), _paused ? "继续保活" : "暂停保活");
            AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
            AppendMenu(menu, MF_STRING, new UIntPtr(IDM_INTERVAL_30S), "间隔 30 秒" + (_intervalSec == 30 ? "  [当前]" : ""));
            AppendMenu(menu, MF_STRING, new UIntPtr(IDM_INTERVAL_5M), "间隔 5 分钟" + (_intervalSec == 300 ? "  [当前]" : ""));
            AppendMenu(menu, MF_STRING, new UIntPtr(IDM_INTERVAL_30M), "间隔 30 分钟" + (_intervalSec == 1800 ? "  [当前]" : ""));
            AppendMenu(menu, MF_SEPARATOR, UIntPtr.Zero, null);
            AppendMenu(menu, MF_STRING, new UIntPtr(IDM_EXIT), "退出");

            GetCursorPos(out POINT pt);
            SetForegroundWindow(_hwnd);
            uint cmd = TrackPopupMenu(menu, TPM_LEFTALIGN | TPM_RETURNCMD, pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);
            DestroyMenu(menu);

            if (cmd == 0) return;
            switch (cmd)
            {
                case IDM_TOGGLE:
                    _paused = !_paused;
                    if (!_paused) SendZeroMouseMove();
                    UpdateTrayTip();
                    break;
                case IDM_INTERVAL_30S:
                    _intervalSec = 30; UpdateTrayTip(); break;
                case IDM_INTERVAL_5M:
                    _intervalSec = 300; UpdateTrayTip(); break;
                case IDM_INTERVAL_30M:
                    _intervalSec = 1800; UpdateTrayTip(); break;
                case IDM_EXIT:
                    _running = false;
                    PostQuitMessage(0);
                    break;
            }
        }

        private static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case WM_TRAYICON:
                    uint iconMsg = (uint)(lParam.ToInt64() & 0xFFFFFFFF);
                    if (iconMsg == WM_RBUTTONUP || iconMsg == WM_LBUTTONDBLCLK)
                        ShowTrayMenu();
                    return IntPtr.Zero;
                case WM_DESTROY:
                    PostQuitMessage(0);
                    return IntPtr.Zero;
                default:
                    return DefWindowProc(hWnd, msg, wParam, lParam);
            }
        }
    }
}
