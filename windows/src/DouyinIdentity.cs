using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace DouyinSwitch
{
    static class DouyinIdentity
    {
        static readonly Regex Number = new Regex(@"^\s*抖音号\s*[:：]\s*([^\s：:]{1,64})\s*$", RegexOptions.CultureInvariant);

        public static string Read(WindowTarget target) { return Read(target,null); }

        public static string Read(WindowTarget target, Action<string, AutomationElement> details)
        {
            var root = AutomationElement.FromHandle(target.Handle);
            if (root == null || root.Current.ProcessId != target.ProcessId) return null;
            var page = root.Current.BoundingRectangle;
            var texts = root.FindAll(TreeScope.Descendants, new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Image),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink))).Cast<AutomationElement>()
                .Where(element => !element.Current.IsOffscreen && !element.Current.BoundingRectangle.IsEmpty).ToArray();

            var editors = texts.Where(element => element.Current.ControlType != ControlType.Text && element.Current.ControlType != ControlType.Image &&
                (element.Current.Name == "编辑资料" || element.Current.Name == "编辑个人资料")).ToArray();
            if (editors.Length != 1) return null;
            var editor = editors[0].Current.BoundingRectangle;
            var values = texts.Where(element => {
                var bounds = element.Current.BoundingRectangle;
                return element.Current.ControlType == ControlType.Text && bounds.X >= page.X + page.Width * .12 &&
                    Math.Abs(bounds.Y - editor.Y) < Math.Min(230, page.Height * .4) &&
                    Math.Abs(bounds.X - editor.X) < page.Width * .55;
            }).Select(element => Number.Match(element.Current.Name ?? "")).Where(match => match.Success)
                .Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal).ToArray();
            if(values.Length != 1) return null;
            if(details != null) {
                var id = texts.First(el => Number.Match(el.Current.Name ?? "").Groups[1].Value == values[0]).Current.BoundingRectangle;
                var near = texts.Where(el => {
                    var r = el.Current.BoundingRectangle;
                    return r.Y < id.Y && id.Y-r.Y <= 110 && Math.Abs(r.X-id.X)<90 && el.Current.ControlType==ControlType.Text;
                }).OrderByDescending(el=>el.Current.BoundingRectangle.Y).Select(el=>(el.Current.Name??"").Trim())
                  .Where(n=>n.Length>0 && n.Length<=40 && !Regex.IsMatch(n,@"抖音号|编辑资料|粉丝|获赞|关注|IP属地|[\r\n]")).ToArray();
                var avatars = texts.Where(el=>{
                    var r=el.Current.BoundingRectangle;
                    return el.Current.ControlType==ControlType.Image && (el.Current.Name??"").Contains("头像")
                        && r.Width>=44 && r.Width<=240 && Math.Abs(r.Width-r.Height)<5 &&
                        r.Right<=id.X+8 && id.X-r.Right<90 && Math.Abs(r.Y-id.Y)<170;
                }).ToArray();
                details(near.Length==0?"":Regex.Replace(near[0],@"^昵称\s*[:：]\s*",""),avatars.Length==1?avatars[0]:null);
            }
            return values[0];
        }

        public static bool Matches(AccountLogin saved, string observed)
        {
            return saved.Confirmed && observed != null && string.Equals(saved.DouyinId, observed, StringComparison.Ordinal);
        }

        public static string ReadOwnProfile(WindowTarget target, Action<string, AutomationElement> details = null)
        {
            var observed = Read(target,details);
            if (observed != null) return observed;
            var root = AutomationElement.FromHandle(target.Handle);
            if (root == null || root.Current.ProcessId != target.ProcessId) return null;
            var page = root.Current.BoundingRectangle;
            var entries = root.FindAll(TreeScope.Descendants, new OrCondition(
                new PropertyCondition(AutomationElement.NameProperty, "我的"),
                new PropertyCondition(AutomationElement.NameProperty, "我的主页"))).Cast<AutomationElement>()
                .Where(element => {
                    var item = element.Current;
                    var box = item.BoundingRectangle;
                    return item.IsEnabled && !item.IsOffscreen && !box.IsEmpty &&
                        (item.ControlType == ControlType.Hyperlink || item.ControlType == ControlType.Button) &&
                        box.X < page.X + page.Width * .24;
                }).ToArray();
            object invoke;
            if (entries.Length != 1 || !entries[0].TryGetCurrentPattern(InvokePattern.Pattern, out invoke)) return null;
            ((InvokePattern)invoke).Invoke();
            for (int attempt = 0; attempt < 6; attempt++) {
                Thread.Sleep(350);
                observed = Read(target,details);
                if (observed != null) return observed;
            }
            return null;
        }
    }
}
