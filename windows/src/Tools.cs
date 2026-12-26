using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace DouyinSwitch
{
    static class SparkAutomation
    {
        static AutomationElement[] Named(AutomationElement window, string label)
        {
            return window.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, label))
                .Cast<AutomationElement>().Where(el => !el.Current.IsOffscreen && el.Current.IsEnabled).ToArray();
        }

        static bool InHeader(AutomationElement root, AutomationElement el)
        {
            var area = root.Current.BoundingRectangle;
            var box = el.Current.BoundingRectangle;
            return !area.IsEmpty && !box.IsEmpty && box.X > area.X + area.Width * .27 &&
                box.Y >= area.Y && box.Y < area.Y + Math.Min(210, area.Height * .34);
        }

        static AutomationElement ConfirmHeader(AutomationElement root, string name)
        {
            var matches = Named(root, name).Where(el => InHeader(root, el)).ToArray();
            if (matches.Length != 1) return null;
            return matches[0];
        }

        static bool Invoke(AutomationElement element)
        {
            object pattern;
            if (element.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) { ((InvokePattern)pattern).Invoke(); return true; }
            if (element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern)) { ((SelectionItemPattern)pattern).Select(); return true; }
            return false;
        }

        static AutomationElement SingleComposer(AutomationElement root)
        {
            var area = root.Current.BoundingRectangle;
            var candidates = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit))
                .Cast<AutomationElement>().Where(el => {
                    var box = el.Current.BoundingRectangle;
                    return !el.Current.IsOffscreen && el.Current.IsEnabled && !box.IsEmpty && box.Y > area.Y + area.Height * .55 && box.X > area.X + area.Width * .27;
                }).ToArray();
            return candidates.Length == 1 ? candidates[0] : null;
        }

        public static string Run(WindowTarget target, string name, string body, bool transmit, Action beforeSend = null)
        {
            var window = AutomationElement.FromHandle(target.Handle);
            if (ConfirmHeader(window, name) == null)
            {
                var list = Named(window, name).Where(el => !InHeader(window, el) &&
                    el.Current.BoundingRectangle.X < window.Current.BoundingRectangle.X + window.Current.BoundingRectangle.Width * .42).ToArray();
                if (list.Length == 1)
                {
                    var item = list[0];
                    if (!Invoke(item))
                    {
                        var parent = TreeWalker.ControlViewWalker.GetParent(item);
                        if (parent != null && (parent.Current.ControlType == ControlType.ListItem || parent.Current.ControlType == ControlType.Button)) Invoke(parent);
                    }
                    Thread.Sleep(450);
                }
            }
            if (ConfirmHeader(window, name) == null) throw new InvalidOperationException("无法唯一核对会话标题。请在对应账号打开目标私信再试。");
            var composer = SingleComposer(window);
            object value;
            if (composer == null || !composer.TryGetCurrentPattern(ValuePattern.Pattern, out value) || ((ValuePattern)value).Current.IsReadOnly)
                throw new InvalidOperationException("当前客户端未暴露可用的聊天输入框，操作已停止。");
            var editor = (ValuePattern)value;
            if (!string.IsNullOrWhiteSpace(editor.Current.Value)) throw new InvalidOperationException("会话里有草稿，请先处理草稿。");
            if (!transmit) return "已定位「" + name + "」和输入框。未发送消息。";
            editor.SetValue(body);
            var verifiedEditor = SingleComposer(window);
            object verifiedValue;
            var send = Named(window, "发送").Where(el => el.Current.ControlType == ControlType.Button &&
                !el.Current.BoundingRectangle.IsEmpty && el.Current.BoundingRectangle.Y > window.Current.BoundingRectangle.Y + window.Current.BoundingRectangle.Height * .55).ToArray();
            object sendPattern;
            if (ConfirmHeader(window, name) == null || verifiedEditor == null ||
                !verifiedEditor.TryGetCurrentPattern(ValuePattern.Pattern, out verifiedValue) || ((ValuePattern)verifiedValue).Current.Value != body ||
                send.Length != 1 || !send[0].TryGetCurrentPattern(InvokePattern.Pattern, out sendPattern))
                return "未触发发送。请在抖音中检查当前会话和草稿。";
            if (beforeSend != null) beforeSend();
            ((InvokePattern)sendPattern).Invoke();
            return SparkContacts.Triggered + "。请在抖音核实消息和火花状态。";
        }
    }

    sealed class DownloadDialog : Form
    {
        public bool Busy { get { return !start.Enabled; } }
        public event Action OpenAccounts;
        public event Action OpenSpark;
        readonly TextBox link = new SwitchTextBox();
        readonly Label status, folderLabel, dateLabel, savedCount, runningCount, attentionCount;
        readonly Button start = new SwitchButton("下载作品", true);
        readonly Button openFolder = new SwitchButton("打开目录");
        readonly ProgressBar progress = new ProgressBar { Style = ProgressBarStyle.Marquee, Visible = false };
        readonly ListBox history = new ListBox { BorderStyle = BorderStyle.None, IntegralHeight = false, HorizontalScrollbar = true };
        string cookieFile;
        string savedFolder;

        public DownloadDialog()
        {
            Text = "作品下载";
            SwitchStyle.Form(this, new Size(942, 614), true);
            var hero = new SwitchCard(SwitchStyle.Raised, SwitchStyle.Tint);
            SwitchStyle.Place(this, hero, new Rectangle(20, 23, 593, 245));
            SwitchStyle.Label(hero, "下载抖音作品", new Rectangle(22, 17, 540, 49), 23, true);
            SwitchStyle.Label(hero, "作品链接或分享文案", new Rectangle(24, 74, 542, 24), 10, true);
            SwitchStyle.Input(link);
            link.AccessibleName = "作品分享链接";
            SwitchStyle.Place(hero, new InputFrame(link), new Rectangle(22, 106, 413, 46));
            SwitchStyle.Place(hero, start, new Rectangle(446, 106, 125, 46));
            var custom = new SwitchButton("选择 Cookie 文件");
            SwitchStyle.Place(hero, custom, new Rectangle(22, 171, 164, 38));
            status = SwitchStyle.Label(hero, "抖音要求登录时，可选用本地 Cookie 文件。", new Rectangle(199, 168, 372, 49), 9, false, true);
            SwitchStyle.Place(hero, progress, new Rectangle(22, 227, 549, 5));

            var recent = new SwitchCard();
            SwitchStyle.Place(this, recent, new Rectangle(20, 284, 593, 308));
            SwitchStyle.Label(recent, "最近下载", new Rectangle(20, 12, 355, 35), 13, true);
            var records = new LinkLabel { Text = "完整操作记录", LinkColor = SwitchStyle.Accent, ActiveLinkColor = SwitchStyle.Focus, AutoSize = true, Location = new Point(474, 23) };
            records.LinkClicked += (s, e) => Preferences.ShowActivity(FindForm());
            recent.Controls.Add(records);
            history.AccessibleName = "最近下载结果";
            history.BackColor = SwitchStyle.Surface;
            history.ForeColor = SwitchStyle.Ink;
            SwitchStyle.Place(recent, history, new Rectangle(20, 62, 551, 219));

            var summary = new SwitchCard();
            SwitchStyle.Place(this, summary, new Rectangle(629, 23, 293, 266));
            SwitchStyle.Label(summary, "今日下载", new Rectangle(16, 12, 130, 32), 13, true);
            dateLabel = SwitchStyle.Label(summary, "", new Rectangle(181, 15, 99, 26), 9, false, true);
            savedCount = AddStat(summary, "已保存", 15, SwitchStyle.SuccessSurface, SwitchStyle.Focus);
            runningCount = AddStat(summary, "进行中", 105, SwitchStyle.WarningSurface, SwitchStyle.Warning);
            attentionCount = AddStat(summary, "未成功", 195, SwitchStyle.Tint, SwitchStyle.Accent);
            SwitchStyle.Label(summary, "保存目录", new Rectangle(16, 140, 256, 26), 10, true);
            folderLabel = SwitchStyle.Label(summary, "", new Rectangle(16, 169, 258, 28), 9, false, true);
            folderLabel.AutoEllipsis = true;
            SwitchStyle.Place(summary, openFolder, new Rectangle(15, 208, 263, 41));

            var shortcuts = new SwitchCard();
            SwitchStyle.Place(this, shortcuts, new Rectangle(629, 305, 293, 182));
            SwitchStyle.Label(shortcuts, "快捷入口", new Rectangle(16, 12, 260, 31), 13, true);
            var accounts = new SwitchButton("账号管理");
            var spark = new SwitchButton("续火花");
            SwitchStyle.Place(shortcuts, accounts, new Rectangle(15, 54, 263, 48));
            SwitchStyle.Place(shortcuts, spark, new Rectangle(15, 116, 263, 48));
            accounts.Click += (s, e) => { if (OpenAccounts != null) OpenAccounts(); };
            spark.Click += (s, e) => { if (OpenSpark != null) OpenSpark(); };

            savedFolder = Preferences.Read("download-folder", "");
            openFolder.Click += (s, e) => {
                try { if (Directory.Exists(savedFolder)) using (Process.Start(new ProcessStartInfo(savedFolder) { UseShellExecute = true })) { } }
                catch (Exception error) { status.Text = error.Message; }
            };
            custom.Click += (s, e) => { using (var open = new OpenFileDialog { Filter = "Cookie 文件 (*.txt)|*.txt", CheckFileExists = true }) {
                if (open.ShowDialog(this) == DialogResult.OK) { cookieFile = open.FileName; status.Text = "已选择本地 Cookie 文件。"; }
            } };
            start.Click += async (s, e) => await Run();
            FormClosing += (s, e) => { if (Busy) e.Cancel = true; };
            RefreshDashboard();
        }

        static Label AddStat(Control parent, string title, int x, Color color, Color countColor)
        {
            var card = new Panel { BackColor = color };
            SwitchStyle.Place(parent, card, new Rectangle(x, 59, 83, 68));
            SwitchStyle.Label(card, title, new Rectangle(8, 37, 69, 24), 9, false, true);
            var count = SwitchStyle.Label(card, "0", new Rectangle(8, 3, 69, 33), 16, true);
            count.ForeColor = countColor;
            count.AccessibleName = title;
            return count;
        }

        public void RefreshDashboard()
        {
            savedFolder = Preferences.Read("download-folder", "");
            var today = DateTime.Now.ToString("yyyy-MM-dd");
            dateLabel.Text = DateTime.Now.ToString("MM 月 dd 日");
            int saved = 0, failed = 0;
            history.Items.Clear();
            var entries = Preferences.Read("activity", "").Replace("\r", "").Split(new[] { "\n\n" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var entry in entries) {
                var lines = entry.Split('\n');
                if (lines.Length < 2 || !lines[0].EndsWith("  作品下载", StringComparison.Ordinal)) continue;
                var success = lines[1].StartsWith("已保存：", StringComparison.Ordinal);
                if (lines[0].StartsWith(today, StringComparison.Ordinal)) { if (success) saved++; else failed++; }
                if (history.Items.Count >= 10) continue;
                var timestamp = lines[0].Substring(0, lines[0].Length - "  作品下载".Length);
                history.Items.Add(timestamp + "  " + lines[1]);
            }
            if (history.Items.Count == 0) history.Items.Add("暂无下载记录，完成一次下载后会显示在这里。");
            savedCount.Text = saved.ToString();
            attentionCount.Text = failed.ToString();
            runningCount.Text = Busy ? "1" : "0";
            folderLabel.Text = string.IsNullOrWhiteSpace(savedFolder) ? "尚未选择目录" : savedFolder;
            openFolder.Enabled = Directory.Exists(savedFolder);
        }

        async Task Run()
        {
            var candidate = ShareLinks.Parse(link.Text);
            if (candidate == null) { status.Text = "未找到有效的抖音分享链接。"; return; }
            string folder = Preferences.Read("download-folder", "");
            if (!Directory.Exists(folder) || Preferences.Read("ask-folder","1") == "1")
            using (var picker = new FolderBrowserDialog { Description = "选择作品保存目录", ShowNewFolderButton = true, SelectedPath = Directory.Exists(savedFolder) ? savedFolder : "" }) {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                folder = picker.SelectedPath;
            }
            var cookies = cookieFile;
            savedFolder = folder;
            Preferences.Write("download-folder", folder);
            openFolder.Enabled = true;
            status.Text = "正在解析并下载…";
            start.Enabled = false;
            progress.Visible = true;
            RefreshDashboard();
            try { status.Text = await Task.Run(() => Download(candidate, folder, cookies)); }
            catch (Exception ex) { status.Text = ex.Message; }
            finally { progress.Visible = false; start.Enabled = true; Preferences.Record("作品下载", status.Text); RefreshDashboard(); }
        }

        static string Download(Uri url, string folder, string cookies)
        {
            var program = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "yt-dlp.exe");
            if (!File.Exists(program)) throw new FileNotFoundException("请把压缩包内的 yt-dlp.exe 和 douyinswitch.exe 放在同一目录。");
            var info = new ProcessStartInfo(program) {
                Arguments = "--ignore-config --no-playlist --no-simulate --socket-timeout 20 --retries 0 --no-mtime -f best --windows-filenames --print after_move:filepath -P " + Quote(folder) +
                    (string.IsNullOrWhiteSpace(cookies) ? "" : " --cookies " + Quote(cookies)) + " -- " + Quote(url.AbsoluteUri),
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8, StandardErrorEncoding = System.Text.Encoding.UTF8
            };
            info.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            using (var process = Process.Start(info))
            {
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(240000)) { process.Kill(); throw new IOException("下载超时。请检查网络后重试。"); }
                var saved = output.GetAwaiter().GetResult().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
                var detail = error.GetAwaiter().GetResult();
                if (process.ExitCode == 0 && !string.IsNullOrWhiteSpace(saved) && File.Exists(saved)) return "已保存：" + saved;
                if (detail.IndexOf("cookies", StringComparison.OrdinalIgnoreCase) >= 0 || detail.Contains("403")) return "抖音拒绝了请求。请选用有效的本地 Cookie 文件后重试。";
                return "下载失败：" + detail.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
            }
        }
        static string Quote(string value) { return "\"" + value.Replace("\"", "%22").TrimEnd('\\') + (value.EndsWith("\\", StringComparison.Ordinal) ? "\\\\" : "") + "\""; }
    }

    static class ShareLinks
    {
        public static Uri Parse(string sharing)
        {
            foreach (Match match in Regex.Matches(sharing, @"https?://[^\s<>，。；、！）】]+", RegexOptions.IgnoreCase))
            {
                Uri url;
                if (Uri.TryCreate(match.Value.TrimEnd(')', '.', ',', '!', '?', '"', '\''), UriKind.Absolute, out url) &&
                    url.Scheme == Uri.UriSchemeHttps && url.IsDefaultPort && string.IsNullOrEmpty(url.UserInfo) &&
                    (url.Host == "v.douyin.com" || ((url.Host == "www.douyin.com" || url.Host == "douyin.com") &&
                    Regex.IsMatch(url.AbsolutePath, @"^/(video|note)/\d+/?$")))) return url;
            }
            return null;
        }
    }
}
