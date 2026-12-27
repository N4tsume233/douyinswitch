using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace DouyinSwitch
{
    sealed class SparkReminder : IDisposable
    {
        readonly Timer timer=new Timer{Interval=30000};
        readonly NotifyIcon icon=new NotifyIcon{Icon=SystemIcons.Information,Text="douyinswitch · 每日提醒"};
        readonly WorkspaceForm owner;
        readonly SwitchButton alert;
        DateTime today=DateTime.Today;
        internal static string Day(DateTime date){return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}
        internal static TimeSpan Clock(){
            TimeSpan t;
            return TimeSpan.TryParseExact(Preferences.Read("reminder-time","20:00"),@"hh\:mm",CultureInfo.InvariantCulture,out t)?t:TimeSpan.FromHours(20);
        }
        internal static bool Due(DateTime now){
            return Preferences.Read("reminder-enabled","0")=="1" &&
                Preferences.Read("reminder-last","")!=Day(now) && now.TimeOfDay>=Clock();
        }
        internal static int[] Counts(){
            int todo=0,review=0;
            foreach(var a in AccountCatalog.Load()){
                foreach(var c in SparkContacts.Load(a.Id)){
                    if(c.Muted) continue;
                    int bucket=SparkContacts.Bucket(SparkContacts.Today(a.Id,c.Name));
                    if(bucket==1)todo++;
                    else if(bucket==2)review++;
                }
            }
            return new[]{todo,review};
        }

        internal SparkReminder(WorkspaceForm owner,Control rail,Action open,Action rollover){
            this.owner=owner;
            alert=new SwitchButton(""){Visible=false};
            SwitchStyle.Place(rail,alert,new Rectangle(15,414,162,62));
            Action show=()=>{
                if(!owner.Enabled || owner.IsDisposed)return;
                owner.WindowState=FormWindowState.Normal;
                owner.Activate();
                alert.Visible=icon.Visible=false;
                open();
            };
            alert.Click+=(s,e)=>show();
            icon.BalloonTipClicked+=(s,e)=>show();
            icon.DoubleClick+=(s,e)=>show();
            timer.Tick+=(s,e)=>{
                if(DateTime.Today!=today){
                    today=DateTime.Today;
                    alert.Visible=icon.Visible=false;
                    rollover();
                }
                Check();
            };
            owner.Shown+=(s,e)=>{timer.Start();Check();};
        }
        void Check(){
            try {
                var now=DateTime.Now;
                if(Preferences.Read("reminder-enabled","0")!="1"){
                    alert.Visible=icon.Visible=false;
                    return;
                }
                if(alert.Visible && !Due(now)){
                    var remaining=Counts();
                    alert.Text=remaining[0]+" 待处理   "+remaining[1]+" 待核实";
                    if(remaining[0]+remaining[1]==0)alert.Visible=icon.Visible=false;
                    return;
                }
                if(!owner.Enabled || !Due(now)) return;
                var counts=Counts();
                if(counts[0]+counts[1]==0)return;
                string message=counts[0]+" 待处理   "+counts[1]+" 待核实";
                alert.Text=message;
                alert.Visible=true;
                Preferences.WriteAtomic("reminder-last",Day(now));
                icon.Visible=true;
                icon.ShowBalloonTip(10000,"douyinswitch · 今日火花",message+"。点击打开续火花。",ToolTipIcon.Info);
            } catch(Exception ex){Preferences.Record("每日提醒",ex.Message);}
        }
        public void Dispose(){timer.Dispose();icon.Dispose();}
    }
}
