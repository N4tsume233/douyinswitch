using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DouyinSwitch
{
    sealed partial class WorkspaceForm : Form
    {
        readonly DownloadQueue queue;
        readonly Form[] pages = new Form[6];
        readonly Panel content = new Panel();
        readonly SwitchButton[] navigation = new SwitchButton[6];
        readonly Timer transition = new Timer { Interval = 15 };
        readonly Timer loginMaintenance = new Timer { Interval = 8000 };
        readonly Stopwatch transitionClock = new Stopwatch();
        readonly Func<bool> motionEnabled;
        Form movingPage;
        int activePage = -1;
        int slideDistance;

        const int TransitionMilliseconds = 170;
        const uint GetClientAreaAnimation = 0x1042;

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint parameter, out int enabled, uint flags);

        bool protectingLogin, closingPrepared;
        public WorkspaceForm() : this(SystemMotionEnabled, true) { }

        internal WorkspaceForm(Func<bool> motionEnabled, bool protectLogin = false, DownloadQueue downloadQueue = null)
        {
            this.motionEnabled = motionEnabled;
            queue = downloadQueue ?? new DownloadQueue(new DownloadWorker(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"yt-dlp.exe")));
            queue.Finished+=(ok,bad)=>{
                if(activePage==4)RefreshHome();
                if(Preferences.Read("download-notify","1")=="1")
                    Notify("队列完成","已保存 "+ok+" 条，失败 "+bad+" 条。点击查看下载管理器。",()=>ShowWorkspace(2));
            };
            queue.Changed+=UpdateDownloadStatus;
            queue.ProgressChanged+=UpdateDownloadStatus;
            Text = "douyinswitch";
            SwitchStyle.Form(this, new Size(1144, 658), false);
            FormBorderStyle = FormBorderStyle.None;
            transition.Tick += AdvanceTransition;
            var rail = new Panel { BackColor = SwitchStyle.Rail };
            SwitchStyle.Place(this, rail, new Rectangle(1, 37, 191, 620));
            SwitchStyle.Label(rail, "douyinswitch", new Rectangle(19, 22, 158, 43), 15, true);
            SwitchStyle.Label(rail, "Windows   /   v" + Updates.Current, new Rectangle(21, 70, 150, 24), 9, false, true);
            SwitchStyle.Place(this, content, new Rectangle(196, 37, 947, 620));
            AddTitleBar();
            var labels = new[] { "工作台", "账号管理", "续火花", "作品下载", "作品发布", "设置中心" };
            var order = new[] { 4, 0, 1, 2, 3, 5 };
            for (int i = 0; i < labels.Length; i++) {
                int page = order[i];
                var button = new SwitchButton(labels[i]) { IsNavigation = true };
                SwitchStyle.Place(rail, button, new Rectangle(15, i == 5 ? 552 : 114 + 52 * i, 162, 44));
                button.Click += (s, e) => Navigate(page);
                navigation[page] = button;
            }
            var history = new SwitchButton("操作记录") { IsNavigation = true };
            history.Click += (s, e) => Preferences.ShowActivity(this);
            SwitchStyle.Place(rail, history, new Rectangle(15, 502, 162, 44));
            FormClosing += async (s, e) => {
                if (updates.Downloading) { e.Cancel = true; MessageBox.Show(this,"正在校验或下载更新，请稍候。"); return; }
                if(queue.Busy){
                    e.Cancel=true;
                    ShowWorkspace(2);
                    MessageBox.Show(this,"请先暂停队列再退出，或最小化窗口让下载在后台继续。","下载尚未完成");
                    return;
                }
                foreach (var page in pages) {
                    if (page == null) continue;
                    var spark = page as SparkDialog;
                    var accounts = page as SwitchForm;
                    var publish = page as PublishDialog;
                    if ((spark != null && spark.Busy) ||
                        (accounts != null && accounts.Busy) || (publish != null && publish.Busy)) {
                        e.Cancel = true;
                        MessageBox.Show(this, "请等待当前操作结束后再关闭。", "douyinswitch");
                        return;
                    }
                }
                if (!protectLogin || closingPrepared || e.CloseReason == CloseReason.WindowsShutDown) return;
                e.Cancel = true;
                if (protectingLogin) return;
                if (await ProtectLoginProfiles(true)) {
                    closingPrepared = true;
                    BeginInvoke(new Action(Close));
                }
            };
            if (protectLogin) {
                SetupTray(WakeName);
                var reminder = new SparkReminder(this,rail,Notify,()=>ShowWorkspace(1),()=>{
                    if(activePage==4)RefreshHome();
                    if(activePage==1)((SparkDialog)pages[1]).RefreshAccountLabels();
                });
                Disposed+=(s,e)=>reminder.Dispose();
                Shown += (s, e) => {
                    try {
                        foreach (var account in AccountCatalog.Load()) {
                            AccountLogin.ProtectLegacyRecord(account.Id);
                            foreach (var path in ClientProfiles.LoginFolders(account))
                                if (LoginVault.Exists(path)) LoginVault.Track(path);
                        }
                    } catch (Exception error) { Preferences.Record("登录存档", error.Message); }
                    loginMaintenance.Start();
                };
                loginMaintenance.Tick += async (s, e) => { if (!protectingLogin) await ProtectLoginProfiles(false); };
            }
            FormClosed += (s, e) => loginMaintenance.Dispose();
            Navigate(4);
            UpdateDownloadStatus();
            if (protectLogin) Shown += async (s,e) => {
                if (Preferences.Read("auto-check","1") == "1") await updates.Check(this, false);
            };
        }

        readonly Updates updates = new Updates();
        void UpdateDownloadStatus()
        {
            if (IsDisposed || Disposing) return;
            string status=queue.Status;
            var home=pages[4] as HomePage;
            if(home!=null)home.SetDownloadStatus(status);
            string text=status.Length==0?"douyinswitch":"douyinswitch · "+status;
            if(tray!=null && tray.Text!=text)tray.Text=text;
        }

        void RefreshHome()
        {
            ((HomePage)pages[4]).Reload();
        }

        async Task<bool> ProtectLoginProfiles(bool closing)
        {
            protectingLogin = true;
            try {
                if (await Task.Run(() => LoginVault.ProtectClosedProfiles())) return true;
                if (closing) MessageBox.Show(this, "请先关闭由工具打开的抖音和创作者中心窗口，再退出 douyinswitch 保存加密登录状态。", "保存登录状态");
            } catch (Exception error) {
                Preferences.Record("加密登录存档失败", error.Message);
                if (closing) MessageBox.Show(this, error.Message, "无法保存登录状态");
            } finally { protectingLogin = false; }
            return false;
        }

        void AddTitleBar()
        {
            var bar = new Panel { BackColor = SwitchStyle.Surface };
            SwitchStyle.Place(this, bar, new Rectangle(1, 1, ClientSize.Width - 2, 35));
            var title = SwitchStyle.Label(bar, Text, new Rectangle(15, 0, 220, 35), 9, true);
            MouseEventHandler drag = (sender, e) => {
                if (e.Button != MouseButtons.Left) return;
                ReleaseCapture();
                SendMessage(Handle, 0x00A1, new IntPtr(2), IntPtr.Zero);
            };
            bar.MouseDown += drag;
            title.MouseDown += drag;
            var minimize = new SwitchButton("–") { AccessibleName = "最小化窗口" };
            var close = new SwitchButton("×") { AccessibleName = "关闭窗口" };
            SwitchStyle.Place(bar, minimize, new Rectangle(bar.Width - 86, 3, 38, 29));
            SwitchStyle.Place(bar, close, new Rectangle(bar.Width - 43, 3, 38, 29));
            minimize.Anchor = close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            minimize.Click += (s, e) => WindowState = FormWindowState.Minimized;
            close.Click += (s, e) => Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var edge = new Pen(SwitchStyle.Line)) {
                e.Graphics.DrawRectangle(edge, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
                e.Graphics.DrawLine(edge, 1, 36, ClientSize.Width - 2, 36);
            }
        }

        async void QuickSwitch(AccountShortcut shortcut)
        {
            if (IsDisposed || !Enabled || closingPrepared) return;
            try {
                ShowWorkspace(0);
                await ((SwitchForm)pages[0]).OpenShortcut(shortcut);
            } catch (Exception error) {
                if (!IsDisposed) MessageBox.Show(this, error.Message, "无法切换账号");
            }
        }

        void Navigate(int index)
        {
            if (index == 4 && pages[4] != null) RefreshHome();
            if (index == activePage) {
                if(index==1)((SparkDialog)pages[1]).RefreshAccountLabels();
                var currentDownload = pages[index] as DownloadDialog;
                if (currentDownload != null) currentDownload.RefreshDashboard();
                var currentPublish = pages[index] as PublishDialog;
                if (currentPublish != null) currentPublish.RefreshAccounts();
                return;
            }
            FinishTransition();
            bool animate = activePage >= 0 && Visible && motionEnabled() && Preferences.Read("motion","1") == "1";
            if (pages[index] == null) {
                Form page;
                if (index == 0) page = new SwitchForm(() =>
                    (pages[1] is SparkDialog && ((SparkDialog)pages[1]).Busy) ||
                    (pages[3] is PublishDialog && ((PublishDialog)pages[3]).Busy));
                else if (index == 4) page = new HomePage(Navigate,QuickSwitch);
                else if (index == 5) page = new SettingsPage(updates);
                else if (index == 1) page = new SparkDialog();
                else if (index == 3) page = new PublishDialog(() => Navigate(0));
                else {
                    var downloads = new DownloadDialog(queue);
                    downloads.OpenAccounts += () => Navigate(0);
                    downloads.OpenSpark += () => Navigate(1);
                    page = downloads;
                }
                page.TopLevel = false;
                page.FormBorderStyle = FormBorderStyle.None;
                page.Location = new Point(0, 0);
                content.Controls.Add(page);
                pages[index] = page;
            }
            var selected = pages[index];
            if (animate) {
                slideDistance = Math.Max(1, (int)Math.Round(12 * content.Width / 947d));
                selected.Left = slideDistance;
            }
            for (int i = 0; i < pages.Length; i++) {
                navigation[i].Selected = i == index;
                if (pages[i] != null) pages[i].Visible = i == index;
            }
            selected.BringToFront();
            activePage = index;
            var dashboard = selected as DownloadDialog;
            if (dashboard != null) dashboard.RefreshDashboard();
            var sparkPage = selected as SparkDialog;
            if (sparkPage != null) sparkPage.RefreshAccountLabels();
            var publishPage = selected as PublishDialog;
            if (publishPage != null) publishPage.RefreshAccounts();
            if (animate) {
                movingPage = selected;
                transitionClock.Restart();
                transition.Start();
            }
        }

        static bool SystemMotionEnabled()
        {
            int enabled;
            return SystemParametersInfo(GetClientAreaAnimation, 0, out enabled, 0) && enabled != 0;
        }

        void AdvanceTransition(object sender, EventArgs e)
        {
            double progress = transitionClock.Elapsed.TotalMilliseconds / TransitionMilliseconds;
            if (progress >= 1 || movingPage == null) { FinishTransition(); return; }
            double remaining = 1 - progress;
            movingPage.Left = (int)Math.Round(slideDistance * remaining * remaining * remaining);
        }

        void FinishTransition()
        {
            transition.Stop();
            transitionClock.Stop();
            if (movingPage == null) return;
            movingPage.Left = 0;
            movingPage = null;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) transition.Dispose();
            base.Dispose(disposing);
        }
    }
}
