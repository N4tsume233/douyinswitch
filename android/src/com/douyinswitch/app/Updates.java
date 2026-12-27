package com.douyinswitch.app;

import android.content.Intent;
import android.net.Uri;
import android.app.Activity;
import org.json.*;
import java.io.*;
import java.net.*;
import java.util.*;

final class Updates {
    static final String VERSION="0.4.1",REPO="N4tsume233/douyinswitch";
    private static boolean busy;
    static boolean newer(String a,String b){
        String[] x=a.split("\\."),y=b.split("\\.");
        for(int i=0;i<3;i++){int cmp=Integer.compare(Integer.parseInt(x[i]),Integer.parseInt(y[i]));if(cmp!=0)return cmp>0;}
        return false;
    }
    static void download(MainActivity a,String url,String version,String digest){
        if(busy)return;
        busy=true;a.toast("正在下载并校验安卓安装包");
        new Thread(()->{
            File file=new File(a.getCacheDir(),"update-"+version+".apk");
            String error="";
            try{
                HttpURLConnection c=(HttpURLConnection)new URL(url).openConnection();
                c.setConnectTimeout(12000);c.setReadTimeout(30000);
                java.security.MessageDigest sha=java.security.MessageDigest.getInstance("SHA-256");
                try(InputStream in=c.getInputStream();OutputStream out=new FileOutputStream(file)){
                    byte[] buf=new byte[16384];int read,total=0;
                    while((read=in.read(buf))!=-1){
                        total+=read;if(total>100*1024*1024)throw new IOException();
                        out.write(buf,0,read);sha.update(buf,0,read);
                    }
                }finally{c.disconnect();}
                StringBuilder hex=new StringBuilder("sha256:");
                for(byte x:sha.digest())hex.append(String.format(Locale.ROOT,"%02x",x&255));
                if(!digest.equals(hex.toString()))throw new IOException();
            }catch(Exception e){error="下载或校验失败，未导出安装包";file.delete();}
            final String result=error;
            a.runOnUiThread(()->{
                busy=false;
                if(a.isFinishing()||a.isDestroyed())return;
                if(!result.isEmpty()){a.toast(result);return;}
                a.b.save("verified-update",file.getName());
                try{a.startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE)
                    .setType("application/vnd.android.package-archive").putExtra(Intent.EXTRA_TITLE,"douyinswitch-v"+version+".apk"),19);}
                catch(RuntimeException e){a.toast("请安装系统文件选择器");}
            });
        }).start();
    }
    static void export(MainActivity a,Uri uri){
        String name=a.b.str("verified-update");
        if(!name.matches("update-[0-9.]+[.]apk"))return;
        File file=new File(a.getCacheDir(),name);
        new Thread(()->{
            try(InputStream in=new FileInputStream(file);OutputStream out=a.getContentResolver().openOutputStream(uri,"wt")){
                byte[] buf=new byte[16384];int n;
                while((n=in.read(buf))!=-1)out.write(buf,0,n);
            }catch(Exception e){a.runOnUiThread(()->a.toast("保存失败，请重试"));return;}
            file.delete();a.runOnUiThread(()->a.toast("校验通过，请在文件管理器中手动安装"));
        }).start();
    }
    static void check(MainActivity a,boolean manual){
        if(busy){if(manual)a.toast("正在检查更新");return;}
        busy=true;
        if(manual)a.toast("正在检查安卓正式版");
        new Thread(()->{
            String best=VERSION,url="",sha="";
            String error="";
            try{
                HttpURLConnection c=(HttpURLConnection)new URL("https://api.github.com/repos/"+REPO+"/releases?per_page=50").openConnection();
                c.setRequestProperty("User-Agent","douyinswitch-android/"+VERSION);c.setConnectTimeout(7500);c.setReadTimeout(12000);
                try(BufferedReader r=new BufferedReader(new InputStreamReader(c.getInputStream(),"UTF-8"))){
                    StringBuilder buffer=new StringBuilder();String line;
                    while((line=r.readLine())!=null)buffer.append(line);
                    JSONArray releases=new JSONArray(buffer.toString());
                    for(int i=0;i<releases.length();i++){
                        JSONObject rel=releases.getJSONObject(i);String tag=rel.optString("tag_name");
                        if(rel.optBoolean("draft")||rel.optBoolean("prerelease")||!tag.matches("(android-)?v[0-9]+\\.[0-9]+\\.[0-9]+"))continue;
                        String version=tag.substring(tag.indexOf('v')+1);
                        JSONArray assets=rel.getJSONArray("assets");
                        for(int j=0;j<assets.length();j++){
                            JSONObject x=assets.getJSONObject(j);String name=x.optString("name");
                            if(!name.equals("douyinswitch.apk")&&!name.equals("douyinswitch-v"+version+".apk"))continue;
                            String candidate="https://github.com/"+REPO+"/releases/download/"+tag+"/"+name;
                            if(newer(version,best)&&candidate.equals(x.optString("browser_download_url"))){best=version;url=candidate;sha=x.optString("digest");}
                        }
                    }
                }finally{c.disconnect();}
            }catch(Exception e){error="无法连接 GitHub，请稍后重试";}
            final String status=error,download=url,version=best,digest=sha;
            a.runOnUiThread(()->{
                busy=false;
                if(a.isDestroyed()||a.isFinishing()||!a.resumed)return;
                if(!status.isEmpty()||download.isEmpty()){if(manual)a.toast(status.isEmpty()?"未发现更新的安卓安装包":status);return;}
                if(!digest.matches("sha256:[0-9a-f]{64}")){a.toast("安装包缺少官方校验值，已停止下载");return;}
                a.confirm("发现 Android v"+version,"下载并校验后选择保存位置，再由你手动安装。","下载",()->download(a,download,version,digest));
            });
        }).start();
    }
}
