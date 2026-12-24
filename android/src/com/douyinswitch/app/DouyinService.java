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
    enum Action { SWITCH, CHECK, SEND, SAVE }
    private enum Step { START, PROFILE, MENU, SETTINGS, PICK_ACCOUNT, VERIFY_SWITCH, MESSAGES, CONVERSATION, SUBMIT, SHARE, SAVE_RESULT, SEND_RESULT }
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

    boolean begin(Action request, String name, String id, String contact, String text, int slot) {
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
        String operation = action == null ? "任务" : action.name();
        action = null;
        handler.removeCallbacks(tick);
        android.content.SharedPreferences preferences = getSharedPreferences(MainActivity.STORE, MODE_PRIVATE);
        if ("SEND".equals(operation)) ContactBook.record(preferences, accountSlot, friend, result);
        String history = preferences.getString("history", "");
        String entry = new java.text.SimpleDateFormat("MM-dd HH:mm:ss", java.util.Locale.getDefault()).format(new java.util.Date()) +
            "  " + operation + "\n" + result + "\n\n";
        preferences.edit().putString("result", result).putString("history", entry + history.substring(0, Math.min(history.length(), 12000))).apply();
        Toast.makeText(this, result, Toast.LENGTH_LONG).show();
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
                if (action == Action.SAVE) saveWork(nodes);
                else if (action == Action.SWITCH) switchAccount(nodes);
                else chat(root, nodes);
            } catch (RuntimeException failure) { cancel("抖音页面已变化，任务已停止。"); return; }
        }
        if (action != null) handler.postDelayed(tick, 600);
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
                if (canSeeAccount(nodes) && click(nodes, "消息")) step = Step.MESSAGES;
                break;
            case MESSAGES:
                if (click(nodes, friend)) step = Step.CONVERSATION;
                break;
            case CONVERSATION:
                if (!inChatHeader(root, nodes)) break;
                AccessibilityNodeInfo edit = composer(nodes, root);
                if (edit == null) break;
                if (nonemptyDraft(edit)) { cancel("会话中有草稿，请先处理草稿。"); return; }
                if (action == Action.CHECK) { cancel("账号和会话已核对，输入框可用。"); return; }
                Bundle text = new Bundle();
                text.putCharSequence(AccessibilityNodeInfo.ACTION_ARGUMENT_SET_TEXT_CHARSEQUENCE, message);
                if (edit.performAction(AccessibilityNodeInfo.ACTION_SET_TEXT, text)) step = Step.SUBMIT;
                break;
            case SUBMIT:
                if (!inChatHeader(root, nodes)) { cancel("会话发生变化，未触发发送。"); return; }
                AccessibilityNodeInfo verify = composer(nodes, root);
                if (verify == null || verify.getText() == null || !message.contentEquals(verify.getText())) break;
                if (click(nodes, "发送")) { step = Step.SEND_RESULT; deadline = SystemClock.elapsedRealtime() + 5000; }
                break;
            case SEND_RESULT:
                AccessibilityNodeInfo after = composer(nodes, root);
                if (inChatHeader(root, nodes) && after != null && !nonemptyDraft(after)) cancel("发送已触发，请在抖音核对消息和火花。" );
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
        if (accountId.isEmpty()) return false;
        String id = accountId.replaceFirst("^@", "");
        for (AccessibilityNodeInfo node : nodes) {
            String text = (node.getText() == null ? "" : node.getText().toString()).trim();
            String description = (node.getContentDescription() == null ? "" : node.getContentDescription().toString()).trim();
            for (String label : new String[] { text, description })
                if (label.matches("抖音号\\s*[：:]\\s*" + java.util.regex.Pattern.quote(id))) return true;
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
