package com.douyinswitch.app;

import android.accessibilityservice.AccessibilityService;
import android.graphics.Rect;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.view.accessibility.AccessibilityEvent;
import android.view.accessibility.AccessibilityNodeInfo;
import android.widget.Toast;
import java.util.ArrayList;
import java.util.LinkedHashSet;
import java.util.List;

public final class DouyinService extends AccessibilityService {
    enum Action { PROFILE, SYNC, SWITCH, CHECK, SEND, SAVE }
    private enum Step { START, RETURN, PROFILE, MENU, SETTINGS, PICK_ACCOUNT, VERIFY_SWITCH, MESSAGES, CONVERSATION, SUBMIT, SHARE, SAVE_RESULT, SEND_RESULT }
    static DouyinService connected;
    private final Handler handler = new Handler(Looper.getMainLooper());
    private final Runnable tick = this::advance;
    private Action action;
    private Step step;
    private String account, accountId, friend, message;
    private long deadline;
    private int accountSlot;

    @Override protected void onServiceConnected() { connected = this; }
    @Override public void onInterrupt() { if (action != null) cancel("操作已中断。"); }
    @Override public void onDestroy() {
        handler.removeCallbacks(tick);
        if (connected == this) connected = null;
        super.onDestroy();
    }

    private final java.util.LinkedHashMap<String,String> queue=new java.util.LinkedHashMap<>();
    private int completed,total;
    private boolean armed;
    private long scanAfter,finishScan;
    private final java.util.LinkedHashMap<String,Integer> scanned=new java.util.LinkedHashMap<>();
    private final java.util.Set<String> excluded=new LinkedHashSet<>();
    boolean busy(){return action!=null;}
    boolean runTask(Action request,Book b,java.util.Map<String,String> items){
        if(busy())return false;
        queue.clear();
        if(items!=null)queue.putAll(items);
        scanned.clear();excluded.clear();finishScan=0;
        total=queue.size();completed=0;armed=false;
        String first=total==0?"":queue.keySet().iterator().next();
        String body=total==0?"":queue.remove(first);
        return begin(request,b.str(b.id+"account"),b.str(b.id+"handle"),first,body,b.id);
    }
    private boolean begin(Action request, String name, String id, String contact, String text, int slot) {
        if (action != null) return false;
        action = request;
        accountSlot = slot;
        account = name;
        accountId = id;
        friend = contact;
        message = text;
        step = Step.START;
        deadline = SystemClock.elapsedRealtime() + 27000;
        getSharedPreferences(MainActivity.STORE, MODE_PRIVATE).edit().putString("result", "正在处理…").apply();
        handler.postDelayed(tick, request == Action.SAVE ? 2000 : 650);
        return true;
    }

    void cancel(String result) {
        if(action==null)return;
        String operation = new String[]{"识别账号","同步好友","账号切换","检查会话","续火花","保存作品"}[action.ordinal()];
        boolean send=action==Action.SEND;
        action = null;
        handler.removeCallbacks(tick);
        android.content.SharedPreferences preferences = getSharedPreferences(MainActivity.STORE, MODE_PRIVATE);
        if(step==Step.SAVE_RESULT && result.equals("作品已保存到相册。")){
            String key="downloads-"+ContactBook.date();
            preferences.edit().putInt(key,preferences.getInt(key,0)+1).apply();
        }
        if(send && armed)ContactBook.record(preferences,accountSlot,friend,"待核实 · "+result);
        if(total>0)result="已处理 "+completed+"/"+total+" · "+friend+" · "+result;
        queue.clear();armed=false;
        String history = preferences.getString("history", "");
        String entry = new java.text.SimpleDateFormat("MM-dd HH:mm:ss", java.util.Locale.getDefault()).format(new java.util.Date()) +
            "  " + operation + "\n" + result + "\n\n";
        preferences.edit().putString("result", result).putString("history", entry + history.substring(0, Math.min(history.length(), 12000))).apply();
        Toast.makeText(this, result, Toast.LENGTH_LONG).show();
    }

    private void next(String result){
        completed++;
        if(action==Action.SEND){
            ContactBook.record(getSharedPreferences(MainActivity.STORE,MODE_PRIVATE),accountSlot,friend,"发送已触发，待核实");
            armed=false;
        }
        if(queue.isEmpty()){cancel(result);return;}
        android.content.SharedPreferences log=getSharedPreferences(MainActivity.STORE,MODE_PRIVATE);
        String prev=log.getString("history","");
        log.edit().putString("history",ContactBook.date()+"  "+friend+" · "+result+"\n\n"+prev.substring(0,Math.min(prev.length(),12000))).apply();
        if(!performGlobalAction(GLOBAL_ACTION_BACK)){cancel("无法返回消息列表，已停止");return;}
        step=Step.RETURN;
        deadline=SystemClock.elapsedRealtime()+27000;
    }

    private static String label(AccessibilityNodeInfo n){
        CharSequence t=n.getText();
        if(t==null||t.length()==0)t=n.getContentDescription();
        return t==null?"":t.toString().trim();
    }
    private static boolean own(List<AccessibilityNodeInfo> nodes){
        return has(nodes,"编辑资料","编辑个人资料","编辑主页");
    }
    private void identify(List<AccessibilityNodeInfo> nodes){
        if(!own(nodes)){click(nodes,"我");return;}
        java.util.Set<String> ids=new LinkedHashSet<>();
        String name="";
        for(AccessibilityNodeInfo n:nodes){
            String t=label(n),key=n.getViewIdResourceName();
            if(t.matches("抖音号\\s*[:：]\\s*\\S{1,64}"))ids.add(t.replaceFirst("^抖音号\\s*[:：]\\s*",""));
            if(t.matches("昵称[:：].{1,40}"))name=t.substring(3).trim();
            else if(key!=null && key.contains("nickname") && t.length()<=40)name=t;
        }
        if(ids.size()==1){
            String id=ids.iterator().next();
            getSharedPreferences(MainActivity.STORE,MODE_PRIVATE).edit()
                .putString("profile-preview",Book.obj("name",name,"id",id).toString()).apply();
            cancel("已读取本人主页，请返回工具确认。");
        }
    }
    private void scan(AccessibilityNodeInfo root,List<AccessibilityNodeInfo> nodes){
        if(SystemClock.elapsedRealtime()<scanAfter || !has(nodes,"消息","私信","消息列表"))return;
        Rect frame=new Rect();root.getBoundsInScreen(frame);
        if(finishScan==0){
            finishScan=SystemClock.elapsedRealtime()+8000;
            deadline=finishScan+5000;
            Toast.makeText(this,"8 秒内可手动滚动私信列表，随后返回工具勾选。",Toast.LENGTH_LONG).show();
        }
        org.json.JSONArray found=new org.json.JSONArray();
        java.util.Set<String> names=new LinkedHashSet<>(),duplicates=new LinkedHashSet<>();
        for(AccessibilityNodeInfo n:nodes){
            if(!n.isClickable() || n.getChildCount()==0)continue;
            Rect row=new Rect();n.getBoundsInScreen(row);
            float height=row.height()/getResources().getDisplayMetrics().density;
            if(height<45 || height>130 || row.width()<frame.width()*.58 || row.bottom>frame.bottom-30)continue;
            List<AccessibilityNodeInfo> parts=new ArrayList<>();collect(n,parts);
            String name="";int days=0;
            for(AccessibilityNodeInfo part:parts){
                String t=label(part);
                if(t.matches("(🔥|火花|连续火花)\\s*[0-9]{1,5}\\s*天")){days=Integer.parseInt(t.replaceAll("[^0-9]",""));continue;}
                Rect pos=new Rect();part.getBoundsInScreen(pos);
                if(part==n || part.getChildCount()>0 || part.getText()==null || pos.top>row.top+row.height()*.50 ||
                    pos.left>row.left+row.width()*.75 || t.length()>60 || t.isEmpty() || t.contains("\n") ||
                    t.matches("消息|朋友|互动消息|陌生人消息|系统通知|新朋友|搜索|粉丝|赞和收藏|评论和@|[0-9]+:[0-9]+"))continue;
                if(name.isEmpty())name=t;
            }
            if(!name.isEmpty()){
                if(!names.add(name))duplicates.add(name);
                else if(!excluded.contains(name) && (days>0 || !scanned.containsKey(name)))scanned.put(name,days);
            }
        }
        excluded.addAll(duplicates);
        for(String duplicate:excluded)scanned.remove(duplicate);
        if(SystemClock.elapsedRealtime()<finishScan)return;
        for(String name:scanned.keySet())found.put(Book.obj("name",name,"days",scanned.get(name)));
        if(found.length()==0){cancel("未识别到可见会话，可手动添加。");return;}
        getSharedPreferences(MainActivity.STORE,MODE_PRIVATE).edit().putString("sync-"+accountSlot,found.toString()).apply();
        cancel("识别到 "+found.length()+" 个会话，返回工具确认导入。");
    }

    @Override public void onAccessibilityEvent(AccessibilityEvent event) {
        if (action == null || event.getEventType() != AccessibilityEvent.TYPE_NOTIFICATION_STATE_CHANGED ||
            !MainActivity.DOUYIN.contentEquals(event.getPackageName() == null ? "" : event.getPackageName())) return;
        for (CharSequence item : event.getText()) {
            if (item == null) continue;
            String text = item.toString();
            if (step == Step.SAVE_RESULT && (text.contains("保存成功") || text.contains("已保存到相册"))) {
                cancel("作品已保存到相册。" ); return;
            }
            if (text.contains("验证") || text.contains("操作频繁") || text.contains("发送失败") || text.contains("保存失败")) {
                cancel("抖音提示：" + text); return;
            }
        }
    }

    private void advance() {
        if (action == null) return;
        if (SystemClock.elapsedRealtime() > deadline) {
            if (step == Step.SAVE_RESULT) cancel("已触发保存，抖音未返回成功提示，请检查相册。" );
            else if (step == Step.SEND_RESULT) cancel("已触发发送，结果未知，请在会话里核对。" );
            else cancel("未能核对抖音页面（" + step.name() + "）。请检查抖音界面或登录状态后重试。" );
            return;
        }
        AccessibilityNodeInfo root = getRootInActiveWindow();
        if (root != null && MainActivity.DOUYIN.contentEquals(root.getPackageName() == null ? "" : root.getPackageName())) {
            List<AccessibilityNodeInfo> nodes = new ArrayList<>();
            collect(root, nodes);
            try {
                if (has(nodes, "请完成安全验证", "安全验证", "操作过于频繁", "短信验证")) { cancel("抖音要求验证或限制操作，请检查当前页面。"); return; }
                if(action==Action.PROFILE)identify(nodes);
                else if (action == Action.SAVE) saveWork(nodes);
                else if (action == Action.SWITCH) switchAccount(nodes);
                else chat(root, nodes);
            } catch (RuntimeException failure) { cancel("抖音页面已变化，任务已停止。"); return; }
        }
        if (action != null) handler.postDelayed(tick,600);
    }

    private void switchAccount(List<AccessibilityNodeInfo> nodes) {
        switch (step) {
            case START:
                if (canSeeAccount(nodes)) { cancel("当前已是目标账号。"); return; }
                if (has(nodes, "切换账号") && has(nodes, "添加账号", "添加或注册账号")) { step = Step.PICK_ACCOUNT; return; }
                if (click(nodes, "我")) step = Step.PROFILE;
                break;
            case PROFILE:
                if (canSeeAccount(nodes)) { cancel("当前已是目标账号。"); return; }
                if (click(nodes, "更多", "菜单", "侧边栏", "设置和隐私")) step = Step.MENU;
                break;
            case MENU:
                if (click(nodes, "切换账号")) step = Step.PICK_ACCOUNT;
                else if (click(nodes, "设置")) step = Step.SETTINGS;
                break;
            case SETTINGS:
                if (click(nodes, "切换账号")) step = Step.PICK_ACCOUNT;
                break;
            case PICK_ACCOUNT:
                if (has(nodes, "切换账号") && click(nodes, account)) step = Step.VERIFY_SWITCH;
                break;
            case VERIFY_SWITCH:
                if (canSeeAccount(nodes)) { cancel("已切换并核对抖音号。" ); return; }
                click(nodes, "我");
                break;
            default: break;
        }
    }

    private void chat(AccessibilityNodeInfo root, List<AccessibilityNodeInfo> nodes) {
        switch (step) {
            case START:
                if (canSeeAccount(nodes)) { step = Step.PROFILE; return; }
                click(nodes, "我");
                if (has(nodes, "切换账号") && !has(nodes, "我")) cancel("请先返回抖音主页，并切到要发送的账号。");
                break;
            case PROFILE:
                if (canSeeAccount(nodes) && click(nodes, "消息")) {step=Step.MESSAGES;scanAfter=SystemClock.elapsedRealtime()+1500;}
                break;
            case RETURN:
                if(has(nodes,"消息") && has(nodes,"我") && click(nodes,"我")){
                    friend=queue.keySet().iterator().next();message=queue.remove(friend);
                    step=Step.PROFILE;
                }
                break;
            case MESSAGES:
                if(action==Action.SYNC){scan(root,nodes);return;}
                if(SystemClock.elapsedRealtime()>=scanAfter && has(nodes,"消息") && click(nodes,friend))step=Step.CONVERSATION;
                break;
            case CONVERSATION:
                if (!inChatHeader(root, nodes)) break;
                AccessibilityNodeInfo edit = composer(nodes, root);
                if (edit == null) break;
                if (nonemptyDraft(edit)) { cancel("会话中有草稿，请先处理草稿。"); return; }
                if (action == Action.CHECK) { next("账号和会话已核对，输入框可用。"); return; }
                if(new Book(getSharedPreferences(MainActivity.STORE,MODE_PRIVATE)).bucket(accountSlot,friend)!=0){
                    cancel("今日已处理该会话");return;
                }
                Bundle text = new Bundle();
                text.putCharSequence(AccessibilityNodeInfo.ACTION_ARGUMENT_SET_TEXT_CHARSEQUENCE, message);
                if (edit.performAction(AccessibilityNodeInfo.ACTION_SET_TEXT, text)) step = Step.SUBMIT;
                break;
            case SUBMIT:
                if (!inChatHeader(root, nodes)) { cancel("会话发生变化，未触发发送。"); return; }
                AccessibilityNodeInfo verify = composer(nodes, root);
                if (verify == null || verify.getText() == null || !message.contentEquals(verify.getText())) break;
                if(!armed){
                    Book book=new Book(getSharedPreferences(MainActivity.STORE,MODE_PRIVATE));
                    if(book.bucket(accountSlot,friend)!=0){cancel("今日已处理此会话");return;}
                    if(!book.p.edit().putString("daily-"+accountSlot+"-"+friend,ContactBook.date()+"\n待核实").commit()){
                        cancel("无法保存待核实记录，未发送");return;
                    }
                    armed=true;
                }
                if (click(nodes, "发送")) { step = Step.SEND_RESULT; deadline = SystemClock.elapsedRealtime() + 5000; }
                break;
            case SEND_RESULT:
                AccessibilityNodeInfo after = composer(nodes, root);
                if (inChatHeader(root, nodes) && after != null && !nonemptyDraft(after)) next("发送已触发，请在抖音核对消息和火花。" );
                break;
            default: break;
        }
    }

    private void saveWork(List<AccessibilityNodeInfo> nodes) {
        if (step == Step.START && click(nodes, "分享")) step = Step.SHARE;
        else if (step == Step.SHARE) {
            if (click(nodes, "保存本地", "保存视频", "保存至相册")) {
                step = Step.SAVE_RESULT;
                deadline = SystemClock.elapsedRealtime() + 10000;
            } else if (has(nodes, "作者已关闭下载", "作者不允许下载")) cancel("这条作品未开放保存。" );
        } else if (step == Step.SAVE_RESULT && has(nodes, "保存成功", "已保存到相册")) cancel("作品已保存到相册。" );
    }

    private boolean canSeeAccount(List<AccessibilityNodeInfo> nodes) {
        if (accountId.isEmpty() || !own(nodes)) return false;
        String id = accountId.replaceFirst("^@", "");
        for (AccessibilityNodeInfo node : nodes) {
            String text = (node.getText() == null ? "" : node.getText().toString()).trim();
            String description = (node.getContentDescription() == null ? "" : node.getContentDescription().toString()).trim();
            for (String label : new String[] { text, description })
                if (label.matches("抖音号\\s*[：:]\\s*" + java.util.regex.Pattern.quote(id))) {
                    getSharedPreferences(MainActivity.STORE,MODE_PRIVATE).edit().putString(accountSlot+"verified",ContactBook.date()).apply();
                    return true;
                }
        }
        return false;
    }

    private boolean inChatHeader(AccessibilityNodeInfo root, List<AccessibilityNodeInfo> nodes) {
        Rect frame = new Rect();
        root.getBoundsInScreen(frame);
        int matches = 0;
        for (AccessibilityNodeInfo node : nodes) {
            if (!matches(node, friend)) continue;
            Rect bounds = new Rect();
            node.getBoundsInScreen(bounds);
            if (!bounds.isEmpty() && bounds.top >= frame.top && bounds.top < frame.top + frame.height() / 5) matches++;
        }
        return matches == 1;
    }

    private static AccessibilityNodeInfo composer(List<AccessibilityNodeInfo> nodes, AccessibilityNodeInfo root) {
        Rect frame = new Rect(); root.getBoundsInScreen(frame);
        AccessibilityNodeInfo match = null;
        for (AccessibilityNodeInfo node : nodes) {
            if (!node.isEditable() || !node.isEnabled()) continue;
            Rect bounds = new Rect(); node.getBoundsInScreen(bounds);
            if (bounds.isEmpty() || bounds.top < frame.top + frame.height() / 2) continue;
            if (match != null) return null;
            match = node;
        }
        return match;
    }
    private static boolean nonemptyDraft(AccessibilityNodeInfo edit) {
        return !edit.isShowingHintText() && edit.getText() != null && !edit.getText().toString().trim().isEmpty();
    }

    private static void collect(AccessibilityNodeInfo node, List<AccessibilityNodeInfo> output) {
        if (output.size() >= 1800) return;
        if (node.isVisibleToUser()) output.add(node);
        for (int i = 0; i < node.getChildCount(); i++) {
            AccessibilityNodeInfo child = node.getChild(i);
            if (child != null) collect(child, output);
        }
    }
    private static boolean matches(AccessibilityNodeInfo node, String expected) {
        return expected.length() > 0 && (expected.contentEquals(node.getText() == null ? "" : node.getText()) ||
            expected.contentEquals(node.getContentDescription() == null ? "" : node.getContentDescription()));
    }
    private static boolean has(List<AccessibilityNodeInfo> nodes, String... labels) {
        for (String label : labels) for (AccessibilityNodeInfo node : nodes) if (matches(node, label)) return true;
        return false;
    }
    private static boolean click(List<AccessibilityNodeInfo> nodes, String... labels) {
        LinkedHashSet<AccessibilityNodeInfo> candidates = new LinkedHashSet<>();
        for (String label : labels) for (AccessibilityNodeInfo node : nodes) {
            if (!matches(node, label)) continue;
            AccessibilityNodeInfo clickable = node;
            for (int up = 0; clickable != null && up < 3; up++, clickable = clickable.getParent()) {
                if (clickable.isClickable() && clickable.isEnabled()) { candidates.add(clickable); break; }
            }
        }
        return candidates.size() == 1 && candidates.iterator().next().performAction(AccessibilityNodeInfo.ACTION_CLICK);
    }
}
