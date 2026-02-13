using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using Serilog;

namespace CiderKeybinder.Services;

public interface IGlobalKeyboardHook : IDisposable
{
    void Start();
    void Stop();
    event Action<Key, ModifierKeys, bool>? KeyEvent;
}

public class GlobalKeyboardHook : IGlobalKeyboardHook
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;

    private IntPtr _hookId = IntPtr.Zero;
    private NativeMethods.LowLevelKeyboardProc? _proc;
    private ModifierKeys _currentModifiers = ModifierKeys.None;

    public event Action<Key, ModifierKeys, bool>? KeyEvent;

    public void Start()
    {
        if (_hookId != IntPtr.Zero) return;
        _proc = HookCallback;
        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule!;
        _hookId = NativeMethods.SetWindowsHookEx(
            WH_KEYBOARD_LL, _proc,
            NativeMethods.GetModuleHandle(module.ModuleName), 0);
        Log.Information("Global keyboard hook installed (handle {HookId})", _hookId);
    }

    public void Stop()
    {
        if (_hookId == IntPtr.Zero) return;
        NativeMethods.UnhookWindowsHookEx(_hookId);
        Log.Information("Global keyboard hook uninstalled");
        _hookId = IntPtr.Zero;
        _proc = null;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int vkCode = Marshal.ReadInt32(lParam);
            int msg = wParam.ToInt32();
            bool isKeyDown = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
            bool isKeyUp = msg == WM_KEYUP || msg == WM_SYSKEYUP;

            if (isKeyDown || isKeyUp)
            {
                var key = KeyInterop.KeyFromVirtualKey(vkCode);
                UpdateModifiers(key, isKeyDown);

                bool isModifierKey = key is Key.LeftCtrl or Key.RightCtrl
                    or Key.LeftAlt or Key.RightAlt
                    or Key.LeftShift or Key.RightShift
                    or Key.LWin or Key.RWin;

                if (!isModifierKey)
                {
                    Log.Verbose("Key {Key} {State} (modifiers: {Modifiers})", key, isKeyDown ? "down" : "up", _currentModifiers);
                    KeyEvent?.Invoke(key, _currentModifiers, isKeyDown);
                }
            }
        }

        return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private void UpdateModifiers(Key key, bool isDown)
    {
        ModifierKeys flag = key switch
        {
            Key.LeftCtrl or Key.RightCtrl => ModifierKeys.Control,
            Key.LeftAlt or Key.RightAlt => ModifierKeys.Alt,
            Key.LeftShift or Key.RightShift => ModifierKeys.Shift,
            Key.LWin or Key.RWin => ModifierKeys.Windows,
            _ => ModifierKeys.None
        };

        if (flag == ModifierKeys.None) return;

        if (isDown)
            _currentModifiers |= flag;
        else
            _currentModifiers &= ~flag;
    }

    public void Dispose()
    {
        Stop();
    }

    private static class NativeMethods
    {
        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);
    }
}
