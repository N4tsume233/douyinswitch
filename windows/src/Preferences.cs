using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;

namespace DouyinSwitch
{
    static class Preferences
    {
        static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "douyinswitch", "settings");
        public static string Read(string key, string fallback)
        {
            try { var file = Path.Combine(Root, key + ".txt"); return File.Exists(file) ? File.ReadAllText(file) : fallback; }
            catch (IOException) { return fallback; }
        }
        public static void Write(string key, string value)
        {
            Directory.CreateDirectory(Root);
            File.WriteAllText(Path.Combine(Root, key + ".txt"), value);
        }
        internal static void WriteAtomic(string key, string value)
        {
            Directory.CreateDirectory(Root);
            var destination = Path.Combine(Root, key + ".txt");
            var temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try {
                File.WriteAllText(temporary, value);
                if (File.Exists(destination)) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
            } finally {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
        public static void Record(string activity, string result)
        {
            try {
                Directory.CreateDirectory(Root);
                var file = Path.Combine(Root, "activity.txt");
                var entry = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + activity + Environment.NewLine + result.Replace('\r', ' ').Replace('\n', ' ') + Environment.NewLine + Environment.NewLine;
                var previous = File.Exists(file) ? File.ReadAllText(file) : "";
                File.WriteAllText(file, entry + previous.Substring(0, Math.Min(previous.Length, 24000)));
            } catch (IOException) { }
        }

        public static void ShowActivity(Form owner)
        {
            using (var form = new Form { Text = "操作记录" }) {
                SwitchStyle.Form(form, new Size(550, 440), true);
                SwitchStyle.Label(form, "操作记录", new Rectangle(22, 10, 500, 42), 19, true);
                var text = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = Read("activity", "还没有操作记录。"), BackColor = SwitchStyle.Canvas, ForeColor = SwitchStyle.Ink };
                SwitchStyle.Place(form, text, new Rectangle(22, 64, 506, 352));
                form.ShowDialog(owner);
            }
        }
    }
}
