using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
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
        public bool Sound { get; set; } = true;
        public bool RestoreClipboard { get; set; } = false; // opt-in fallback only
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
        private bool suspended;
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
            menu.Items.Add("Direction: Auto (pause 2s)", null, (_, __) => { suspended = true; ApplyMode(ConvertMode.Auto); tray.ShowBalloonTip(2000, "Persian Layout Fix", "Auto direction. Paused 2 seconds so you can press the hotkey again.", ToolTipIcon.Info); });
            menu.Items.Add("Direction: Persian to English (pause 2s)", null, (_, __) => { suspended = true; ApplyMode(ConvertMode.FaToEn); tray.ShowBalloonTip(2000, "Persian Layout Fix", "Persian to English. Paused 2 seconds so you can press the hotkey again.", ToolTipIcon.Info); });
            menu.Items.Add("Direction: English to Persian (pause 2s)", null, (_, __) => { suspended = true; ApplyMode(ConvertMode.EnToFa); tray.ShowBalloonTip(2000, "Persian Layout Fix", "English to Persian. Paused 2 seconds so you can press the hotkey again.", ToolTipIcon.Info); });
            menu.Items.Add("Settings...", null, (_, __) => ShowSettings());
            menu.Items.Add("How to use", null, (_, __) => ShowHelp());
            menu.Items.Add("Exit", null, (_, __) => Application.Exit());
            tray.ContextMenuStrip = menu;
            menu.Opening += (_, e) =>
            {
                // Suspension protects the next hotkey press; the menu itself is not a conversion.
                for (int i = 1; i <= 3; i++) menu.Items[i].Text = menu.Items[i].Text.Replace(" (pause 2s)", "");
            };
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
            // A bare letter would block that key everywhere; always require a modifier.
            if (mod == 0) { cfg.Alt = true; mod = MOD_ALT; }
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
                "4) Selected text is converted and replaced instantly. Your clipboard is not touched.\n\n" +
                "Direction: if text has Persian chars -> Persian to English; else English to Persian. " +
                "To force a direction, right-click the tray icon and pick one (then press the hotkey within 2 seconds).\n" +
                "Settings has a beep on/off switch and an optional clipboard fallback for apps that block direct selection access.\n" +
                "Tip: if the app cannot control another app, run this app as Administrator.\n" +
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
                Width = 380,
                Height = 320,
                Icon = tray.Icon
            };
            var cbAlt = new CheckBox { Text = "Alt", Left = 20, Top = 20, Width = 60, Checked = cfg.Alt };
            var cbCtrl = new CheckBox { Text = "Ctrl", Left = 90, Top = 20, Width = 60, Checked = cfg.Ctrl };
            var cbShift = new CheckBox { Text = "Shift", Left = 160, Top = 20, Width = 70, Checked = cfg.Shift };
            var cbWin = new CheckBox { Text = "Win", Left = 240, Top = 20, Width = 60, Checked = cfg.Win };
            var lblKey = new Label { Text = "Key (A-Z, 0-9, F1-F12, or ` - = [ ] ; ' , . /):", Left = 20, Top = 60, Width = 340 };
            var tbKey = new TextBox { Left = 20, Top = 85, Width = 120, Text = cfg.Key };
            var cbSound = new CheckBox { Text = "Beep on success / error", Left = 20, Top = 120, Width = 220, Checked = cfg.Sound };
            var cbClip = new CheckBox { Text = "Clipboard fallback (changes clipboard)", Left = 20, Top = 145, Width = 320, Checked = cfg.RestoreClipboard };
            var info = new Label { Left = 20, Top = 175, Width = 330, Height = 60, Text = "Normal mode reads the selection directly and leaves your clipboard alone. " +
                "Turn on the fallback only for apps that block that, such as some games or admin windows; it copies, converts and pastes, then restores your clipboard." };
            var btnSave = new Button { Text = "Save", Left = 170, Top = 250, Width = 80, DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Cancel", Left = 260, Top = 250, Width = 80, DialogResult = DialogResult.Cancel };
            dlg.Controls.AddRange(new Control[] { cbAlt, cbCtrl, cbShift, cbWin, lblKey, tbKey, cbSound, cbClip, info, btnSave, btnCancel });
            dlg.AcceptButton = btnSave; dlg.CancelButton = btnCancel;
            if (dlg.ShowDialog() == DialogResult.OK)
            {
                cfg.Alt = cbAlt.Checked; cfg.Ctrl = cbCtrl.Checked; cfg.Shift = cbShift.Checked; cfg.Win = cbWin.Checked;
                cfg.Key = string.IsNullOrWhiteSpace(tbKey.Text) ? "P" : tbKey.Text.Trim().ToUpperInvariant();
                cfg.Sound = cbSound.Checked; cfg.RestoreClipboard = cbClip.Checked;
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
            if (suspended)
            {
                suspended = false;
                busy = false;
                return; // swallow the hotkey press used right after choosing a direction
            }
            BeginInvoke(new Action(async () =>
            {
                try { await ConvertSelectionAsync(); }
                catch (Exception ex) { Notify("Error: " + ex.Message, ToolTipIcon.Error); }
                finally { busy = false; }
            }));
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

        void ApplyMode(ConvertMode mode)
        {
            Converter.ForcedMode = mode;
            Converter.ForcedUntil = DateTime.UtcNow.AddSeconds(2);
        }

        void Notify(string message, ToolTipIcon icon)
        {
            tray.ShowBalloonTip(icon == ToolTipIcon.Error ? 4000 : 2000, "Persian Layout Fix", message, icon);
            if (cfg.Sound)
            {
                try { System.Media.SystemSounds.Beep.Play(); } catch { }
            }
        }

        async Task ConvertSelectionAsync()
        {
            // Wait until the hotkey modifiers are released so injected keys cannot be swallowed.
            for (int i = 0; i < 40 && IsModifierDown(); i++) await Task.Delay(10);
            if (IsModifierDown())
            {
                Notify("Release the hotkey keys first, then press again.", ToolTipIcon.Warning);
                return;
            }

            string selected = null;
            bool viaClipboard = false;
            IDataObject oldObj = null;
            string originalClipboard = null;

            if (!cfg.RestoreClipboard)
            {
                // Fast path: read selection from the focused edit control with Win32 messages. No clipboard, no polling.
                selected = ReadFocusedSelection();
                if (selected == null)
                    Notify("Could not read the selection in this app. Select text in an editor, or turn on the clipboard fallback in Settings.", ToolTipIcon.Warning);
            }

            if (selected == null && cfg.RestoreClipboard)
            {
                // Fallback path: copy via Ctrl+C, convert, paste back, restore the clipboard.
                viaClipboard = true;
                oldObj = TryGetClipboard();
                if (Clipboard.ContainsText()) originalClipboard = Clipboard.GetText();
                // Clear first: any text captured afterwards must come from the app's copy.
                TrySetClipboardText("");
                SendCtrlC();
                for (int i = 0; i < 30; i++)
                {
                    await Task.Delay(10);
                    try
                    {
                        if (Clipboard.ContainsText())
                        {
                            var t = Clipboard.GetText();
                            if (!string.IsNullOrEmpty(t)) { selected = t; break; }
                        }
                    }
                    catch { }
                }
            }

            if (selected == null) { if (viaClipboard) RestoreClipboard(oldObj, originalClipboard); return; }

            string converted = Converter.Convert(selected);
            if (converted == selected)
            {
                if (viaClipboard) RestoreClipboard(oldObj, originalClipboard);
                Notify("Nothing to convert.", ToolTipIcon.Info);
                return;
            }

            try
            {
                if (viaClipboard)
                {
                    // Ctrl+C left the selection in place; Ctrl+V replaces it with the converted text.
                    TrySetClipboardText(converted);
                    SendCtrlV();
                }
                else
                {
                    // Direct read left the selection in place; delete it, then type the replacement.
                    SendDelete();
                    SendText(converted);
                }
                Notify("Converted.", ToolTipIcon.Info);
            }
            catch (Exception)
            {
                if (viaClipboard)
                {
                    // Typing blocked: keep the converted text on the clipboard for manual Ctrl+V.
                    Clipboard.SetText(converted);
                    Notify("Could not type into the app. Converted text is on the clipboard, paste it with Ctrl+V.", ToolTipIcon.Warning);
                    return;
                }
                throw;
            }
            finally
            {
                if (viaClipboard) RestoreClipboard(oldObj, originalClipboard);
            }
        }

        // Read the selection from the foreground edit control using Win32 messages only.
        // Works with Notepad, Word, browsers' address/text fields, most standard editors.
        static string ReadFocusedSelection()
        {
            IntPtr hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return null;

            // Determine which thread owns the focused window, then get its caret/selection.
            uint pid;
            uint tid = GetWindowThreadProcessId(hwnd, out pid);
            var guiThreadInfo = new GUITHREADINFO { cbSize = Marshal.SizeOf(typeof(GUITHREADINFO)) };
            if (!GetGUIThreadInfo(tid, ref guiThreadInfo)) return null;
            IntPtr focus = guiThreadInfo.hwndFocus != IntPtr.Zero ? guiThreadInfo.hwndFocus : hwnd;

            try
            {
                int start = 0, end = 0;
                IntPtr msgStart = SendMessage(focus, EM_GETSEL, IntPtr.Zero, IntPtr.Zero);
                if (msgStart != IntPtr.Zero)
                {
                    start = (int)((uint)msgStart & 0xFFFF); // LOWORD
                    end = (int)(((uint)msgStart >> 16) & 0xFFFF); // HIWORD
                }
                else if (IsRichEdit(focus))
                {
                    // Rich edit controls use EM_EXGETSEL; the selection may exceed 64K.
                    var range = new CHARRANGE();
                    IntPtr lParam = Marshal.AllocHGlobal(Marshal.SizeOf(range));
                    try
                    {
                        if (SendMessage(focus, EM_EXGETSEL, IntPtr.Zero, lParam) != IntPtr.Zero)
                            range = (CHARRANGE)Marshal.PtrToStructure(lParam, typeof(CHARRANGE));
                        start = range.cpMin; end = range.cpMax;
                    }
                    finally { Marshal.FreeHGlobal(lParam); }
                }

                if (end > start)
                {
                    int len = end - start;
                    if (IsRichEdit(focus))
                    {
                        // wParam is the buffer size in characters; allocate one extra for the null.
                        IntPtr buf = Marshal.AllocHGlobal((len + 1) * 2);
                        try
                        {
                            SendMessage(focus, EM_GETSELTEXTW, new IntPtr(len + 1), buf);
                            string s = Marshal.PtrToStringUni(buf);
                            if (!string.IsNullOrEmpty(s)) return s;
                        }
                        finally { Marshal.FreeHGlobal(buf); }
                    }
                    else
                    {
                        // WM_GETTEXT is more reliable than GetWindowText for cross-process controls.
                        var text = new StringBuilder(len + 2);
                        SendMessage(focus, WM_GETTEXT, new IntPtr(len + 1), text);
                        if (text.Length >= len) return text.ToString(0, len);

                        int got = GetWindowTextLength(focus);
                        if (got > 0 && end <= got)
                        {
                            var full = new StringBuilder(got + 1);
                            GetWindowText(focus, full, full.Capacity);
                            if (full.Length >= end) return full.ToString(start, len);
                        }
                    }
                }
                return null;
            }
            catch { return null; }
        }

        static bool IsRichEdit(IntPtr hwnd)
        {
            var name = new StringBuilder(32);
            GetClassName(hwnd, name, name.Capacity);
            string n = name.ToString();
            return n.Contains("RichEdit") || n.Contains("RichEdit20") || n.Contains("RichEdit50");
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

        // Delete the current selection (VK_DELETE with scan code) before typing the replacement.
        static void SendDelete()
        {
            ushort scan = 0x53; // VK_DELETE scan code
            var inputs = new INPUT[2];
            inputs[0] = MakeKey(0x2E, scan, 8u /*KEYEVENTF_SCANCODE*/);
            inputs[1] = MakeKey(0x2E, scan, 8u | 2u /*KEYUP*/);
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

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
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        static ushort ScanForVk(ushort vk) => vk switch
        {
            0x11 => 0x1D, 0x10 => 0x2A, 0x43 => 0x2E, 0x56 => 0x2F,
            _ => 0,
        };

        // SendInput with KEYEVENTF_UNICODE: one pass, no per-key layout switching, Unicode-safe.
        static void SendText(string text)
        {
            var events = new List<INPUT>(text.Length * 2);
            foreach (char c in text)
            {
                events.Add(MakeUnicode(c, 0));
                events.Add(MakeUnicode(c, 2)); // KEYEVENTF_KEYUP
            }
            if (events.Count == 0) return;
            var arr = events.ToArray();
            const int CHUNK = 400;
            for (int offset = 0; offset < arr.Length; offset += CHUNK)
            {
                int count = Math.Min(CHUNK, arr.Length - offset);
                var part = new INPUT[count];
                Array.Copy(arr, offset, part, 0, count);
                uint sent = SendInput((uint)count, part, Marshal.SizeOf(typeof(INPUT)));
                if (sent != count) throw new InvalidOperationException("Windows blocked the simulated keystrokes (run this app as Administrator).");
                Task.Delay(5).Wait(); // let the target app catch up on long strings
            }
        }

        static INPUT MakeUnicode(char c, uint flags) => new INPUT
        {
            type = 1,
            U = new InputUnion { ki = new KEYBDINPUT { wVk = 0, wScan = c, dwFlags = flags | 4 /*KEYEVENTF_UNICODE*/ } }
        };

        static INPUT MakeKey(ushort vk, ushort scan, uint flags) => new INPUT { type = 1, U = new InputUnion { ki = new KEYBDINPUT { wVk = vk, wScan = scan, dwFlags = flags } } };

        private const uint EM_GETSEL = 0x00B0;
        private const uint WM_GETTEXT = 0x000D;
        private const uint EM_GETSELTEXT = 0x0436;
        private const uint EM_GETSELTEXTW = 0x0436;
        private const uint EM_EXGETSEL = 0x0434;

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll", SetLastError = true)] private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, StringBuilder lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder name, int count);

        [StructLayout(LayoutKind.Sequential)]
        struct CHARRANGE { public int cpMin; public int cpMax; }

        [StructLayout(LayoutKind.Sequential)]
        struct GUITHREADINFO
        {
            public int cbSize;
            public uint flags;
            public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
            public RECT rcCaret;
        }
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public InputUnion U; }
        [StructLayout(LayoutKind.Explicit, Size = 32)] struct InputUnion
        {
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public MOUSEINPUT mi; // must be present: cbSize must be 40 or SendInput fails with error 87
        }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public UIntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public UIntPtr dwExtraInfo; }
    }
}
