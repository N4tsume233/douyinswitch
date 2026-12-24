using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DouyinSwitch
{
    sealed class PublishDialog : Form
    {
        const string VideoFilter = "常用视频|*.mp4;*.mov;*.m4v;*.webm;*.avi;*.mkv;*.wmv;*.mpeg;*.mpg|所有文件|*.*";
        readonly ComboBox accounts = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FormattingEnabled = true, AccessibleName = "发布账号" };
        readonly TextBox caption = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, AccessibleName = "作品文案" };
        readonly SwitchButton manage = new SwitchButton("账号管理");
        readonly SwitchButton open = new SwitchButton("打开上传页", true);
        readonly SwitchButton copyCaption = new SwitchButton("复制文案");
        readonly SwitchButton clear = new SwitchButton("移除");
        readonly Label fileName, fileDetails, accountHint, status;
        string videoPath;
        Form transfer;
        public bool Busy { get; private set; }

        public PublishDialog(Action openAccounts)
        {
            Text = "作品发布";
            SwitchStyle.Form(this, new Size(947, 620), true);
            SwitchStyle.Label(this, Text, new Rectangle(22, 15, 850, 45), 22, true);
            SwitchStyle.Label(this, "准备本地视频和文案，在抖音创作者中心上传并发布。", new Rectangle(24, 58, 870, 27), 10, false, true);

            var draft = new SwitchCard();
            SwitchStyle.Place(this, draft, new Rectangle(22, 97, 566, 427));
            SwitchStyle.Label(draft, "准备作品", new Rectangle(18, 11, 525, 37), 13, true);

            var fileArea = new Panel { BackColor = SwitchStyle.Tint, AllowDrop = true };
            SwitchStyle.Place(draft, fileArea, new Rectangle(18, 59, 530, 125));
            fileName = SwitchStyle.Label(fileArea, "把视频拖到这里", new Rectangle(14, 9, 502, 28), 11, true);
            fileName.AutoEllipsis = true;
            fileDetails = SwitchStyle.Label(fileArea, "也可以从电脑选择一个视频。", new Rectangle(14, 40, 502, 24), 9, false, true);
            fileDetails.AutoEllipsis = true;
            var choose = new SwitchButton("选择视频");
            SwitchStyle.Place(fileArea, choose, new Rectangle(14, 74, 109, 39));
            SwitchStyle.Place(fileArea, clear, new Rectangle(134, 74, 73, 39));
            foreach (var target in new Control[] { fileArea, fileName, fileDetails }) {
                target.AllowDrop = true;
                target.DragEnter += (s, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
                target.DragDrop += (s, e) => {
                    var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (paths == null || paths.Length != 1) { status.Text = "请一次拖入一个视频。"; return; }
                    SelectVideo(paths[0]);
                };
            }

            SwitchStyle.Label(draft, "作品文案", new Rectangle(18, 197, 530, 25), 10, true);
            SwitchStyle.Input(caption);
            SwitchStyle.Place(draft, new InputFrame(caption), new Rectangle(18, 230, 530, 121));
            SwitchStyle.Place(draft, copyCaption, new Rectangle(18, 369, 110, 39));

            var publish = new SwitchCard();
            SwitchStyle.Place(this, publish, new Rectangle(605, 97, 318, 427));
            SwitchStyle.Label(publish, "上传到抖音", new Rectangle(18, 11, 282, 37), 13, true);
            SwitchStyle.Label(publish, "发布账号", new Rectangle(18, 56, 282, 26), 9, true);
            SwitchStyle.Input(accounts);
            SwitchStyle.Place(publish, accounts, new Rectangle(18, 89, 282, 34));
            accountHint = SwitchStyle.Label(publish, "", new Rectangle(18, 132, 282, 55), 9, false, true);
            SwitchStyle.Place(publish, manage, new Rectangle(18, 194, 108, 38));
            SwitchStyle.Label(publish, "在上传页拖入视频，再填写文案、设置封面和可见范围。核对发布账号后，在抖音页面确认发布。",
                new Rectangle(18, 251, 280, 75), 10);
            SwitchStyle.Place(publish, open, new Rectangle(18, 363, 282, 45));

            status = SwitchStyle.Label(this, "请选择要上传的本地视频。", new Rectangle(24, 536, 895, 48), 10, false, true);
            status.AutoEllipsis = true;
            accounts.Format += (s, e) => {
                var account = e.ListItem as AccountProfile;
                if (account != null) e.Value = account + " · " + account.Method;
            };
            accounts.SelectedIndexChanged += (s, e) => UpdateControls();
            caption.TextChanged += (s, e) => UpdateControls();
            manage.Click += (s, e) => openAccounts();
            choose.Click += (s, e) => {
                using (var dialog = new OpenFileDialog { Filter = VideoFilter, CheckFileExists = true, Title = "选择抖音作品视频" }) {
                    if (dialog.ShowDialog(this) == DialogResult.OK) SelectVideo(dialog.FileName);
                }
            };
            clear.Click += (s, e) => {
                videoPath = null;
                fileName.Text = "把视频拖到这里";
                fileDetails.Text = "也可以从电脑选择一个视频。";
                status.Text = "请选择要上传的本地视频。";
                UpdateControls();
            };
            copyCaption.Click += (s, e) => Copy(caption.Text.Trim(), status, "文案已复制，可以粘贴到抖音。");
            open.Click += async (s, e) => await OpenUpload();
        }

        public void RefreshAccounts()
        {
            var selected = accounts.SelectedItem as AccountProfile;
            var profiles = AccountCatalog.Load();
            accounts.BeginUpdate();
            try {
                accounts.Items.Clear();
                foreach (var profile in profiles) accounts.Items.Add(profile);
                int index = selected == null ? -1 : profiles.FindIndex(profile => profile.Id == selected.Id);
                accounts.SelectedIndex = index >= 0 ? index : profiles.Count == 1 ? 0 : -1;
            } finally { accounts.EndUpdate(); }
            UpdateControls();
        }

        void UpdateControls()
        {
            var account = accounts.SelectedItem as AccountProfile;
            accounts.Enabled = accounts.Items.Count > 0;
            open.Enabled = !Busy && account != null && videoPath != null;
            clear.Enabled = videoPath != null;
            copyCaption.Enabled = !string.IsNullOrWhiteSpace(caption.Text);
            accountHint.Text = account == null
                ? accounts.Items.Count == 0 ? "请先到账号管理添加账号。" : "请选择这条作品的发布账号。"
                : account.Kind == ClientKind.Desktop
                    ? "该账号的发布页单独在 Edge 登录。首次使用请扫码并核对账号。"
                    : "使用所选账号的 Edge 配置。若创作者中心要求登录，请用该账号扫码。";
        }

        void SelectVideo(string path)
        {
            try {
                var file = new FileInfo(path);
                if (file.Length == 0) { status.Text = "视频文件为空，请重新选择。"; return; }
                videoPath = file.FullName;
                fileName.Text = file.Name;
                fileDetails.Text = (file.Length / 1048576d).ToString("0.##") + " MB";
                status.Text = "视频已选好。请选择发布账号并打开上传页。";
                UpdateControls();
            } catch (IOException ex) { status.Text = "无法读取文件 · " + ex.Message; }
            catch (UnauthorizedAccessException ex) { status.Text = "无法读取文件 · " + ex.Message; }
        }

        async Task OpenUpload()
        {
            var account = accounts.SelectedItem as AccountProfile;
            var path = videoPath;
            if (account == null || path == null || Busy) return;
            if (!File.Exists(path)) { status.Text = "找不到所选文件，请重新选择。"; return; }
            var text = caption.Text.Trim();
            Busy = true;
            UpdateControls();
            try {
                await Task.Run(() => ClientProfiles.OpenCreator(account));
                if (transfer != null) transfer.Close();
                ShowTransfer(path, text);
                status.Text = "已打开上传页。上传进度和发布结果请在抖音查看。";
                Preferences.Record("打开作品上传页 · " + account, Path.GetFileName(path));
            } catch (Exception ex) {
                status.Text = "无法打开上传页 · " + ex.Message;
            } finally { Busy = false; UpdateControls(); }
        }

        void ShowTransfer(string path, string text)
        {
            var window = new Form { Text = "传送视频到抖音", TopMost = true, ShowInTaskbar = false };
            SwitchStyle.Form(window, new Size(350, 178), true);
            window.FormBorderStyle = FormBorderStyle.FixedToolWindow;
            window.StartPosition = FormStartPosition.Manual;
            var area = Screen.FromControl(this).WorkingArea;
            window.Location = new Point(area.Right - window.Width - 24, area.Bottom - window.Height - 24);
            var handle = new SwitchButton("按住并拖到抖音上传区域", true);
            SwitchStyle.Place(window, handle, new Rectangle(14, 62, 322, 42));
            var name = SwitchStyle.Label(window, Path.GetFileName(path), new Rectangle(14, 12, 322, 28), 11, true);
            name.AutoEllipsis = true;
            var feedback = SwitchStyle.Label(window, "", new Rectangle(14, 139, 322, 31), 9, false, true);
            feedback.AutoEllipsis = true;
            handle.MouseDown += (s, e) => {
                if (e.Button != MouseButtons.Left) return;
                if (!File.Exists(path)) { feedback.Text = "找不到文件，请重新选择。"; return; }
                window.DoDragDrop(new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy);
            };
            handle.Click += (s, e) => feedback.Text = "用鼠标按住拖动，或复制路径后在文件选择框粘贴。";
            var copyPath = new SwitchButton("复制视频路径");
            var copyText = new SwitchButton("复制文案") { Enabled = text.Length > 0 };
            SwitchStyle.Place(window, copyPath, new Rectangle(14, 110, 126, 31));
            SwitchStyle.Place(window, copyText, new Rectangle(150, 110, 96, 31));
            copyPath.Click += (s, e) => Copy(path, feedback, "请在抖音选文件的窗口粘贴路径。");
            copyText.Click += (s, e) => Copy(text, feedback, "文案已复制。");
            window.FormClosed += (s, e) => transfer = null;
            transfer = window;
            window.Show(TopLevelControl);
        }

        static void Copy(string text, Label feedback, string success)
        {
            try {
                Clipboard.SetText(text);
                feedback.Text = success;
            } catch (ExternalException) { feedback.Text = "剪贴板暂时被占用，请再试一次。"; }
        }
    }
}
