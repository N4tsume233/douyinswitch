package com.douyinswitch.app;

import android.app.*;
import android.content.*;
import android.content.pm.PackageManager;
import android.graphics.*;
import android.net.Uri;
import android.os.*;
import android.provider.Settings;
import android.view.*;
import android.widget.*;
import java.util.*;
import java.util.regex.*;
import org.json.*;
import static com.douyinswitch.app.DouyinService.Action;

public final class MainActivity extends Screen {
    static final String DOUYIN="com.ss.android.ugc.aweme",STORE="douyinswitch";
    Book b;
    LinearLayout page,rows;
    ScrollView scroll;
    int tab,filter;
    String search="",last="",link="",videoName="";
    Uri video;
    final Set<String> selected=new LinkedHashSet<>();
    String[] states={"待处理","待核实","已核实"};
    TextView selection;
    EditText shared;
    boolean resumed;
    String accountFilter="";
    final Handler ui=new Handler(Looper.getMainLooper());
    final Runnable monitor=new Runnable(){
        public void run(){
            if(!resumed)return;
            if(!last.equals(b.str("result"))){
                refresh();
                if(!b.str("profile-preview").isEmpty())profilePreview();
                else if(b.id>=0&&!b.str("sync-"+b.id).isEmpty())syncPreview();
            }
            if(service()!=null&&service().busy())ui.postDelayed(this,700);
        }
    };

    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        b=new Book(getSharedPreferences(STORE,MODE_PRIVATE));
        getWindow().setStatusBarColor(BG);getWindow().setNavigationBarColor(0xff16171e);
        getWindow().setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE);
        if(state!=null){
            tab=state.getInt("tab");link=state.getString("link","");video=state.getParcelable("video");videoName=state.getString("filename","");
            selected.addAll(state.getStringArrayList("selected"));
        }else receive(getIntent());
        show(tab);
        Reminder.schedule(this);
        if(state==null && b.p.getBoolean("updates",true))Updates.check(this,false);
    }
    @Override protected void onSaveInstanceState(Bundle out){
        super.onSaveInstanceState(out);out.putInt("tab",tab);out.putString("link",link);
        out.putParcelable("video",video);out.putString("filename",videoName);out.putStringArrayList("selected",new ArrayList<>(selected));
    }
    void receive(Intent i){
        if(Intent.ACTION_SEND.equals(i.getAction())){String raw=i.getStringExtra(Intent.EXTRA_TEXT);if(raw!=null){link=raw;tab=3;}}
        if("spark".equals(i.getAction()))tab=2;
    }
    @Override protected void onNewIntent(Intent i){super.onNewIntent(i);receive(i);show(tab);}
    @Override protected void onResume(){
        super.onResume();resumed=true;
        String result=b.str("result");
        if(!last.equals(result)||tab==4||tab==0||(service()!=null&&service().busy()))refresh();
        if(!b.str("profile-preview").isEmpty())profilePreview();
        else if(b.id>=0 && !b.str("sync-"+b.id).isEmpty())syncPreview();
        Reminder.notifyDue(this);
        if(service()!=null && service().busy())ui.postDelayed(monitor,700);
    }
    @Override protected void onPause(){resumed=false;ui.removeCallbacks(monitor);super.onPause();}
    @Override public void onBackPressed(){if(tab!=0)show(0);else super.onBackPressed();}
    void refresh(){int y=scroll.getScrollY();show(tab);scroll.post(()->scroll.scrollTo(0,y));}
    void show(int index){
        tab=index;last=b.str("result");
        LinearLayout root=col();root.setBackgroundColor(BG);
        scroll=new ScrollView(this);scroll.setFillViewport(true);
        root.addView(scroll,new LinearLayout.LayoutParams(-1,0,1));
        page=col();int side=Math.max(dp(20),(getResources().getDisplayMetrics().widthPixels-dp(620))/2);
        page.setPadding(side,dp(20),side,dp(26));scroll.addView(page);
        LinearLayout top=row(page,0);
        grow(txt(top,new String[]{"工作台","账号管理","续火花","作品中心","设置"}[tab],27,WHITE,true,0));
        if(tab==1)action(top,"添加账号",v->editAccount(-1,"",""));
        else if(tab==4)action(top,"操作记录",v->history());
        else if(tab==0)action(top,"操作记录",v->history());
        else action(top,b.id<0?"添加账号":shortName(b.name(b.id))+"  ›",v->pickAccount());
        if(service()!=null && service().busy())btn(page,"停止当前任务",false,v->{if(service()!=null)service().cancel("用户停止任务");refresh();});
        switch(tab){
            case 0:home();break;
            case 1:accounts();break;
            case 2:sparks();break;
            case 3:works();break;
            default:settings();
        }
        nav(root,tab,this::show);setContentView(root);
    }
    String shortName(String s){return s.codePointCount(0,s.length())<=9?s:s.substring(0,s.offsetByCodePoints(0,8))+"…";}
    DouyinService service(){return DouyinService.connected;}
    void home(){
        sub(page,"douyinswitch    /    "+new java.text.SimpleDateFormat("M 月 d 日  E",Locale.CHINA).format(new Date()));
        int[] n=b.counts(false);
        LinearLayout hero=card(page);
        android.graphics.drawable.GradientDrawable shade=new android.graphics.drawable.GradientDrawable(
            android.graphics.drawable.GradientDrawable.Orientation.TL_BR,new int[]{0xff411d30,0xff221d2a,0xff1d1d26});
        shade.setCornerRadius(dp(18));hero.setBackground(shade);
        LinearLayout r=row(hero,0),left=col();r.addView(left);grow(left);
        txt(left,"今日火花",15,WHITE,true,0);
        LinearLayout num=row(left,5);txt(num,""+n[2],38,WHITE,true,0);
        txt(num,"  /  "+(n[0]+n[1]+n[2])+"   已核实",14,DIM,false,4);
        r.addView(new Icon(5,PINK),lp(dp(82),dp(82),0));
        sub(hero,n[0]+" 个待处理      "+n[1]+" 个待核实      "+b.ids().size()+" 个账号");
        btn(hero,b.id<0?"添加第一个账号":"进入续火花",true,v->{if(b.id<0)editAccount(-1,"","");else show(2);});
        LinearLayout a=card(page);LinearLayout h=row(a,0);
        grow(txt(h,"当前配置",16,WHITE,true,0));action(h,"管理账号",v->show(1));
        title(a,b.id<0?"尚未选择账号":b.name(b.id));
        sub(a,b.id<0?"先登录抖音 App，再添加或识别账号。":"抖音号  "+b.str(b.id+"handle")+"   ·   "+verified(b.id));
        if(b.id>=0)btn(a,"切换到此账号",false,v->launch(Action.SWITCH,null));
        LinearLayout quick=row(page,15);btn(quick,"下载作品",false,v->show(3));btn(quick,"发布作品",false,v->publishPage());
        if(service()==null)action(page,"配置抖音操作权限  ›",v->show(4));
        if(!last.isEmpty())sub(page,"最近操作   "+last);
        sub(page,"今日已保存作品 "+b.p.getInt("downloads-"+ContactBook.date(),0)+" 个   ·   仅统计抖音已确认的保存");
    }
    void history(){
        LinearLayout x=col();txt(x,b.p.getString("history","还没有操作记录。"),14,WHITE,false,12);sheet("操作记录",x);
    }
    void reset(){selected.clear();search="";filter=0;video=null;videoName="";}
    void pickAccount(){
        List<Integer> ids=b.ids();
        if(ids.isEmpty()){editAccount(-1,"","");return;}
        String[] choices=new String[ids.size()];
        for(int i=0;i<ids.size();i++)choices[i]=b.name(ids.get(i))+"   @"+b.str(ids.get(i)+"handle");
        style(new AlertDialog.Builder(this).setTitle("选择工具配置").setItems(choices,(d,k)->{reset();b.select(ids.get(k));show(tab);}).show());
    }
    String verified(int i){return b.str(i+"verified").isEmpty()?"待核对":"上次核对 "+b.str(i+"verified");}
    void accounts(){
        sub(page,"抖音 App 管理登录，切换时核对抖音号。");
        btn(page,"识别抖音本人主页",true,v->launch(Action.PROFILE,null));
        if(!last.isEmpty())sub(page,last);
        if(b.ids().isEmpty())sub(page,"也可以点击右上角，手动添加账号。");
        LinearLayout index=col();
        if(b.ids().size()>2){
            EditText searchBox=field(page,"搜索账号","昵称、抖音号或备注",accountFilter,1);
            watch(searchBox,q->{accountFilter=q;accountRows(index);});
        }
        page.addView(index);accountRows(index);
        action(page,"打开抖音登录或重新扫码  ›",v->openApp());
    }
    void accountRows(LinearLayout index){
        index.removeAllViews();
        for(int i:b.ids()){
            String lookup=b.name(i)+" "+b.str(i+"handle")+" "+b.str(i+"remark");
            if(!lookup.toLowerCase(Locale.ROOT).contains(accountFilter.trim().toLowerCase(Locale.ROOT)))continue;
            LinearLayout x=card(index),r=row(x,0);
            String name=b.name(i);
            TextView badge=txt(r,name.substring(0,name.offsetByCodePoints(0,1)),16,i==b.id?PINK:CYAN,true,0);
            badge.setBackground(bg(i==b.id?0xff442532:0xff19373b,20));badge.setGravity(Gravity.CENTER);
            LinearLayout.LayoutParams badgeSize=lp(dp(38),dp(38),0);badgeSize.rightMargin=dp(10);badge.setLayoutParams(badgeSize);
            grow(txt(r,b.name(i),18,WHITE,true,0));
            if(i==b.id)txt(r,"已选配置",12,CYAN,true,0);
            sub(x,"@"+b.str(i+"handle")+"   ·   "+verified(i));
            if(!b.str(i+"remark").isEmpty())sub(x,b.str(i+"remark"));
            LinearLayout tools=row(x,10);
            btn(tools,"编辑",false,v->editAccount(i,b.str(i+"account"),b.str(i+"handle")));
            btn(tools,"选用",false,v->{reset();b.select(i);show(1);});
            btn(tools,"切换",i==b.id,v->{reset();b.select(i);show(1);launch(Action.SWITCH,null);});
        }
        if(index.getChildCount()==0&&!b.ids().isEmpty())sub(index,"没有匹配的账号");
    }
    void editAccount(int i,String name,String handle){
        LinearLayout x=col();
        EditText n=field(x,"账号名称","与抖音切换列表一致",name,1);
        EditText h=field(x,"抖音号","个人主页显示的完整号码",handle,1);
        if(i>=0&&!handle.isEmpty()){
            h.setEnabled(false);
            sub(x,"已绑定抖音号。更换账号请使用添加账号。");
        }
        EditText note=field(x,"备注","仅本机可见",i<0?"":b.str(i+"remark"),1);
        AlertDialog d=sheet(i<0?"添加账号":"编辑账号",x);
        btn(x,"保存并选用",true,v->{
            String id=val(h).replaceFirst("^@","");
            if(val(n).isEmpty()||!id.matches("[^\\s：:]{1,64}")){toast("请填写完整的名称和抖音号");return;}
            for(int j:b.ids())if(i!=j && id.equalsIgnoreCase(b.str(j+"handle").replaceFirst("^@",""))){toast("已添加此抖音号");return;}
            reset();accountFilter="";b.account(i,val(n),id);b.save(b.id+"remark",val(note));d.dismiss();show(tab);
        });
        if(i>=0)action(x,"移除本机配置",v->confirm("移除「"+name+"」？","该配置的联系人、文案和核实记录会被删除，抖音 App 仍会保持登录。","移除",()->{
            if(service()!=null && service().busy()){toast("请先停止任务");return;}
            reset();b.select(i);b.remove();d.dismiss();show(1);
        }));
    }
    void profilePreview(){
        String raw=b.str("profile-preview");b.save("profile-preview","");
        try{
            JSONObject data=new JSONObject(raw);
            String id=data.getString("id"),name=data.optString("name");
            for(int i:b.ids())if(b.str(i+"handle").replaceFirst("^@","").equals(id)){
                b.save(i+"verified",ContactBook.date());reset();b.select(i);show(1);
                editAccount(i,name.isEmpty()?b.name(i):name,id);return;
            }
            editAccount(-1,name,id);
        }catch(JSONException e){toast("请手动输入账号");}
    }
    void openApp(){
        Intent i=getPackageManager().getLaunchIntentForPackage(DOUYIN);
        if(i==null)toast("请先安装官方抖音 App");else startActivity(i);
    }
    void launch(Action act,Map<String,String> queue){
        if(service()==null){confirm("需要操作权限","仅在你主动执行任务时读取抖音界面。请在系统无障碍设置中启用 douyinswitch。","去设置",()->startActivity(new Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)));return;}
        if(act!=Action.PROFILE&&act!=Action.SAVE&&(b.id<0||b.str(b.id+"handle").isEmpty())){toast("请先完善账号资料");return;}
        Intent app=getPackageManager().getLaunchIntentForPackage(DOUYIN);
        if(act==Action.SAVE){
            Uri uri=parseLink(link);if(uri==null){toast("未识别到抖音作品链接");return;}
            app=new Intent(Intent.ACTION_VIEW,uri).setPackage(DOUYIN);
        }
        if(app==null||app.resolveActivity(getPackageManager())==null){toast("请安装官方抖音 App");return;}
        if(!service().runTask(act,b,queue)){toast("有任务正在执行");return;}
        try{startActivity(app);}catch(RuntimeException e){service().cancel("无法打开抖音");}
    }

    void sparks(){
        if(b.id<0){sub(page,"添加账号后可分别管理好友、模板和记录。");btn(page,"添加账号",true,v->editAccount(-1,"",""));return;}
        if(!last.isEmpty())sub(page,last);
        LinearLayout tools=row(page,10);
        btn(tools,"同步好友",false,v->confirm("同步「"+b.name(b.id)+"」的好友","核对抖音号后会读取可见的私信标题和火花天数。进入消息列表后可手动滚动 8 秒，再返回勾选。跨屏同名会合并，请先设置唯一备注。","开始同步",()->launch(Action.SYNC,null)));
        btn(tools,"添加会话",false,v->contact(null));
        btn(tools,"文案模板",false,v->templates(shared));
        LinearLayout box=card(page);title(box,"准备问候");
        shared=field(box,"统一文案","未设置专属文案时使用",b.str("shared-"+b.id),2);
        final int owner=b.id;watch(shared,s->b.save("shared-"+owner,s));
        selection=sub(box,"");LinearLayout r=row(box,13);
        btn(r,"检查会话",false,v->batch(false));btn(r,"一键续火花",true,v->batch(true));
        EditText q=field(page,"好友与群聊","搜索会话标题",search,1);
        HorizontalScrollView strip=new HorizontalScrollView(this);strip.setHorizontalScrollBarEnabled(false);
        LinearLayout filters=new LinearLayout(this);strip.addView(filters);page.addView(strip,lp(-1,-2,8));
        String[] f={"全部","待处理","待核实","已核实","置顶","有火花"};
        for(int i=0;i<f.length;i++){
            final int k=i;TextView t=action(filters,f[k],v->{filter=k;refresh();});
            t.setTextColor(k==filter?PINK:DIM);t.setPadding(dp(9),0,dp(9),0);
            if(k==filter)t.setBackground(bg(SOFT,12));
        }
        LinearLayout choices=row(page,0);action(choices,"全选当前",v->{for(JSONObject c:visible())selected.add(c.optString("name"));renderContacts();});
        choices.addView(new View(this),lp(dp(15),1,0));action(choices,"清空选择",v->{selected.clear();renderContacts();});
        rows=col();page.addView(rows);watch(q,s->{search=s;renderContacts();});renderContacts();
    }
    List<JSONObject> visible(){
        List<JSONObject> result=new ArrayList<>();
        for(JSONObject c:b.contacts(b.id)){
            String n=c.optString("name");
            if(!n.toLowerCase(Locale.ROOT).contains(search.trim().toLowerCase(Locale.ROOT)))continue;
            if(filter>0&&filter<=3&&filter-1!=b.bucket(b.id,n)||filter==4&&!c.optBoolean("pin")||filter==5&&c.optInt("days")==0)continue;
            result.add(c);
        }
        return result;
    }
    void renderContacts(){
        rows.removeAllViews();List<JSONObject> entries=visible();
        if(entries.isEmpty())sub(rows,"没有匹配的会话。可添加好友或从私信同步。");
        for(JSONObject c:entries){
            String name=c.optString("name");int state=b.bucket(b.id,name);
            LinearLayout r=row(rows,7);r.setPadding(dp(5),dp(10),dp(8),dp(10));r.setBackground(bg(CARD,13));
            CheckBox check=new CheckBox(this);check.setContentDescription(name);check.setChecked(selected.contains(name));r.addView(check);
            check.setButtonTintList(android.content.res.ColorStateList.valueOf(check.isChecked()?PINK:DIM));
            LinearLayout center=col();r.addView(center);grow(center);
            txt(center,(c.optBoolean("pin")?"置顶  ":"")+name,16,WHITE,true,0);
            int days=c.optInt("days");
            txt(center,states[state]+(days>0?"   ·   "+days+" 天":"")+(c.optString("message").isEmpty()?"":"   ·   专属"),12,state==2?CYAN:DIM,false,4);
            center.setOnClickListener(v->check.toggle());action(r,"管理",v->contact(c));
            check.setOnCheckedChangeListener((v,on)->{
                if(on)selected.add(name);else selected.remove(name);
                check.setButtonTintList(android.content.res.ColorStateList.valueOf(on?PINK:DIM));count(entries);
            });
        }
        count(entries);
    }
    void count(List<JSONObject> entries){
        int hidden=selected.size();for(JSONObject c:entries)if(selected.contains(c.optString("name")))hidden--;
        selection.setText("已选 "+selected.size()+" 个会话"+(hidden>0?"，其中 "+hidden+" 个不在当前列表":""));
    }
    CheckBox check(LinearLayout x,String label,boolean on){
        CheckBox c=new CheckBox(this);c.setText(label);c.setChecked(on);c.setTextColor(WHITE);x.addView(c,lp(-1,dp(46),4));return c;
    }
    void contact(JSONObject old){
        boolean fresh=old==null;
        JSONObject c=fresh?new JSONObject():old;
        String name=c.optString("name");
        LinearLayout x=col();EditText n=field(x,"好友或群聊","完整会话标题",name,1);n.setEnabled(fresh);
        EditText msg=field(x,"专属文案","留空使用统一文案",c.optString("message"),2);
        action(x,"从模板填入",v->templates(msg));
        EditText days=field(x,"火花天数"+(c.optString("date").isEmpty()?"":"  ·  "+c.optString("date")),"按抖音显示填写",c.optInt("days")==0?"":""+c.optInt("days"),1);
        days.setInputType(android.text.InputType.TYPE_CLASS_NUMBER);
        CheckBox pin=check(x,"置顶会话",c.optBoolean("pin")),mute=check(x,"不计入每日提醒",c.optBoolean("mute"));
        AlertDialog d=sheet(fresh?"添加会话":"火花管理",x);
        btn(x,"保存",true,v->{
            String key=val(n);
            if(key.isEmpty()||val(msg).length()>250||!val(days).matches("[0-9]{0,5}")){toast("填写会话标题，文案最多 250 字，天数最多 5 位");return;}
            if(fresh&&Book.find(b.array("contacts-"+b.id),key)!=null){toast("已有该会话，请使用管理");return;}
            int value=val(days).isEmpty()?0:Integer.parseInt(val(days));
            b.replace("contacts-"+b.id,key,Book.obj("name",key,"message",val(msg),"days",value,"pin",pin.isChecked(),"mute",mute.isChecked(),
                "date",value==0?"":value==c.optInt("days")?c.optString("date"):ContactBook.date()));
            d.dismiss();filter=0;search="";refresh();
        });
        if(fresh)return;
        sub(x,ContactBook.today(b.p,b.id,name));
        sub(x,"近 14 天手动核实记录");
        Set<String> dates=b.p.getStringSet("dates-"+b.id+"-"+name,Collections.emptySet());
        Calendar date=Calendar.getInstance();date.add(Calendar.DATE,-13);
        for(int k=0;k<2;k++){
            LinearLayout week=row(x,5);
            for(int j=0;j<7;j++){
                String day=new java.text.SimpleDateFormat("yyyy-MM-dd",Locale.US).format(date.getTime());
                boolean done=dates.contains(day)||day.equals(ContactBook.date())&&b.bucket(b.id,name)==2;
                TextView cell=txt(week,day.substring(8),14,done?CYAN:DIM,done,0);cell.setGravity(Gravity.CENTER);cell.setMinHeight(dp(30));grow(cell);
                cell.setBackground(bg(done?0xff16433f:FIELD,6));date.add(Calendar.DATE,1);
            }
        }
        action(x,"标记今日已核实",v->confirm("已在抖音核实「"+name+"」？","确认后今天不再发送。","已核实",()->{
            ContactBook.record(b.p,b.id,name,"用户已核实完成");selected.remove(name);d.dismiss();refresh();
        }));
        action(x,"移除会话",v->confirm("移除会话？","同时移除专属文案。","移除",()->{
            b.replace("contacts-"+b.id,name,null);selected.remove(name);d.dismiss();refresh();
        }));
    }
    void templates(EditText target){
        LinearLayout x=col();JSONArray items=b.templates();
        AlertDialog d=sheet("文案模板",x);
        LinearLayout bar=row(x,0);
        btn(bar,"新建模板",false,v->editTemplate(null,d,target));
        btn(bar,"随机填入",false,v->{if(items.length()>0){target.setText(items.optJSONObject(new Random().nextInt(items.length())).optString("message"));d.dismiss();}});
        sub(x,"仅当前账号可用，点击文案填入。");
        for(int i=0;i<items.length();i++){
            JSONObject c=items.optJSONObject(i);
            LinearLayout r=row(x,10);r.setBackground(bg(FIELD,12));r.setPadding(dp(14),dp(13),dp(10),dp(13));
            LinearLayout preview=col();r.addView(preview);grow(preview);
            txt(preview,c.optString("name"),16,WHITE,true,0);
            sub(preview,c.optString("message")).setMaxLines(3);
            preview.setOnClickListener(v->{target.setText(c.optString("message"));d.dismiss();});
            action(r,"编辑",v->editTemplate(c,d,target));
        }
    }
    void editTemplate(JSONObject item,AlertDialog parent,EditText target){
        String old=item==null?"":item.optString("name");
        LinearLayout x=col();EditText n=field(x,"模板名称","例：周末",old,1);
        EditText m=field(x,"问候内容","写一句问候",item==null?"":item.optString("message"),4);
        TextView count=sub(x,m.length()+" / 250");watch(m,s->count.setText(s.length()+" / 250"));
        AlertDialog d=sheet(item==null?"新建模板":"编辑模板",x);
        Runnable finish=()->{d.dismiss();parent.dismiss();templates(target);};
        btn(x,"保存模板",true,v->{
            if(val(n).isEmpty()||val(m).isEmpty()||val(m).length()>250){toast("请填写模板名称及 250 字以内文案");return;}
            if(!old.equals(val(n))&&Book.find(b.templates(),val(n))!=null){toast("模板名称重复");return;}
            b.replace("templates-"+b.id,old,Book.obj("name",val(n),"message",val(m)));finish.run();
        });
        if(item!=null)action(x,"删除模板",v->confirm("删除模板？",old,"删除",()->{b.replace("templates-"+b.id,old,null);finish.run();}));
    }
    void batch(boolean send){
        Map<String,String> queue=new LinkedHashMap<>();
        StringBuilder preview=new StringBuilder("账号  "+b.name(b.id)+"  @"+b.str(b.id+"handle")+"\n");
        for(JSONObject c:b.contacts(b.id)){
            String n=c.optString("name");if(!selected.contains(n)||send&&b.bucket(b.id,n)!=0)continue;
            String text=c.optString("message").trim();if(text.isEmpty())text=val(shared);
            if(send&&(text.isEmpty()||text.length()>250)){toast("请为「"+n+"」填写 250 字内文案");return;}
            queue.put(n,text);preview.append("\n").append(n).append(send?"\n"+text+"\n":"");
        }
        if(queue.isEmpty()){toast("请选择会话，已发送或待核实的会话会跳过");return;}
        preview.append("\n返回本工具可停止任务。");
        confirm((send?"确认发送":"预检会话")+" · "+queue.size()+" 个",preview.toString(),send?"确认发送":"检查",()->launch(send?Action.SEND:Action.CHECK,queue));
    }
    void syncPreview(){
        String key="sync-"+b.id;
        JSONArray list=b.array(key);if(list.length()==0)return;
        LinearLayout x=col();sub(x,"核对标题及天数后勾选。重复导入保留已有文案。");
        EditText query=field(x,"搜索","筛选会话标题","",1);
        List<CheckBox> boxes=new ArrayList<>();
        for(int k=0;k<list.length();k++){
            JSONObject c=list.optJSONObject(k);String n=c.optString("name");
            boxes.add(check(x,n+(c.optInt("days")>0?" · "+c.optInt("days")+" 天":"")+(Book.find(b.array("contacts-"+b.id),n)!=null?" · 已保存":""),false));
        }
        AlertDialog d=sheet("同步好友 · "+b.name(b.id),x);
        d.setOnDismissListener(v->b.save(key,""));
        watch(query,q->{for(CheckBox box:boxes)box.setVisibility(box.getText().toString().contains(q.trim())?View.VISIBLE:View.GONE);});
        action(x,"全选当前结果",v->{for(CheckBox box:boxes)if(box.getVisibility()==View.VISIBLE)box.setChecked(true);});
        btn(x,"导入勾选的会话",true,v->{
            JSONArray existing=b.array("contacts-"+b.id);int total=0;
            for(int i=0;i<boxes.size();i++)if(boxes.get(i).isChecked()){
                JSONObject entry=list.optJSONObject(i);String name=entry.optString("name");
                JSONObject old=Book.find(existing,name);
                if(old==null){old=Book.obj("name",name,"message","");existing.put(old);}
                if(entry.optInt("days")>0)try{old.put("days",entry.optInt("days")).put("date",ContactBook.date());}catch(JSONException ignored){}
                total++;
            }
            b.save("contacts-"+b.id,existing);d.dismiss();toast("已合并 "+total+" 个会话");filter=0;search="";show(2);
        });
    }

    void publishPage(){show(3);scroll.post(()->scroll.fullScroll(View.FOCUS_DOWN));}
    void works(){
        LinearLayout x=card(page);title(x,"保存作品");
        EditText source=field(x,"作品链接或分享文案","粘贴链接，或从抖音分享至此",link,3);
        watch(source,s->link=s);
        btn(x,"在抖音保存到相册",true,v->launch(Action.SAVE,null));
        sub(x,"仅支持作者允许保存的作品。");
        if(!last.isEmpty())sub(x,last);
        LinearLayout y=card(page);title(y,"发布视频");
        sub(y,"请先在抖音确认当前账号。封面、可见范围和最终发布在抖音完成。");
        btn(y,video==null?"从手机选择视频":"重新选择 · "+videoName,false,v->{
            Intent pick=new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("video/*");
            try{startActivityForResult(pick,12);}catch(ActivityNotFoundException e){toast("未找到文件选择器");}
        });
        String key=b.id+"caption";
        EditText caption=field(y,"发布文案","自动保存为本机草稿",b.str(key),3);watch(caption,s->b.save(key,s));
        LinearLayout r=row(y,12);
        btn(r,"复制文案",false,v->{getSystemService(ClipboardManager.class).setPrimaryClip(ClipData.newPlainText("发布文案",val(caption)));toast("已复制");});
        btn(r,"交给抖音",true,v->{
            if(video==null){toast("请先选择视频");return;}
            Intent share=new Intent(Intent.ACTION_SEND).setPackage(DOUYIN).setType("video/*").putExtra(Intent.EXTRA_STREAM,video)
                .putExtra(Intent.EXTRA_TEXT,val(caption)).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);
            share.setClipData(ClipData.newUri(getContentResolver(),"视频",video));
            try{startActivity(share);}catch(RuntimeException e){toast("当前抖音不支持接收视频，请在抖音内选择该作品");openApp();}
        });
    }
    @Override protected void onActivityResult(int req,int code,Intent data){
        super.onActivityResult(req,code,data);
        if(req==19 && code==RESULT_OK && data!=null && data.getData()!=null && "content".equals(data.getData().getScheme()))
            Updates.export(this,data.getData());
        if(req==12&&code==RESULT_OK&&data!=null&&data.getData()!=null&&"content".equals(data.getData().getScheme())){
            video=data.getData();videoName="已选视频";
            try(android.database.Cursor c=getContentResolver().query(video,new String[]{"_display_name"},null,null,null)){
                if(c!=null&&c.moveToFirst())videoName=shortName(c.getString(0));
            }catch(RuntimeException ignored){}
            publishPage();
        }
    }
    void settings(){
        LinearLayout x=card(page);title(x,"抖音操作权限");
        sub(x,service()==null?"尚未开启。切换、同步、预检、发送及保存作品需要无障碍服务。":"已连接 · 仅在你发起任务时操作抖音。");
        btn(x,"系统无障碍设置",false,v->startActivity(new Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)));
        LinearLayout y=card(page);title(y,"每日火花提醒");
        CheckBox enabled=check(y,"提醒待处理及待核实会话",b.p.getBoolean("notify",false));
        enabled.setOnCheckedChangeListener((view,on)->{
            if(on && Build.VERSION.SDK_INT>=33 && checkSelfPermission("android.permission.POST_NOTIFICATIONS")!=PackageManager.PERMISSION_GRANTED){
                view.setChecked(false);requestPermissions(new String[]{"android.permission.POST_NOTIFICATIONS"},8);return;
            }
            b.p.edit().putBoolean("notify",on).apply();Reminder.schedule(this);Reminder.notifyDue(this);
        });
        int mins=b.p.getInt("minutes",1200);
        action(y,String.format(Locale.CHINA,"提醒时间     %02d:%02d    ›",mins/60,mins%60),v->new TimePickerDialog(this,(a,h,m)->{
            b.p.edit().putInt("minutes",60*h+m).apply();Reminder.schedule(this);refresh();
        },mins/60,mins%60,true).show());
        sub(y,"每天至多一次，不自动发送。省电模式可能延迟通知。");
        if(!getSystemService(NotificationManager.class).areNotificationsEnabled())
            action(y,"打开系统通知设置",v->startActivity(new Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE,getPackageName())));
        LinearLayout z=card(page);title(z,"douyinswitch   v"+Updates.VERSION);
        check(z,"启动时检查安卓更新",b.p.getBoolean("updates",true)).setOnCheckedChangeListener((v,on)->b.p.edit().putBoolean("updates",on).apply());
        btn(z,"检查 GitHub 更新",false,v->Updates.check(this,true));
        sub(z,"仅检查 Android 安装包。账号登录由抖音管理，配置与文案保存在本机。");
    }
    @Override public void onRequestPermissionsResult(int req,String[] names,int[] grants){
        super.onRequestPermissionsResult(req,names,grants);
        if(req==8){
            b.p.edit().putBoolean("notify",grants.length>0&&grants[0]==PackageManager.PERMISSION_GRANTED).apply();
            Reminder.schedule(this);refresh();
        }
    }

    private static Uri parseLink(String raw) {
        Matcher candidates = Pattern.compile("https://[^\\s<>，。；、！）】]+", Pattern.CASE_INSENSITIVE).matcher(raw);
        while (candidates.find()) {
            Uri uri = Uri.parse(candidates.group().replaceFirst("[)!,.'\"?]+$", ""));
            String host = uri.getHost(), path = uri.getPath();
            if (uri.getPort() != -1 && uri.getPort() != 443 || uri.getUserInfo() != null || path == null) continue;
            if ("v.douyin.com".equalsIgnoreCase(host) || (("www.douyin.com".equalsIgnoreCase(host) || "douyin.com".equalsIgnoreCase(host)) &&
                path.matches("/(video|note)/[0-9]+/?"))) return uri;
        }
        return null;
    }
}
