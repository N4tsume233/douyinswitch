using System;
using System.Drawing;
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
                catch (Exception error) { Console.Error.WriteLine(error.Message); }
                finally { form.Close(); }
            };
            Application.Run(form);
        }
        return result;
    }
}
