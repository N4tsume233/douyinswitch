using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DouyinSwitch
{
    sealed class DownloadDialog : DeskPage
    {
        internal readonly DownloadQueue Queue;
        public event Action OpenAccounts, OpenSpark;
        readonly TextBox input=new TextBox {Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,MaxLength=100000,AccessibleName="作品链接或分享文案"};
        readonly Label hint,folderLabel,empty,summary,detail;
        readonly SwitchButton cookies,folderOpen,pause,retry,clear,apply,go,export,reset;
        readonly TextBox search=new TextBox {MaxLength=200,AccessibleName="按文件名或链接搜索任务"};
        readonly ListBox list=new ListBox{DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=38,BorderStyle=BorderStyle.None,
            BackColor=SwitchStyle.Surface,ForeColor=SwitchStyle.Ink,IntegralHeight=false,AccessibleName="下载管理器"};
        readonly ComboBox filter=new SwitchDropDown{AccessibleName="任务筛选"};
        readonly ToolTip tips=new ToolTip();
        readonly Font small;
        string folder;
        DownloadItem Current {get{return list.SelectedItem as DownloadItem;}}

        public DownloadDialog(DownloadQueue queue) : base("作品下载","粘贴分享文案或拖入 TXT 文件，确认链接后加入队列。")
        {
            Queue=queue;
            small=new Font(Font.FontFamily,9);
            Disposed+=(s,e)=>{tips.Dispose();small.Dispose();};
            Link(this,"账号管理",601,24,100,()=>{if(OpenAccounts!=null)OpenAccounts();});
            Link(this,"续火花",710,24,90,()=>{if(OpenSpark!=null)OpenSpark();});
            Link(this,"操作记录",809,24,114,()=>Preferences.ShowActivity(this));
            var compose=Card(22,99,573,176);
            SwitchStyle.Label(compose,"批量添加",new Rectangle(16,9,125,29),12,true);
            hint=SwitchStyle.Label(compose,"支持抖音短链接、视频和图文链接",new Rectangle(144,10,411,27),9,false,true);
            hint.TextAlign=ContentAlignment.MiddleRight;
            hint.AutoEllipsis=true;
            SwitchStyle.Place(compose,new InputFrame(input),new Rectangle(16,45,540,65));
            Link(compose,"粘贴",16,121,80,Paste);
            Link(compose,"导入 TXT",105,121,111,PickBatch);
            Link(compose,"清空",225,121,80,()=>input.Clear());
            foreach(Control target in new Control[]{this,compose,input,input.Parent}){
                target.AllowDrop=true;
                target.DragEnter+=DragBatch;
                target.DragDrop+=DropBatch;
            }
            go=Link(compose,"加入队列",403,121,153,Enqueue,true);
            input.TextChanged+=(s,e)=>{
                int count=ShareLinks.Extract(input.Text).Select(u=>u.AbsoluteUri).Distinct().Count();
                hint.Text=input.TextLength==0?"支持抖音短链接、视频和图文链接":count==0?"未识别到有效的抖音链接":"已识别 "+count+" 条不同链接";
                go.Text=count>0?"加入队列 ("+count+")":"加入队列";
            };
            input.KeyDown+=(s,e)=>{if(e.Control && e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Enqueue();}};
            tips.SetToolTip(go,"Ctrl + Enter 加入队列");
            var dest=Card(609,99,314,176);
            SwitchStyle.Label(dest,"保存目录",new Rectangle(16,9,134,30),12,true);
            folderLabel=SwitchStyle.Label(dest,"",new Rectangle(16,44,280,29),10,false,true);
            folderLabel.AutoEllipsis=true;
            Link(dest,"更改目录",16,78,134,()=>ChooseFolder());
            folderOpen=Link(dest,"打开目录",161,78,136,()=>Open(folder,null));
            cookies=Link(dest,"选择 Cookie 文件（可选）",16,124,281,PickCookies);
            var manager=Card(22,288,901,314);
            SwitchStyle.Label(manager,"下载管理器",new Rectangle(16,8,136,32),13,true);
            summary=SwitchStyle.Label(manager,"",new Rectangle(155,9,729,30),9,false,true);
            summary.AutoEllipsis=true;
            SwitchStyle.Label(manager,"搜索",new Rectangle(16,46,48,37),10,false,true);
            SwitchStyle.Place(manager,new InputFrame(search),new Rectangle(66,45,190,39));
            tips.SetToolTip(search,"按文件名或链接搜索，按 Esc 清空");
            SwitchStyle.Input(filter);
            filter.ItemHeight=33;
            filter.Items.AddRange(new[]{"全部任务","未完成","已保存","失败","已取消"});
            filter.SelectedIndex=0;
            SwitchStyle.Place(manager,filter,new Rectangle(267,45,112,39));
            reset=Link(manager,"重置",389,45,61,ResetFilter);
            pause=Link(manager,"暂停队列",468,45,94,()=>Queue.TogglePause());
            retry=Link(manager,"重试失败项",569,45,103,RetryFailed);
            export=Link(manager,"导出失败项",679,45,103,ExportFailed);
            clear=Link(manager,"清理记录",789,45,95,ClearHistory);
            tips.SetToolTip(export,"将筛选结果里的失败链接导出为 TXT");
            tips.SetToolTip(pause,"暂停或继续整个队列，不受筛选影响");
            tips.SetToolTip(retry,"重试筛选结果中的失败任务");
            tips.SetToolTip(clear,"只清理筛选结果里的已保存、失败和已取消记录");
            SwitchStyle.Place(manager,list,new Rectangle(15,95,871,152));
            empty=SwitchStyle.Label(manager,"",new Rectangle(35,129,830,75),11,false,true);
            empty.TextAlign=ContentAlignment.MiddleCenter;
            detail=SwitchStyle.Label(manager,"",new Rectangle(18,254,716,48),9,false,true);
            detail.AutoEllipsis=true;
            detail.UseMnemonic=false;
            apply=Link(manager,"取消任务",748,258,136,Act);
            search.TextChanged+=(s,e)=>UpdateList();
            search.KeyDown+=(s,e)=>{
                if(e.KeyCode==Keys.Escape){search.Clear();e.SuppressKeyPress=true;}
            };
            list.DrawItem+=DrawJob;
            list.SelectedIndexChanged+=(s,e)=>Buttons();
            list.DoubleClick+=(s,e)=>{if(Current!=null && Current.State==DownloadState.Saved)Act();};
            filter.SelectedIndexChanged+=(s,e)=>UpdateList();
            Queue.Changed+=UpdateList;
            Queue.ProgressChanged+=list.Invalidate;
            Disposed+=(s,e)=>{
                Queue.Changed-=UpdateList;
                Queue.ProgressChanged-=list.Invalidate;
            };
            RefreshDashboard();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            if(keys==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();return true;}
            return base.ProcessCmdKey(ref msg,keys);
        }

        void PickBatch()
        {
            using(var dialog=new OpenFileDialog{Filter="链接文本 (*.txt)|*.txt",Multiselect=true,CheckFileExists=true,Title="导入抖音作品链接"}){
                if(Directory.Exists(folder))dialog.InitialDirectory=folder;
                if(dialog.ShowDialog(this)==DialogResult.OK)ImportFiles(dialog.FileNames);
            }
        }
        static void DragBatch(object sender,DragEventArgs e)
        {
            e.Effect=DragDropEffects.None;
            if((e.AllowedEffect & DragDropEffects.Copy)==0)return;
            if(e.Data.GetDataPresent(DataFormats.FileDrop)){
                if(DownloadBatch.Supported(e.Data.GetData(DataFormats.FileDrop) as string[])) e.Effect=DragDropEffects.Copy;
            }else if(e.Data.GetDataPresent(DataFormats.UnicodeText))e.Effect=DragDropEffects.Copy;
        }
        void DropBatch(object sender,DragEventArgs e)
        {
            try{
                if(e.Data.GetDataPresent(DataFormats.FileDrop))ImportFiles(e.Data.GetData(DataFormats.FileDrop) as string[]);
                else AppendText(e.Data.GetData(DataFormats.UnicodeText) as string);
            }catch(Exception ex){hint.Text="导入失败："+ex.Message;}
        }
        internal void ImportFiles(string[] paths)
        {
            try{
                int added;
                var preview=DownloadBatch.Import(paths,input.Text,input.MaxLength,out added);
                if(added==0){hint.Text="文件中没有新的有效抖音作品链接";return;}
                input.Text=preview;
                input.SelectionStart=input.TextLength;
                input.ScrollToCaret();
                hint.Text="已导入 "+added+" 条新链接，确认后加入队列";
            }catch(Exception ex){hint.Text=ex.Message;}
        }
        void AppendText(string text)
        {
            if(string.IsNullOrWhiteSpace(text)){hint.Text="没有可添加的文本";return;}
            string addition=(input.TextLength==0?"":Environment.NewLine)+text;
            if(addition.Length>input.MaxLength-input.TextLength){hint.Text="文本过长，请分批粘贴";return;}
            input.AppendText(addition);
        }
        void Paste()
        {
            try{
                AppendText(Clipboard.GetText());
            }catch(Exception ex){hint.Text=ex.Message;}
        }
        void PickCookies()
        {
            if(Queue.Cookies!=null){
                Queue.Cookies=null;cookies.Text="选择 Cookie 文件（可选）";hint.Text="后续任务不再使用 Cookie";return;
            }
            using(var picker=new OpenFileDialog{Filter="Netscape Cookie 文件 (*.txt)|*.txt",CheckFileExists=true}){
                if(picker.ShowDialog(this)!=DialogResult.OK)return;
                Queue.Cookies=picker.FileName;cookies.Text="已选择 Cookie  ·  点击清除";
                hint.Text="仅本次运行有效，后续任务使用此文件";
            }
        }
        bool ChooseFolder()
        {
            using(var picker=new FolderBrowserDialog{Description="选择本批作品的保存目录",SelectedPath=Directory.Exists(folder)?folder:""}){
                if(picker.ShowDialog(this)!=DialogResult.OK)return false;
                try{Preferences.WriteAtomic("download-folder",picker.SelectedPath);RefreshDashboard();return true;}
                catch(Exception error){hint.Text=error.Message;return false;}
            }
        }
        void Open(string directory,string file)
        {
            try{
                if(!Directory.Exists(directory))throw new IOException("目录不存在。");
                if(file!=null && !File.Exists(file))throw new IOException("文件已移动或删除，可重新添加链接。");
                var info=file==null?new ProcessStartInfo(directory){UseShellExecute=true}:
                    new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                        "/select,\""+Path.GetFullPath(file)+"\""){UseShellExecute=false};
                using(Process.Start(info)){}
            }catch(Exception ex){detail.Text=ex.Message;}
        }
        void Enqueue()
        {
            var urls=ShareLinks.Extract(input.Text).ToList();
            if(urls.Count==0){hint.Text="请粘贴有效的抖音作品链接";return;}
            if((!Directory.Exists(folder)||Preferences.Read("ask-folder","1")=="1")&&!ChooseFolder())return;
            int added=Queue.Add(urls,folder);
            ResetFilter();
            input.Clear();
            hint.Text="已添加 "+added+" 条，跳过重复 "+(urls.Count-added)+" 条";
            if(added>0)list.SelectedItem=Queue.Items[Queue.Items.Count-added];
        }
        void ResetFilter()
        {
            filter.SelectedIndex=0;
            search.Clear();
        }
        DownloadItem[] VisibleJobs()
        {
            return list.Items.Cast<DownloadItem>().ToArray();
        }
        void RetryFailed()
        {
            Queue.Retry(VisibleJobs().Where(i=>i.State==DownloadState.Failed).ToArray());
        }
        void ExportFailed()
        {
            var links=DownloadBatch.FailedLinks(VisibleJobs());
            if(links.Length==0)return;
            using(var dialog=new SaveFileDialog{Title="导出失败链接",Filter="链接文本 (*.txt)|*.txt",DefaultExt="txt",
                FileName="douyinswitch-失败链接-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt",OverwritePrompt=true}){
                if(Directory.Exists(folder))dialog.InitialDirectory=folder;
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                try{
                    DownloadBatch.WriteLinks(dialog.FileName,links);
                    hint.Text="已导出 "+links.Length+" 条失败链接";
                }catch(Exception ex){hint.Text="导出失败："+ex.Message;}
            }
        }
        void ClearHistory()
        {
            var completed=VisibleJobs().Where(DownloadQueue.CanClear).ToArray();
            if(completed.Length==0)return;
            if(MessageBox.Show(this,"清除当前列表中 "+completed.Length+" 条已保存、已取消或失败的记录？\n本地文件和操作记录会保留。","清理记录",MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK)Queue.Clear(completed);
        }
        void Act()
        {
            var item=Current;
            if(item==null)return;
            if(item.State==DownloadState.Saved)Open(item.Folder,item.FileName);
            else if(item.State==DownloadState.Active || item.State==DownloadState.Waiting)Queue.Cancel(item);
            else Queue.Retry(new[]{item});
        }
        public void RefreshDashboard()
        {
            folder=Preferences.Read("download-folder",Directory.Exists(@"D:\Downloads")?@"D:\Downloads":"");
            folderLabel.Text=folder.Length==0?"首次下载时选择目录":folder;
            folderOpen.Enabled=Directory.Exists(folder);
            tips.SetToolTip(folderLabel,folderLabel.Text);
            UpdateList();
        }
        bool Matches(DownloadItem item)
        {
            switch(filter.SelectedIndex){
                case 1:return item.State==DownloadState.Active||item.State==DownloadState.Waiting;
                case 2:return item.State==DownloadState.Saved;
                case 3:return item.State==DownloadState.Failed;
                case 4:return item.State==DownloadState.Cancelled;
                default:return true;
            }
        }
        void UpdateList()
        {
            var items=Queue.Items;
            var query=search.Text.Trim();
            var shown=items.Where(i=>Matches(i) && DownloadBatch.Matches(i,query))
                .OrderBy(x=>x.State==DownloadState.Active?0:x.State==DownloadState.Waiting?1:2).ToArray();
            reset.Enabled=filter.SelectedIndex!=0 || search.TextLength>0;
            string scope=reset.Enabled?"匹配 "+shown.Length+" / "+items.Count+" 条    ":"";
            summary.Text=(Queue.Paused?"已暂停    ":"")+scope+string.Format("等待 {0}    已保存 {1}    失败 {2}",Queue.Waiting,
                items.Count(i=>i.State==DownloadState.Saved),items.Count(i=>i.State==DownloadState.Failed));
            pause.Enabled=Queue.CanToggle;
            pause.Text=Queue.Stopping?"停止中…":Queue.Paused?"继续队列":"暂停队列";
            retry.Enabled=export.Enabled=shown.Any(i=>i.State==DownloadState.Failed);
            clear.Enabled=shown.Any(DownloadQueue.CanClear);
            if(!list.Items.Cast<DownloadItem>().SequenceEqual(shown)){
                var selected=Current;
                int top=list.TopIndex;
                list.BeginUpdate();
                try{
                    list.Items.Clear();list.Items.AddRange(shown);
                    if(selected!=null && shown.Contains(selected))list.SelectedItem=selected;
                    else if(shown.Length>0)list.SelectedIndex=0;
                    if(top>0 && top<shown.Length && selected!=null && shown.Contains(selected))list.TopIndex=top;
                }finally{list.EndUpdate();}
            }
            list.Invalidate();
            list.Visible=shown.Length>0;
            empty.Visible=shown.Length==0;
            empty.Text=items.Count==0?"暂无任务\r\n粘贴多条作品链接，按 Ctrl + Enter 开始下载":"没有匹配的任务，试试更换关键词或重置筛选";
            Buttons();
        }
        void Buttons()
        {
            var job=Current;
            apply.Visible=job!=null;
            if(job==null)detail.Text=Queue.Items.Count==0?"旧版下载结果可在「操作记录」中查看。":"";
            else{
                apply.Enabled=!Queue.Stopping;
                apply.Text=job.State==DownloadState.Saved?"定位文件":job.State==DownloadState.Active||job.State==DownloadState.Waiting?"取消任务":"重新下载";
                detail.Text=job.State==DownloadState.Saved?job.FileName:job.State==DownloadState.Failed?job.Error:
                    job.Url+"\r\n"+job.Folder;
            }
            if(!string.IsNullOrEmpty(Queue.StorageError))detail.Text=Queue.StorageError;
            tips.SetToolTip(detail,detail.Text);
        }
        void DrawJob(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0 || e.Index>=list.Items.Count)return;
            var job=(DownloadItem)list.Items[e.Index];
            var r=e.Bounds;
            bool active=job.State==DownloadState.Active;
            bool saved=job.State==DownloadState.Saved;
            bool failed=job.State==DownloadState.Failed;
            var ink=saved?SwitchStyle.Focus:failed?SwitchStyle.Accent:active?SwitchStyle.Warning:SwitchStyle.Muted;
            string state=active?(Queue.Stopping?"停止中":"下载中"):saved?"已保存":failed?"失败":job.State==DownloadState.Cancelled?"已取消":Queue.Paused?"已暂停":"等待中";
            var p=job.Progress;
            using(var brush=new SolidBrush((e.State&DrawItemState.Selected)!=0?SwitchStyle.Raised:SwitchStyle.Surface))
                e.Graphics.FillRectangle(brush,r);
            var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics,job.Label,Font,new Rectangle(10,r.Y,r.Width-440,r.Height),SwitchStyle.Ink,flags);
            int x=r.Right-416;
            if(active){
                TextRenderer.DrawText(e.Graphics,p.Percent<0?"解析中":p.Percent+"%",small,new Rectangle(x,r.Y,65,r.Height),ink,flags);
                TextRenderer.DrawText(e.Graphics,p.Speed,small,new Rectangle(x+68,r.Y,120,r.Height),SwitchStyle.Muted,flags);
                TextRenderer.DrawText(e.Graphics,p.Eta.Length==0?"":"剩余 "+p.Eta,small,new Rectangle(x+192,r.Y,130,r.Height),SwitchStyle.Muted,flags);
                if(p.Percent>=0)using(var bar=new SolidBrush(ink))e.Graphics.FillRectangle(bar,10,r.Bottom-3,(r.Width-20)*p.Percent/100,2);
            }
            TextRenderer.DrawText(e.Graphics,state,small,new Rectangle(r.Right-99,r.Y,86,r.Height),ink,flags|TextFormatFlags.Right);
        }
    }
}
