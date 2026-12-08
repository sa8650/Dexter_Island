using System.Runtime.InteropServices;

namespace DesktopControlCenter.Infrastructure.Windows;

/// <summary>
/// A minimal message-only window that exists solely to receive <c>WM_HOTKEY</c>.
/// </summary>
/// <remarks>
/// It is created on a dedicated background thread which runs its own message
/// loop, so the hotkey keeps working even while the WPF window is hidden and
/// never depends on the UI thread being idle.
/// </remarks>
internal sealed class HotkeyMessageWindow : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const string WindowClassName = "DesktopControlCenter.HotkeyWindow";

    private readonly ManualResetEventSlim _ready = new(false);
    private readonly Thread _thread;
    private readonly WindowProcedure _procedure;
    private IntPtr _windowHandle;
    private uint _threadId;
    private bool _disposed;

    internal HotkeyMessageWindow()
    {
        _procedure = WindowProc;
        _thread = new Thread(ThreadMain)
        {
            IsBackground = true,
            Name = "Hotkey message pump",
        };
        _thread.Start();

        if (!_ready.Wait(TimeSpan.FromSeconds(5)))
        {
            throw new InvalidOperationException("The hotkey message window could not be created.");
        }
    }

    /// <summary>Raised on the message thread when a registered hotkey fires.</summary>
    internal event EventHandler? HotkeyMessage;

    internal bool TryRegister(int id, uint modifiers, uint virtualKey)
    {
        if (_windowHandle == IntPtr.Zero)
        {
            return false;
        }

        return RegisterHotKey(_windowHandle, id, modifiers, virtualKey);
    }

    internal bool TryUnregister(int id)
    {
        if (_windowHandle == IntPtr.Zero)
        {
            return false;
        }

        return UnregisterHotKey(_windowHandle, id);
    }

    private void ThreadMain()
    {
        _threadId = GetCurrentThreadId();

        WndClass wndClass = new()
        {
            lpfnWndProc = _procedure,
            hInstance = GetModuleHandle(null),
            lpszClassName = WindowClassName,
        };

        RegisterClass(ref wndClass);

        // HWND_MESSAGE (-3) makes this a message-only window: it is invisible,
        // is not enumerated and cannot be activated.
        _windowHandle = CreateWindowEx(
            0, WindowClassName, "Hotkey", 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, wndClass.hInstance, IntPtr.Zero);

        _ready.Set();

        if (_windowHandle == IntPtr.Zero)
        {
            return;
        }

        while (GetMessage(out Message message, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref message);
            DispatchMessage(ref message);
        }

        DestroyWindow(_windowHandle);
        _windowHandle = IntPtr.Zero;
    }

    private IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WmHotkey)
        {
            HotkeyMessage?.Invoke(this, EventArgs.Empty);
            return IntPtr.Zero;
        }

        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    /// <summary>Stops the message pump and joins the message thread.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_threadId != 0)
        {
            PostThreadMessage(_threadId, 0x0012 /* WM_QUIT */, IntPtr.Zero, IntPtr.Zero);
        }

        _thread.Join(TimeSpan.FromSeconds(2));
        _ready.Dispose();
    }

    private delegate IntPtr WindowProcedure(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClass
    {
        public uint style;
        public WindowProcedure lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClass(ref WndClass lpWndClass);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out Message lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Message lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref Message lpMsg);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
}
