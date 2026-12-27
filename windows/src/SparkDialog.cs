using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DouyinSwitch
{
    sealed partial class SparkDialog : Form
    {
        const string OpenPrivateMessages = "请先在对应抖音账号中打开私信。";
        public bool Busy { get; private set; }

        readonly ComboBox route = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "发送账号" };
        readonly TextBox search = new SwitchTextBox { AccessibleName = "搜索好友或群聊" };
        readonly TextBox friend = new SwitchTextBox { AccessibleName = "完整会话标题" };
        readonly CheckedListBox contacts = new CheckedListBox {
            CheckOnClick = true, IntegralHeight = false, BorderStyle = BorderStyle.None,
            BackColor = SwitchStyle.Surface, ForeColor = SwitchStyle.Ink, AccessibleName = "好友与今日状态"
        };
        readonly TextBox shared = Composer("统一文案");
        readonly TextBox personal = Composer("专属文案");
        readonly Button add = new SwitchButton("添加");
        readonly Button selectAll = new SwitchButton("勾选搜索结果");
        readonly Button clear = new SwitchButton("取消全选");
        readonly Button save = new SwitchButton("保存文案");
        readonly Button remove = new SwitchButton("移除");
        readonly Button verified = new SwitchButton("标记已核实");
        readonly Button check = new SwitchButton("检查会话");
        readonly Button stop = new SwitchButton("停止");
        readonly Button send = new SwitchButton("一键续火花", true);
        readonly Label selection, status, personalTitle, detail, listSummary;
        readonly ProgressBar progress = new ProgressBar { Style = ProgressBarStyle.Continuous, AccessibleName = "批次处理进度" };
        readonly HashSet<string> selectedNames = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> personalDrafts = new Dictionary<string, string>(StringComparer.Ordinal);
        List<SparkContact> saved = new List<SparkContact>();
        bool updating, refreshingRoutes, stopRequested, accountLoaded;
        int accountId = -1;

        sealed class ContactRow
        {
            public SparkContact Contact;
            public string State;
            public override string ToString() { return Contact.Badge + "    ·    " + State; }
        }

        public SparkDialog()
        {
            Text = "续火花";
            SwitchStyle.Form(this, new Size(947, 620), true);
            SwitchStyle.Label(this, "续火花", new Rectangle(22, 15, 420, 45), 22, true);
            SwitchStyle.Label(this, "按今日状态筛选，核实后记录进度。", new Rectangle(24, 58, 355, 27), 10, false, true);
            SwitchStyle.Label(this, "发送账号", new Rectangle(650, 17, 273, 23), 9, true);
            SwitchStyle.Input(route);
            SwitchStyle.Place(this, route, new Rectangle(650, 45, 273, 30));

            SwitchStyle.Place(this, manage, new Rectangle(365, 35, 125, 42));
            SwitchStyle.Place(this, templates, new Rectangle(500, 35, 125, 42));
            manage.Click+=(s,e)=>ManageSpark();
            templates.Click+=(s,e)=>ChooseTemplate();
            var listCard = new SwitchCard();
            SwitchStyle.Place(this, listCard, new Rectangle(22, 97, 442, 401));
            SwitchStyle.Label(listCard, "好友与群聊", new Rectangle(16, 10, 155, 29), 13, true);
            listSummary = SwitchStyle.Label(listCard, "", new Rectangle(197, 10, 226, 29), 9, false, true);
            listSummary.TextAlign = ContentAlignment.MiddleRight;
            filterState.Items.AddRange(new object[]{"全部会话","待处理","待核实","已核实","已置顶","有火花天数"});
            SwitchStyle.Input(filterState);
            filterState.SelectedIndex=0;
            SwitchStyle.Place(listCard,filterState,new Rectangle(16,53,130,32));
            filterState.SelectedIndexChanged+=(s,e)=>{if(!updating) RefreshList(CurrentName);};
            SwitchStyle.Label(listCard,"搜索",new Rectangle(151,49,43,39),9,false,true);
            PlaceInput(listCard, search, new Rectangle(194, 49, 232, 39));
            SwitchStyle.Place(listCard, selectAll, new Rectangle(16, 97, 140, 34));
            SwitchStyle.Place(listCard, clear, new Rectangle(165, 97, 111, 34));
            SwitchStyle.Place(listCard, sync, new Rectangle(285,97,141,34));
            sync.Click += async (s,e)=>await SyncContacts();
            SwitchStyle.Place(listCard, contacts, new Rectangle(16, 145, 410, 164));
            contacts.Font = new Font(Font.FontFamily, 11);
            SwitchStyle.Label(listCard, "添加会话 · 输入抖音中显示的完整标题", new Rectangle(16, 314, 410, 24), 9, false, true);
            PlaceInput(listCard, friend, new Rectangle(16, 343, 318, 42));
            SwitchStyle.Place(listCard, add, new Rectangle(344, 343, 82, 42));

            var composeCard = new SwitchCard();
            SwitchStyle.Place(this, composeCard, new Rectangle(480, 97, 443, 401));
            SwitchStyle.Label(composeCard, "准备问候", new Rectangle(16, 10, 411, 29), 13, true);
            SwitchStyle.Label(composeCard, "统一文案 · 用于没有专属文案的会话", new Rectangle(16, 47, 411, 24), 9, false, true);
            PlaceInput(composeCard, shared, new Rectangle(16, 76, 411, 72));
            personalTitle = SwitchStyle.Label(composeCard, "专属文案", new Rectangle(16, 159, 411, 25), 10, true);
            personalTitle.AutoEllipsis = true;
            PlaceInput(composeCard, personal, new Rectangle(16, 190, 411, 72));
            SwitchStyle.Label(composeCard, "留空后保存，即对这条会话使用统一文案。", new Rectangle(16, 266, 411, 26), 9, false, true);
            SwitchStyle.Place(composeCard, save, new Rectangle(16, 299, 115, 35));
            SwitchStyle.Place(composeCard, remove, new Rectangle(141, 299, 80, 35));
            SwitchStyle.Place(composeCard, verified, new Rectangle(311, 299, 116, 35));
            detail = SwitchStyle.Label(composeCard, "选中会话可查看今日记录。", new Rectangle(16, 343, 411, 44), 9, false, true);
            detail.AutoEllipsis = true;

            var footer = new SwitchCard();
            SwitchStyle.Place(this, footer, new Rectangle(22, 515, 901, 82));
            selection = SwitchStyle.Label(footer, "已选 0 个会话", new Rectangle(16, 9, 518, 26), 11, true);
            status = SwitchStyle.Label(footer, OpenPrivateMessages, new Rectangle(16, 37, 518, 28), 9, false, true);
            status.AutoEllipsis = true;
            SwitchStyle.Place(footer, progress, new Rectangle(16, 70, 869, 4));
            SwitchStyle.Place(footer, check, new Rectangle(545, 17, 113, 42));
            SwitchStyle.Place(footer, stop, new Rectangle(668, 17, 69, 42));
            SwitchStyle.Place(footer, send, new Rectangle(747, 17, 138, 42));

            search.TextChanged += (s, e) => { if (!updating) RefreshList(CurrentName); };
            contacts.SelectedIndexChanged += (s, e) => { if (!updating) ShowContact(); };
            personal.TextChanged += (s, e) => {
                var row = CurrentRow;
                if (updating || row == null) return;
                if (personal.Text.Trim() == row.Contact.Message) personalDrafts.Remove(row.Contact.Name);
                else personalDrafts[row.Contact.Name] = personal.Text;
            };
            contacts.ItemCheck += (s, e) => {
                if (updating) return;
                var name = ((ContactRow)contacts.Items[e.Index]).Contact.Name;
                if (e.NewValue == CheckState.Checked) selectedNames.Add(name);
                else selectedNames.Remove(name);
                UpdateControls();
            };
            selectAll.Click += (s, e) => {
                foreach (ContactRow row in contacts.Items) selectedNames.Add(row.Contact.Name);
                RefreshList(CurrentName);
            };
            clear.Click += (s, e) => { selectedNames.Clear(); RefreshList(CurrentName); };
            add.Click += (s, e) => AddContact();
            save.Click += (s, e) => SaveDrafts();
            remove.Click += (s, e) => RemoveContact();
            verified.Click += (s, e) => VerifyContact();
            route.SelectedIndexChanged += (s, e) => { if (!refreshingRoutes) ChangeAccount(); };
            check.Click += async (s, e) => await RunBatch(false);
            send.Click += async (s, e) => await RunBatch(true);
            stop.Click += (s, e) => {
                stopRequested = true;
                status.Text = "正在完成当前会话，随后停止。";
                UpdateControls();
            };

            int.TryParse(Preferences.Read("spark-route", "-1"), out accountId);
            RefreshAccountLabels();
        }

        static TextBox Composer(string name)
        {
            return new TextBox { Multiline = true, MaxLength = 250, ScrollBars = ScrollBars.Vertical, AccessibleName = name };
        }

        static void PlaceInput(Control parent, TextBox field, Rectangle bounds)
        {
            SwitchStyle.Input(field);
            SwitchStyle.Place(parent, new InputFrame(field), bounds);
        }

        ContactRow CurrentRow { get { return contacts.SelectedItem as ContactRow; } }
        string CurrentName { get { return CurrentRow == null ? null : CurrentRow.Contact.Name; } }

        public void RefreshAccountLabels()
        {
            if (Busy) return;
            refreshingRoutes = true;
            try {
                var accounts = AccountCatalog.Load();
                route.Items.Clear();
                route.Items.AddRange(accounts.Cast<object>().ToArray());
                var index = accounts.FindIndex(account => account.Id == accountId);
                route.SelectedIndex = index >= 0 ? index : accounts.Count > 0 ? 0 : -1;
                var current = route.SelectedItem as AccountProfile;
                if (!accountLoaded || accountId != (current == null ? -1 : current.Id)) ChangeAccount();
                else RefreshList(CurrentName);
            } finally { refreshingRoutes = false; }
        }

        internal static string Preference(int index)
        {
            var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "douyinswitch", "spark");
            return Path.Combine(root, index + ".txt");
        }

        void ChangeAccount()
        {
            accountLoaded = true;
            var account = route.SelectedItem as AccountProfile;
            accountId = account == null ? -1 : account.Id;
            updating = true;
            try { filterState.SelectedIndex=0; search.Clear(); friend.Clear(); }
            finally { updating = false; }
            selectedNames.Clear();
            personalDrafts.Clear();
            progress.Value = 0;
            saved = account == null ? new List<SparkContact>() : SparkContacts.Load(accountId);
            shared.Text = "";
            status.Text = account == null ? "请先在账号管理中添加抖音账号。" : OpenPrivateMessages;
            if (account != null) RunLocal(() => {
                var key = "spark-shared-" + accountId;
                var draft = Preferences.Read(key, null);
                if (draft == null) {
                    var path = Preference(accountId);
                    var legacy = File.Exists(path) ? File.ReadAllLines(path) : new string[0];
                    var name = (legacy.ElementAtOrDefault(0) ?? "").Trim();
                    if (name.Length > 0 && !saved.Any(contact => contact.Name == name)) {
                        var migrated = saved.Concat(new[] { new SparkContact { Name = name, Message = string.Join(Environment.NewLine, legacy.Skip(1)).Trim() } }).ToList();
                        SparkContacts.Save(accountId, migrated);
                        saved = migrated;
                    }
                    Preferences.Write(key, "");
                }
                shared.Text = draft ?? "";
                Preferences.Write("spark-route", accountId.ToString());
            });
            RefreshList(null);
        }

        void RefreshList(string name)
        {
            updating = true;
            contacts.BeginUpdate();
            try {
                contacts.Items.Clear();
                var query = search.Text.Trim();
                foreach (var contact in saved.OrderByDescending(c=>c.Pinned).ThenByDescending(c=>c.Days)) {
                    if (contact.Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                    var record = SparkContacts.Today(accountId, contact.Name);
                    int filter=filterState.SelectedIndex;
                    if(filter>=1 && filter<=3 && SparkContacts.Bucket(record)!=filter) continue;
                    if((filter==4 && !contact.Pinned) || (filter==5 && contact.Days==0)) continue;
                    var state=SparkContacts.State(record);
                    int index = contacts.Items.Add(new ContactRow { Contact = contact, State = state }, selectedNames.Contains(contact.Name));
                    if (contact.Name == name) contacts.SelectedIndex = index;
                }
            } finally { contacts.EndUpdate(); updating = false; }
            listSummary.Text = saved.Count == 0 ? "暂无会话" : string.Format("显示 {0} / {1} 个", contacts.Items.Count, saved.Count);
            ShowContact();
        }

        void ShowContact()
        {
            var row = CurrentRow;
            personalTitle.Text = row == null ? "专属文案" : "专属文案 · " + row.Contact.Name;
            string draft;
            updating = true;
            try {
                personal.Text = row == null ? "" : personalDrafts.TryGetValue(row.Contact.Name, out draft) ? draft : row.Contact.Message;
            } finally { updating = false; }
            detail.Text = row == null ? "选中会话可查看今日记录。" : SparkContacts.Today(accountId, row.Contact.Name);
            UpdateControls();
        }

        void UpdateControls()
        {
            bool ready = accountId >= 0 && !Busy;
            bool editingContact = ready && CurrentRow != null;
            route.Enabled = search.Enabled = friend.Enabled = contacts.Enabled = add.Enabled = shared.Enabled = save.Enabled = ready;
            personal.Enabled = remove.Enabled = verified.Enabled = editingContact;
            selectAll.Enabled = ready && contacts.Items.Count > 0;
            clear.Enabled = check.Enabled = send.Enabled = ready && selectedNames.Count > 0;
            templates.Enabled=filterState.Enabled=sync.Enabled=ready;
            manage.Enabled=ready && saved.Count>0;
            stop.Enabled = Busy && !syncing && !stopRequested;
            int hidden=selectedNames.Count-contacts.Items.Cast<ContactRow>().Count(r=>selectedNames.Contains(r.Contact.Name));
            selection.Text = "已选 " + selectedNames.Count + " 个会话"+(hidden>0?"  ·  含 "+hidden+" 个筛选外会话":"");
            selection.ForeColor=hidden>0?SwitchStyle.Warning:SwitchStyle.Ink;
        }

        void RunLocal(Action edit)
        {
            try { edit(); }
            catch (IOException ex) { status.Text = "无法访问本地记录 · " + ex.Message; }
            catch (UnauthorizedAccessException ex) { status.Text = "无法访问本地记录 · " + ex.Message; }
        }

        void AddContact()
        {
            var name = friend.Text.Trim();
            if (name.Length == 0) { status.Text = "请填写会话的完整标题。"; return; }
            RunLocal(() => {
                if (!saved.Any(contact => contact.Name == name)) {
                    var next = saved.Concat(new[] { new SparkContact { Name = name, Message = "" } }).ToList();
                    SparkContacts.Save(accountId, next);
                    saved = next;
                }
                updating = true;
                try { filterState.SelectedIndex=0; search.Clear(); friend.Clear(); }
                finally { updating = false; }
                selectedNames.Add(name);
                RefreshList(name);
                status.Text = "已选中「" + name + "」。";
            });
        }

        void SaveDrafts()
        {
            RunLocal(() => {
                Preferences.Write("spark-shared-" + accountId, shared.Text.Trim());
                var row = CurrentRow;
                if (row != null) {
                    var name = row.Contact.Name;
                    var updated = row.Contact.Copy();
                    updated.Message=personal.Text.Trim();
                    var next = saved.Select(contact => contact.Name == name ? updated : contact).ToList();
                    SparkContacts.Save(accountId, next);
                    saved = next;
                    personalDrafts.Remove(name);
                    RefreshList(name);
                }
                status.Text = "文案已保存。";
            });
        }

        void RemoveContact()
        {
            var name = CurrentName;
            if (name == null || MessageBox.Show(this, "从列表移除「" + name + "」？", "移除会话", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            RunLocal(() => {
                var next = saved.Where(contact => contact.Name != name).ToList();
                SparkContacts.Save(accountId, next);
                saved = next;
                selectedNames.Remove(name);
                personalDrafts.Remove(name);
                RefreshList(null);
                status.Text = "已移除「" + name + "」。";
            });
        }

        void VerifyContact()
        {
            var name = CurrentName;
            if (name == null || MessageBox.Show(this, "已在抖音核对「" + name + "」今天的火花状态？", "标记今日记录", MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            RunLocal(() => {
                SparkContacts.Record(accountId, name, SparkContacts.Verified);
                RefreshList(name);
                status.Text = "已标记「" + name + "」。";
            });
        }

        bool ConfirmBatch(AccountProfile account, SparkContact[] queue, int skipped, string template)
        {
            using (var dialog = new Form { Text = "确认续火花" }) {
                SwitchStyle.Form(dialog, new Size(530, 420), true);
                SwitchStyle.Label(dialog, account + " · " + queue.Length + " 个待发送会话", new Rectangle(20, 12, 490, 34), 13, true);
                SwitchStyle.Label(dialog, "今日已处理或待核实的会话将跳过（" + skipped + " 个）。", new Rectangle(20, 49, 490, 28), 9, false, true);
                var preview = new TextBox {
                    ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical,
                    Text = string.Join(Environment.NewLine + Environment.NewLine, queue.Select(contact => contact.Name + Environment.NewLine + contact.ResolveMessage(template))),
                    AccessibleName = "会话和发送内容"
                };
                SwitchStyle.Input(preview);
                SwitchStyle.Place(dialog, preview, new Rectangle(20, 85, 490, 267));
                var cancel = new SwitchButton("取消") { DialogResult = DialogResult.Cancel };
                var submit = new SwitchButton("确认发送", true) { DialogResult = DialogResult.OK };
                SwitchStyle.Place(dialog, cancel, new Rectangle(263, 366, 108, 40));
                SwitchStyle.Place(dialog, submit, new Rectangle(383, 366, 127, 40));
                dialog.CancelButton = cancel;
                dialog.Shown += (s, e) => cancel.Focus();
                return dialog.ShowDialog(this) == DialogResult.OK;
            }
        }

        async Task RunBatch(bool transmit)
        {
            var account = route.SelectedItem as AccountProfile;
            if (account == null || Busy) return;
            var login = account.Login;
            if (transmit && login.Revision > 0 && !login.Confirmed) {
                status.Text = "该账号已重置登录，请到账号管理扫码并核对抖音号。";
                return;
            }
            var selected = saved.Where(contact => selectedNames.Contains(contact.Name)).ToArray();
            var queue = selected.Where(contact => !transmit || !SparkContacts.SkipToday(SparkContacts.Today(account.Id, contact.Name))).ToArray();
            int skipped = selected.Length - queue.Length;
            if (queue.Length == 0) { status.Text = "所选会话今天已处理或待核实。"; return; }

            var template = shared.Text;
            var unsaved = queue.FirstOrDefault(contact => personalDrafts.ContainsKey(contact.Name));
            if (unsaved != null && transmit) {
                status.Text = "「" + unsaved.Name + "」的专属文案有改动，请先保存。";
                return;
            }
            if (transmit) {
                var missing = queue.FirstOrDefault(contact => contact.ResolveMessage(template).Length == 0);
                if (missing != null) { status.Text = "请为「" + missing.Name + "」填写文案。"; return; }
                if (!ConfirmBatch(account, queue, skipped, template)) return;
            }

            var name = CurrentName;
            Busy = true;
            stopRequested = false;
            progress.Maximum = queue.Length;
            progress.Value = 0;
            UpdateControls();
            int processed = 0, succeeded = 0, failed = 0, uncertain = 0;
            try {
                status.Text = "正在打开对应账号…";
                var target = await Task.Run(() => ClientProfiles.Open(account.Kind, account.StorageKey));
                foreach (var contact in queue) {
                    if (stopRequested) break;
                    status.Text = string.Format("{0}/{1} · 正在处理「{2}」…", processed + 1, queue.Length, contact.Name);
                    var time = DateTime.Now;
                    bool armed = false;
                    string result;
                    try {
                        var body = contact.ResolveMessage(template);
                        result = await Task.Run(() => SparkAutomation.Run(target, contact.Name, body, transmit, () => {
                            time = DateTime.Now;
                            SparkContacts.Record(account.Id, contact.Name, SparkContacts.Pending, time);
                            armed = true;
                        }));
                        if (!transmit || result.StartsWith(SparkContacts.Triggered, StringComparison.Ordinal)) succeeded++;
                        else failed++;
                    } catch (Exception ex) {
                        result = armed ? SparkContacts.Pending + " · " + ex.Message : ex.Message;
                        if (armed) uncertain++; else failed++;
                    }
                    Preferences.Record((transmit ? "发送 · " : "检查 · ") + account + " · " + contact.Name, result);
                    if (transmit) SparkContacts.Record(account.Id, contact.Name, result, time);
                    progress.Value = ++processed;
                    RefreshList(name);
                }
                status.Text = string.Format("{0} · {1} {2}，失败 {3}，待核实 {4}，跳过 {5}，未处理 {6}",
                    stopRequested && processed < queue.Length ? "已停止" : "批次结束",
                    transmit ? "触发" : "通过", succeeded, failed, uncertain, skipped, queue.Length - processed);
            } catch (Exception ex) {
                status.Text = "批次中止 · " + ex.Message;
            } finally {
                Busy = false;
                UpdateControls();
            }
        }
    }
}
