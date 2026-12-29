using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DouyinSwitch
{
    class DeskPage : Form
    {
        protected DeskPage(string heading, string caption)
        {
            Text = heading;
            SwitchStyle.Form(this, new Size(947,620), true);
            SwitchStyle.Label(this,heading,new Rectangle(22,15,590,46),22,true);
            SwitchStyle.Label(this,caption,new Rectangle(24,61,680,24),10,false,true);
        }

        protected SwitchCard Card(int x,int y,int width,int height)
        {
            var card = new SwitchCard();
            SwitchStyle.Place(this,card,new Rectangle(x,y,width,height));
            return card;
        }

        protected static SwitchButton Link(Control parent,string text,int x,int y,int width,Action action,bool primary=false)
        {
            var b = new SwitchButton(text,primary);
            SwitchStyle.Place(parent,b,new Rectangle(x,y,width,39));
            b.Click += (s,e) => action();
            return b;
        }
    }

    sealed class HomePage : DeskPage
    {
        readonly Label[] counts = new Label[4], names = new Label[4], states = new Label[4];
        readonly Label summary, date, pending, accountsHint;
        readonly SwitchButton manage, previous, next, downloads;
        readonly SwitchButton[] actions = new SwitchButton[4];
        readonly ToolTip tips = new ToolTip();
        AccountShortcut[] shortcuts = new AccountShortcut[0];
        int pageIndex;

        public HomePage(Action<int> go, Action<AccountShortcut> open) : base("工作台","今日概览  /  本机记录")
        {
            date = SwitchStyle.Label(this,"",new Rectangle(678,28,240,30),11,true,true);
            date.TextAlign = ContentAlignment.MiddleRight;
            string[] captions = {"已绑定账号","已保存会话","今日已核实","今日下载"};
            for(int i=0;i<4;i++) {
                var card = Card(22+i*229,103,214,109);
                SwitchStyle.Label(card,captions[i],new Rectangle(18,13,176,26),10,false,true);
                counts[i] = SwitchStyle.Label(card,"0",new Rectangle(16,40,185,54),24,true);
                if(i==0) counts[i].ForeColor=SwitchStyle.Focus;
                if(i==2) counts[i].ForeColor=SwitchStyle.Accent;
            }
            var list=Card(22,230,524,289);
            SwitchStyle.Label(list,"我的账号",new Rectangle(19,14,220,34),14,true);
            manage=Link(list,"管理账号",381,12,124,()=>go(0));
            for(int i=0;i<actions.Length;i++) {
                int row = i;
                int y = 58 + i * 44;
                names[i]=SwitchStyle.Label(list,"",new Rectangle(19,y,250,36),10,true);
                names[i].AutoEllipsis=true;
                names[i].UseMnemonic=false;
                states[i]=SwitchStyle.Label(list,"",new Rectangle(270,y,139,36),9,false,true);
                states[i].TextAlign=ContentAlignment.MiddleRight;
                var button=actions[i]=new SwitchButton("切换");
                SwitchStyle.Place(list,button,new Rectangle(422,y+1,83,34));
                button.Click+=(s,e)=>{
                    var shortcut=actions[row].Tag as AccountShortcut;
                    if(shortcut!=null) open(shortcut);
                };
            }
            accountsHint=SwitchStyle.Label(list,"",new Rectangle(19,242,325,34),9,false,true);
            previous=new SwitchButton("上一页");
            next=new SwitchButton("下一页");
            SwitchStyle.Place(list,previous,new Rectangle(347,242,75,34));
            SwitchStyle.Place(list,next,new Rectangle(430,242,75,34));
            previous.Click+=(s,e)=>{pageIndex--;ShowAccounts();};
            next.Click+=(s,e)=>{pageIndex++;ShowAccounts();};
            Disposed+=(s,e)=>tips.Dispose();
            var today=Card(562,230,361,289);
            SwitchStyle.Label(today,"今天的火花",new Rectangle(19,14,310,34),14,true);
            summary=SwitchStyle.Label(today,"",new Rectangle(19,65,322,45),17,true);
            summary.ForeColor=SwitchStyle.Accent;
            pending=SwitchStyle.Label(today,"",new Rectangle(20,113,320,84),10,false,true);
            Link(today,"进入续火花",20,222,321,()=>go(1),true);
            downloads=Link(this,"下载作品",22,545,214,()=>go(2));
            Link(this,"发布作品",251,545,214,()=>go(3));
            Link(this,"操作记录",480,545,214,()=>Preferences.ShowActivity(this));
            Link(this,"刷新概览",709,545,214,Reload);
            Reload();
        }

        public void SetDownloadStatus(string status)
        {
            string text=status.Length==0?"下载作品":"下载管理  ·  "+status;
            if(downloads.Text!=text)downloads.Text=text;
        }

        void ShowAccounts()
        {
            int count=shortcuts.Length, size=actions.Length;
            int pages=Math.Max(1,(count+size-1)/size);
            pageIndex=Math.Max(0,Math.Min(pageIndex,pages-1));
            manage.Text=count==0?"去添加账号":"管理账号";
            previous.Visible=next.Visible=pages>1;
            previous.Enabled=pageIndex>0;
            next.Enabled=pageIndex+1<pages;
            accountsHint.Text=count==0?"添加账号并扫码后，在本人主页核对抖音号。":
                "共 "+count+" 个账号   ·   "+(pages>1?"第 "+(pageIndex+1)+" / "+pages+" 页":"切换时会重新核对身份");
            for(int i=0;i<size;i++) {
                int index=pageIndex*size+i;
                var item=index<count?shortcuts[index]:null;
                actions[i].Tag=item;
                actions[i].Visible=item!=null;
                names[i].Text=states[i].Text="";
                tips.SetToolTip(names[i],null);
                if(item==null)continue;
                names[i].Text=(item.Pinned?"置顶  ·  ":"")+item.Display;
                names[i].ForeColor=item.Pinned?SwitchStyle.Focus:SwitchStyle.Ink;
                tips.SetToolTip(names[i],item.Display);
                states[i].Text=item.Method+"  ·  "+(item.Confirmed?"已绑定":"待核对");
                states[i].ForeColor=item.Confirmed?SwitchStyle.Muted:SwitchStyle.Warning;
                actions[i].Text=item.Confirmed?"切换":"去核对";
                actions[i].AccessibleName=actions[i].Text+" "+item.Method+" "+item.Display;
            }
            if(count==0)names[0].Text="还没有账号";
        }

        public void Reload()
        {
            try {
                date.Text=DateTime.Now.ToString("MM 月 dd 日   dddd",new System.Globalization.CultureInfo("zh-CN"));
                var profiles=AccountCatalog.Load();
                var ordered=AccountShortcut.Ordered(profiles);
                if(!ordered.Select(a=>a.Id).SequenceEqual(shortcuts.Select(a=>a.Id)))pageIndex=0;
                shortcuts=ordered;
                ShowAccounts();
                int bound=shortcuts.Count(a=>a.Confirmed),total=0,done=0,review=0;
                foreach(var a in profiles) {
                    foreach(var c in SparkContacts.Load(a.Id)) {
                        total++;
                        var record=SparkContacts.Today(a.Id,c.Name);
                        if(SparkContacts.State(record)=="已核实") done++;
                        else if(SparkContacts.SkipToday(record)) review++;
                    }
                }
                counts[0].Text=bound+" / "+profiles.Count;
                counts[1].Text=total.ToString();
                counts[2].Text=done.ToString();
                counts[3].Text=Preferences.Read("activity","").Replace("\r","").Split(new[]{"\n\n"},StringSplitOptions.RemoveEmptyEntries)
                    .Count(x=>x.StartsWith(DateTime.Now.ToString("yyyy-MM-dd")) && x.Contains("  作品下载\n已保存：")).ToString();
                summary.Text=total==0?"尚未添加会话":(total-done-review)+" 个待处理";
                pending.Text=total==0?"打开抖音私信，在续火花页同步好友和群聊，或手动添加会话。":
                    review+" 个待核实   ·   "+done+" 个已核实\n请在抖音确认实际发送结果。";
            } catch(Exception ex) { accountsHint.Text="刷新失败："+ex.Message; }
        }
    }

    sealed class SettingsPage : DeskPage
    {
        readonly Label folder;
        public SettingsPage(Updates updates) : base("设置中心","偏好设置仅保存在当前 Windows 用户下，修改后立即生效。")
        {
            var download=Card(22,102,900,147);
            SwitchStyle.Label(download,"作品保存目录",new Rectangle(20,12,300,34),13,true);
            folder=SwitchStyle.Label(download,"",new Rectangle(20,50,682,32),10,false,true);
            folder.AutoEllipsis=true;
            VisibleChanged+=(s,e)=>RefreshFolder();
            Link(download,"选择目录",724,44,155,Choose);
            Toggle(download,94,"每次下载前询问保存位置","ask-folder");
            Toggle(download,94,"队列完成时通知","download-notify",455,320);
            var general=Card(22,265,900,125);
            SwitchStyle.Label(general,"界面与登录",new Rectangle(20,12,300,34),13,true);
            Toggle(general,57,"页面切换动画","motion",22,190);
            Toggle(general,57,"扫码后自动识别本人主页", "auto-profile",225,300);
            Toggle(general,57,"最小化到系统托盘","minimize-tray",550,300);
            var reminder=Card(22,406,423,187);
            SwitchStyle.Label(reminder,"每日火花提醒",new Rectangle(20,12,360,36),13,true);
            Toggle(reminder,55,"每天提醒","reminder-enabled",22,160,"0");
            var clock=new DateTimePicker {Format=DateTimePickerFormat.Custom,CustomFormat="HH:mm",ShowUpDown=true,
                Value=DateTime.Today.Add(SparkReminder.Clock()),AccessibleName="每日提醒时间"};
            SwitchStyle.Place(reminder,clock,new Rectangle(269,61,128,34));
            clock.ValueChanged+=(s,e)=>{
                try {Preferences.WriteAtomic("reminder-time",clock.Value.ToString("HH:mm",System.Globalization.CultureInfo.InvariantCulture));}
                catch(Exception ex){MessageBox.Show(this,ex.Message);}
            };
            SwitchStyle.Label(reminder,"程序运行时有未完成会话才提醒。错过时间会在当天补提醒，每天最多一次。",new Rectangle(20,99,382,74),9,false,true);
            var version=Card(462,406,460,187);
            SwitchStyle.Label(version,"版本更新    v"+Updates.Current,new Rectangle(20,12,420,36),13,true);
            Toggle(version,55,"启动时自动检查 GitHub 正式版","auto-check");
            var status=SwitchStyle.Label(version,"",new Rectangle(20,99,269,74),10,false,true);
            var check=new SwitchButton("检查更新",true);
            SwitchStyle.Place(version,check,new Rectangle(296,109,144,41));
            check.Click+=async(s,e)=>await updates.Check(TopLevelControl as Form,true);
            updates.Changed=()=>{ status.Text=updates.Status; check.Enabled=!updates.Busy; };
            updates.Changed();
        }
        void RefreshFolder() { folder.Text=Preferences.Read("download-folder",System.IO.Directory.Exists(@"D:\Downloads")?@"D:\Downloads":"尚未选择，首次下载时选择目录"); }
        void Choose()
        {
            using(var d=new FolderBrowserDialog { SelectedPath=Preferences.Read("download-folder","") }) {
                if(d.ShowDialog(this)!=DialogResult.OK) return;
                try { Preferences.WriteAtomic("download-folder",d.SelectedPath); RefreshFolder(); }
                catch(Exception ex){ MessageBox.Show(this,ex.Message); }
            }
        }
        static void Toggle(Control host,int y,string title,string key,int x=22,int width=365,string fallback="1")
        {
            var box=new CheckBox { Text=title,Checked=Preferences.Read(key,fallback)=="1",BackColor=SwitchStyle.Surface,ForeColor=SwitchStyle.Ink };
            SwitchStyle.Place(host,box,new Rectangle(x,y,width,38));
            box.Click+=(s,e)=>{
                try { Preferences.WriteAtomic(key,box.Checked?"1":"0"); }
                catch(Exception ex) { box.Checked=!box.Checked; MessageBox.Show(host,ex.Message); }
            };
        }
    }
}
