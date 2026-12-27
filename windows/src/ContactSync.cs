using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace DouyinSwitch
{
    static class ConversationReader
    {
        static readonly Regex Skip = new Regex(@"^(私信|消息|朋友|聊天|搜索|全部消息|陌生人消息|消息请求|系统通知|互动消息|抖音小助手|新的朋友|联系人|好友|群聊|昨天|今天|刚刚|\d+条未读消息|\d{1,2}:\d{2}|\d+)$");
        internal static string[] Unique(string[] names)
        {
            return names.Select(n=>n.Trim()).Where(n=>n.Length>0 && n.Length<=64 && !n.Any(char.IsControl) && !Skip.IsMatch(n))
                .GroupBy(n=>n).Where(group=>group.Count()==1).Select(group=>group.Key).ToArray();
        }

        static readonly Regex Fire = new Regex(@"^(?:🔥\uFE0F?|连续火花|火花|火花已持续)\s*[:：]?\s*(\d{1,5})\s*天$");
        internal static int ParseDays(string text){
            var m=Fire.Match((text??"").Trim());
            return m.Success?int.Parse(m.Groups[1].Value):0;
        }
        public static string[] Read(WindowTarget target){
            return Unique(Scan(target).Select(c=>c.Name).ToArray());
        }
        public static List<SparkContact> Scan(WindowTarget target)
        {
            var root=AutomationElement.FromHandle(target.Handle);
            if(root==null || root.Current.ProcessId!=target.ProcessId) throw new InvalidOperationException("请重新打开对应账号的私信窗口。");
            var area=root.Current.BoundingRectangle;
            var markers=root.FindAll(TreeScope.Descendants,new OrCondition(
                new PropertyCondition(AutomationElement.NameProperty,"私信"),
                new PropertyCondition(AutomationElement.NameProperty,"消息"),
                new PropertyCondition(AutomationElement.NameProperty,"聊天"),
                new PropertyCondition(AutomationElement.NameProperty,"全部消息"),
                new PropertyCondition(AutomationElement.NameProperty,"消息列表"),
                new PropertyCondition(AutomationElement.NameProperty,"最近会话"),
                new PropertyCondition(AutomationElement.NameProperty,"私信列表"),
                new PropertyCondition(AutomationElement.NameProperty,"会话列表"))).Cast<AutomationElement>()
                .Where(el=>!el.Current.IsOffscreen).ToArray();
            if(markers.Length==0) throw new InvalidOperationException("请先打开私信列表，保持窗口可见后重试。");
            var container=markers.FirstOrDefault(el=>(el.Current.Name.EndsWith("列表") || el.Current.Name=="最近会话") &&
                (el.Current.ControlType==ControlType.List || el.Current.ControlType==ControlType.Pane || el.Current.ControlType==ControlType.Group));
            var rows=(container??root).FindAll(TreeScope.Descendants,new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.DataItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button))).Cast<AutomationElement>();
            var names=new List<SparkContact>();
            foreach(var row in rows) {
                var r=row.Current.BoundingRectangle;
                if(row.Current.IsOffscreen || r.IsEmpty || r.Width<125 || r.Height<36 || r.Height>155 || r.Width>area.Width*.60) continue;
                var labels=row.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text))
                    .Cast<AutomationElement>().Where(el=>!el.Current.IsOffscreen && !el.Current.BoundingRectangle.IsEmpty &&
                    el.Current.BoundingRectangle.Y<r.Y+r.Height*.55 && el.Current.BoundingRectangle.X<r.X+r.Width*.76)
                    .OrderBy(el=>el.Current.BoundingRectangle.Y).ThenBy(el=>el.Current.BoundingRectangle.X).ToArray();
                if(row.Current.ControlType==ControlType.Button && labels.Length==0) continue;
                if(container==null && (r.Width<165 || r.Height<45 || labels.Length==0)) continue;
                var parts=labels.Select(el=>(el.Current.Name??"").Trim()).ToArray();
                var line=(row.Current.Name??"").Split('\n','\r')[0].Trim();
                var name=parts.Length==0?line:parts.FirstOrDefault(x=>ParseDays(x)==0 && !Skip.IsMatch(x));
                int days=parts.Select(ParseDays).FirstOrDefault(d=>d>0);
                if(!string.IsNullOrWhiteSpace(name) && Unique(new[]{name}).Length==1 && ParseDays(name)==0)
                    names.Add(new SparkContact{Name=name,Days=days,Message=""});
            }
            return names;
        }
    }

    sealed partial class SparkDialog
    {
        readonly Button sync=new SwitchButton("同步好友");
        bool syncing;
        async Task SyncContacts()
        {
            var account=route.SelectedItem as AccountProfile;
            if(Busy || account==null) return;
            Busy=syncing=true;
            UpdateControls();
            try {
                var login=account.Login;
                if(!login.Confirmed){status.Text="请先到账号管理核对抖音号，再同步好友。";return;}
                status.Text="正在读取可见的私信会话…";
                var target=await Task.Run(()=>ClientProfiles.Open(account.Kind,account.StorageKeyAt(login.Revision)));
                using(var dlg=new ImportDialog(account,target,saved)){
                    if(dlg.ShowDialog(this)!=DialogResult.OK){status.Text="已取消同步。";return;}
                    if(account.Login.Revision!=login.Revision || accountId!=account.Id || !account.Login.Confirmed)
                        throw new InvalidOperationException("账号已变化，请重新同步。");
                    var next=ImportDialog.Merge(saved,dlg.Selected);
                    SparkContacts.Save(accountId,next);
                    int added=next.Count-saved.Count;
                    saved=next;
                    var previous=CurrentName;
                    updating=true;
                    try {search.Clear();filterState.SelectedIndex=0;}
                    finally {updating=false;}
                    RefreshList(previous);
                    status.Text="新增 "+added+" 个会话，更新 "+(dlg.Selected.Count-added)+" 个火花记录，已保留原文案。";
                }
            } catch(Exception ex){status.Text=ex.Message;}
            finally {Busy=syncing=false; UpdateControls();}
        }
    }
}
