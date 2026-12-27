package com.douyinswitch.app;

import android.content.SharedPreferences;
import java.util.*;
import org.json.*;

final class Book {
    final SharedPreferences p;
    int id;
    Book(SharedPreferences p){
        this.p=p;
        if(!p.contains("accounts")){
            JSONArray ids=new JSONArray();
            for(int i=0;i<2;i++){
                String draft=str(i+"friend");
                if(!str(i+"account").isEmpty() || !str(i+"handle").isEmpty() || !draft.isEmpty() ||
                   !str(i+"message").isEmpty() || ContactBook.load(p,i).length()>0){
                    ids.put(i);
                    if(!draft.isEmpty() && find(array("contacts-"+i),draft)==null)
                        save("contacts-"+i,array("contacts-"+i).put(obj("name",draft,"message",str(i+"message"))));
                }
            }
            save("accounts",ids);
        }
        List<Integer> ids=ids();
        id=p.getInt("lastSlot",-1);
        if(!ids.contains(id)) select(ids.isEmpty()?-1:ids.get(0));
    }
    String str(String k){return p.getString(k,"");}
    void save(String k,Object value){p.edit().putString(k,value.toString()).apply();}
    JSONArray array(String key){
        try{return new JSONArray(p.getString(key,"[]"));}catch(JSONException e){return new JSONArray();}
    }
    static JSONObject obj(Object... pairs){
        JSONObject j=new JSONObject();
        try{for(int i=0;i<pairs.length;i+=2)j.put((String)pairs[i],pairs[i+1]);}
        catch(JSONException e){throw new IllegalArgumentException(e);}
        return j;
    }
    static JSONObject find(JSONArray a,String name){
        for(int i=0;i<a.length();i++)if(name.equals(a.optJSONObject(i).optString("name")))return a.optJSONObject(i);
        return null;
    }
    List<Integer> ids(){
        List<Integer> out=new ArrayList<>(); JSONArray a=array("accounts");
        for(int i=0;i<a.length();i++)out.add(a.optInt(i));
        return out;
    }
    void select(int i){id=i;p.edit().putInt("lastSlot",i).apply();}
    String name(int i){String n=str(i+"account");return n.isEmpty()?"待完善账号 "+(i+1):n;}
    void account(int i,String n,String h){
        if(i<0){
            i=p.getInt("next",2);
            p.edit().putInt("next",i+1).putString("accounts",array("accounts").put(i).toString()).apply();
        }
        p.edit().putString(i+"account",n).putString(i+"handle",h).apply();
        select(i);
    }
    void remove(){
        JSONArray keep=new JSONArray();
        for(int i:ids())if(i!=id)keep.put(i);
        SharedPreferences.Editor e=p.edit();
        for(String k:p.getAll().keySet())
            if(k.startsWith("daily-"+id+"-") || k.startsWith("dates-"+id+"-") ||
                k.matches(id+"(account|handle|friend|message|verified|caption|remark)") ||
                k.matches("(contacts|templates|sync|shared)-"+id))e.remove(k);
        e.putString("accounts",keep.toString()).apply();
        select(keep.optInt(0,-1));
    }
    JSONArray templates(){
        String key="templates-"+id;
        if(!p.contains(key))save(key,new JSONArray().put(obj("name","早安","message","早呀，今天也要好好吃早餐 ☀️"))
            .put(obj("name","日常问候","message","今天过得怎么样？来续个火花 🔥"))
            .put(obj("name","晚安","message","早点休息，晚安 🌙")).put(obj("name","周末","message","周末快乐！有什么计划吗？")));
        return array(key);
    }
    List<JSONObject> contacts(int i){
        JSONArray a=ContactBook.load(p,i);
        List<JSONObject> out=new ArrayList<>();
        for(int k=0;k<a.length();k++)if(a.optJSONObject(k)!=null)out.add(a.optJSONObject(k));
        out.sort((x,y)->x.optBoolean("pin")!=y.optBoolean("pin")?(x.optBoolean("pin")?-1:1):Integer.compare(y.optInt("days"),x.optInt("days")));
        return out;
    }
    void replace(String key,String name,JSONObject entry){
        JSONArray a=array(key);
        for(int k=a.length()-1;k>=0;k--)if(name.equals(a.optJSONObject(k).optString("name")))a.remove(k);
        if(entry!=null)a.put(entry);
        save(key,a);
    }
    int bucket(int slot,String name){
        String r=ContactBook.today(p,slot,name);
        if(r.contains("用户已核实完成"))return 2;
        if(r.contains("发送已触发")||r.contains("已触发发送")||r.contains("待核实"))return 1;
        return 0;
    }
    int[] counts(boolean reminder){
        int[] n=new int[3];
        for(int i:ids())for(JSONObject c:contacts(i))if(!reminder || !c.optBoolean("mute"))
            n[bucket(i,c.optString("name"))]++;
        return n;
    }
}
