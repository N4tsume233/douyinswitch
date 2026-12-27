using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DouyinSwitch
{
    sealed class ImportDialog : Form
    {
        readonly Dictionary<string,SparkContact> original;
        readonly Dictionary<string,SparkContact> seen=new Dictionary<string,SparkContact>();
        readonly HashSet<string> ambiguous=new HashSet<string>();
        readonly HashSet<string> chosen=new HashSet<string>();
        readonly CheckedListBox list=new CheckedListBox {CheckOnClick=true,IntegralHeight=false,BackColor=SwitchStyle.Surface,ForeColor=SwitchStyle.Ink,BorderStyle=BorderStyle.None};
        readonly TextBox query=new SwitchTextBox{AccessibleName="搜索识别结果"};
        readonly Button scan=new SwitchButton("读取当前屏"), all=new SwitchButton("全选可见"), ok=new SwitchButton("导入所选",true);
        readonly Label summary,hint;
        readonly WindowTarget target;
        bool reading,refreshing;
        internal List<SparkContact> Selected {get{return chosen.Select(n=>seen[n]).ToList();}}

        sealed class Row
        {
            public SparkContact Item;
            public bool Existing;
            public override string ToString(){return (Existing?"更新天数    ":"新会话        ")+Item.Badge;}
        }
        internal static List<SparkContact> Merge(List<SparkContact> previous,IEnumerable<SparkContact> incoming){
            var next=previous.Select(c=>c.Copy()).ToList();
            foreach(var entry in incoming){
                var c=next.FirstOrDefault(x=>x.Name==entry.Name);
                if(c==null){c=new SparkContact{Name=entry.Name,Message=""};next.Add(c);}
                if(entry.Days>0){c.Days=entry.Days;c.Observed=DateTime.Today.ToString("yyyy-MM-dd");}
            }
            return next;
        }

        internal ImportDialog(AccountProfile a,WindowTarget target,List<SparkContact> saved)
        {
            this.target=target;
            original=saved.GroupBy(c=>c.Name).ToDictionary(g=>g.Key,g=>g.First());
            Text="同步好友";
            SwitchStyle.Form(this,new Size(620,555),true);
            SwitchStyle.Label(this,"同步到「"+a+"」",new Rectangle(20,14,580,44),17,true).AutoEllipsis=true;
            SwitchStyle.Label(this,"在抖音滚动私信列表，再读取当前屏。可多次累积，勾选后导入。",new Rectangle(22,60,580,32),10,false,true);
            SwitchStyle.Label(this,"搜索",new Rectangle(22,104,49,39),10,false,true);
            SwitchStyle.Input(query);
            SwitchStyle.Place(this,new InputFrame(query),new Rectangle(72,104,266,39));
            SwitchStyle.Place(this,scan,new Rectangle(348,104,135,39));
            SwitchStyle.Place(this,all,new Rectangle(491,104,107,39));
            summary=SwitchStyle.Label(this,"",new Rectangle(22,151,574,32),10,true);
            SwitchStyle.Place(this,list,new Rectangle(22,189,576,214));
            hint=SwitchStyle.Label(this,"",new Rectangle(22,412,576,55),9,false,true);
            var cancel=new SwitchButton("取消"){DialogResult=DialogResult.Cancel};
            SwitchStyle.Place(this,cancel,new Rectangle(340,484,104,44));
            SwitchStyle.Place(this,ok,new Rectangle(454,484,144,44));
            CancelButton=cancel;
            query.TextChanged+=(s,e)=>Render();
            list.ItemCheck+=(s,e)=>{
                if(refreshing)return;
                var name=((Row)list.Items[e.Index]).Item.Name;
                if(e.NewValue==CheckState.Checked)chosen.Add(name);else chosen.Remove(name);
                Counts();
            };
            all.Click+=(s,e)=>{
                bool select=list.Items.Cast<Row>().Any(r=>!chosen.Contains(r.Item.Name));
                foreach(Row row in list.Items){
                    if(select)chosen.Add(row.Item.Name);else chosen.Remove(row.Item.Name);
                }
                Render();
            };
            ok.Click+=(s,e)=>{if(!reading && chosen.Count>0)DialogResult=DialogResult.OK;};
            scan.Click+=async(s,e)=>await ReadPage();
            Shown+=async(s,e)=>await ReadPage();
            Counts();
        }

        internal void Accumulate(IEnumerable<SparkContact> page){
            foreach(var group in page.GroupBy(c=>c.Name)){
                var name=group.Key;
                if(group.Count()>1){
                    ambiguous.Add(name);
                    seen.Remove(name);
                    chosen.Remove(name);
                    continue;
                }
                if(ambiguous.Contains(name)) continue;
                var c=group.First();
                if(!seen.ContainsKey(name) || c.Days>0)seen[name]=c;
            }
            Render();
        }
        async Task ReadPage(){
            if(reading)return;
            reading=true;Counts();
            hint.Text="正在读取当前可见的私信会话…";
            try {
                var page=await Task.Run(()=>ConversationReader.Scan(target));
                if(IsDisposed || !Visible)return;
                Accumulate(page);
                hint.Text=page.Count==0?"本屏没有可识别的会话。请展开私信列表再试，也可以手动添加。":
                    "请核对标题和天数。同屏重名会跳过，跨屏同名按同一会话合并。导入不会发消息。";
            } catch(Exception ex){if(!IsDisposed)hint.Text=ex.Message;}
            finally{reading=false;if(!IsDisposed)Counts();}
        }
        void Render(){
            refreshing=true;list.BeginUpdate();
            try {
                list.Items.Clear();
                foreach(var c in seen.Values.OrderByDescending(x=>x.Days)){
                    if(c.Name.IndexOf(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
                    SparkContact old;
                    bool exists=original.TryGetValue(c.Name,out old);
                    if(exists && (c.Days==0 || (old.Days==c.Days && old.Observed==DateTime.Today.ToString("yyyy-MM-dd")))){
                        chosen.Remove(c.Name);
                        continue;
                    }
                    list.Items.Add(new Row{Item=c,Existing=exists},chosen.Contains(c.Name));
                }
            } finally{list.EndUpdate();refreshing=false;}
            Counts();
        }
        void Counts(){
            summary.Text=string.Format("已识别 {0}   ·   已保存 {1}   ·   重名跳过 {2}   ·   已选 {3}",seen.Count,seen.Keys.Count(original.ContainsKey),ambiguous.Count,chosen.Count);
            scan.Enabled=!reading;
            all.Enabled=!reading && list.Items.Count>0;
            all.Text=list.Items.Count>0 && list.Items.Cast<Row>().All(r=>chosen.Contains(r.Item.Name))?"清空可见":"全选可见";
            ok.Enabled=!reading && chosen.Count>0;
            ok.Text="导入所选 ("+chosen.Count+")";
        }
    }
}
