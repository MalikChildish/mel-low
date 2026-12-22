using System;
using System.Text;
using UnityEngine;
using System.Runtime.InteropServices;

public class TransparentWindow : MonoBehaviour
{
    public struct MARGINS
    {
        public int leftWidth, rightWidth, topHeight, bottomHeight;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT { public int X; public int Y; }

    delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder name, int maxCount);
    [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll")] static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
    [DllImport("user32.dll")] static extern int BringWindowToTop(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
    [DllImport("Dwmapi.dll")] static extern uint DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS margins);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int nIndex);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT lpPoint);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);
    [DllImport("user32.dll")] static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    const int  GWL_STYLE      = -16;
    const long WS_MINIMIZEBOX = 0x00020000L;
    const long WS_SYSMENU     = 0x00080000L;

    public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    const int  GWL_EXSTYLE              = -20;
    const long WS_EX_LAYERED            = 0x00080000L;
    const long WS_EX_TRANSPARENT        = 0x00000020L;

    [Tooltip("Frame cap for the overlay. Lower uses less GPU.")]
    [Range(15, 144)] public int targetFrameRate = 60;

    static IntPtr _hwnd;
    bool          _clickThrough;
    SettingsUI    _settingsUI;

    public static IntPtr Hwnd
    {
        get
        {
            if (_hwnd == IntPtr.Zero) _hwnd = FindMainWindow();
            return _hwnd;
        }
    }

    static IntPtr FindMainWindow()
    {
        uint   pid   = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
        IntPtr found = IntPtr.Zero;
        var    name  = new StringBuilder(64);
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out uint owner);
            if (owner != pid) return true;
            name.Length = 0;
            GetClassName(h, name, name.Capacity);
            if (name.ToString() != "UnityWndClass") return true;
            found = h;
            return false;
        }, IntPtr.Zero);
        return found != IntPtr.Zero ? found : GetActiveWindow();
    }

    public static Vector2 CursorWindowPos()
    {
        GetCursorPos(out POINT p);
        if (_hwnd != IntPtr.Zero) ScreenToClient(_hwnd, ref p);
        return new Vector2(p.X, Screen.height - p.Y);
    }

    void Start()
    {
#if !UNITY_EDITOR
        Application.runInBackground = true;
        QualitySettings.vSyncCount  = 0;
        Application.targetFrameRate = targetFrameRate;

        IntPtr hwnd = Hwnd;

        MARGINS margins = new MARGINS { leftWidth = -1 };
        DwmExtendFrameIntoClientArea(hwnd, ref margins);

        long winStyle = (long)GetWindowLongPtr(hwnd, GWL_STYLE);
        SetWindowLongPtr(hwnd, GWL_STYLE, (IntPtr)(winStyle | WS_MINIMIZEBOX | WS_SYSMENU));

        BringWindowToTop(hwnd);

        int screenW = GetSystemMetrics(0);
        int screenH = GetSystemMetrics(1);
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, screenW, screenH, 0);

        SetClickThrough(true);
        _settingsUI = FindAnyObjectByType<SettingsUI>();
#endif
    }

    void Update()
    {
#if !UNITY_EDITOR
        Vector2 cp  = CursorWindowPos();
        Ray     ray = Camera.main.ScreenPointToRay(new Vector3(cp.x, cp.y, 0));
        bool overAvatar = Physics.Raycast(ray)
                       || (_settingsUI != null && _settingsUI.IsPointerOverUI())
                       || AvatarDrag.IsDragging
                       || CalculatorPopup.IsDragging;
        if (overAvatar != !_clickThrough)
            SetClickThrough(!overAvatar);
#endif
    }

    void OnApplicationQuit() => PlayerPrefs.Save();

    void SetClickThrough(bool on)
    {
        _clickThrough = on;
        long style = (long)GetWindowLongPtr(_hwnd, GWL_EXSTYLE) | WS_EX_LAYERED;
        style = on ? style | WS_EX_TRANSPARENT : style & ~WS_EX_TRANSPARENT;
        SetWindowLongPtr(_hwnd, GWL_EXSTYLE, (IntPtr)style);
    }
}
