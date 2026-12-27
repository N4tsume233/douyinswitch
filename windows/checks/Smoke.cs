using System;
using System.Drawing;
using System.Linq;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;
using DouyinSwitch;

static class Smoke
{
    static void Require(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
    }

    [STAThread]
    static int Main()
    {
        var isolated = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ds-contacts-" + Guid.NewGuid());
        typeof(Preferences).GetField("Root", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, isolated);
        var webAccount = new AccountProfile(2, ClientKind.Web);
        var otherAccount = new AccountProfile(3, ClientKind.Web);
        var previousKey = webAccount.StorageKey;
        Require(previousKey == "A" && !webAccount.Login.Confirmed, "existing browser profile retained");
        AccountLogin.Confirm(webAccount.Id, "test_account_2026");
        Require(webAccount.Login.Confirmed && webAccount.StorageKey == previousKey, "confirm identity without modifying profile");
        Require(Preferences.Read("account-login-2", "").StartsWith("dpapi:") &&
            !Preferences.Read("account-login-2", "").Contains("test_account_2026"), "binding encrypted on disk");
        Require(DouyinIdentity.Matches(webAccount.Login, "test_account_2026") &&
            !DouyinIdentity.Matches(webAccount.Login, null) &&
            !DouyinIdentity.Matches(webAccount.Login, "another_account"), "verified switch requires exact live identity");
        AccountLogin.Reset(webAccount.Id);
        Require(!webAccount.Login.Confirmed && webAccount.Login.DouyinId == "test_account_2026" &&
            webAccount.StorageKey != previousKey && otherAccount.StorageKey == "B", "login reset only rotates selected profile");
        try {
            AccountLogin.Confirm(webAccount.Id, "another_account");
            throw new Exception("identity mismatch was accepted");
        } catch (InvalidOperationException) { }
        Require(!webAccount.Login.Confirmed, "a mismatched number stays unconfirmed");
        AccountLogin.Confirm(webAccount.Id, "test_account_2026");
        Require(webAccount.Login.Confirmed && !otherAccount.Login.Confirmed, "rebinding checks original identity");
        var desktopAccount = new AccountProfile(0, ClientKind.Desktop);
        var previousCreatorRoute = ClientProfiles.CreatorArguments(desktopAccount);
        AccountLogin.Reset(desktopAccount.Id);
        Require(previousCreatorRoute != ClientProfiles.CreatorArguments(desktopAccount), "desktop reset also rotates creator profile");
        Console.WriteLine("PASS: legacy login, identity mismatch, profile rotation and account isolation.");
        var profile = System.IO.Path.Combine(isolated, "profile-vault-fixture");
        var cookieFile = System.IO.Path.Combine(profile, "Default", "Network", "Cookies");
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(cookieFile));
        var secret = new byte[1048603];
        var header = System.Text.Encoding.UTF8.GetBytes("mock_cookie_do_not_persist_plaintext");
        header.CopyTo(secret, 0);
        secret[secret.Length - 1] = 127;
        System.IO.File.WriteAllBytes(cookieFile, secret);
        LoginVault.Seal(profile);
        var archived = System.IO.File.ReadAllBytes(LoginVault.Archive(profile));
        Require(!System.IO.Directory.Exists(profile) &&
            !System.Text.Encoding.UTF8.GetString(archived).Contains("mock_cookie_do_not_persist_plaintext"), "closed profile is stored only as ciphertext");
        var damaged = (byte[])archived.Clone();
        damaged[damaged.Length - 4] ^= 0x80;
        System.IO.File.WriteAllBytes(LoginVault.Archive(profile), damaged);
        try {
            LoginVault.Restore(profile);
            throw new Exception("tampered archive was accepted");
        } catch (System.Security.Cryptography.CryptographicException) { }
        Require(!System.IO.Directory.Exists(profile) && !System.IO.Directory.Exists(profile + ".restore"), "damaged vault leaves no plaintext staging");
        System.IO.File.WriteAllBytes(LoginVault.Archive(profile), archived);
        LoginVault.Restore(profile);
        Require(Convert.ToBase64String(System.IO.File.ReadAllBytes(cookieFile)) == Convert.ToBase64String(secret), "DPAPI profile roundtrip over multiple blocks");
        LoginVault.Forget(new[] { profile });
        Require(!LoginVault.Exists(profile), "forget removes working and encrypted copies");
        Console.WriteLine("PASS: native DPAPI profile seal, restore, tamper rejection and forget.");
        var friends = new[] {
            new SparkContact { Name = "好友甲:备注", Message = "早上好：今天也开心" },
            new SparkContact { Name = "好友乙", Message = "独立文案" }
        };
        SparkContacts.Save(0, friends);
        Require(SparkContacts.Load(0).Count == 2 && SparkContacts.Load(0)[0].Message == friends[0].Message, "contact roundtrip");
        Require(SparkContacts.Load(1).Count == 0, "contact account isolation");
        SparkContacts.Record(0, friends[0].Name, "用户已核实完成");
        Require(SparkContacts.SkipToday(SparkContacts.Today(0, friends[0].Name)), "skip a verified conversation");
        Require(SparkContacts.SkipToday("19:23  " + SparkContacts.Triggered + "。"), "skip a previously triggered send");
        Require(SparkContacts.SkipToday("19:24  " + SparkContacts.Pending), "skip an uncertain send");
        Require(!SparkContacts.SkipToday("19:25  未触发发送。"), "retry a confirmed pre-send failure");
        Require(friends[0].ResolveMessage("统一文案") == friends[0].Message &&
            new SparkContact { Message = "" }.ResolveMessage(" 统一文案 ") == "统一文案", "personal message and shared fallback");
        Require(SparkContacts.Today(0, friends[0].Name).Contains("用户已核实完成"), "daily verification");
        Require(SparkContacts.Today(0, friends[1].Name) == "今天未记录" && SparkContacts.Today(1, friends[0].Name) == "今天未记录", "daily contact/account isolation");
        var daily = System.IO.Directory.GetFiles(isolated, "daily-*.txt")[0];
        System.IO.File.WriteAllText(daily, DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd") + "\n用户已核实完成");
        Require(SparkContacts.Today(0, friends[0].Name) == "今天未记录", "daily rollover");
        SparkContacts.Save(0, new[] { friends[1] });
        Require(SparkContacts.Load(0).Count == 1 && SparkContacts.Load(0)[0].Name == friends[1].Name, "remove saved friend");
        Console.WriteLine("PASS: multiple contacts, independent messages, account isolation and daily rollover.");
        Require(ShareLinks.Parse("看看 https://v.douyin.com/abc/ 复制打开") != null, "short URL");
        Require(ShareLinks.Parse("https://www.douyin.com/video/123?x=y") != null, "video URL");
        Require(ShareLinks.Parse("https://www.douyin.com.evil.example/video/123") == null, "foreign host");
        Require(ShareLinks.Parse("https://abc@www.douyin.com/video/123") == null, "credentials in URL");

        Require(Updates.Current=="0.6.18","version");
        Require(Updates.NewAsset(new Updates.Release{tag_name="v0.6.15"})==null,"older release");
        var asset=new Updates.Asset{name="douyinswitch-windows.zip",digest="sha256:"+new string('a',64),
            browser_download_url="https://github.com/N4tsume233/douyinswitch/releases/download/v0.6.19/douyinswitch-windows.zip"};
        var release=new Updates.Release{tag_name="v0.6.19",assets=new[]{asset}};
        Require(Updates.NewAsset(release)==asset,"new release");
        asset.browser_download_url="https://example.org/package";
        try{Updates.NewAsset(release);throw new Exception("wrong origin");}catch(System.IO.InvalidDataException){}
        try{Updates.Verify(new System.IO.MemoryStream(),asset.digest);throw new Exception("digest mismatch");}catch(System.IO.InvalidDataException){}
        Updates.Verify(new System.IO.MemoryStream(),"sha256:e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855");
        Require(ConversationReader.Unique(new[]{"同名","同名","私信"," 伙伴 ","12:11"}).Single()=="伙伴","contact filtering");
        Console.WriteLine("PASS: version, release source, checksum and duplicate names.");
        if(Environment.GetEnvironmentVariable("DS_LIVE")=="1") Console.WriteLine("GitHub latest "+Updates.Latest().tag_name);
        Preferences.Write("account-list","4,Web");
        Preferences.Write("account-4","测试账号");
        Preferences.Write("spark-shared-4","");
        var old=new SparkContact{Name="小雨",Message="你好",Pinned=true,Muted=true,Days=8};
        var incoming=new[]{new SparkContact{Name="小雨",Days=25},new SparkContact{Name="周末小队",Days=30}};
        var merged=ImportDialog.Merge(new[]{old}.ToList(),incoming);
        SparkContacts.Save(4,merged);
        var copy=SparkContacts.Load(4);
        Require(copy.Count==2 && copy[0].Pinned && copy[0].Muted && copy[0].Days==25 && copy[0].Message=="你好" && old.Days==8,"safe metadata merge");
        Require(ConversationReader.ParseDays("🔥 128 天")==128 && ConversationReader.ParseDays("火花： 15 天")==15 && ConversationReader.ParseDays("明天还有 2 天")==0,"only explicit streaks");
        var texts=Greeting.Load(4);
        texts.Add(new Greeting{Title="专属",Body="周末\n一起玩🔥"});
        Greeting.Save(4,texts);
        Require(Greeting.Load(4).Last().Body==texts.Last().Body && Greeting.Load(5).Count==4,"template persistence and isolation");
        var now=DateTime.Today.AddHours(21);
        Require(!SparkReminder.Due(now),"reminders opt in");
        Preferences.Write("reminder-enabled","1");
        Preferences.Write("reminder-time","21:00");
        Require(!SparkReminder.Due(now.AddSeconds(-1)) && SparkReminder.Due(now),"reminder time");
        Preferences.Write("reminder-last",SparkReminder.Day(now));
        Require(!SparkReminder.Due(now.AddMinutes(1)) && SparkReminder.Due(now.AddDays(1)),"one reminder per date");
        Require(SparkReminder.Counts().SequenceEqual(new[]{1,0}),"muted contact excluded");
        SparkContacts.Record(4,"周末小队",SparkContacts.Pending);
        Require(SparkReminder.Counts().SequenceEqual(new[]{0,1}),"pending separated");
        SparkContacts.Record(4,"周末小队",SparkContacts.Verified,now.AddDays(-1));
        SparkContacts.Record(4,"周末小队",SparkContacts.Verified);
        SparkContacts.Record(4,"周末小队",SparkContacts.Verified);
        Require(SparkReminder.Counts().Sum()==0 && SparkContacts.VerifiedDates(4,"周末小队").Length==2,"verified date dedup");
        using(var import=new ImportDialog(new AccountProfile(4,ClientKind.Web),null,new System.Collections.Generic.List<SparkContact>())){

            var list=import.Controls.OfType<CheckedListBox>().Single();
            import.Accumulate(incoming);
            list.SetItemChecked(0,true);
            import.Accumulate(new[]{incoming[0],new SparkContact{Name="新朋友"}});
            Require(list.Items.Count==3 && import.Selected.Count==1,"multi-screen selections");
            import.Accumulate(new[]{incoming[1],incoming[1]});
            Require(list.Items.Count==2 && import.Selected.Count==0,"excluded ambiguous title");
        }
        Console.WriteLine("PASS: spark history, pinned and muted contacts, templates, reminder schedule, multi-page import.");
        using(var desk=new WorkspaceForm(()=>false)){
            desk.Show();
            Application.DoEvents();
            var rail=desk.Controls.OfType<Panel>().First(x=>x.Controls.OfType<SwitchButton>().Any(b=>b.Text=="工作台"));
            foreach(var page in new[]{"工作台","账号管理","续火花","作品下载","作品发布","设置中心","工作台"}){
                rail.Controls.OfType<SwitchButton>().Single(b=>b.Text==page).PerformClick();
                Application.DoEvents();
                Require(desk.Controls.OfType<Panel>().Any(panel=>panel.Controls.OfType<Form>().Any(f=>f.Visible && f.Text==page)),"page "+page);
                if(page=="续火花"){
                    var spark=desk.Controls.OfType<Panel>().SelectMany(panel=>panel.Controls.OfType<SparkDialog>()).Single();
                    foreach(var caption in new[]{"火花管理","文案模板"}){
                        bool opened=false;
                        desk.BeginInvoke(new Action(()=>{
                            var dialog=Application.OpenForms.Cast<Form>().FirstOrDefault(f=>f.Text==caption);
                            if(dialog==null)return;
                            using(var bmp=new Bitmap(dialog.Width,dialog.Height)){
                                dialog.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));
                                bmp.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,caption+".png"));
                            }
                            opened=true;
                            if(caption=="文案模板")dialog.Controls.OfType<Button>().Single(b=>b.Text=="填入统一文案").PerformClick();
                            else dialog.Close();
                        }));
                        spark.Controls.OfType<Button>().Single(b=>b.Text==caption).PerformClick();
                        Require(opened,caption);
                    }
                    Require(Preferences.Read("spark-shared-4","")=="","template draft not auto-saved");
                }
                if(page=="工作台" || page=="设置中心" || page=="续火花"){
                    using(var bmp=new Bitmap(desk.Width,desk.Height)){
                        desk.DrawToBitmap(bmp,desk.ClientRectangle);
                        bmp.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,page+".png"));
                    }
                }
            }
            desk.Close();
        }
        Console.WriteLine("PASS: workspace navigation.");
        var result = 1;
        var sends = 0;
        using (var form = new Form { ClientSize = new Size(740, 550), Text = "douyinswitch local safe test" })
        using (var editor = new TextBox { Location = new Point(290, 460), Size = new Size(280, 30) })
        using (var send = new Button { Text = "发送", Location = new Point(590, 460), Size = new Size(110, 32) })
        {
            form.Controls.Add(new Label { Text = "测试好友", Location = new Point(300, 30), Size = new Size(140, 25) });
            form.Controls.Add(editor);
            form.Controls.Add(send);
            var identityLabel = new Label { Text = "抖音号：test_account_2026", Location = new Point(300, 85), Size = new Size(205, 26), Visible = false };
            var editProfile = new Button { Text = "编辑资料", Location = new Point(520, 85), Size = new Size(110, 28), Visible = false };
            var myPage = new Button { Text = "我的", Location = new Point(20, 85), Size = new Size(85, 28) };
            myPage.Click += (s, e) => { identityLabel.Show(); editProfile.Show(); };
            var inbox=new ListBox { AccessibleName="会话列表",Location=new Point(15,175),Size=new Size(225,210),Font=new Font("Microsoft YaHei UI",24) };
            inbox.Items.Add("新会话");
            form.Controls.Add(inbox);
            form.Controls.Add(new Label{Text="昵称：小海",Location=new Point(302,60),Size=new Size(150,24)});
            form.Controls.Add(identityLabel);
            form.Controls.Add(editProfile);
            form.Controls.Add(myPage);
            send.Click += (s, e) => { sends++; editor.Clear(); };
            form.Shown += async (s, e) => {
                try
                {
                    var window = new WindowTarget(Process.GetCurrentProcess().Id, form.Handle);
                    Require(await Task.Run(() => DouyinIdentity.Read(window)) == null, "unverified screen cannot supply account identity");
                    Require(await Task.Run(() => DouyinIdentity.ReadOwnProfile(window)) == "test_account_2026", "read own profile identity from UI Automation");
                    var info=new ProfileInfo();
                    Require(await Task.Run(()=>DouyinIdentity.Read(window,info.Capture))=="test_account_2026" && info.Nick=="小海","profile nickname");
                    Require((await Task.Run(()=>ConversationReader.Read(window))).Contains("新会话"),"visible conversation");
                    Console.WriteLine("PASS: UI Automation nickname and conversation list.");
                    editProfile.Hide();
                    Require(await Task.Run(() => DouyinIdentity.Read(window)) == null, "someone else's public page cannot supply own identity");
                    await Task.Run(() => SparkAutomation.Run(window, "测试好友", "测试文案", false));
                    Require(sends == 0 && editor.Text.Length == 0, "preview must not write a draft or send");
                    try { await Task.Run(() => SparkAutomation.Run(window, "错误会话", "测试文案", true)); throw new Exception("wrong contact passed"); }
                    catch (InvalidOperationException) { }
                    Require(sends == 0 && editor.Text.Length == 0, "wrong contact must not send");
                    editor.Text = "已有草稿";
                    try { await Task.Run(() => SparkAutomation.Run(window, "测试好友", "测试文案", true)); throw new Exception("draft passed"); }
                    catch (InvalidOperationException) { }
                    Require(sends == 0 && editor.Text == "已有草稿", "existing draft must be preserved");
                    editor.Clear();
                    try {
                        await Task.Run(() => SparkAutomation.Run(window, "测试好友", "测试文案", true,
                            () => { throw new InvalidOperationException("无法写入本地记录"); }));
                        throw new Exception("failed journal must prevent invocation");
                    } catch (InvalidOperationException) { }
                    Require(sends == 0, "no sends when the pending record cannot be stored");
                    editor.Clear();
                    await Task.Run(() => SparkAutomation.Run(window, "测试好友", "测试文案", true,
                        () => SparkContacts.Record(0, "测试好友", SparkContacts.Pending)));
                    await Task.Delay(350);
                    Require(sends == 1 && editor.Text.Length == 0, "expected one click on local fake send button");
                    Require(SparkContacts.SkipToday(SparkContacts.Today(0, "测试好友")), "pending record survives after click");
                    Console.WriteLine("PASS: URL scope, preview, wrong contact, existing draft and a single local send.");
                    result = 0;
                }
                catch (Exception error) { Console.Error.WriteLine(error); }
                finally { form.Close(); }
            };
            Application.Run(form);
        }
        return result;
    }
}
