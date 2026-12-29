using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace DouyinSwitch
{
    sealed class SparkReminder : IDisposable
    {
        readonly Timer timer=new Timer{Interval=30000};
        readonly Action<string,string,Action> notify;
        readonly Action show;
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

        internal SparkReminder(WorkspaceForm owner,Control rail,Action<string,string,Action> notify,Action open,Action rollover){
            this.owner=owner;
            this.notify=notify;
            alert=new SwitchButton(""){Visible=false};
            SwitchStyle.Place(rail,alert,new Rectangle(15,414,162,62));
            show=()=>{
                if(!owner.Enabled || owner.IsDisposed)return;
                alert.Visible=false;
                open();
            };
            alert.Click+=(s,e)=>show();
            timer.Tick+=(s,e)=>{
                if(DateTime.Today!=today){
                    today=DateTime.Today;
                    alert.Visible=false;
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
                    alert.Visible=false;
                    return;
                }
                if(alert.Visible && !Due(now)){
                    var remaining=Counts();
                    alert.Text=remaining[0]+" 待处理   "+remaining[1]+" 待核实";
                    if(remaining[0]+remaining[1]==0)alert.Visible=false;
                    return;
                }
                if(!owner.Enabled || !Due(now)) return;
                var counts=Counts();
                if(counts[0]+counts[1]==0)return;
                string message=counts[0]+" 待处理   "+counts[1]+" 待核实";
                alert.Text=message;
                alert.Visible=true;
                Preferences.WriteAtomic("reminder-last",Day(now));
                notify("今日火花",message+"。点击打开续火花。",show);
            } catch(Exception ex){Preferences.Record("每日提醒",ex.Message);}
        }
        public void Dispose(){timer.Dispose();}
    }
}
