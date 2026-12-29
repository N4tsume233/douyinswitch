using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace DouyinSwitch
{
    sealed class AccountProfile
    {
        public readonly int Id;
        public readonly ClientKind Kind;

        public AccountProfile(int id, ClientKind kind) { Id = id; Kind = kind; }

        public string StorageKey {
            get { return StorageKeyAt(Login.Revision); }
        }
        internal string StorageKeyAt(int revision)
        {
            if (revision > 0) return "account-" + Id + "-login-" + revision;
            return Id < 4 ? (Id % 2 == 0 ? "A" : "B") : "account-" + Id;
        }
        public AccountLogin Login { get { return AccountLogin.Load(Id); } }
        public string Method { get { return Kind == ClientKind.Desktop ? "客户端" : "浏览器"; } }
        public string Name { get { return Preferences.Read("account-" + Id, "").Trim(); } }

        public bool Pinned {
            get { return Preferences.Read("pin-account-" + Id, "0") == "1"; }
            set { Preferences.WriteAtomic("pin-account-" + Id, value ? "1" : "0"); }
        }

        public string Nickname { get { return Preferences.Read("nickname-" + Id, ""); } }
        public string Display {
            get {
                string nick = Nickname;
                return nick.Length == 0 || nick == Name ? ToString() : nick + "  ·  " + ToString();
            }
        }

        public override string ToString()
        {
            return Name.Length == 0 ? (Id < 4 ? "已保存账号 " + (Id + 1) : "抖音账号 " + Id) : Name;
        }
    }

    // Neither a live session nor a grant to activate a window. Both shortcut
    // surfaces use these labels, then SwitchForm revalidates the selected profile.
    sealed class AccountShortcut
    {
        public readonly int Id, Revision;
        public readonly ClientKind Kind;
        public readonly string Display, Method;
        public readonly bool Confirmed, Pinned;
        public AccountShortcut(AccountProfile account)
        {
            Id = account.Id;
            Kind = account.Kind;
            Display = account.Display;
            Method = account.Method;
            Pinned = account.Pinned;
            var login = account.Login;
            Confirmed = login.Confirmed;
            Revision = login.Revision;
        }

        public static AccountShortcut[] Ordered(IEnumerable<AccountProfile> profiles)
        {
            return profiles.Select(a => new AccountShortcut(a)).OrderByDescending(a => a.Pinned).ToArray();
        }
    }

    sealed class AccountLogin
    {
        public readonly string DouyinId;
        public readonly int Revision;
        public readonly bool Confirmed;

        AccountLogin(string douyinId, int revision, bool confirmed)
        {
            DouyinId = douyinId;
            Revision = revision;
            Confirmed = confirmed;
        }

        static string Key(int id) { return "account-login-" + id; }

        public static AccountLogin Load(int id)
        {
            var record = Preferences.Read(Key(id), "");
            if (record.StartsWith("dpapi:", StringComparison.Ordinal)) {
                try {
                    var bytes = Convert.FromBase64String(record.Substring(6));
                    record = Encoding.UTF8.GetString(ProtectedData.Unprotect(bytes, BitConverter.GetBytes(id), DataProtectionScope.CurrentUser));
                } catch (CryptographicException error) {
                    throw new InvalidDataException("无法读取当前 Windows 用户的登录记录。", error);
                } catch (FormatException error) {
                    throw new InvalidDataException("无法读取当前 Windows 用户的登录记录。", error);
                }
            }
            var fields = record.Split('\n');
            int revision;
            if (fields.Length != 3 || !int.TryParse(fields[0], out revision) || revision < 0)
                return new AccountLogin("", 0, false);
            return new AccountLogin(fields[2], revision, fields[1] == "confirmed" && fields[2].Length > 0);
        }

        public static void Confirm(int id, string douyinId)
        {
            var input = douyinId.Trim();
            if (input.Length == 0 || input.Length > 64 || input.Any(char.IsWhiteSpace) || input.Any(char.IsControl))
                throw new InvalidOperationException("请输入抖音个人主页上显示的完整抖音号。");
            var login = Load(id);
            if (login.DouyinId.Length > 0 && !string.Equals(login.DouyinId, input, StringComparison.Ordinal))
                throw new InvalidOperationException("抖音号与已绑定账号不一致。请切换到原账号后再核对。");
            Save(id, login.Revision, input, true);
        }

        public static void Reset(int id)
        {
            var login = Load(id);
            Save(id, checked(login.Revision + 1), login.DouyinId, false);
        }

        public static void ProtectLegacyRecord(int id)
        {
            var record = Preferences.Read(Key(id), "");
            if (record.Length == 0 || record.StartsWith("dpapi:", StringComparison.Ordinal)) return;
            var login = Load(id);
            Save(id, login.Revision, login.DouyinId, login.Confirmed);
        }

        static void Save(int id, int revision, string douyinId, bool confirmed)
        {
            var value = Encoding.UTF8.GetBytes(revision + "\n" + (confirmed ? "confirmed" : "pending") + "\n" + douyinId);
            var protectedValue = ProtectedData.Protect(value, BitConverter.GetBytes(id), DataProtectionScope.CurrentUser);
            Preferences.WriteAtomic(Key(id), "dpapi:" + Convert.ToBase64String(protectedValue));
        }
    }

    static class AccountCatalog
    {
        public static List<AccountProfile> Load()
        {
            const string unset = "missing";
            var value = Preferences.Read("account-list", unset);
            var accounts = new List<AccountProfile>();
            if (value == unset) {
                for (int i = 0; i < 4; i++) {
                    var profile = new AccountProfile(i, i < 2 ? ClientKind.Desktop : ClientKind.Web);
                    if (LoginVault.Exists(ClientProfiles.Folder(profile.Kind, profile.StorageKey)) || profile.Name.Length != 0 ||
                        SparkContacts.Load(i).Count != 0 || profile.Login.Revision > 0 || profile.Login.Confirmed || HasSparkDraft(i)) accounts.Add(profile);
                }
                return accounts;
            }
            foreach (var line in value.Split('\n')) {
                var fields = line.Trim().Split(',');
                int id;
                ClientKind kind;
                if (fields.Length == 2 && int.TryParse(fields[0], out id) && id >= 0 &&
                    Enum.TryParse(fields[1], out kind) && Enum.IsDefined(typeof(ClientKind), kind) && !accounts.Any(a => a.Id == id))
                    accounts.Add(new AccountProfile(id, kind));
            }
            return accounts;
        }

        static bool HasSparkDraft(int id)
        {
            try {
                var path = SparkDialog.Preference(id);
                return File.Exists(path) && !string.IsNullOrWhiteSpace(File.ReadAllText(path));
            } catch (IOException) { return false; }
        }

        public static AccountProfile Add(ClientKind kind, string name)
        {
            var accounts = Load();
            if (accounts.Any(a => a.Kind == kind && string.Equals(a.ToString(), name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("这个登录方式下已有同名账号，请换一个名称。");
            var account = new AccountProfile(accounts.Count == 0 ? 4 : Math.Max(4, accounts.Max(a => a.Id) + 1), kind);
            Preferences.Write("account-" + account.Id, name);
            accounts.Add(account);
            Preferences.Write("account-list", string.Join("\n", accounts.Select(a => a.Id + "," + a.Kind)));
            return account;
        }
    }
}
