using System;
using System.Drawing;
using System.Linq;
using System.IO;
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

    static void Until(Func<bool> condition)
    {
        var watch=Stopwatch.StartNew();
        while(!condition()){
            if(watch.Elapsed.TotalSeconds>10)throw new Exception("UI wait timed out");
            Application.DoEvents();
            System.Threading.Thread.Sleep(15);
        }
    }
    static int Simulate(string url)
    {
        string dir=Environment.GetEnvironmentVariable("DS_TEST_FOLDER");
        if(string.IsNullOrEmpty(dir) || !Directory.Exists(dir))return 9;
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        Console.WriteLine("DS_PROGRESS| 37.0%|2MiB/s|00:15");
        System.Threading.Thread.Sleep(650);
        if(url.EndsWith("/23") && !File.Exists(Path.Combine(dir,"retry"))){
            Console.Error.WriteLine("ERROR: 403");
            return 1;
        }
        var file=Path.Combine(dir,"本地测试 "+new Uri(url).Segments.Last().TrimEnd('/')+".mp4");
        File.WriteAllText(file,"fixture");
        Console.WriteLine("DS_FILE|"+file);
        return 0;
    }
    static void CheckDownloads(string folder,WorkspaceForm desk)
    {
        var id="Local\\douyinswitch-test-"+Guid.NewGuid();
        desk.SetupTray(id);
        desk.WindowState=FormWindowState.Minimized;
        Until(()=>!desk.Visible);
        using(var wake=System.Threading.EventWaitHandle.OpenExisting(id))wake.Set();
        Until(()=>desk.Visible && desk.WindowState==FormWindowState.Normal);
        Console.WriteLine("PASS: tray hide and single instance restore.");
        Environment.SetEnvironmentVariable("DS_TEST_FOLDER",folder);
        var worker=new DownloadWorker(Application.ExecutablePath);
        var q=new DownloadQueue(worker);
        var urls=ShareLinks.Extract("分享 https://v.douyin.com/abc/，https://www.douyin.com/note/23?token=private\nhttps://douyin.com/note/23 https://www.douyin.com/video/24 https://www.douyin.com/video/25 http://v.douyin.com/xyz/").ToList();
        q.Cookies=Path.Combine(folder,"secret-cookie.txt");
        File.WriteAllText(q.Cookies,"fixture");
        Require(urls.Count==5 && q.Add(urls,folder)==4 && q.Add(urls,folder)==0,"normalize and deduplicate batch");
        Until(()=>q.Items[0].Progress.Percent==37);
        Require(q.Waiting==3 && q.Items[0].Progress.Eta=="00:15","serial queue and ETA");
        var stored=Preferences.Read("download-queue","");
        Require(stored.Length>0 && !stored.Contains("private") && !stored.Contains("secret-cookie"),"queue privacy");
        var recovered=new DownloadQueue(worker);
        Require(recovered.Paused && recovered.Waiting==4 && !recovered.Busy,"recover interrupted work");
        q.TogglePause();
        Until(()=>!q.Busy);
        Require(q.Paused && q.Waiting==4,"pause current process");
        q=new DownloadQueue(worker);
        q.Cancel(q.Items[3]);
        int good=0,bad=0;
        q.Finished+=(a,b)=>{good=a;bad=b;};
        q.TogglePause();
        Until(()=>q.Items[2].Progress.Percent==37);
        q.Cancel(q.Items[2]);
        Until(()=>!q.Busy);
        Require(q.Items[0].State==DownloadState.Saved && good==1 && bad==1 && q.Items[1].Error.Contains("Cookie") &&
            q.Items.Skip(2).All(i=>i.State==DownloadState.Cancelled),"saved, failed and cancelled states");
        File.WriteAllText(Path.Combine(folder,"retry"),"1");
        q.Retry(new[]{q.Items[1]});
        Until(()=>!q.Busy);
        Require(good==1 && bad==0 && q.Add(urls.Take(2),folder)==0,"retry and on-disk deduplication");
        var file=q.Items[1].FileName;
        q.Clear(q.Items);
        Require(File.Exists(file) && new DownloadQueue(worker).Items.Count==0,"clear without deleting files");
        Environment.SetEnvironmentVariable("DS_TEST_FOLDER",null);
        Console.WriteLine("PASS: batch, progress, recovery, pause, cancel, retry, deduplication and clear.");
    }
    static System.Collections.Generic.IEnumerable<Control> Descendants(Control root)
    {
        foreach(Control child in root.Controls){
            yield return child;
            foreach(var nested in Descendants(child))yield return nested;
        }
    }

    static void Screen(WorkspaceForm desk,string name)
    {
        Application.DoEvents();
        using(var bmp=new Bitmap(desk.Width,desk.Height)){
            desk.DrawToBitmap(bmp,desk.ClientRectangle);
            bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name+".png"));
        }
    }

    static void CheckBatchFiles(string folder)
    {
        string a=Path.Combine(folder,"示例-1.txt"), b=Path.Combine(folder,"示例-2.TXT"),
               c=Path.Combine(folder,"示例-3.txt");
        File.WriteAllText(a,"分享 https://www.douyin.com/video/123?private=secret\nhttps://douyin.com/note/321，https://v.douyin.com/Example/ https://example.com/foo");
        File.WriteAllText(b,"分享 https://v.douyin.com/Example/ https://douyin.com/video/222",System.Text.Encoding.Unicode);
        File.WriteAllText(c,"抖音 https://www.douyin.com/video/333",System.Text.Encoding.GetEncoding("GB18030"));
        int added;
        string initial="https://douyin.com/video/123";
        var result=DownloadBatch.Import(new[]{a,b,c},initial,100000,out added);
        Require(added==4 && result.StartsWith(initial) && result.EndsWith("/333") &&
            !result.Contains("secret") && !result.Contains("example.com") && !result.Contains("分享"),
            "UTF-8, UTF-16, GB18030, query stripping, cross-file and input deduplication");
        Require(!DownloadBatch.Supported(new string[0]) && !DownloadBatch.Supported(new[]{a+".exe"}) &&
            !DownloadBatch.Supported(Enumerable.Repeat(a,33).ToArray()),"import limits");
        try{
            DownloadBatch.Import(new[]{a},"",4,out added);
            throw new Exception("oversized batch accepted");
        }catch(InvalidDataException){}
        string big=Path.Combine(folder,"big.txt");
        File.WriteAllText(big,new string('x',1024*1024));
        try{
            DownloadBatch.Import(new[]{a,big},"",100000,out added);
            throw new Exception("oversized files accepted");
        }catch(InvalidDataException){}
        var one=new DownloadItem{State=DownloadState.Failed,Url=initial+"?private=secret",Error="secret",Folder=folder};
        var two=new DownloadItem{State=DownloadState.Failed,Url="https://www.douyin.com/video/123"};
        var active=new DownloadItem{State=DownloadState.Active,Url="https://www.douyin.com/video/333"};
        var links=DownloadBatch.FailedLinks(new[]{one,two,active});
        Require(links.Length==1 && links[0]==two.Url,"failed export only includes unique work addresses");
        string exported=Path.Combine(folder,"导出.txt");
        DownloadBatch.WriteLinks(exported,links);
        Require(DownloadBatch.Import(new[]{exported},"",100000,out added)==two.Url && added==1,"failed links round trip");
        var q=new DownloadQueue(new DownloadWorker(Application.ExecutablePath));
        q.Items.AddRange(new[]{one,two,active});
        q.Clear(new[]{one,active});
        Require(q.Items.SequenceEqual(new[]{two,active}),"clear keeps filtered-out failures and running items");
        Preferences.Write("download-queue","[]");
        Console.WriteLine("PASS: TXT preview, size and encoding rules, export/import and scoped clearing.");
    }

    // Exercise asynchronous callbacks under the same UI message loop as the packaged app.
    static void RunWorkspace(WorkspaceForm desk,Action check)
    {
        Exception failure=null;
        desk.Shown+=(s,e)=>desk.BeginInvoke(new Action(()=>{
            try{
                Require(System.Threading.SynchronizationContext.Current is WindowsFormsSynchronizationContext,
                    "WinForms synchronization context");
                check();
            }catch(Exception error){failure=error;}
            finally{desk.Dispose();}
        }));
        Application.Run(desk);
        if(failure!=null)throw new Exception("Workspace tests failed",failure);
    }

    static void CheckTrayRecovery(string folder)
    {
        string record=Preferences.Read("download-queue","[]");
        var item=new DownloadItem{State=DownloadState.Active,Url="https://www.douyin.com/video/556",Folder=folder};
        Preferences.Write("download-queue",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new[]{item}));
        Preferences.Write("download-notify","0");
        Environment.SetEnvironmentVariable("DS_TEST_FOLDER",folder);
        try{
            var restored=new DownloadQueue(new DownloadWorker(Application.ExecutablePath));
            using(var desk=new WorkspaceForm(()=>false,false,restored)){
                desk.SetupTray("Local\\douyinswitch-queue-test-"+Guid.NewGuid());
                RunWorkspace(desk,()=>{
                    var tray=(NotifyIcon)typeof(WorkspaceForm).GetField("tray",System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Instance).GetValue(desk);
                    Require(tray.Text.Contains("已暂停") && !restored.Busy && restored.CanToggle &&
                        !Descendants(desk).OfType<DownloadDialog>().Any(),"startup restores before download page opens");
                    Require(Descendants(desk).OfType<SwitchButton>().Any(b=>b.Text.Contains("已暂停")),"paused status on home");
                    desk.WindowState=FormWindowState.Minimized;
                    Until(()=>!desk.Visible);
                    var menu=tray.ContextMenuStrip;
                    menu.Show(new Point(42,42));
                    Application.DoEvents();
                    var resume=menu.Items.Cast<ToolStripItem>().Single(i=>i.Text=="继续队列");
                    Require(resume.Enabled,"tray continue enabled without download page");
                    menu.Close();
                    resume.PerformClick();
                    Until(()=>restored.Items.Single().Progress.Percent==37);
                    Until(()=>tray.Text.Contains("37%") || !restored.Busy);
                    var background=tray.Text.Contains("37%") && !desk.Visible;
                    desk.ShowWorkspace(2);
                    var view=Descendants(desk).OfType<DownloadDialog>().Single();
                    Require(view.Queue==restored,"same queue on tray and download manager");
                    Until(()=>!restored.Busy);
                    Require(restored.Items.Single().State==DownloadState.Saved && tray.Text=="douyinswitch","tray status cleared");
                    Require(background,"background tray progress");
                });
            }
        }finally{
            Preferences.Write("download-queue",record);
            Preferences.Write("download-notify","1");
            Environment.SetEnvironmentVariable("DS_TEST_FOLDER",null);
        }
        Console.WriteLine("PASS: cold start, tray resume without opening manager, background progress and shared queue.");
    }

    static void CheckShortcuts(WorkspaceForm desk)
    {
        var home=Descendants(desk).OfType<HomePage>().Single();
        var page=Descendants(desk).OfType<SwitchForm>().Single();
        var existing=AccountCatalog.Load().Single();
        var a=AccountCatalog.Add(ClientKind.Desktop,"旅行日记");
        var b=AccountCatalog.Add(ClientKind.Web,"日常分享");
        var c=AccountCatalog.Add(ClientKind.Web,"摄影工作室");
        var d=AccountCatalog.Add(ClientKind.Desktop,"测试账号");
        AccountLogin.Confirm(a.Id,"exampleA");
        AccountLogin.Confirm(b.Id,"exampleB");
        var menu=new ToolStripMenuItem();
        try{
            desk.PopulateShortcuts(menu);
            Require(menu.DropDownItems.Count==5,"tray catalog count");
            desk.ShowWorkspace(0);
            var fields=Descendants(page).OfType<TextBox>().ToList();
            var filter=fields.Single(t=>t.AccessibleName=="搜索账号");
            var notes=fields.Single(t=>t.AccessibleName=="账号备注");
            var accounts=Descendants(page).OfType<ListBox>().Single();
            filter.Text="工作室";
            notes.Text="待保存的备注";
            menu.DropDownItems[4].PerformClick();
            Require(filter.Text=="" && ((AccountProfile)accounts.SelectedItem).Id==d.Id && !page.Busy,
                "tray clears search and selects exact pending profile even when names match");
            var pin=Descendants(page).OfType<SwitchButton>().Single(k=>k.Text=="置顶账号");
            pin.PerformClick();
            Require(d.Pinned && !existing.Pinned && pin.Text=="取消置顶","pin by ID");
            desk.PopulateShortcuts(menu);
            Require(menu.DropDownItems.Count==5 && menu.DropDownItems[0].Text.Contains("置顶") &&
                menu.DropDownItems[0].Text.Contains("客户端") && !menu.DropDownItems[2].Text.Contains("exampleA"),
                "tray refresh, pinned order and no login ID in labels");
            desk.ShowWorkspace(4);
            var buttons=Descendants(home).OfType<SwitchButton>().ToList();
            var rows=buttons.Where(k=>k.Tag is AccountShortcut).ToList();
            Require(rows.Count==4 && ((AccountShortcut)rows[0].Tag).Id==d.Id,"pinned home order");
            buttons.Single(k=>k.Text=="下一页").PerformClick();
            var last=rows.Single(k=>k.Visible);
            Require(((AccountShortcut)last.Tag).Id==c.Id,"last page");
            last.PerformClick();
            Require(page.Visible && ((AccountProfile)accounts.SelectedItem).Id==c.Id && notes.Text=="待保存的备注" && !page.Busy,
                "home shortcut preserves unsaved note and pending login");
            var stale=new AccountShortcut(a);
            AccountLogin.Reset(a.Id);
            AccountLogin.Confirm(a.Id,"exampleA");
            Require(page.OpenShortcut(stale).IsCompleted && !page.Busy,"rotated login requires fresh shortcut");
            var missing=new AccountShortcut(new AccountProfile(999,ClientKind.Web));
            Require(page.OpenShortcut(missing).IsCompleted && accounts.SelectedIndex==-1,"deleted shortcut has no fallback");
            menu.DropDownItems[0].PerformClick();
            Screen(desk,"账号管理");
            pin.PerformClick();
            Require(!d.Pinned,"unpin");
            a.Pinned=true;
            desk.ShowWorkspace(4);
            buttons.Single(k=>k.Text=="上一页").PerformClick();
            Screen(desk,"工作台");
            Require(((AccountShortcut)rows[0].Tag).Id==a.Id && rows[0].Text=="切换","verified shortcut on first page");
            using(var locked=new SwitchForm(()=>true)){
                Require(locked.OpenShortcut(new AccountShortcut(a)).IsCompleted && !locked.Busy,
                    "switch prevented while another operation is using Douyin");
            }
        }finally{menu.Dispose();}
        Console.WriteLine("PASS: home pagination, pin, tray rebuild, stale sessions, draft preservation and busy lock.");
    }

    [STAThread]
    static int Main(string[] args)
    {
        if(args.Length>0 && args[0]=="--ignore-config")return Simulate(args.Last());
        var isolated = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ds-contacts-" + Guid.NewGuid());
        typeof(Preferences).GetField("Root", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, isolated);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Control.CheckForIllegalCrossThreadCalls=true;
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

        Require(Updates.Current=="0.6.20","version");
        Require(Updates.NewAsset(new Updates.Release{tag_name="v0.6.15"})==null,"older release");
        var asset=new Updates.Asset{name="douyinswitch-windows.zip",digest="sha256:"+new string('a',64),
            browser_download_url="https://github.com/N4tsume233/douyinswitch/releases/download/v0.6.21/douyinswitch-windows.zip"};
        var release=new Updates.Release{tag_name="v0.6.21",assets=new[]{asset}};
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
            RunWorkspace(desk,()=>{
                CheckDownloads(isolated,desk);
                CheckBatchFiles(isolated);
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
                    if(page=="作品下载"){
                        var download=desk.Controls.OfType<Panel>().SelectMany(panel=>panel.Controls.OfType<DownloadDialog>()).Single();
                        var jobs=download.Queue.Items;
                        var input=Descendants(download).OfType<TextBox>().Single(x=>x.AccessibleName=="作品链接或分享文案");
                        var search=Descendants(download).OfType<TextBox>().Single(x=>x.AccessibleName=="按文件名或链接搜索任务");
                        Require(input.AllowDrop && download.AllowDrop,"drop target enabled");
                        var data=new DataObject();
                        data.SetData(DataFormats.FileDrop,new[]{Path.Combine(isolated,"示例-1.txt")});
                        var drag=new DragEventArgs(data,0,1,1,DragDropEffects.Copy,DragDropEffects.None);
                        var nonpublic=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                        typeof(Control).GetMethod("OnDragEnter",nonpublic).Invoke(input,new object[]{drag});
                        Require(drag.Effect==DragDropEffects.Copy,"TXT drag accepted");
                        typeof(Control).GetMethod("OnDragDrop",nonpublic).Invoke(input,new object[]{drag});
                        Require(ShareLinks.Extract(input.Text).Count()==3 && jobs.Count==0 && !download.Queue.Busy,"preview before enqueue");
                        var previous=input.Text;
                        download.ImportFiles(new[]{Path.Combine(isolated,"示例-2.TXT"),Path.Combine(isolated,"missing.txt")});
                        Require(input.Text==previous,"failed import preserves whole preview");
                        input.Clear();
                        const string folder=@"D:\Downloads";
                        jobs.Add(new DownloadItem{Url="https://www.douyin.com/video/741234567890",Folder=folder,State=DownloadState.Active,
                            Progress=new DownloadProgress{Percent=37,Speed="2.4 MiB/s",Eta="00:15"}});
                        jobs.Add(new DownloadItem{Url="https://v.douyin.com/Example/",Folder=folder});
                        jobs.Add(new DownloadItem{Url="https://www.douyin.com/video/741234567892",Folder=folder,State=DownloadState.Saved,FileName=folder+@"\傍晚的海边.mp4"});
                        jobs.Add(new DownloadItem{Url="https://www.douyin.com/video/741234567893",Folder=folder,State=DownloadState.Failed,Error="示例错误"});
                        download.RefreshDashboard();
                        var controls=download.Controls.Cast<Control>().SelectMany(c=>c.Controls.Cast<Control>()).ToList();
                        var filter=controls.OfType<ComboBox>().Single();
                        var list=controls.OfType<ListBox>().Single();
                        filter.DroppedDown=true;
                        Application.DoEvents();
                        Require(filter.DroppedDown,"native task filter opens");
                        filter.DroppedDown=false;
                        filter.SelectedIndex=3;
                        Require(list.Items.Count==1 && list.SelectedItem==jobs[3],"filter failed jobs");
                        var export=controls.OfType<SwitchButton>().Single(x=>x.Text=="导出失败项");
                        Require(export.Enabled,"export visible failures enabled");
                        search.Text="海边";
                        Require(list.Items.Count==0 && !export.Enabled,"combined filter and export scope");
                        filter.SelectedIndex=0;
                        Require(list.Items.Count==1 && list.SelectedItem==jobs[2],"filename search");
                        search.Text="exaMPLe";
                        Require(list.Items.Count==1 && list.SelectedItem==jobs[1],"case-insensitive URL search");
                        controls.OfType<SwitchButton>().Single(x=>x.Text=="重置").PerformClick();
                        Require(search.Text=="" && export.Enabled,"reset query");
                        list.SelectedIndex=0;
                        Require(list.Items.Count==4,"show all jobs");
                        Application.DoEvents();
                    }
                    if(page=="作品下载" || page=="工作台" || page=="设置中心" || page=="续火花"){
                        using(var bmp=new Bitmap(desk.Width,desk.Height)){
                            desk.DrawToBitmap(bmp,desk.ClientRectangle);
                            bmp.Save(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,page+".png"));
                        }
                    }
                }
                CheckShortcuts(desk);
            });
        }
        Console.WriteLine("PASS: workspace navigation.");
        CheckTrayRecovery(isolated);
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
                    var same=AccountCatalog.Add(ClientKind.Web,"已核对示例");
                    var different=AccountCatalog.Add(ClientKind.Desktop,"身份不符示例");
                    AccountLogin.Confirm(same.Id,"test_account_2026");
                    AccountLogin.Confirm(different.Id,"different_id");
                    string requested="";
                    using(var chooser=new SwitchForm(()=>false,(kind,key)=>{requested=kind+" "+key;return window;})){
                        await chooser.OpenShortcut(new AccountShortcut(different));
                        Require(requested=="Desktop "+different.StorageKey && different.Nickname=="" &&
                            Preferences.Read("activity","").Contains("当前窗口的抖音号与绑定账号不同"),"mismatched shortcut blocked");
                        await chooser.OpenShortcut(new AccountShortcut(same));
                        Require(requested=="Web "+same.StorageKey && same.Nickname=="小海" &&
                            Preferences.Read("activity","").Contains("身份已核对"),"matched shortcut through regular identity check");
                    }
                    Console.WriteLine("PASS: verified and mismatched shortcut against a local profile UI.");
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
