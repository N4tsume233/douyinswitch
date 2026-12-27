package com.douyinswitch.app;

import android.content.SharedPreferences;
import org.json.JSONArray;
import org.json.JSONException;
import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.Locale;

final class ContactBook {
    static JSONArray load(SharedPreferences preferences, int slot) {
        try { return new JSONArray(preferences.getString("contacts-" + slot, "[]")); }
        catch (JSONException error) { return new JSONArray(); }
    }
    static String date() { return new SimpleDateFormat("yyyy-MM-dd", Locale.US).format(new Date()); }
    private static String key(int slot, String name) { return "daily-" + slot + "-" + name; }
    static String today(SharedPreferences preferences, int slot, String name) {
        String value = preferences.getString(key(slot, name), "");
        String prefix = date() + "\n";
        return value.startsWith(prefix) ? value.substring(prefix.length()) : "今天未记录";
    }
    static void record(SharedPreferences preferences, int slot, String name, String result) {
        String time = new SimpleDateFormat("HH:mm", Locale.US).format(new Date());
        SharedPreferences.Editor edit=preferences.edit().putString(key(slot,name),date()+"\n"+time+"  "+result);
        if(result.equals("用户已核实完成")){
            String k="dates-"+slot+"-"+name;
            java.util.TreeSet<String> days=new java.util.TreeSet<>(preferences.getStringSet(k,java.util.Collections.emptySet()));
            days.add(date());
            while(days.size()>90)days.pollFirst();
            edit.putStringSet(k,days);
        }
        edit.apply();
    }
}
