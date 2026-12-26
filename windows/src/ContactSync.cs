using System;
using System.Drawing;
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

        public static string[] Read(WindowTarget target)
        {
            var root=AutomationElement.FromHandle(target.Handle);
            if(root==null || root.Current.ProcessId!=target.ProcessId) throw new InvalidOperationException("请重新打开对应账号的私信窗口。");
            var area=root.Current.BoundingRectangle;
            var markers=root.FindAll(TreeScope.Descendants,new OrCondition(
                new PropertyCondition(AutomationElement.NameProperty,"私信"),
                new PropertyCondition(AutomationElement.NameProperty,"消息"),
                new PropertyCondition(AutomationElement.NameProperty,"聊天"),
                new PropertyCondition(AutomationElement.NameProperty,"全部消息"),
                new PropertyCondition(AutomationElement.NameProperty,"会话列表"))).Cast<AutomationElement>()
                .Where(el=>!el.Current.IsOffscreen).ToArray();
            if(markers.Length==0) throw new InvalidOperationException("请先打开私信列表，保持窗口可见后重试。");
            var container=markers.FirstOrDefault(el=>el.Current.Name=="会话列表" &&
                (el.Current.ControlType==ControlType.List || el.Current.ControlType==ControlType.Pane || el.Current.ControlType==ControlType.Group));
            var rows=(container??root).FindAll(TreeScope.Descendants,new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.DataItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button))).Cast<AutomationElement>();
            var names=new System.Collections.Generic.List<string>();
            foreach(var row in rows) {
                var r=row.Current.BoundingRectangle;
                if(row.Current.IsOffscreen || r.IsEmpty || r.Width<125 || r.Height<36 || r.Height>155 || r.Width>area.Width*.60) continue;
                var labels=row.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text))
                    .Cast<AutomationElement>().Where(el=>!el.Current.IsOffscreen && !el.Current.BoundingRectangle.IsEmpty &&
                    el.Current.BoundingRectangle.Y<r.Y+r.Height*.55 && el.Current.BoundingRectangle.X<r.X+r.Width*.76)
                    .OrderBy(el=>el.Current.BoundingRectangle.Y).ThenBy(el=>el.Current.BoundingRectangle.X).ToArray();
                if(row.Current.ControlType==ControlType.Button && labels.Length==0) continue;
                if(container==null && (r.Width<165 || r.Height<45 || labels.Length==0)) continue;
                string name=labels.Length>0?labels[0].Current.Name:row.Current.Name;
                if(!string.IsNullOrWhiteSpace(name)) names.Add(name.Split('\n','\r')[0]);
            }
            return Unique(names.ToArray());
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
                var found=await Task.Run(()=>ConversationReader.Read(ClientProfiles.Open(account.Kind,account.StorageKeyAt(login.Revision))));
                var candidates=found.Except(saved.Select(c=>c.Name)).ToArray();
                if(candidates.Length==0){
                    status.Text=found.Length==0?"未识别到会话，请展开私信列表或手动添加。":"当前可识别的会话都已保存。";
                    return;
                }
                using(var dlg=new Form {Text="同步好友"}){
                    SwitchStyle.Form(dlg,new Size(490,470),true);
                    SwitchStyle.Label(dlg,"导入到「"+account+"」",new Rectangle(19,14,450,38),14,true).AutoEllipsis=true;
                    SwitchStyle.Label(dlg,"核对下方会话标题，仅导入勾选项，不会发送消息。",new Rectangle(20,54,450,30),10,false,true);
                    var list=new CheckedListBox {CheckOnClick=true,BackColor=SwitchStyle.Surface,ForeColor=SwitchStyle.Ink,BorderStyle=BorderStyle.None};
                    foreach(var n in candidates) list.Items.Add(n,false);
                    SwitchStyle.Place(dlg,list,new Rectangle(20,95,450,294));
                    var all=new SwitchButton("全选");
                    var cancel=new SwitchButton("取消"){DialogResult=DialogResult.Cancel};
                    var ok=new SwitchButton("导入所选",true){DialogResult=DialogResult.OK,Enabled=false};
                    list.ItemCheck+=(s,e)=>ok.Enabled=list.CheckedItems.Count+(e.NewValue==CheckState.Checked?1:-1)>0;
                    all.Click+=(s,e)=>{bool select=list.CheckedItems.Count!=list.Items.Count;for(int i=0;i<list.Items.Count;i++) list.SetItemChecked(i,select);all.Text=select?"清空":"全选";};
                    SwitchStyle.Place(dlg,all,new Rectangle(20,402,90,43));
                    SwitchStyle.Place(dlg,cancel,new Rectangle(228,402,100,43));
                    SwitchStyle.Place(dlg,ok,new Rectangle(340,402,130,43));
                    dlg.CancelButton=cancel;
                    if(dlg.ShowDialog(this)!=DialogResult.OK){status.Text="已取消同步。";return;}
                    if(account.Login.Revision!=login.Revision || accountId!=account.Id) throw new InvalidOperationException("账号已变化，请重新同步。");
                    var next=saved.Concat(list.CheckedItems.Cast<string>().Select(n=>new SparkContact{Name=n,Message=""})).ToList();
                    SparkContacts.Save(accountId,next);
                    saved=next;
                    search.Clear();
                    RefreshList(CurrentName);
                    status.Text="已新增 "+list.CheckedItems.Count+" 个会话，原有文案已保留。";
                }
            } catch(Exception ex){status.Text=ex.Message;}
            finally {Busy=syncing=false; UpdateControls();}
        }
    }
}
