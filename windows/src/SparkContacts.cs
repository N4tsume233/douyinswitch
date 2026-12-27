using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DouyinSwitch
{
    sealed class SparkContact
    {
        public string Name;
        public string Message;
        public int Days;
        public bool Pinned, Muted;
        public string Observed = "";
        public string Badge {
            get { return (Pinned ? "★ " : "") + Name + (Days>0 ? "  ·  "+Days+" 天" : ""); }
        }
        public SparkContact Copy() { return (SparkContact)MemberwiseClone(); }
        public string ResolveMessage(string shared)
        {
            return string.IsNullOrWhiteSpace(Message) ? shared.Trim() : Message.Trim();
        }
        public override string ToString() { return Name; }
    }

    static class SparkContacts
    {
        public const string Pending = "结果待核实";
        public const string Verified = "用户已核实完成";
        public const string Triggered = "已触发发送";
        public const string Unrecorded = "今天未记录";

        static string Encode(string text) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(text)); }
        static string Decode(string text) { return Encoding.UTF8.GetString(Convert.FromBase64String(text)); }
        public static List<SparkContact> Load(int route)
        {
            var result = new List<SparkContact>();
            foreach (var line in Preferences.Read("contacts-" + route, "").Split('\n')) {
                var fields = line.Trim().Split(':');
                if (fields.Length != 2) continue;
                try { result.Add(new SparkContact { Name = Decode(fields[0]), Message = Decode(fields[1]) }); }
                catch (FormatException) { }
            }
            var byName=result.GroupBy(c=>c.Name).ToDictionary(g=>g.Key,g=>g.First());
            foreach(var line in Preferences.Read("spark-meta-"+route,"").Split('\n')){
                var fields=line.Trim().Split(':');
                if(fields.Length!=5) continue;
                try {
                    SparkContact c;
                    if(!byName.TryGetValue(Decode(fields[0]),out c)) continue;
                    int days;
                    if(int.TryParse(fields[1],out days) && days>0 && days<=99999) c.Days=days;
                    c.Pinned=fields[2]=="1";
                    c.Muted=fields[3]=="1";
                    c.Observed=fields[4];
                } catch(FormatException){}
            }
            return result;
        }
        public static void Save(int route, IEnumerable<SparkContact> contacts)
        {
            var items=contacts.ToArray();
            Preferences.WriteAtomic("spark-meta-"+route,string.Join("\n",items.Select(c=>Encode(c.Name)+":"+c.Days+":"+(c.Pinned?"1":"0")+":"+(c.Muted?"1":"0")+":"+c.Observed)));
            Preferences.WriteAtomic("contacts-" + route, string.Join("\n", items.Select(c => Encode(c.Name) + ":" + Encode(c.Message))));
        }
        static string Key(int route, string name)
        {
            using(var sha=System.Security.Cryptography.SHA256.Create())
                return "daily-" + route + "-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(name))).Replace("-", "");
        }
        public static string Today(int route, string name)
        {
            var value = Preferences.Read(Key(route, name), "");
            var prefix = DateTime.Now.ToString("yyyy-MM-dd") + "\n";
            return value.StartsWith(prefix, StringComparison.Ordinal) ? value.Substring(prefix.Length) : Unrecorded;
        }
        public static string State(string record)
        {
            if (record == Unrecorded) return "今日未发";
            var result = record.Length > 7 && record[5] == ' ' && record[6] == ' ' ? record.Substring(7) : record;
            if (result.StartsWith(Verified, StringComparison.Ordinal)) return "已核实";
            if (result.StartsWith(Triggered, StringComparison.Ordinal)) return "已触发 · 待核实";
            if (result.StartsWith(Pending, StringComparison.Ordinal)) return "结果待核实";
            return "发送未完成";
        }
        public static bool SkipToday(string record)
        {
            var state = State(record);
            return state != "今日未发" && state != "发送未完成";
        }
        public static int Bucket(string record)
        {
            return State(record)=="已核实" ? 3 : SkipToday(record) ? 2 : 1;
        }
        public static string[] VerifiedDates(int route,string name)
        {
            return Preferences.Read("history-"+Key(route,name),"").Split(new[]{','},StringSplitOptions.RemoveEmptyEntries);
        }
        public static void Record(int route, string name, string result)
        {
            Record(route, name, result, DateTime.Now);
        }
        public static void Record(int route, string name, string result, DateTime time)
        {
            if(result==Verified){
                var date=time.ToString("yyyy-MM-dd");
                var dates=VerifiedDates(route,name).Concat(new[]{date}).Distinct().OrderByDescending(x=>x).Take(90);
                Preferences.WriteAtomic("history-"+Key(route,name),string.Join(",",dates));
            }
            Preferences.WriteAtomic(Key(route, name), time.ToString("yyyy-MM-dd") + "\n" + time.ToString("HH:mm") + "  " + result);
        }
    }
}
