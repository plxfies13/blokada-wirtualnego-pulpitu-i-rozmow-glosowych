// BlokPulpitow – blokuje tworzenie nowych pulpitów wirtualnych w Windows 10/11.
// 1) Przechwytuje skrót Win+Ctrl+D (nowy pulpit) i go pomija.
// 2) Pilnuje liczby pulpitów (rejestr Explorera). Jeśli ktoś doda pulpit przez
//    Widok zadań (Win+Tab -> "Nowy pulpit"), aplikacja od razu go zamyka
//    (okna z zamkniętego pulpitu Windows przenosi na sąsiedni, nic nie ginie).
// 3) Opcja "Uruchamiaj przy starcie Windows" (klucz HKCU\...\Run).
//
// Kompilacja (bez instalowania niczego): build.bat

using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("BlokPulpitow")]
[assembly: System.Reflection.AssemblyProduct("BlokPulpitow")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

namespace BlokPulpitow
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool created;
            using (Mutex mutex = new Mutex(true, "Local\\BlokPulpitow_SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("BlokPulpitow już działa (ikona w zasobniku obok zegara).",
                        "BlokPulpitow", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                // Pierwsze uruchomienie bez parametrów -> włącz autostart, jeśli nikt go wcześniej nie wyłączył.
                Autostart.InitDefault();

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp(Array.IndexOf(args, "--autostart") >= 0));
            }
        }
    }

    // ---------------------------------------------------------------- Autostart
    internal static class Autostart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppKey = @"Software\BlokPulpitow";
        private const string ValueName = "BlokPulpitow";

        private static string Command
        {
            get { return "\"" + Application.ExecutablePath + "\" --autostart"; }
        }

        public static bool IsEnabled
        {
            get
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    object v = k == null ? null : k.GetValue(ValueName);
                    return v != null && string.Equals(v.ToString(), Command, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        public static void Set(bool enable)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enable) k.SetValue(ValueName, Command);
                else if (k.GetValue(ValueName) != null) k.DeleteValue(ValueName);
            }
            using (RegistryKey a = Registry.CurrentUser.CreateSubKey(AppKey))
            {
                a.SetValue("AutostartChosen", 1, RegistryValueKind.DWord);
            }
        }

        // Domyślnie autostart włączony; jeśli użytkownik go wyłączył w menu, nie nadpisujemy.
        // Gdy exe zostało przeniesione, poprawiamy ścieżkę w kluczu Run.
        public static void InitDefault()
        {
            bool chosen;
            using (RegistryKey a = Registry.CurrentUser.OpenSubKey(AppKey))
            {
                chosen = a != null && a.GetValue("AutostartChosen") != null;
            }
            bool present;
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                present = k != null && k.GetValue(ValueName) != null;
            }
            if (!chosen || present) Set(true);
        }
    }

    // ------------------------------------------------------------- Aplikacja
    internal sealed class TrayApp : ApplicationContext
    {
        private readonly NotifyIcon _icon;
        private readonly ToolStripMenuItem _miActive;
        private readonly ToolStripMenuItem _miAutostart;
        private readonly System.Windows.Forms.Timer _timer;
        private readonly KeyboardBlocker _blocker;
        private int _removing; // 0/1 – czy trwa zamykanie nadmiarowych pulpitów
        private bool _active = true;
        private int _ticks;

        public TrayApp(bool fromAutostart)
        {
            _blocker = new KeyboardBlocker();
            _blocker.Start();

            _miActive = new ToolStripMenuItem("Blokada aktywna", null, delegate { ToggleActive(); });
            _miActive.Checked = true;
            _miAutostart = new ToolStripMenuItem("Uruchamiaj przy starcie Windows", null, delegate { ToggleAutostart(); });
            _miAutostart.Checked = Autostart.IsEnabled;

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(new ToolStripLabel("BlokPulpitow 1.0") { Enabled = false });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_miActive);
            menu.Items.Add(_miAutostart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Zamknij", null, delegate { ExitThread(); }));
            menu.Opening += delegate { _miAutostart.Checked = Autostart.IsEnabled; };

            _icon = new NotifyIcon();
            _icon.Icon = SystemIcons.Shield;
            _icon.Text = "BlokPulpitow – blokada nowych pulpitów";
            _icon.ContextMenuStrip = menu;
            _icon.Visible = true;

            _timer = new System.Windows.Forms.Timer();
            _timer.Interval = 400;
            _timer.Tick += delegate
            {
                if (_blocker.BlockedPending)
                {
                    _blocker.BlockedPending = false;
                    ShowTip("Tworzenie nowych pulpitów jest zablokowane.");
                }
                // co ~60 s odświeżamy hook klawiatury (Windows potrafi go po cichu odpiąć)
                if (++_ticks % 150 == 0 && _removing == 0) _blocker.Restart();
                CheckDesktops();
            };
            _timer.Start();

            if (!fromAutostart)
                ShowTip("Działa w tle. Kliknij prawym na ikonę tarczy, aby zmienić ustawienia.");
        }

        private void ToggleActive()
        {
            _active = !_active;
            _miActive.Checked = _active;
            _blocker.Enabled = _active;
            ShowTip(_active ? "Blokada włączona." : "Blokada wyłączona.");
        }

        private void ToggleAutostart()
        {
            try
            {
                Autostart.Set(!Autostart.IsEnabled);
                _miAutostart.Checked = Autostart.IsEnabled;
                ShowTip(_miAutostart.Checked ? "Autostart włączony." : "Autostart wyłączony.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Nie udało się zmienić autostartu:\n" + ex.Message, "BlokPulpitow",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ShowTip(string text)
        {
            _icon.ShowBalloonTip(2500, "BlokPulpitow", text, ToolTipIcon.Info);
        }

        private void CheckDesktops()
        {
            if (!_active || _removing == 1) return;
            if (VirtualDesktops.Count() <= 1) return;

            _removing = 1;
            ShowTip("Wykryto nowy pulpit – zamykam go.");
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { VirtualDesktops.CollapseToOne(); }
                catch { }
                finally { _removing = 0; }
            });
        }

        protected override void ExitThreadCore()
        {
            _timer.Stop();
            _blocker.Dispose();
            _icon.Visible = false;
            _icon.Dispose();
            base.ExitThreadCore();
        }
    }

    // ----------------------------------------------------- Pulpity wirtualne
    internal static class VirtualDesktops
    {
        private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";

        // Lista GUID-ów pulpitów (16 bajtów na pulpit). Brak wartości = jeden pulpit.
        public static int Count()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key))
                {
                    byte[] ids = k == null ? null : k.GetValue("VirtualDesktopIDs") as byte[];
                    if (ids == null || ids.Length < 16) return 1;
                    return ids.Length / 16;
                }
            }
            catch { return 1; }
        }

        // Przechodzi na ostatni pulpit i zamyka go (Win+Ctrl+F4), aż zostanie jeden.
        // Windows przenosi okna z zamykanego pulpitu na sąsiedni.
        public static void CollapseToOne()
        {
            for (int guard = 0; guard < 30; guard++)
            {
                int n = Count();
                if (n <= 1) return;

                for (int i = 0; i < n - 1; i++)
                {
                    KeySender.Combo(KeySender.VK_RIGHT);
                    Thread.Sleep(120);
                }
                Thread.Sleep(250);
                KeySender.Combo(KeySender.VK_F4);
                Thread.Sleep(600);
            }
        }
    }

    internal static class KeySender
    {
        public const byte VK_LWIN = 0x5B, VK_CONTROL = 0x11, VK_RIGHT = 0x27, VK_F4 = 0x73;
        private const uint KEYEVENTF_EXTENDEDKEY = 0x1, KEYEVENTF_KEYUP = 0x2;

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        // Win+Ctrl+<key>; dodatkowy znacznik pozwala hookowi rozpoznać własne naciśnięcia.
        public static void Combo(byte key)
        {
            UIntPtr tag = KeyboardBlocker.OwnTag;
            uint ext = key == VK_RIGHT ? KEYEVENTF_EXTENDEDKEY : 0;
            keybd_event(VK_LWIN, 0, KEYEVENTF_EXTENDEDKEY, tag);
            keybd_event(VK_CONTROL, 0, 0, tag);
            keybd_event(key, 0, ext, tag);
            keybd_event(key, 0, ext | KEYEVENTF_KEYUP, tag);
            keybd_event(VK_CONTROL, 0, KEYEVENTF_KEYUP, tag);
            keybd_event(VK_LWIN, 0, KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP, tag);
        }
    }

    // ------------------------------------------- Blokada skrótu Win+Ctrl+D
    internal sealed class KeyboardBlocker : IDisposable
    {
        public static readonly UIntPtr OwnTag = new UIntPtr(0x424C4B50); // "BLKP"

        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
        private const int VK_D = 0x44, VK_S = 0x53,VK_LWIN = 0x5B, VK_RWIN = 0x5C, VK_CONTROL = 0x11;

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode, scanCode, flags, time;
            public UIntPtr dwExtraInfo;
        }

        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc fn, IntPtr hMod, uint threadId);
        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandle(string name);

        private readonly HookProc _proc; // trzymamy referencję, żeby GC nie zebrał delegata
        private IntPtr _hook = IntPtr.Zero;
        public bool Enabled = true;

        public KeyboardBlocker() { _proc = Callback; }

        public void Start()
        {
            using (Process p = Process.GetCurrentProcess())
            using (ProcessModule m = p.MainModule)
            {
                _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(m.ModuleName), 0);
            }
        }

        // Windows po cichu odpina hook, jeśli kiedyś odpowie za wolno – odświeżamy go co jakiś czas.
        public void Restart()
        {
            if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
            Start();
        }

        private static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        // Stan modyfikatorów śledzimy sami (GetAsyncKeyState bywa nieaktualny w hooku).
        private bool _lWin, _rWin, _lCtrl, _rCtrl;
        private const int VK_LCONTROL = 0xA2, VK_RCONTROL = 0xA3;
        private const int WM_KEYUP = 0x101, WM_SYSKEYUP = 0x105;

        private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = wParam.ToInt32();
                bool down = msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN;
                bool up = msg == WM_KEYUP || msg == WM_SYSKEYUP;
                KBDLLHOOKSTRUCT k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                int vk = (int)k.vkCode;

                if (down || up)
                {
                    if (vk == VK_LWIN) _lWin = down;
                    else if (vk == VK_RWIN) _rWin = down;
                    else if (vk == VK_LCONTROL || vk == VK_CONTROL) _lCtrl = down;
                    else if (vk == VK_RCONTROL) _rCtrl = down;
                }

                // Blokowane: Win+Ctrl+D (nowy pulpit) i Win+Ctrl+S
                if (Enabled && (vk == VK_D || vk == VK_S) && k.dwExtraInfo != OwnTag)
                {
                    bool win = _lWin || _rWin || Down(VK_LWIN) || Down(VK_RWIN);
                    bool ctrl = _lCtrl || _rCtrl || Down(VK_CONTROL);
                    if (win && ctrl)
                    {
                        if (down && vk == VK_D) BlockedPending = true; // dymek pokaże timer, hook musi być szybki
                        return new IntPtr(1); // połykamy klawisz (wciśnięcie i puszczenie)
                    }
                }
            }
            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        public volatile bool BlockedPending;

        public void Dispose()
        {
            if (_hook != IntPtr.Zero) { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
        }
    }
}
