using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace labsync_desktop
{
    /// <summary>
    /// Blocks system-level key combinations (Windows key / Alt+Tab) that the lock
    /// screen cannot catch via normal WinForms key handling. Installed via a
    /// low-level keyboard hook while the PC is locked.
    /// </summary>
    public static class KeyboardGuard
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_SYSKEYDOWN = 0x0104;

        private const int VK_LWIN = 0x5B;
        private const int VK_RWIN = 0x5C;
        private const int VK_TAB = 0x09;
        private const int VK_ESCAPE = 0x1B;
        private const int VK_LMENU = 0xA4;
        private const int VK_RMENU = 0xA5;
        private const int VK_CONTROL = 0x11;
        private const int VK_LCONTROL = 0xA2;
        private const int VK_RCONTROL = 0xA3;
        private const int VK_APPS = 0x5D;

        private static IntPtr _hookId = IntPtr.Zero;
        private static HookProc _proc;

        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        public static void Enable()
        {
            if (_hookId != IntPtr.Zero)
            {
                return;
            }

            _proc = HookCallback;
            using (var curProcess = Process.GetCurrentProcess())
            using (var curModule = curProcess.MainModule)
            {
                _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc,
                    GetModuleHandle(curModule.ModuleName), 0);
            }
        }

        public static void Disable()
        {
            if (_hookId == IntPtr.Zero)
            {
                return;
            }
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                var vk = Marshal.ReadInt32(lParam);
                var isDown = wParam.ToInt32() == WM_KEYDOWN || wParam.ToInt32() == WM_SYSKEYDOWN;

                // Block the Windows key (Win+Tab, Win+D, Win+L, Win+E, ...).
                if (vk == VK_LWIN || vk == VK_RWIN)
                {
                    return new IntPtr(1);
                }

                // Block Apps/Context-Menu key.
                if (vk == VK_APPS)
                {
                    return new IntPtr(1);
                }

                // Block Ctrl+Esc (OS synonym for Win → Start Menu) when locked.
                var ctrlDown = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0
                    || (GetAsyncKeyState(VK_LCONTROL) & 0x8000) != 0
                    || (GetAsyncKeyState(VK_RCONTROL) & 0x8000) != 0;
                if (isDown && ctrlDown && vk == VK_ESCAPE)
                {
                    return new IntPtr(1);
                }

                // Block Esc alone when locked (prevents Start Menu via Ctrl+Esc race and stray Esc).
                if (isDown && vk == VK_ESCAPE)
                {
                    return new IntPtr(1);
                }

                // Block Alt+Tab / Alt+Esc task switching.
                var altDown = (GetAsyncKeyState(VK_LMENU) & 0x8000) != 0
                    || (GetAsyncKeyState(VK_RMENU) & 0x8000) != 0;
                if (isDown && altDown && (vk == VK_TAB || vk == VK_ESCAPE))
                {
                    return new IntPtr(1);
                }
            }
            return CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
    }
}
