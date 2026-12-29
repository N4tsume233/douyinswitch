using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DouyinSwitch
{
    sealed partial class WorkspaceForm
    {
        internal const string WakeName=@"Local\douyinswitch-windows-restore";
        NotifyIcon tray;
        Action onNotification;
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
        static Icon TrayLogo()
        {
            using(var bitmap=new Bitmap(32,32))
            using(var g=Graphics.FromImage(bitmap))
            using(var accent=new Pen(Color.FromArgb(255,45,87),4))
            using(var bright=new Pen(Color.FromArgb(46,242,237),4)){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.FillEllipse(Brushes.Black,0,0,32,32);
                bright.StartCap=bright.EndCap=accent.StartCap=accent.EndCap=LineCap.Round;
                g.DrawLines(bright,new[]{new Point(8,13),new Point(14,7),new Point(20,13)});
                g.DrawLines(accent,new[]{new Point(12,19),new Point(18,25),new Point(24,19)});
                var handle=bitmap.GetHicon();
                try{return (Icon)Icon.FromHandle(handle).Clone();}
                finally{DestroyIcon(handle);}
            }
        }
        internal void ShowWorkspace(int index)
        {
            if(IsDisposed || !Enabled || closingPrepared)return;
            Show();
            WindowState=FormWindowState.Normal;
            Activate();
            if(index>=0)Navigate(index);
        }
        void Notify(string title,string message,Action clicked)
        {
            if(tray==null || !tray.Visible)return;
            onNotification=clicked;
            tray.ShowBalloonTip(8000,"douyinswitch · "+title,message,ToolTipIcon.Info);
        }
        internal void PopulateShortcuts(ToolStripMenuItem menu)
        {
            var entries=menu.DropDownItems;
            while(entries.Count>0) entries[0].Dispose();
            try {
                foreach(var shortcut in AccountShortcut.Ordered(AccountCatalog.Load())){
                    var name=shortcut.Display.Replace("&","&&");
                    var label=(shortcut.Pinned?"置顶  ·  ":"")+name+"  ·  "+shortcut.Method+
                        (shortcut.Confirmed?"":"  ·  去核对");
                    entries.Add(label,null,(s,e)=>QuickSwitch(shortcut));
                }
                if(entries.Count==0)entries.Add("去添加账号",null,(s,e)=>ShowWorkspace(0));
            } catch(Exception) {
                entries.Add("无法读取账号，请打开账号管理").Enabled=false;
            }
        }

        internal void SetupTray(string eventName)
        {
            var menu=new ContextMenuStrip();
            var logo=TrayLogo();
            tray=new NotifyIcon {Icon=logo,Text="douyinswitch",ContextMenuStrip=menu};
            menu.Items.Add("显示主窗口",null,(s,e)=>ShowWorkspace(-1));
            menu.Items.Add(new ToolStripSeparator());
            var quick=new ToolStripMenuItem("切换账号");
            menu.Items.Add(quick);
            menu.Items.Add("账号管理",null,(s,e)=>ShowWorkspace(0));
            menu.Items.Add("续火花",null,(s,e)=>ShowWorkspace(1));
            menu.Items.Add("下载管理器",null,(s,e)=>ShowWorkspace(2));
            var pause=menu.Items.Add("暂停队列",null,(s,e)=>{
                if(Enabled && !closingPrepared && queue.CanToggle)queue.TogglePause();
            });
            menu.Opening+=(s,e)=>{
                if(!Enabled || closingPrepared){e.Cancel=true;return;}
                PopulateShortcuts(quick);
                quick.Enabled=!(pages[0] is SwitchForm && ((SwitchForm)pages[0]).Busy) &&
                    !(pages[1] is SparkDialog && ((SparkDialog)pages[1]).Busy) &&
                    !(pages[3] is PublishDialog && ((PublishDialog)pages[3]).Busy);
                pause.Enabled=queue.CanToggle;
                pause.Text=queue.Paused?"继续队列":"暂停队列";
            };
            menu.Items.Add("设置中心",null,(s,e)=>ShowWorkspace(5));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("退出 douyinswitch",null,(s,e)=>{if(Enabled){ShowWorkspace(-1);Close();}});
            tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)ShowWorkspace(-1);};
            tray.BalloonTipClicked+=(s,e)=>{if(onNotification!=null)onNotification();};
            tray.Visible=true;
            UpdateDownloadStatus();
            Resize+=(s,e)=>{
                if(WindowState==FormWindowState.Minimized && tray.Visible && Preferences.Read("minimize-tray","1")=="1")Hide();
            };
            var wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,eventName);
            var timer=new Timer{Interval=500};
            timer.Tick+=(s,e)=>{if(Enabled && wake.WaitOne(0))ShowWorkspace(-1);};
            timer.Start();
            Disposed+=(s,e)=>{
                timer.Dispose();wake.Dispose();
                tray.Visible=false;tray.Dispose();menu.Dispose();logo.Dispose();
            };
        }
    }
}
