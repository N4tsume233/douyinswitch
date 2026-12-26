using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace DouyinSwitch
{
    sealed class ProfileInfo
    {
        public string Nick = "";
        string avatar;
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        public IntPtr Window;

        // Only copy the small, explicitly labelled avatar while the profile is unobscured.
        public void Capture(string nick, AutomationElement image)
        {
            Nick=nick;
            if(image==null || Window==IntPtr.Zero || Window!=GetForegroundWindow()) return;
            try {
                var b=image.Current.BoundingRectangle;
                var r=new Rectangle((int)b.X,(int)b.Y,(int)b.Width,(int)b.Height);
                if(r.Width<44 || r.Width>240 || r.Height<44 || r.Height>240) return;
                for(int x=0;x<r.Width;x+=8)
                    for(int y=0;y<r.Height;y+=8)
                        if(GetAncestor(WindowFromPoint(new Point(r.X+x,r.Y+y)),2)!=Window) return;
                using(var bmp=new Bitmap(r.Width,r.Height))
                using(var g=Graphics.FromImage(bmp))
                using(var output=new MemoryStream()){
                    if(Window!=GetForegroundWindow()) return;
                    g.CopyFromScreen(r.Location,Point.Empty,r.Size);
                    using(var small=new Bitmap(bmp,64,64)) small.Save(output,ImageFormat.Png);
                    avatar=Convert.ToBase64String(output.ToArray());
                }
            } catch(Exception) { avatar=null; }
        }

        public void Save(AccountProfile a)
        {
            if(Nick.Length>0) Preferences.WriteAtomic("nickname-"+a.Id,Nick);
            if(avatar!=null) Preferences.WriteAtomic("avatar-"+a.Id,avatar);
        }
    }

    sealed partial class SwitchForm
    {
        int watchId;
        static bool DrawAvatar(AccountProfile a,Graphics graphics,Rectangle chip)
        {
            if(!a.Login.Confirmed) return false;
            var data=Preferences.Read("avatar-"+a.Id,"");
            if(data.Length==0 || data.Length>65536) return false;
            try {
                using(var input=new MemoryStream(Convert.FromBase64String(data)))
                using(var image=Image.FromStream(input))
                using(var path=SwitchStyle.Round(chip,15)){
                    var state=graphics.Save();
                    try { graphics.SetClip(path); graphics.DrawImage(image,chip); }
                    finally { graphics.Restore(state); }
                }
                return true;
            } catch(Exception){return false;}
        }

        async void WatchProfile(AccountProfile a,WindowTarget target)
        {
            int token=++watchId;
            try {
                for(int i=0;i<60;i++){
                    await Task.Delay(2500);
                    if(IsDisposed || token!=watchId || selection!=a.Id || !Visible || Preferences.Read("auto-profile","1")!="1") return;
                    var info=new ProfileInfo { Window=target.Handle };
                    var id=await Task.Run(()=>DouyinIdentity.Read(target,info.Capture));
                    if(IsDisposed || token!=watchId || selection!=a.Id || !Visible || sending()) return;
                    if(id==null) continue;
                    if(a.Login.DouyinId.Length>0 && a.Login.DouyinId!=id){
                        status.Text="当前抖音号不匹配，请重新扫码。"; return;
                    }
                    if(MessageBox.Show(this,"将「"+a+"」绑定到 "+info.Nick+"（抖音号 "+id+"）？","识别到本人主页",
                        MessageBoxButtons.OKCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.OK) return;
                    if(token!=watchId || IsDisposed || selection!=a.Id) return;
                    AccountLogin.Confirm(a.Id,id);
                    info.Save(a);
                    FillAccounts();
                    status.Text="已核对抖音号并更新账号资料。";
                    return;
                }
                if(!IsDisposed && token==watchId) status.Text="自动识别超时，请打开本人主页后手动核对。";
            } catch(Exception ex) { if(!IsDisposed && token==watchId) status.Text="请手动核对账号："+ex.Message; }
        }
    }
}
