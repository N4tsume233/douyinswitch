using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyProduct("douyinswitch")]
[assembly: System.Reflection.AssemblyTitle("douyinswitch")]
[assembly: System.Reflection.AssemblyVersion("0.6.20.0")]

namespace DouyinSwitch
{
    enum ClientKind { Desktop, Web }

    sealed class WindowTarget
    {
        public readonly int ProcessId;
        public readonly IntPtr Handle;

        public WindowTarget(int processId, IntPtr handle)
        {
            ProcessId = processId;
            Handle = handle;
        }
    }

    static class ClientProfiles
    {
        public const string Website = "https://www.douyin.com/";
        public const string Download = "https://www.douyin.com/downloadpage/pc";
        public const string CreatorUpload = "https://creator.douyin.com/creator-micro/content/upload";
        static readonly string DataRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "douyinswitch", "profiles");

        public static string Folder(ClientKind kind, string account)
        {
            var slot = "profile-" + account.ToLowerInvariant();
            if (kind == ClientKind.Desktop)
            {
                var trial = LegacyDesktopFolder(slot);
                if (File.Exists(Path.Combine(trial, "Local State")) || File.Exists(LoginVault.Archive(trial))) return trial;
            }
            return Path.Combine(DataRoot, kind.ToString().ToLowerInvariant(), slot);
        }

        static string LegacyDesktopFolder(string slot)
        {
            return Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", ".spike", "official", slot));
        }

        static string FindDesktop()
        {
            const string uninstall = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
            foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            using (var root = RegistryKey.OpenBaseKey(hive, view))
            using (var key = root.OpenSubKey(uninstall))
            {
                if (key == null) continue;
                foreach (var name in key.GetSubKeyNames())
                using (var entry = key.OpenSubKey(name))
                {
                    if (entry == null) continue;
                    var label = entry.GetValue("DisplayName") as string;
                    if (label != "抖音" && !string.Equals(label, "douyin", StringComparison.OrdinalIgnoreCase)) continue;
                    var location = entry.GetValue("InstallLocation") as string;
                    if (string.IsNullOrWhiteSpace(location)) continue;
                    var exe = Path.Combine(location.Trim().Trim('"'), "douyin.exe");
                    if (File.Exists(exe)) return exe;
                }
            }
            throw new InvalidOperationException("未找到官方抖音客户端。请先安装客户端，再点击桌面账号。");
        }

        static string FindEdge()
        {
            foreach (var folder in new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.LocalApplicationData })
            {
                var exe = Path.Combine(Environment.GetFolderPath(folder), "Microsoft", "Edge", "Application", "msedge.exe");
                if (File.Exists(exe)) return exe;
            }
            throw new InvalidOperationException("未找到 Microsoft Edge。请安装 Edge 后再打开网页账号。");
        }

        public static void OpenCreator(AccountProfile account)
        {
            var edge = FindEdge();
            lock (LoginVault.Gate) {
                var profile = CreatorProfile(account, account.Login.Revision);
                LoginVault.Track(profile);
                LoginVault.Restore(profile);
                Directory.CreateDirectory(profile);
                using (Process.Start(new ProcessStartInfo(edge, CreatorArguments(account)) {
                    WorkingDirectory = Path.GetDirectoryName(edge), UseShellExecute = false
                })) { }
            }
        }

        internal static string CreatorArguments(AccountProfile account)
        {
            return "--user-data-dir=\"" + CreatorProfile(account, account.Login.Revision) +
                "\" --no-first-run --disable-background-mode --new-window " + CreatorUpload;
        }

        static string CreatorProfile(AccountProfile account, int revision)
        {
            var key = account.Kind == ClientKind.Web ? account.StorageKeyAt(revision) :
                revision == 0 ? "creator-account-" + account.Id : "creator-" + account.StorageKeyAt(revision);
            return Folder(ClientKind.Web, key);
        }

        public static System.Collections.Generic.IEnumerable<string> LoginFolders(AccountProfile account)
        {
            var revision = account.Login.Revision;
            for (int i = 0; i <= revision; i++) {
                var key = account.StorageKeyAt(i);
                if (account.Kind == ClientKind.Desktop) {
                    var slot = "profile-" + key.ToLowerInvariant();
                    yield return Path.Combine(DataRoot, "desktop", slot);
                    var trial = LegacyDesktopFolder(slot);
                    if (File.Exists(Path.Combine(trial, "Local State")) || File.Exists(LoginVault.Archive(trial)))
                        yield return trial;
                    yield return CreatorProfile(account, i);
                } else yield return Folder(account.Kind, key);
            }
        }

        public static System.Collections.Generic.HashSet<string> RunningProfiles()
        {
            var profiles = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var query = new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE Name='msedge.exe' OR Name='douyin.exe'"))
            using (var rows = query.Get())
            foreach (ManagementObject row in rows)
            using (row) {
                const string option = "--user-data-dir=";
                foreach (var arg in NativeWindow.SplitCommandLine((string)row["CommandLine"])) {
                    if (arg.StartsWith(option, StringComparison.OrdinalIgnoreCase)) profiles.Add(arg.Substring(option.Length));
                }
            }
            return profiles;
        }

        public static WindowTarget Open(ClientKind kind, string account)
        {
            lock (LoginVault.Gate) return OpenProfile(kind, account);
        }

        static WindowTarget OpenProfile(ClientKind kind, string account)
        {
            var exe = kind == ClientKind.Desktop ? FindDesktop() : FindEdge();
            var profile = Folder(kind, account);
            LoginVault.Track(profile);
            var target = FindWindow(exe, profile, kind);
            if (target != null) return target;

            LoginVault.Restore(profile);
            Directory.CreateDirectory(profile);
            var args = "--user-data-dir=\"" + profile + "\"";
            if (kind == ClientKind.Web) args += " --app=" + Website + " --no-first-run --disable-background-mode";
            using (Process.Start(new ProcessStartInfo(exe, args) {
                WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false
            })) { }

            var clock = Stopwatch.StartNew();
            do
            {
                Thread.Sleep(400);
                target = FindWindow(exe, profile, kind);
                if (target != null) return target;
            } while (clock.Elapsed < TimeSpan.FromSeconds(20));
            throw new InvalidOperationException("等待独立窗口超时。请检查客户端状态，再试一次。");
        }

        static WindowTarget FindWindow(string executable, string profile, ClientKind kind)
        {
            var name = Path.GetFileName(executable);
            using (var query = new ManagementObjectSearcher("SELECT ProcessId,ExecutablePath,CommandLine FROM Win32_Process WHERE Name='" + name + "'"))
            using (var rows = query.Get())
            foreach (ManagementObject row in rows)
            using (row)
            {
                if (!string.Equals((string)row["ExecutablePath"], executable, StringComparison.OrdinalIgnoreCase)) continue;
                var arguments = NativeWindow.SplitCommandLine((string)row["CommandLine"]);
                if (!arguments.Contains("--user-data-dir=" + profile, StringComparer.OrdinalIgnoreCase) ||
                    arguments.Any(arg => arg.StartsWith("--type=", StringComparison.OrdinalIgnoreCase))) continue;
                try
                {
                    using (var process = Process.GetProcessById(Convert.ToInt32(row["ProcessId"])))
                    {
                        if (kind == ClientKind.Web)
                        {
                            var browserWindow = NativeWindow.FindDouyinWindow(process.Id);
                            if (browserWindow != IntPtr.Zero) return new WindowTarget(process.Id, browserWindow);
                            continue;
                        }
                        if (process.MainWindowHandle == IntPtr.Zero) continue;
                        if (process.MainWindowTitle.Contains("出现错误")) continue;
                        return new WindowTarget(process.Id, process.MainWindowHandle);
                    }
                }
                catch (ArgumentException) { /* Process exited between enumeration and lookup. */ }
                catch (InvalidOperationException) { /* Process exited before its window was read. */ }
            }
            return null;
        }
    }

    static class NativeWindow
    {
        delegate bool WindowVisitor(IntPtr window, IntPtr context);
        [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visitor, IntPtr context);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder title, int length);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr window, int command);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool FlashWindow(IntPtr window, bool invert);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string command, out int count);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);

        public static string Title(IntPtr window)
        {
            var title = new StringBuilder(512);
            GetWindowText(window, title, title.Capacity);
            return title.ToString();
        }

        public static IntPtr FindDouyinWindow(int processId)
        {
            var match = IntPtr.Zero;
            EnumWindows((window, context) => {
                int owner;
                GetWindowThreadProcessId(window, out owner);
                if (owner != processId || !IsWindowVisible(window)) return true;
                var title = Title(window);
                if (title.Contains("创作者中心")) return true;
                if (!title.Contains("抖音") && title.IndexOf("douyin", StringComparison.OrdinalIgnoreCase) < 0) return true;
                match = window;
                return false;
            }, IntPtr.Zero);
            return match;
        }

        public static bool Activate(IntPtr window)
        {
            if (IsIconic(window)) ShowWindowAsync(window, 9);
            SetForegroundWindow(window);
            if (GetForegroundWindow() == window) return true;
            FlashWindow(window, true);
            return false;
        }

        public static string[] SplitCommandLine(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return new string[0];
            int count;
            var memory = CommandLineToArgvW(command, out count);
            if (memory == IntPtr.Zero) return new string[0];
            try
            {
                var args = new string[count];
                for (int i = 0; i < count; i++) args[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(memory, i * IntPtr.Size));
                return args;
            }
            finally { LocalFree(memory); }
        }
    }

    sealed partial class SwitchForm : Form
    {
        readonly ListBox accounts = new ListBox { DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 58,
            IntegralHeight = false, BorderStyle = BorderStyle.None, AccessibleName = "账号列表" };
        readonly TextBox filter = new SwitchTextBox { AccessibleName = "搜索账号" };
        readonly TextBox note = new SwitchTextBox { AccessibleName = "账号备注", MaxLength = 16 };
        readonly SwitchButton open = new SwitchButton("打开抖音窗口", true);
        readonly SwitchButton save = new SwitchButton("保存备注");
        readonly SwitchButton confirm = new SwitchButton("核对抖音号");
        readonly SwitchButton relogin = new SwitchButton("重新扫码");
        readonly SwitchButton forget = new SwitchButton("忘记登录");
        readonly ComboBox accountSwitch = new SwitchDropDown { AccessibleName = "切换账号" };
        readonly Label title, type, status, empty;
        readonly Func<bool> sending;
        readonly Func<ClientKind,string,WindowTarget> openClient;
        readonly System.Collections.Generic.Dictionary<int, string> drafts = new System.Collections.Generic.Dictionary<int, string>();
        readonly SwitchButton add = new SwitchButton("添加账号");
        readonly SwitchButton pin = new SwitchButton("置顶账号");
        int selection = -1;
        bool updating;
        public bool Busy { get; private set; }

        public SwitchForm() : this(() => false) { }

        public SwitchForm(Func<bool> sending, Func<ClientKind,string,WindowTarget> openClient = null)
        {
            this.sending = sending;
            this.openClient = openClient ?? ClientProfiles.Open;
            Text = "账号管理";
            SwitchStyle.Form(this, new Size(942, 602), false);
            SwitchStyle.Label(this, Text, new Rectangle(22, 18, 880, 48), 25, true);
            SwitchStyle.Label(this, "在抖音扫码，在下拉框选账号，核对抖音号后切换。", new Rectangle(24, 67, 880, 24), 10, false, true);

            var left = new SwitchCard();
            SwitchStyle.Place(this, left, new Rectangle(20, 108, 443, 372));
            SwitchStyle.Label(left, "账号列表", new Rectangle(18, 13, 235, 40), 13, true);
            SwitchStyle.Place(left, add, new Rectangle(299, 13, 126, 40));
            add.Click += async (sender, e) => await AddAccount();
            SwitchStyle.Label(left, "搜索账号或备注", new Rectangle(20, 59, 405, 21), 9, false, true);
            SwitchStyle.Place(left, new InputFrame(filter), new Rectangle(17, 83, 408, 40));
            SwitchStyle.Label(left, "账号 / 备注", new Rectangle(21, 131, 282, 24), 9, false, true);
            SwitchStyle.Label(left, "登录核对", new Rectangle(310, 131, 104, 24), 9, false, true);
            accounts.ItemHeight = 49;
            accounts.BackColor = SwitchStyle.Surface;
            accounts.ForeColor = SwitchStyle.Ink;
            accounts.DrawItem += DrawAccount;
            SwitchStyle.Place(left, accounts, new Rectangle(17, 160, 408, 197));
            empty = SwitchStyle.Label(left, "还没有账号，请点击「添加账号」。", new Rectangle(22, 166, 395, 34), 10, false, true);
            empty.BringToFront();

            var details = new SwitchCard();
            SwitchStyle.Place(this, details, new Rectangle(479, 108, 443, 372));
            SwitchStyle.Label(details, "账号详情", new Rectangle(19, 12, 240, 32), 13, true);
            SwitchStyle.Place(details, pin, new Rectangle(311, 11, 114, 36));
            pin.Click += (s, e) => TogglePin();
            var identity = new SwitchCard(SwitchStyle.Raised, SwitchStyle.Tint);
            SwitchStyle.Place(details, identity, new Rectangle(18, 57, 407, 98));
            title = SwitchStyle.Label(identity, "", new Rectangle(15, 9, 375, 39), 17, true);
            title.AutoEllipsis = true;
            type = SwitchStyle.Label(identity, "", new Rectangle(16, 50, 375, 32), 9, false, true);
            SwitchStyle.Label(details, "账号备注", new Rectangle(19, 170, 395, 26), 10, true);
            SwitchStyle.Place(details, new InputFrame(note), new Rectangle(18, 204, 407, 45));
            SwitchStyle.Place(details, save, new Rectangle(312, 260, 113, 36));
            SwitchStyle.Place(details, confirm, new Rectangle(18, 260, 112, 36));
            SwitchStyle.Place(details, relogin, new Rectangle(18, 309, 103, 36));
            SwitchStyle.Place(details, forget, new Rectangle(131, 309, 103, 36));
            var official = new LinkLabel { Text = "下载抖音客户端", LinkColor = SwitchStyle.Accent, ActiveLinkColor = SwitchStyle.Focus, AutoSize = true, Location = new Point(270, 320) };
            official.LinkClicked += (sender, e) => {
                try { using (Process.Start(new ProcessStartInfo(ClientProfiles.Download) { UseShellExecute = true })) { } }
                catch (Exception ex) { status.Text = ex.Message; }
            };
            details.Controls.Add(official);

            var footer = new SwitchCard();
            SwitchStyle.Place(this, footer, new Rectangle(20, 498, 902, 78));
            SwitchStyle.Label(footer, "切换账号", new Rectangle(17, 8, 245, 24), 9, true);
            SwitchStyle.Input(accountSwitch);
            SwitchStyle.Place(footer, accountSwitch, new Rectangle(17, 35, 245, 31));
            status = SwitchStyle.Label(footer, "首次使用时，请在打开的窗口里扫码登录。", new Rectangle(280, 8, 410, 62), 9, false, true);
            SwitchStyle.Place(footer, open, new Rectangle(704, 15, 179, 48));

            accounts.SelectedIndexChanged += (sender, e) => { if (!updating) SelectAccount(); };
            filter.TextChanged += (sender, e) => FillAccounts();
            save.Click += (sender, e) => SaveNote();
            open.Click += async (sender, e) => await OpenAccount();
            confirm.Click += async (sender, e) => await ConfirmIdentity();
            relogin.Click += async (sender, e) => await ResetLogin(true);
            forget.Click += async (sender, e) => await ResetLogin(false);
            accounts.DoubleClick += async (sender, e) => await OpenAccount();
            accountSwitch.SelectionChangeCommitted += async (sender, e) => {
                accounts.SelectedIndex = accountSwitch.SelectedIndex;
                await OpenAccount();
            };
            FillAccounts();
        }

        void FillAccounts()
        {
            updating = true;
            var query = filter.Text.Trim();
            var previous = selection;
            accounts.BeginUpdate();
            try {
                accounts.Items.Clear();
                accountSwitch.Items.Clear();
                foreach (var item in AccountCatalog.Load()) {
                    if ((item.Display + " " + item.Method + " " + item.Login.DouyinId).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) {
                        accounts.Items.Add(item);
                        accountSwitch.Items.Add(item);
                    }
                }
                for (int i = 0; i < accounts.Items.Count; i++)
                    if (((AccountProfile)accounts.Items[i]).Id == previous) accounts.SelectedIndex = i;
                if (accounts.SelectedIndex < 0 && accounts.Items.Count > 0) accounts.SelectedIndex = 0;
                empty.Text = query.Length == 0 ? "还没有账号，请点击「添加账号」。" : "没有找到匹配的账号。";
                empty.Visible = accounts.Items.Count == 0;
                accounts.Visible = accounts.Items.Count != 0;
                add.Selected = query.Length == 0 && accounts.Items.Count == 0;
            } finally { accounts.EndUpdate(); updating = false; }
            SelectAccount();
        }

        void SelectAccount()
        {
            if (selection >= 0) drafts[selection] = note.Text;
            var item = accounts.SelectedItem as AccountProfile;
            selection = item == null ? -1 : item.Id;
            accountSwitch.SelectedIndex = accounts.SelectedIndex;
            accountSwitch.Enabled = accounts.Items.Count > 0 && !Busy;
            pin.Enabled = open.Enabled = note.Enabled = save.Enabled = confirm.Enabled = relogin.Enabled = forget.Enabled = !Busy && selection >= 0;
            pin.Text = item != null && item.Pinned ? "取消置顶" : "置顶账号";
            title.Text = item == null ? "未选择账号" : item.Display;
            var login = item == null ? null : item.Login;
            type.AutoEllipsis = true;
            type.Text = login == null ? "" : item.Method + "  ·  " + (login.Confirmed ? "上次已核对 · " + login.DouyinId :
                login.DouyinId.Length == 0 ? "待扫码或核对" : "待重新核对 · " + login.DouyinId);
            open.Text = login != null && login.Confirmed ? "切换到此账号" : "打开扫码窗口";
            string draft;
            note.Text = item == null ? "" : drafts.TryGetValue(selection, out draft) ? draft : item.Name;
        }

        void TogglePin()
        {
            var account = accounts.SelectedItem as AccountProfile;
            if (account == null || Busy) return;
            try {
                account.Pinned = !account.Pinned;
                pin.Text = account.Pinned ? "取消置顶" : "置顶账号";
                status.Text = account.Pinned ? "已置顶到工作台和托盘的账号列表。" : "已取消置顶。";
            } catch (Exception ex) { status.Text = "保存置顶设置失败：" + ex.Message; }
        }

        // Resolve the account again by its stable ID. The catalog, filter or login may
        // have changed while a shortcut was visible. Never open a fallback selection.
        internal async Task OpenShortcut(AccountShortcut shortcut)
        {
            if (Busy) return;
            if (sending()) { status.Text = "请等待续火花或上传页操作结束后再切换。"; return; }
            try {
                if (filter.TextLength > 0) filter.Clear();
                else FillAccounts();
                var profile = accounts.Items.Cast<AccountProfile>().FirstOrDefault(
                    a => a.Id == shortcut.Id && a.Kind == shortcut.Kind);
                if (profile == null) {
                    accounts.SelectedIndex = -1;
                    status.Text = "此账号已不在列表中，请重新选择。";
                    return;
                }
                accounts.SelectedItem = profile;
                var login = profile.Login;
                if (!shortcut.Confirmed || !login.Confirmed || shortcut.Revision != login.Revision) {
                    status.Text = "请先在此页面打开抖音，扫码并核对抖音号。";
                    return;
                }
                await OpenAccount();
            } catch (Exception ex) { status.Text = ex.Message; }
        }

        async Task ConfirmIdentity()
        {
            var account = accounts.SelectedItem as AccountProfile;
            if (account == null || Busy) return;
            SetBusy(true);
            try {
                status.Text = "正在读取抖音账号身份…";
                var target = await Task.Run(() => openClient(account.Kind, account.StorageKey));
                var info = new ProfileInfo { Window=target.Handle };
                var observed = await Task.Run(() => DouyinIdentity.ReadOwnProfile(target,info.Capture));
                if (observed == null) {
                    NativeWindow.Activate(target.Handle);
                    status.Text = "请在抖音打开自己的个人主页，显示抖音号后返回核对。";
                    return;
                }
                if (account.Login.DouyinId.Length == 0 &&
                    MessageBox.Show(this, "绑定已读取的抖音号「" + observed + "」？", "核对抖音账号",
                        MessageBoxButtons.OKCancel, MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.OK) {
                    status.Text = "已取消绑定。";
                    return;
                }
                AccountLogin.Confirm(account.Id, observed);
                info.Save(account);
                FillAccounts();
                status.Text = "已核对并保存抖音号。";
            } catch (Exception ex) { status.Text = ex.Message; }
            finally { SetBusy(false); }
        }

        void SetBusy(bool busy)
        {
            if (busy) watchId++;
            Busy = busy;
            add.Enabled = filter.Enabled = accounts.Enabled = !busy;
            accountSwitch.Enabled = !busy && accounts.Items.Count > 0;
            pin.Enabled = open.Enabled = note.Enabled = save.Enabled = confirm.Enabled = relogin.Enabled = forget.Enabled = !busy && selection >= 0;
        }

        async Task ForgetProfiles(AccountProfile account)
        {
            SetBusy(true);
            try {
                await Task.Run(() => LoginVault.Forget(ClientProfiles.LoginFolders(account)));
                AccountLogin.Reset(account.Id);
            } finally { SetBusy(false); }
        }

        async Task ResetLogin(bool reopen)
        {
            var account = accounts.SelectedItem as AccountProfile;
            if (account == null || Busy) return;
            if (sending()) { status.Text = "请先等待续火花或上传页打开操作结束。"; return; }
            var message = reopen ? "为「" + account + "」打开新的扫码窗口？原登录配置将停用。" :
                "删除「" + account + "」在本机保存的登录配置？请先关闭此账号的抖音和创作者中心窗口。";
            message += "\n\n账号备注、绑定的抖音号和好友文案会保留。";
            if (MessageBox.Show(this, message, reopen ? "重新扫码" : "忘记登录", MessageBoxButtons.OKCancel,
                MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            if (sending()) { status.Text = "请先等待续火花或上传页打开操作结束。"; return; }
            try {
                if (reopen) AccountLogin.Reset(account.Id);
                else await ForgetProfiles(account);
                Preferences.WriteAtomic("nickname-"+account.Id,"");
                Preferences.WriteAtomic("avatar-"+account.Id,"");
                FillAccounts();
                status.Text = reopen ? "已准备新的扫码窗口。" : "已删除本机登录配置，下次打开时请扫码。";
                Preferences.Record("登录配置 · " + account, status.Text);
                if (reopen) await OpenAccount(true);
            } catch (Exception ex) { status.Text = ex.Message; }
        }

        void DrawAccount(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var item = (AccountProfile)accounts.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            var row = e.Bounds;
            using (var baseFill = new SolidBrush(SwitchStyle.Surface)) e.Graphics.FillRectangle(baseFill, row);
            if (selected) {
                using (var shape = SwitchStyle.Round(new Rectangle(row.X, row.Y + 2, row.Width - 1, row.Height - 4), 10))
                using (var fill = new SolidBrush(SwitchStyle.Tint)) e.Graphics.FillPath(fill, shape);
            }
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var chip = new Rectangle(row.X + 10, row.Y + (row.Height - 32) / 2, 32, 32);
            var badge = item.Kind == ClientKind.Desktop ? SwitchStyle.Tint : SwitchStyle.SuccessSurface;
            var badgeInk = item.Kind == ClientKind.Desktop ? SwitchStyle.Accent : SwitchStyle.Focus;
            using (var fill = new SolidBrush(badge)) e.Graphics.FillEllipse(fill, chip);
            if (!DrawAvatar(item,e.Graphics,chip)) TextRenderer.DrawText(e.Graphics, item.Kind == ClientKind.Desktop ? "端" : "网", Font, chip, badgeInk,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics, item.Display, Font, new Rectangle(row.X + 56, row.Y, row.Width - 172, row.Height), SwitchStyle.Ink, flags);
            var confirmed = item.Login.Confirmed;
            TextRenderer.DrawText(e.Graphics, confirmed ? "上次已核对" : "待核对", Font,
                new Rectangle(row.Right - 111, row.Y, 98, row.Height), confirmed ? SwitchStyle.Focus : SwitchStyle.Muted, flags);
            if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
        }

        void SaveNote()
        {
            if (selection < 0) return;
            try {
                note.Text = note.Text.Trim().Replace("\r", " ").Replace("\n", " ");
                Preferences.Write("account-" + selection, note.Text);
                status.Text = "已保存账号备注。";
                FillAccounts();
            } catch (IOException ex) { status.Text = "备注保存失败：" + ex.Message; }
        }

        async Task AddAccount()
        {
            using (var dialog = new Form { Text = "添加账号" }) {
                SwitchStyle.Form(dialog, new Size(436, 282), true);
                SwitchStyle.Label(dialog, "添加账号", new Rectangle(20, 13, 390, 41), 18, true);
                SwitchStyle.Label(dialog, "给账号起个名称，下一步在抖音扫码登录。", new Rectangle(21, 55, 392, 31), 9, false, true);
                var name = new TextBox { MaxLength = 16, AccessibleName = "账号名称" };
                var method = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "登录方式" };
                method.Items.AddRange(new object[] { "抖音网页", "官方桌面客户端" });
                method.SelectedIndex = 0;
                SwitchStyle.Input(name); SwitchStyle.Input(method);
                SwitchStyle.Label(dialog, "账号名称", new Rectangle(21, 92, 390, 24), 10, true);
                SwitchStyle.Place(dialog, name, new Rectangle(21, 117, 394, 28));
                SwitchStyle.Label(dialog, "登录方式", new Rectangle(21, 153, 390, 24), 10, true);
                SwitchStyle.Place(dialog, method, new Rectangle(21, 179, 394, 31));
                var proceed = new SwitchButton("打开抖音扫码", true);
                var cancel = new SwitchButton("取消") { DialogResult = DialogResult.Cancel };
                SwitchStyle.Place(dialog, cancel, new Rectangle(165, 225, 75, 42));
                SwitchStyle.Place(dialog, proceed, new Rectangle(250, 225, 165, 42));
                AccountProfile added = null;
                proceed.Click += (s, e) => {
                    var label = name.Text.Trim();
                    if (label.Length == 0) { name.Focus(); return; }
                    try {
                        added = AccountCatalog.Add(method.SelectedIndex == 0 ? ClientKind.Web : ClientKind.Desktop, label);
                        dialog.DialogResult = DialogResult.OK;
                    } catch (Exception error) { MessageBox.Show(dialog, error.Message, "无法添加账号"); }
                };
                dialog.AcceptButton = proceed;
                dialog.CancelButton = cancel;
                if (dialog.ShowDialog(this) != DialogResult.OK || added == null) return;
                filter.Clear();
                FillAccounts();
                for (int i = 0; i < accounts.Items.Count; i++)
                    if (((AccountProfile)accounts.Items[i]).Id == added.Id) accounts.SelectedIndex = i;
                await OpenAccount(true);
            }
        }

        async Task OpenAccount(bool firstLogin = false)
        {
            var account = accounts.SelectedItem as AccountProfile;
            if (account == null || Busy) return;
            if (sending()) { status.Text = "请等待续火花或上传页操作结束后再切换。"; return; }
            var label = account.ToString();
            SetBusy(true);
            status.Text = "正在打开 " + label + "…";
            try {
                var login = account.Login;
                var target = await Task.Run(() => openClient(account.Kind, account.StorageKeyAt(login.Revision)));
                if (!firstLogin && login.Confirmed) {
                    var info = new ProfileInfo { Window=target.Handle };
                    var observed = await Task.Run(() => DouyinIdentity.ReadOwnProfile(target,info.Capture));
                    if (!DouyinIdentity.Matches(login, observed)) {
                        status.Text = observed == null ? "未读取到身份。点「核对抖音号」并打开抖音的个人主页。" :
                            "当前窗口的抖音号与绑定账号不同。请重新扫码。";
                        return;
                    }
                    var current = account.Login;
                    if (current.Revision != login.Revision || !DouyinIdentity.Matches(current, observed)) {
                        status.Text = "登录状态已改变，请重新选择账号。";
                        return;
                    }
                    if (sending()) { status.Text = "其他操作正在使用抖音，请稍后再切换。"; return; }
                    info.Save(account);
                    FillAccounts();
                }
                var activated = NativeWindow.Activate(target.Handle);
                if(firstLogin || !login.Confirmed) WatchProfile(account,target);
                status.Text = firstLogin || !login.Confirmed ?
                    (Preferences.Read("auto-profile","1")=="1" ? "扫码后打开本人主页，自动识别或点击核对。" : "扫码后打开本人主页，点击核对抖音号。") :
                    activated ? "身份已核对，已切换到 " + label : "身份已核对，请从任务栏打开 " + label + "。";
            } catch (Exception ex) { status.Text = ex.Message; }
            finally {
                SetBusy(false);
                Preferences.Record(label, status.Text);
            }
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 4 && args[0] == "--check")
            {
                try
                {
                    ClientKind kind;
                    if (!Enum.TryParse(args[1], true, out kind) || !Enum.IsDefined(typeof(ClientKind), kind) || (args[2] != "A" && args[2] != "B")) return 2;
                    var window = ClientProfiles.Open(kind, args[2]);
                    File.WriteAllLines(args[3], new[] { window.ProcessId.ToString(), window.Handle.ToInt64().ToString(), ClientProfiles.Folder(kind, args[2]), NativeWindow.Title(window.Handle) });
                    return 0;
                }
                catch (Exception ex) { File.WriteAllText(args[3], ex.Message); return 1; }
            }

            using (var mutex = new Mutex(false, @"Local\douyinswitch-windows"))
            {
                bool acquired;
                try { acquired = mutex.WaitOne(0); }
                catch (AbandonedMutexException) { acquired = true; }
                if (!acquired) {
                    try { using (var wake = EventWaitHandle.OpenExisting(WorkspaceForm.WakeName)) wake.Set(); }
                    catch (WaitHandleCannotBeOpenedException) { }
                    return 0;
                }
                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.Run(new WorkspaceForm());
                }
                finally { mutex.ReleaseMutex(); }
            }
            return 0;
        }
    }
}
