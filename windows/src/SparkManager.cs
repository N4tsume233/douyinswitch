using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace DouyinSwitch
{
    sealed class Greeting
    {
        public string Title {get;set;}
        public string Body {get;set;}
        public override string ToString(){return Title;}
        public static List<Greeting> Load(int id)
        {
            var data=Preferences.Read("greetings-"+id,"");
            if(data!="") return new JavaScriptSerializer().Deserialize<List<Greeting>>(data);
            return new List<Greeting>{
                new Greeting{Title="早安",Body="早呀，今天也要好好吃早餐 ☀️"},
                new Greeting{Title="日常问候",Body="今天过得怎么样？来续个火花 🔥"},
                new Greeting{Title="晚安",Body="忙了一天，早点休息，晚安 🌙"},
                new Greeting{Title="周末",Body="周末快乐！有什么好玩的计划吗？"}
            };
        }
        public static void Save(int id,List<Greeting> items){
            Preferences.WriteAtomic("greetings-"+id,new JavaScriptSerializer().Serialize(items));
        }
    }

    sealed partial class SparkDialog
    {
        readonly Button manage=new SwitchButton("火花管理");
        readonly Button templates=new SwitchButton("文案模板");
        readonly ComboBox filterState=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="火花筛选"};
        static readonly Random random=new Random();

        static Button ActionButton(Control parent,string title,int x,int y,int w,Action click,bool primary=false)
        {
            var b=new SwitchButton(title,primary);
            SwitchStyle.Place(parent,b,new Rectangle(x,y,w,40));
            b.Click+=(s,e)=>click();
            return b;
        }

        void ManageSpark()
        {
            if(Busy || saved.Count==0)return;
            using(var dlg=new Form{Text="火花管理"}){
                SwitchStyle.Form(dlg,new Size(578,470),true);
                SwitchStyle.Label(dlg,"火花管理",new Rectangle(22,14,530,44),18,true);
                var picker=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="选择会话"};
                SwitchStyle.Input(picker);
                picker.Items.AddRange(saved.Cast<object>().ToArray());
                SwitchStyle.Place(dlg,picker,new Rectangle(24,68,530,34));
                var hint=SwitchStyle.Label(dlg,"",new Rectangle(24,107,530,31),10,false,true);
                SwitchStyle.Label(dlg,"抖音显示的火花天数",new Rectangle(24,146,185,34),10,true);
                var days=new NumericUpDown{Maximum=99999,BackColor=SwitchStyle.Field,ForeColor=SwitchStyle.Ink};
                SwitchStyle.Place(dlg,days,new Rectangle(216,150,99,32));
                var observed=SwitchStyle.Label(dlg,"",new Rectangle(326,146,230,34),9,false,true);
                var pin=new CheckBox{Text="置顶此会话"};
                var mute=new CheckBox{Text="不计入每日提醒"};
                SwitchStyle.Place(dlg,pin,new Rectangle(24,189,196,36));
                SwitchStyle.Place(dlg,mute,new Rectangle(228,189,246,36));
                SwitchStyle.Label(dlg,"近 14 天核实记录",new Rectangle(24,242,520,30),11,true);
                var cells=new Label[14];
                for(int i=0;i<14;i++){
                    cells[i]=SwitchStyle.Label(dlg,DateTime.Today.AddDays(i-13).ToString("dd"),new Rectangle(24+i*38,281,34,36),9,true);
                    cells[i].TextAlign=ContentAlignment.MiddleCenter;
                }
                SwitchStyle.Label(dlg,"青色表示已手动核实。天数以抖音为准，填 0 可清空。",new Rectangle(24,324,535,38),9,false,true);
                picker.SelectedIndexChanged+=(s,e)=>{
                    var c=(SparkContact)picker.SelectedItem;
                    pin.Checked=c.Pinned;mute.Checked=c.Muted;days.Value=c.Days;
                    observed.Text=c.Observed==""?"尚无记录":"记录于 "+c.Observed;
                    hint.Text="今日状态   ·   "+SparkContacts.State(SparkContacts.Today(accountId,c.Name));
                    var dates=SparkContacts.VerifiedDates(accountId,c.Name);
                    for(int i=0;i<14;i++){
                        var date=DateTime.Today.AddDays(i-13);
                        bool done=dates.Contains(date.ToString("yyyy-MM-dd")) ||
                            (i==13 && SparkContacts.Bucket(SparkContacts.Today(accountId,c.Name))==3);
                        cells[i].ForeColor=done?SwitchStyle.Focus:SwitchStyle.Muted;
                        cells[i].BackColor=done?SwitchStyle.SuccessSurface:SwitchStyle.Raised;
                        cells[i].AccessibleName=date.ToShortDateString()+(done?" 已核实":" 未核实");
                    }
                };
                picker.SelectedIndex=Math.Max(0,saved.FindIndex(c=>c.Name==CurrentName));
                ActionButton(dlg,"取消",303,402,108,()=>dlg.Close());
                ActionButton(dlg,"保存设置",423,402,131,()=> {
                    var item=((SparkContact)picker.SelectedItem).Copy();
                    item.Pinned=pin.Checked;item.Muted=mute.Checked;
                    if(item.Days!=(int)days.Value) item.Observed=days.Value==0?"":DateTime.Today.ToString("yyyy-MM-dd");
                    item.Days=(int)days.Value;
                    var next=saved.Select(c=>c.Name==item.Name?item:c).ToList();
                    try { SparkContacts.Save(accountId,next); }
                    catch(Exception ex){MessageBox.Show(dlg,ex.Message);return;}
                    saved=next;
                    RefreshList(item.Name);
                    status.Text="已保存「"+item.Name+"」的火花设置。";
                    dlg.Close();
                },true);
                dlg.ShowDialog(this);
            }
        }

        void ChooseTemplate()
        {
            if(Busy || accountId<0)return;
            List<Greeting> items;
            try {items=Greeting.Load(accountId);}
            catch(Exception ex){MessageBox.Show(this,ex.Message,"无法读取模板");return;}
            using(var dlg=new Form{Text="文案模板"}){
                SwitchStyle.Form(dlg,new Size(824,552),true);
                dlg.FormBorderStyle=FormBorderStyle.None;
                dlg.KeyPreview=true;
                dlg.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)dlg.Close();};
                dlg.Paint+=(s,e)=>{
                    using(var line=new Pen(SwitchStyle.Line)){
                        e.Graphics.DrawRectangle(line,0,0,dlg.ClientSize.Width-1,dlg.ClientSize.Height-1);
                        e.Graphics.DrawLine(line,278,1,278,550);
                        e.Graphics.DrawLine(line,279,449,822,449);
                    }
                };
                var rail=new Panel{BackColor=SwitchStyle.Rail};
                SwitchStyle.Place(dlg,rail,new Rectangle(1,1,277,550));
                var heading=SwitchStyle.Label(rail,"文案模板",new Rectangle(21,18,165,43),17,true);
                var total=SwitchStyle.Label(rail,"",new Rectangle(185,23,68,34),10,false,true);
                total.TextAlign=ContentAlignment.MiddleRight;
                var list=new ListBox{BackColor=SwitchStyle.Rail,ForeColor=SwitchStyle.Ink,BorderStyle=BorderStyle.None,
                    IntegralHeight=false,AccessibleName="已保存模板",Cursor=Cursors.Hand,DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=68};
                var itemFont=new Font(dlg.Font.FontFamily,11,FontStyle.Bold);
                var previewFont=new Font(dlg.Font.FontFamily,9);
                dlg.Disposed+=(s,e)=>{itemFont.Dispose();previewFont.Dispose();};
                int hover=-1;
                list.MouseMove+=(s,e)=>{int i=list.IndexFromPoint(e.Location);if(i!=hover){hover=i;list.Invalidate();}};
                list.MouseLeave+=(s,e)=>{hover=-1;list.Invalidate();};
                list.DrawItem+=(sender,e)=>{
                    if(e.Index<0 || e.Index>=list.Items.Count)return;
                    var entry=(Greeting)list.Items[e.Index];
                    bool active=(e.State&DrawItemState.Selected)!=0;
                    var box=e.Bounds;
                    e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    using(var bg=new SolidBrush(SwitchStyle.Rail))e.Graphics.FillRectangle(bg,box);
                    if(active || hover==e.Index){
                        using(var path=SwitchStyle.Round(new Rectangle(box.X+1,box.Y+2,box.Width-3,box.Height-4),11))
                        using(var brush=new SolidBrush(active?SwitchStyle.Tint:SwitchStyle.Surface))e.Graphics.FillPath(brush,path);
                    }
                    var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
                    TextRenderer.DrawText(e.Graphics,entry.Title,itemFont,new Rectangle(box.X+13,box.Y+8,box.Width-52,25),
                        active?SwitchStyle.Accent:SwitchStyle.Ink,flags);
                    TextRenderer.DrawText(e.Graphics,entry.Body.Replace("\r","").Replace("\n"," "),previewFont,
                        new Rectangle(box.X+13,box.Y+34,box.Width-26,23),SwitchStyle.Muted,flags);
                    if(active)using(var pen=new Pen(SwitchStyle.Accent,2)){
                        int x=box.Right-26,y=box.Y+20;
                        e.Graphics.DrawLines(pen,new[]{new Point(x-4,y),new Point(x,y+4),new Point(x+8,y-5)});
                    }
                };
                SwitchStyle.Place(rail,list,new Rectangle(12,75,253,408));
                var empty=SwitchStyle.Label(rail,"还没有模板，点击下方新建。",new Rectangle(20,97,240,32),10,false,true);
                empty.BringToFront();
                var editor=SwitchStyle.Label(dlg,"编辑模板",new Rectangle(308,18,248,44),17,true);
                var close=ActionButton(dlg,"×",768,20,36,()=>dlg.Close());
                close.AccessibleName="关闭模板窗口";
                close.Height=34;
                dlg.CancelButton=close;
                Point drag=Point.Empty;
                foreach(Control handle in new Control[]{dlg,rail,heading,editor}){
                    handle.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left)drag=new Point(Cursor.Position.X-dlg.Left,Cursor.Position.Y-dlg.Top);};
                    handle.MouseMove+=(s,e)=>{if(handle.Capture && e.Button==MouseButtons.Left)dlg.Location=new Point(Cursor.Position.X-drag.X,Cursor.Position.Y-drag.Y);};
                }
                SwitchStyle.Label(dlg,"模板名称",new Rectangle(310,78,260,25),10,true);
                var titleBox=new TextBox{MaxLength=24,AccessibleName="模板名称"};
                var body=new TextBox{MaxLength=250,Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.None,AccessibleName="模板内容"};
                PlaceInput(dlg,titleBox,new Rectangle(309,112,484,43));
                SwitchStyle.Label(dlg,"问候内容",new Rectangle(310,176,260,25),10,true);
                var limit=SwitchStyle.Label(dlg,"0 / 250",new Rectangle(644,176,148,25),9,false,true);
                limit.TextAlign=ContentAlignment.MiddleRight;
                body.TextChanged+=(s,e)=>{
                    limit.Text=body.TextLength+" / 250";
                    limit.ForeColor=body.TextLength==250?SwitchStyle.Warning:SwitchStyle.Muted;
                    body.ScrollBars=body.TextLength>150 || body.Lines.Length>6?ScrollBars.Vertical:ScrollBars.None;
                };
                PlaceInput(dlg,body,new Rectangle(309,210,484,148));
                var feedback=SwitchStyle.Label(dlg,"",new Rectangle(416,380,235,38),9,false,true);
                feedback.ForeColor=SwitchStyle.Focus;
                var delete=new LinkLabel{Text="删除模板",LinkColor=SwitchStyle.Muted,ActiveLinkColor=SwitchStyle.Accent,
                    LinkBehavior=LinkBehavior.HoverUnderline,TextAlign=ContentAlignment.MiddleLeft};
                SwitchStyle.Place(dlg,delete,new Rectangle(311,381,88,36));
                delete.MouseEnter+=(s,e)=>delete.LinkColor=SwitchStyle.Accent;
                delete.MouseLeave+=(s,e)=>delete.LinkColor=SwitchStyle.Muted;
                Action refresh=()=>{
                    total.Text=items.Count+" 条";
                    empty.Visible=items.Count==0;
                    editor.Text=list.SelectedIndex<0?"新建模板":"编辑模板";
                    delete.Visible=list.SelectedIndex>=0;
                    feedback.Text="";
                };
                titleBox.TextChanged+=(s,e)=>feedback.Text="";
                body.TextChanged+=(s,e)=>feedback.Text="";
                list.SelectedIndexChanged+=(s,e)=>{
                    var g=list.SelectedItem as Greeting;
                    titleBox.Text=g==null?"":g.Title;body.Text=g==null?"":g.Body;
                    refresh();
                };
                Action<int> reload=index=>{
                    list.Items.Clear();list.Items.AddRange(items.Cast<object>().ToArray());
                    list.SelectedIndex=index;
                    if(index<0){titleBox.Clear();body.Clear();}
                    refresh();
                };
                reload(items.Count==0?-1:0);
                ActionButton(rail,"新建模板",15,493,119,()=>{ reload(-1);titleBox.Focus(); });
                ActionButton(rail,"随机选取",144,493,118,()=>{
                    if(items.Count>0)list.SelectedIndex=items.Count>1 && list.SelectedIndex>=0 ?
                        (list.SelectedIndex+1+random.Next(items.Count-1))%items.Count : random.Next(items.Count);
                });
                delete.LinkClicked+=(s,e)=>{
                    int i=list.SelectedIndex;
                    if(i<0 || MessageBox.Show(dlg,"删除「"+items[i].Title+"」？","删除模板",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
                    var next=items.ToList();next.RemoveAt(i);
                    try {Greeting.Save(accountId,next);items=next;reload(Math.Min(i,items.Count-1));}
                    catch(Exception ex){MessageBox.Show(dlg,ex.Message);}
                };
                ActionButton(dlg,"保存模板",670,378,123,()=>{
                    var g=new Greeting{Title=titleBox.Text.Trim(),Body=body.Text.Trim()};
                    int i=list.SelectedIndex;
                    if(g.Title=="" || g.Body==""){MessageBox.Show(dlg,"请填写名称和内容。");return;}
                    if(items.Where((x,j)=>j!=i).Any(x=>x.Title==g.Title)){MessageBox.Show(dlg,"模板名称已存在。");return;}
                    var next=items.ToList();
                    if(i<0){i=next.Count;next.Add(g);} else next[i]=g;
                    try {Greeting.Save(accountId,next);items=next;reload(i);feedback.Text="已保存到当前账号";}
                    catch(Exception ex){MessageBox.Show(dlg,ex.Message);}
                });
                Action<TextBox> apply=box=>{
                    if(body.Text.Trim()==""){body.Focus();return;}
                    box.Text=body.Text.Trim();
                    status.Text="已填入草稿，可编辑后保存文案。";
                    dlg.Close();
                };
                var recipient=SwitchStyle.Label(dlg,CurrentRow==null?"选择会话后可填入专属文案":"当前会话  ·  "+CurrentName,
                    new Rectangle(309,456,483,27),9,false,true);
                recipient.AutoEllipsis=true;
                ActionButton(dlg,"填入专属文案",474,490,151,()=>apply(personal)).Enabled=CurrentRow!=null;
                ActionButton(dlg,"填入统一文案",637,490,156,()=>apply(shared),true);
                dlg.ShowDialog(this);
            }
        }
    }
}
