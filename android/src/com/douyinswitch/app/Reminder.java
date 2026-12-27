package com.douyinswitch.app;

import android.app.*;
import android.content.*;
import java.util.Calendar;

public final class Reminder extends BroadcastReceiver {
    static void schedule(Context context){
        SharedPreferences p=context.getSharedPreferences(MainActivity.STORE,0);
        AlarmManager am=context.getSystemService(AlarmManager.class);
        PendingIntent alarm=PendingIntent.getBroadcast(context,7,new Intent(context,Reminder.class),PendingIntent.FLAG_IMMUTABLE);
        if(!p.getBoolean("notify",false)){am.cancel(alarm);return;}
        Calendar c=Calendar.getInstance();
        int m=p.getInt("minutes",1200);
        c.set(Calendar.HOUR_OF_DAY,m/60);c.set(Calendar.MINUTE,m%60);c.set(Calendar.SECOND,0);c.set(Calendar.MILLISECOND,0);
        if(c.getTimeInMillis()<=System.currentTimeMillis())c.add(Calendar.DAY_OF_YEAR,1);
        am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP,c.getTimeInMillis(),alarm);
    }
    static void notifyDue(Context context){
        SharedPreferences p=context.getSharedPreferences(MainActivity.STORE,0);
        Calendar c=Calendar.getInstance();
        if(!p.getBoolean("notify",false)||c.get(Calendar.HOUR_OF_DAY)*60+c.get(Calendar.MINUTE)<p.getInt("minutes",1200)
            ||p.getString("notified","").equals(ContactBook.date()))return;
        int[] n=new Book(p).counts(true);if(n[0]+n[1]==0)return;
        NotificationManager nm=context.getSystemService(NotificationManager.class);
        if(!nm.areNotificationsEnabled())return;
        nm.createNotificationChannel(new NotificationChannel("spark","每日火花",NotificationManager.IMPORTANCE_DEFAULT));
        PendingIntent open=PendingIntent.getActivity(context,9,new Intent(context,MainActivity.class).setAction("spark"),PendingIntent.FLAG_IMMUTABLE);
        nm.notify(9,new Notification.Builder(context,"spark").setSmallIcon(android.R.drawable.ic_dialog_info)
            .setContentTitle("今日火花").setContentText(n[0]+" 个待处理，"+n[1]+" 个待核实").setAutoCancel(true).setContentIntent(open).build());
        p.edit().putString("notified",ContactBook.date()).apply();
    }
    public void onReceive(Context context,Intent intent){schedule(context);notifyDue(context);}
}
