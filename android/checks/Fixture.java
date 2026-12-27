package com.douyinswitch.app;
import android.content.*;
import java.util.*;
import org.json.*;
final class Fixture {
    static void ok(boolean b){if(!b) throw new IllegalStateException("Smoke check failed");}
    static void run(Context ctx){
        SharedPreferences p=ctx.getSharedPreferences(MainActivity.STORE,0);
        if(!ctx.getPackageName().equals("com.douyinswitch.app.preview"))throw new SecurityException();
        p.edit().clear().apply();
        p.edit().putString("0account","生活号").putString("0handle","test_01").putString("1account","摄影号").putString("1handle","test_02")
            .putString("0friend","小雨").putString("0message","今天也要开心呀").putBoolean("updates",false).putInt("lastSlot",1).apply();
        Book b=new Book(p);
        ok(b.ids().size()==2 && b.id==1 && b.contacts(0).size()==1 && b.contacts(0).get(0).optString("message").equals("今天也要开心呀"));
        b.account(-1,"工作号","test_03");ok(b.id==2 && b.ids().size()==3);
        b.templates();b.replace("templates-2","",Book.obj("name","独立","message","你好"));
        b.select(0);ok(b.templates().length()==4);
        b.replace("contacts-0","小雨",Book.obj("name","小雨","message","今天也要开心呀","days",128,"pin",true,"date",ContactBook.date()));
        b.replace("contacts-0","",Book.obj("name","周末去看海","days",72,"mute",true));
        b.replace("contacts-0","",Book.obj("name","周末小分队","days",36));
        b.replace("contacts-0","",Book.obj("name","阿远","days",15));
        ContactBook.record(p,0,"小雨","用户已核实完成");
        ContactBook.record(p,0,"阿远","发送已触发，待核实");
        ok(b.bucket(1,"小雨")==0 && Arrays.equals(b.counts(false),new int[]{2,1,1}) && Arrays.equals(b.counts(true),new int[]{1,1,1}));
        b.account(-1,"临时","test_04");b.remove();b.account(-1,"临时","test_05");ok(b.id==4);b.remove();
        ok(Updates.newer("0.4.10","0.4.9")&&!Updates.newer("0.4.1","0.4.1"));
        b.select(0);b.save("shared-0","今天过得怎么样？来续个火花 🔥");
        p.edit().putBoolean("passed",true).apply();
        android.util.Log.i("SwitchFixture","PASS: migration, third account, unique ids, templates, history, reminders, versions");
    }
}
