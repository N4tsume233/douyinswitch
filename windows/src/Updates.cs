using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace DouyinSwitch
{
    sealed class Updates
    {
        const string Repo="N4tsume233/douyinswitch";
        const string Package="douyinswitch-windows.zip";
        public static readonly string Current=typeof(Updates).Assembly.GetName().Version.ToString(3);
        public string Status="自动检查正式版，确认后下载并校验安装包。";
        public bool Busy,Downloading;
        public Action Changed=delegate{};
        public sealed class Asset {
            public string name {get;set;}
            public string digest {get;set;}
            public string browser_download_url {get;set;}
        }
        public sealed class Release {
            public string tag_name {get;set;}
            public bool prerelease {get;set;}
            public bool draft {get;set;}
            public Asset[] assets {get;set;}
        }
        sealed class ReleaseClient : WebClient {
            protected override WebRequest GetWebRequest(Uri address){
                var request=(HttpWebRequest)base.GetWebRequest(address);
                request.Timeout=20000;
                request.ReadWriteTimeout=30000;
                return request;
            }
        }
        static WebClient Client(){
            var c=new ReleaseClient();
            c.Headers["User-Agent"]="douyinswitch/"+Current;
            c.Encoding=System.Text.Encoding.UTF8;
            return c;
        }
        internal static Release Latest()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using(var client=Client()){
                return new JavaScriptSerializer().Deserialize<Release>(client.DownloadString("https://api.github.com/repos/"+Repo+"/releases/latest"));
            }
        }
        internal static Asset NewAsset(Release release)
        {
            if(release.draft || release.prerelease || !Regex.IsMatch(release.tag_name??"",@"^v\d+\.\d+\.\d+$"))
                throw new InvalidDataException("未识别到 Windows 正式版本。");
            if(new Version(release.tag_name.Substring(1))<=new Version(Current)) return null;
            var url="https://github.com/"+Repo+"/releases/download/"+release.tag_name+"/"+Package;
            var asset=(release.assets??new Asset[0]).SingleOrDefault(a=>a.name==Package && a.browser_download_url==url);
            if(asset==null || !Regex.IsMatch(asset.digest??"","^sha256:[0-9a-f]{64}$"))
                throw new InvalidDataException("缺少官方 Windows 安装包或 SHA-256 校验值。");
            return asset;
        }

        internal static void Verify(Stream input,string digest)
        {
            using(var sha=SHA256.Create()){
                if("sha256:"+BitConverter.ToString(sha.ComputeHash(input)).Replace("-","").ToLowerInvariant()!=digest)
                    throw new InvalidDataException("更新包校验失败，请重试。");
            }
        }
        public async Task Check(Form owner,bool manual)
        {
            if(Busy || owner==null) return;
            Busy=true;
            Status="正在检查 GitHub Release…";
            Changed();
            try {
                var release=await Task.Run(()=>Latest());
                if(owner.IsDisposed || !owner.Visible) return;
                var asset=NewAsset(release);
                if(asset==null){Status="没有更新的正式版。GitHub 最新发布为 "+release.tag_name;return;}
                Status="发现新版本 "+release.tag_name;
                if(!manual && Preferences.Read("auto-check","1")!="1") return;
                var root=Directory.Exists(@"D:\")?@"D:\Downloads":Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads");
                var path=Path.Combine(root,"douyinswitch-"+release.tag_name+"-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip");
                if(MessageBox.Show(owner,Status+"，下载到以下位置吗？\n"+path,"版本更新",MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
                Downloading=true;
                Status="正在下载并校验 "+release.tag_name+"…";
                Changed();
                await Task.Run(()=>{
                    Directory.CreateDirectory(root);
                    string temp=path+".partial";
                    using(var client=Client())
                    using(var input=client.OpenRead(asset.browser_download_url))
                    using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                        byte[] buffer=new byte[65536];
                        int count;
                        while((count=input.Read(buffer,0,buffer.Length))>0){
                            if(file.Length+count>256L*1024*1024) throw new InvalidDataException("更新包超过 256 MB，请在 GitHub 核对版本。");
                            file.Write(buffer,0,count);
                        }
                        file.Position=0;
                        Verify(file,asset.digest);
                    }
                    File.Move(temp,path);
                });
                Status="已校验 "+path+"。请退出当前版本后解压运行新版。";
                MessageBox.Show(owner,Status,"更新包已就绪");
            } catch(Exception ex){Status="检查或下载失败："+ex.Message;}
            finally {
                Busy=Downloading=false;
                if(!owner.IsDisposed) Changed();
            }
        }
    }
}
