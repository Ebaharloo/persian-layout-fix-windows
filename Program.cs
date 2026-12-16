using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PersianLayoutFix
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool createdNew;
            try
            {
                using (var mutex = new Mutex(true, "PersianLayoutFix_SingleInstance_Mutex", out createdNew))
                {
                    if (!createdNew)
                    {
                            MessageBox.Show("Persian Layout Fix is already running. Check the system tray (near clock, ^ hidden icons).", "Persian Layout Fix", MessageBoxButtons.OK, MessageBoxIcon.Information);
                            return;
                        }
                        ApplicationConfiguration.Initialize();
                        Application.Run(new HiddenForm());
                }
            }
            catch (Exception ex)
            {
                try { MessageBox.Show("Startup error: " + ex.Message, "Persian Layout Fix", MessageBoxButtons.OK, MessageBoxIcon.Error); } catch { }
            }
        }
    }

    class HotkeyConfig
    {
        public bool Alt { get; set; } = true;
        public bool Ctrl { get; set; } = false;
        public bool Shift { get; set; } = true;
        public bool Win { get; set; } = false;
        public string Key { get; set; } = "P";
    }

    class HiddenForm : Form
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_MAIN = 1;
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_WIN = 0x0008;

        private NotifyIcon tray;
        private bool busy;
        private HotkeyConfig cfg;
        private string cfgPath;

        public HiddenForm()
        {
            ShowInTaskbar = false;
            WindowState = FormWindowState.Minimized;
            Visible = false;
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(1, 1);

            cfgPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PersianLayoutFixApp", "config.json");
            cfg = LoadConfig();

            Icon appIcon = LoadIcon();
            tray = new NotifyIcon { Icon = appIcon, Text = "Persian Layout Fix", Visible = true };
            tray.DoubleClick += (_, __) => ShowSettings();
            tray.BalloonTipClicked += (_, __) => ShowSettings();

            var menu = new ContextMenuStrip();
            menu.Items.Add("Convert now (Alt+Shift+P default)", null, (_, __) => TriggerConvert());
            menu.Items.Add("Settings...", null, (_, __) => ShowSettings());
            menu.Items.Add("How to use", null, (_, __) => ShowHelp());
            menu.Items.Add("Exit", null, (_, __) => Application.Exit());
            tray.ContextMenuStrip = menu;
        }

        Icon LoadIcon()
        {
            try
            {
                var ico = Path.Combine(AppContext.BaseDirectory, "app.ico");
                if (File.Exists(ico)) return new Icon(ico);
            }
            catch { }
            try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application; } catch { }
            return SystemIcons.Application;
        }

        HotkeyConfig LoadConfig()
        {
            try
            {
                if (File.Exists(cfgPath))
                {
                    var json = File.ReadAllText(cfgPath);
                    return JsonSerializer.Deserialize<HotkeyConfig>(json) ?? new HotkeyConfig();
                }
            }
            catch { }
            return new HotkeyConfig();
        }

        void SaveConfig()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cfgPath));
                File.WriteAllText(cfgPath, JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyHotkey(true);
            BeginInvoke(new Action(() => tray.ShowBalloonTip(6000, "Persian Layout Fix", $"Running in tray. Hotkey: {HotkeyText()}. Select text and press hotkey to convert.", ToolTipIcon.Info)));
        }

        bool _hotkeyOk;

        string KeyDisplay(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return "P";
            key = key.Trim();
            if (key == "`") return "`";
            return key.ToUpperInvariant();
        }

        string HotkeyText()
        {
            var parts = new List<string>();
            if (cfg.Ctrl) parts.Add("Ctrl");
            if (cfg.Alt) parts.Add("Alt");
            if (cfg.Shift) parts.Add("Shift");
            if (cfg.Win) parts.Add("Win");
            parts.Add(KeyDisplay(cfg.Key));
            return string.Join("+", parts);
        }

        void ApplyHotkey(bool showError)
        {
            UnregisterHotKey(Handle, HOTKEY_MAIN);
            uint mod = 0;
            if (cfg.Alt) mod |= MOD_ALT;
            if (cfg.Ctrl) mod |= MOD_CONTROL;
            if (cfg.Shift) mod |= MOD_SHIFT;
            if (cfg.Win) mod |= MOD_WIN;
            uint vk = VkFromString(cfg.Key);
            if (vk == 0) { vk = 0x50; cfg.Key = "P"; }
            bool ok = RegisterHotKey(Handle, HOTKEY_MAIN, mod, vk);
            _hotkeyOk = ok;
            if (!ok && showError)
                tray.ShowBalloonTip(6000, "Persian Layout Fix", $"Hotkey {HotkeyText()} not available (used by Windows or another app). Open Settings and choose another.", ToolTipIcon.Warning);
            else if (ok)
                tray.Text = "Persian Layout Fix - " + HotkeyText();
        }

        uint VkFromString(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return 0x50;
            key = key.Trim();
            if (key.Length == 1)
            {
                char c = char.ToUpperInvariant(key[0]);
                if (c >= 'A' && c <= 'Z') return (uint)c;
                if (c >= '0' && c <= '9') return (uint)c;
                return key[0] switch
                {
                    '`' or '~' => 0xC0, // VK_OEM_3
                    '-' or '_' => 0xBD, // VK_OEM_MINUS
                    '=' or '+' => 0xBB, // VK_OEM_PLUS
                    '[' or '{' => 0xDB, // VK_OEM_4
                    ']' or '}' => 0xDD, // VK_OEM_6
                    '\\' or '|' => 0xDC, // VK_OEM_5
                    ';' or ':' => 0xBA, // VK_OEM_1
                    '\'' or '"' => 0xDE, // VK_OEM_7
                    ',' or '<' => 0xBC, // VK_OEM_COMMA
                    '.' or '>' => 0xBE, // VK_OEM_PERIOD
                    '/' or '?' => 0xBF, // VK_OEM_2
                    _ => 0
                };
            }
            var u = key.ToUpperInvariant();
            if (u.StartsWith("F") && int.TryParse(u.Substring(1), out int fn) && fn >= 1 && fn <= 24) return (uint)(0x70 + fn - 1);
            return u switch
            {
                "SPACE" => 0x20,
                "TAB" => 0x09,
                "ENTER" or "RETURN" => 0x0D,
                "ESC" or "ESCAPE" => 0x1B,
                "INSERT" or "INS" => 0x2D,
                "DELETE" or "DEL" => 0x2E,
                "HOME" => 0x24,
                "END" => 0x23,
                "PAGEUP" => 0x21,
                "PAGEDOWN" => 0x22,
                "BACKQUOTE" or "OEM3" or "GRAVE" => 0xC0,
                _ => 0
            };
        }

        void ShowHelp()
        {
            MessageBox.Show(
                "1) Run app (tray icon near clock).\n" +
                "2) Select text in any app (Notepad, browser, Word...).\n" +
                $"3) Press hotkey: {HotkeyText()}.\n" +
                "4) Selected text is converted and replaced.\n\n" +
                "Direction: if text has Persian chars → Persian→English; else English letters/digits/symbols → English-layout→Persian.\n" +
                "Tip: if app cannot control another app, run this app as Administrator. Some apps block simulated keys.\n" +
                "Right-click tray icon for Settings/Exit.",
                "Persian Layout Fix", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void ShowSettings()
        {
            using var dlg = new Form
            {
                Text = "Persian Layout Fix - Settings",
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterScreen,
                MinimizeBox = false,
                MaximizeBox = false,
                Width = 360,
                Height = 240,
                Icon = tray.Icon
            };
            var cbAlt = new CheckBox { Text = "Alt", Left = 20, Top = 20, Width = 60, Checked = cfg.Alt };
            var cbCtrl = new CheckBox { Text = "Ctrl", Left = 90, Top = 20, Width = 60, Checked = cfg.Ctrl };
            var cbShift = new CheckBox { Text = "Shift", Left = 160, Top = 20, Width = 70, Checked = cfg.Shift };
            var cbWin = new CheckBox { Text = "Win", Left = 240, Top = 20, Width = 60, Checked = cfg.Win };
            var lblKey = new Label { Text = "Key (A-Z, 0-9, F1-F12, or ` - = [ ] ; ' , . /):", Left = 20, Top = 60, Width = 320 };
            var tbKey = new TextBox { Left = 20, Top = 85, Width = 120, Text = cfg.Key };
            var info = new Label { Left = 20, Top = 120, Width = 300, Height = 40, Text = "App runs in tray with icon. Only one instance allowed. Hotkey works system-wide." };
            var btnSave = new Button { Text = "Save", Left = 150, Top = 160, Width = 80, DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Left = 240, Top = 160, Width = 80, DialogResult = DialogResult.Cancel };
            dlg.Controls.AddRange(new Control[] { cbAlt, cbCtrl, cbShift, cbWin, lblKey, tbKey, info, btnSave, btnCancel });
            dlg.AcceptButton = btnSave; dlg.CancelButton = btnCancel;
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                cfg.Alt = cbAlt.Checked; cfg.Ctrl = cbCtrl.Checked; cfg.Shift = cbShift.Checked; cfg.Win = cbWin.Checked;
                cfg.Key = string.IsNullOrWhiteSpace(tbKey.Text) ? "P" : tbKey.Text.Trim().ToUpperInvariant();
                SaveConfig();
                ApplyHotkey(true);
                tray.ShowBalloonTip(3000, "Persian Layout Fix", $"Hotkey set: {HotkeyText()}", ToolTipIcon.Info);
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try { UnregisterHotKey(Handle, HOTKEY_MAIN); } catch { }
            try { tray.Visible = false; tray.Dispose(); } catch { }
            base.OnFormClosing(e);
        }

        void TriggerConvert()
        {
            if (busy) return;
            busy = true;
            try { } catch { }
            // never throw from here
            BeginInvoke(new Action(async () => { try { await ConvertSelectionAsync(); } finally { busy = false; } }));
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_MAIN)
            {
                TriggerConvert();
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        async Task ConvertSelectionAsync()
        {
            string original = null;
            IDataObject oldObj = null;
            try
            {
                // wait for user to release hotkey modifiers so simulated Ctrl+C works cleanly
                for (int i = 0; i < 40; i++)
                {
                    if (!IsModifierDown()) break;
                    await Task.Delay(25);
                }
                await Task.Delay(30);

                oldObj = TryGetClipboard();
                if (Clipboard.ContainsText()) original = Clipboard.GetText();

                // copy selection: sentinel on clipboard, send Ctrl+C, poll for clipboard != sentinel
                const string MARK = "\u0001PLF_MARK\u0001";
                TrySetClipboardText(MARK);
                await Task.Delay(30);
                string selected = null;
                for (int attempt = 0; attempt < 3 && selected == null; attempt++)
                {
                    TrySetClipboardText(MARK);
                    SendCtrlC();
                    for (int i = 0; i < 40; i++)  // up to 400ms per attempt
                    {
                        await Task.Delay(10);
                        if (Clipboard.ContainsText())
                        {
                            var t = Clipboard.GetText();
                            if (!string.IsNullOrEmpty(t) && t != MARK) { selected = t; break; }
                        }
                    }
                }
                if (selected == null)
                {
                    RestoreClipboard(oldObj, original);
                    tray.ShowBalloonTip(3000, "Persian Layout Fix", "No selected text captured. Select text, release keys, then press hotkey. In Word try running app as Administrator.", ToolTipIcon.Warning);
                    return;
                }

                string converted = Converter.Convert(selected);
                if (converted == selected)
                {
                    RestoreClipboard(oldObj, original);
                    tray.ShowBalloonTip(2000, "Persian Layout Fix", "Nothing to convert.", ToolTipIcon.Info);
                    return;
                }

                Clipboard.SetText(converted);
                await Task.Delay(20);
                SendCtrlV();
                await Task.Delay(120);
                RestoreClipboard(oldObj, original);
            }
            catch (Exception ex)
            {
                try { RestoreClipboard(oldObj, original); } catch { }
                try { tray.ShowBalloonTip(3000, "Persian Layout Fix", "Error: " + ex.Message, ToolTipIcon.Error); } catch { }
            }
        }

        bool IsModifierDown()
        {
            return (GetAsyncKeyState(0x10) & 0x8000) != 0 || // SHIFT
                   (GetAsyncKeyState(0x11) & 0x8000) != 0 || // CTRL
                   (GetAsyncKeyState(0x12) & 0x8000) != 0 || // ALT
                   (GetAsyncKeyState(0x5B) & 0x8000) != 0 || // LWIN
                   (GetAsyncKeyState(0x5C) & 0x8000) != 0;   // RWIN
        }

        void SendCtrlC() => SendCtrlKey(0x43);
        void SendCtrlV() => SendCtrlKey(0x56);

        IDataObject TryGetClipboard() { try { return Clipboard.GetDataObject(); } catch { return null; } }
        void TrySetClipboardText(string t) { try { Clipboard.SetText(t); } catch { } }
        void RestoreClipboard(IDataObject oldObj, string original)
        {
            try
            {
                if (oldObj != null) { Clipboard.SetDataObject(oldObj, true); return; }
                if (original != null) Clipboard.SetText(original);
            }
            catch { }
        }

        void SendCtrlKey(ushort vk)
        {
            // scan code: WinUI/XAML apps (new Notepad) may ignore vk-only synthesized keys
            ushort scan = ScanForVk(vk);
            uint flagsDown = scan != 0 ? 8u /*KEYEVENTF_SCANCODE*/ : 0;
            var inputs = new INPUT[4];
            inputs[0] = MakeKey(0x11, 0x1D, flagsDown);
            inputs[1] = MakeKey(vk, scan, flagsDown);
            inputs[2] = MakeKey(vk, scan, flagsDown | 2);
            inputs[3] = MakeKey(0x11, 0x1D, flagsDown | 2);
            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        static ushort ScanForVk(ushort vk)
        {
            return vk switch
            {
                0x11 => 0x1D, 0x10 => 0x2A, 0x43 => 0x2E, 0x56 => 0x2F,
                _ => 0,
            };
        }

        static INPUT MakeKey(ushort vk, ushort scan, uint flags) => new INPUT { type = 1, U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags } } };


        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int count);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);

        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public InputUnion U; }
        [StructLayout(LayoutKind.Explicit, Size = 32)] struct InputUnion
        {
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public MOUSEINPUT mi; // must be present: cbSize must be 40 or SendInput fails with error 87
        }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public UIntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public UIntPtr dwExtraInfo; }
    }

    static class Converter
    {
        // layout read live from the user's installed Windows Persian layout (ToUnicodeEx, unshifted keys only)
        static readonly Dictionary<char, char> EnToFa = new Dictionary<char, char>
        {
            {'q','ض'},{'w','ص'},{'e','ث'},{'r','ق'},{'t','ف'},{'y','غ'},{'u','ع'},
            {'i','ه'},{'o','خ'},{'p','ح'},{'a','ش'},{'s','س'},{'d','ی'},{'f','ب'},
            {'g','ل'},{'h','ا'},{'j','ت'},{'k','ن'},{'l','م'},{'m','ئ'},{'n','د'},
            {'z','ظ'},{'x','ط'},{'c','ز'},{'v','ر'},{'b','ذ'},
            {';','ک'},{'\'','گ'},{'[','ج'},{']','چ'},{'\\','پ'},{',','و'},
            {'.','.'},{'/','/'},{'-','-'},{'=','='},{'`','÷'},
            {'(',')'},{'1','1'},{'2','2'},{'3','3'},{'4','4'},{'5','5'},{'6','6'},
            {'7','7'},{'8','8'},{'9','9'},{'0','0'},{' ',' '},
        };

        public static string Convert(string text)
        {
            // capitals fold to lowercase before mapping (user request: no shift variants)
            text = text.ToLowerInvariant();
            if (IsPersian(text)) return ConvertFaToEn(text);
            return ConvertEnToFa(text);
        }

        static bool IsPersian(string text)
        {
            foreach (char c in text)
                if (c >= '\u0600' && c <= '\u06FF') return true;
            return false;
        }

        static string ConvertFaToEn(string text)
        {
            var sb = new System.Text.StringBuilder(text.Length);
            foreach (char c in text)
            {
                bool hit = false;
                foreach (var kv in EnToFa)
                    if (kv.Value.ToString() == c.ToString()) { sb.Append(kv.Key); hit = true; break; }
                if (!hit) sb.Append(c);
            }
            return sb.ToString();
        }

        static string ConvertEnToFa(string text)
        {
            var sb = new System.Text.StringBuilder(text.Length);
            foreach (char c in text)
                sb.Append(EnToFa.TryGetValue(c, out var v) ? v : c.ToString());
            return sb.ToString();
        }
    }
}