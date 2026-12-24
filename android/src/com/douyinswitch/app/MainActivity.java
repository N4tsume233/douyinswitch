package com.douyinswitch.app;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.res.ColorStateList;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.net.Uri;
import android.os.Bundle;
import android.provider.Settings;
import android.view.View;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.TextView;
import java.util.regex.Matcher;
import java.util.regex.Pattern;
import org.json.JSONArray;
import org.json.JSONObject;
import org.json.JSONException;

public final class MainActivity extends Activity {
    static final String DOUYIN = "com.ss.android.ugc.aweme";
    static final String STORE = "douyinswitch";
    private static final int CANVAS = 0xff19151d, INK = 0xfff8edf3, MUTED = 0xffbdb0c0;
    private static final int ACCENT = 0xfff4a3bf, TINT = 0xff412c3b, LINE = 0xff4b3d4d;
    private EditText account, handle, friend, message, link;
    private TextView status;
    private Button permission;
    private final Button[] slots = new Button[2];
    private SharedPreferences preferences;
    private int previousSlot = -1;

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        preferences = getSharedPreferences(STORE, MODE_PRIVATE);
        getWindow().setStatusBarColor(CANVAS);
        getWindow().setNavigationBarColor(CANVAS);
        getWindow().getDecorView().setSystemUiVisibility(0);
        ScrollView scroll = new ScrollView(this);
        scroll.setFillViewport(true);
        scroll.setBackgroundColor(CANVAS);
        LinearLayout layout = new LinearLayout(this);
        layout.setPadding(dp(20), dp(24), dp(20), dp(28));
        layout.setOrientation(LinearLayout.VERTICAL);
        scroll.addView(layout);
        setContentView(scroll);

        label(layout, "douyinswitch", 28, true);
        label(layout, "先在抖音登录要使用的账号。", 14, false).setTextColor(MUTED);
        status = label(layout, "", 14, false);
        status.setPadding(dp(13), dp(12), dp(13), dp(12));
        status.setBackground(shape(TINT, 10, 0));
        status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        permission = button(layout, "开启抖音操作权限", false, v -> startActivity(new Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)));

        LinearLayout accounts = card(layout, "账号切换");
        LinearLayout row = new LinearLayout(this);
        accounts.addView(row, new LinearLayout.LayoutParams(-1, -2));
        slots[0] = rowButton(row, "账号 A", true, v -> selectSlot(0));
        slots[1] = rowButton(row, "账号 B", false, v -> selectSlot(1));
        account = field(accounts, "账号名称", "与抖音切换列表一致");
        handle = field(accounts, "抖音号", "用于核对当前账号");
        button(accounts, "切换到所选账号", true, v -> start(DouyinService.Action.SWITCH));

        LinearLayout spark = card(layout, "续火花");
        friend = field(spark, "好友会话", "完整昵称或备注");
        message = field(spark, "发送文案", "输入要发送的消息");
        LinearLayout contactActions = new LinearLayout(this);
        spark.addView(contactActions, new LinearLayout.LayoutParams(-1, -2));
        rowButton(contactActions, "选择好友 / 今日记录", false, v -> showContacts());
        rowButton(contactActions, "保存好友文案", false, v -> storeContact());
        LinearLayout sparkActions = new LinearLayout(this);
        spark.addView(sparkActions, new LinearLayout.LayoutParams(-1, -2));
        rowButton(sparkActions, "检查会话", false, v -> start(DouyinService.Action.CHECK));
        rowButton(sparkActions, "一键续火花", true, v -> start(DouyinService.Action.SEND));
        button(spark, "标记今日已核实", false, v -> {
            String name = value(friend);
            if (name.isEmpty()) { status.setText("请先选择好友。"); return; }
            final int slotId = previousSlot;
            new AlertDialog.Builder(this).setTitle("标记今日记录").setMessage("已在抖音核对「" + name + "」今天的火花状态？")
                .setNegativeButton("取消", null).setPositiveButton("已核实", (dialog, which) -> {
                    ContactBook.record(preferences, slotId, name, "用户已核实完成");
                    status.setText(name + " · " + ContactBook.today(preferences, slotId, name));
                }).show();
        });

        LinearLayout downloads = card(layout, "作品下载");
        link = field(downloads, "作品链接", "粘贴单条作品链接或分享文案");
        button(downloads, "在抖音保存作品", false, v -> start(DouyinService.Action.SAVE));
        button(layout, "查看操作记录", false, v -> {
            TextView history = new TextView(this);
            history.setPadding(dp(18), dp(12), dp(18), dp(12));
            history.setTextColor(INK);
            history.setText(preferences.getString("history", "还没有操作记录。"));
            ScrollView historyScroll = new ScrollView(this);
            historyScroll.addView(history);
            new AlertDialog.Builder(this).setTitle("操作记录").setView(historyScroll).setPositiveButton("关闭", null).show();
        });
        int last = state == null ? preferences.getInt("lastSlot", 0) : state.getInt("slot", 0);
        showSlot(last == 1 ? 1 : 0);
        acceptShare(getIntent());
    }

    @Override protected void onNewIntent(Intent intent) { super.onNewIntent(intent); acceptShare(intent); }
    @Override protected void onResume() {
        super.onResume();
        boolean enabled = DouyinService.connected != null;
        if (status != null) status.setText(preferences.getString("result", enabled ? "请选择账号或操作。" : "请先启用抖音操作权限。"));
        if (permission != null) permission.setVisibility(enabled ? View.GONE : View.VISIBLE);
    }
    @Override protected void onPause() { if (preferences != null) save(); super.onPause(); }
    @Override protected void onSaveInstanceState(Bundle state) { state.putInt("slot", previousSlot); super.onSaveInstanceState(state); }

    private void acceptShare(Intent intent) {
        if (Intent.ACTION_SEND.equals(intent.getAction()) && link != null) {
            String shared = intent.getStringExtra(Intent.EXTRA_TEXT);
            if (shared != null) link.setText(shared);
        }
    }
    private int dp(int value) { return Math.round(getResources().getDisplayMetrics().density * value); }
    private TextView label(LinearLayout parent, String text, int size, boolean bold) {
        TextView value = new TextView(this);
        value.setTextSize(size);
        value.setText(text);
        value.setTextColor(INK);
        if (bold) value.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        value.setPadding(0, dp(3), 0, dp(6));
        parent.addView(value, new LinearLayout.LayoutParams(-1, -2));
        return value;
    }
    private LinearLayout card(LinearLayout parent, String title) {
        LinearLayout box = new LinearLayout(this);
        box.setOrientation(LinearLayout.VERTICAL);
        box.setPadding(dp(16), dp(14), dp(16), dp(16));
        box.setBackground(shape(0xff27222e, 16, LINE));
        LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(-1, -2);
        params.topMargin = dp(18);
        parent.addView(box, params);
        label(box, title, 18, true);
        return box;
    }
    private GradientDrawable shape(int fill, int radius, int stroke) {
        GradientDrawable value = new GradientDrawable();
        value.setColor(fill);
        value.setCornerRadius(dp(radius));
        if (stroke != 0) value.setStroke(dp(1), stroke);
        return value;
    }
    private EditText field(LinearLayout parent, String title, String hint) {
        TextView caption = label(parent, title, 13, true);
        caption.setPadding(0, dp(8), 0, dp(4));
        EditText value = new EditText(this);
        value.setId(View.generateViewId());
        caption.setLabelFor(value.getId());
        value.setSingleLine(true);
        value.setHint(hint);
        value.setHintTextColor(MUTED);
        value.setTextColor(INK);
        value.setTextSize(15);
        value.setMinHeight(dp(50));
        value.setPadding(dp(12), dp(8), dp(12), dp(8));
        value.setBackground(shape(CANVAS, 9, LINE));
        value.setOnFocusChangeListener((view, focused) -> value.setBackground(shape(0xff27222e, 9, focused ? ACCENT : LINE)));
        parent.addView(value, new LinearLayout.LayoutParams(-1, -2));
        return value;
    }
    private void buttonStyle(Button value, boolean primary) {
        value.setTextColor(primary ? CANVAS : INK);
        int ripple = primary ? 0x40ffffff : 0x30f4a3bf;
        value.setBackground(new RippleDrawable(ColorStateList.valueOf(ripple), shape(primary ? ACCENT : TINT, 11, 0), null));
    }
    private Button makeButton(String text, boolean primary, View.OnClickListener clicked) {
        Button value = new Button(this);
        value.setText(text);
        value.setAllCaps(false);
        value.setTextSize(14);
        value.setTypeface(Typeface.DEFAULT, Typeface.BOLD);
        value.setMinHeight(dp(50));
        value.setMinimumHeight(dp(50));
        value.setPadding(dp(9), dp(7), dp(9), dp(7));
        buttonStyle(value, primary);
        value.setOnClickListener(clicked);
        return value;
    }
    private Button button(LinearLayout parent, String text, boolean primary, View.OnClickListener clicked) {
        Button value = makeButton(text, primary, clicked);
        LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(-1, -2);
        params.topMargin = dp(14);
        parent.addView(value, params);
        return value;
    }
    private Button rowButton(LinearLayout parent, String text, boolean primary, View.OnClickListener clicked) {
        Button value = makeButton(text, primary, clicked);
        LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(0, -2, 1);
        params.topMargin = dp(10);
        if (parent.getChildCount() > 0) params.leftMargin = dp(9);
        parent.addView(value, params);
        return value;
    }
    private void selectSlot(int slot) {
        if (slot == previousSlot) return;
        save();
        showSlot(slot);
    }
    private void storeContact() {
        String name = value(friend), body = value(message);
        if (name.isEmpty() || body.isEmpty()) { status.setText("请先填写好友和文案。"); return; }
        if (body.length() > 250) { status.setText("消息最多 250 字。"); return; }
        try {
            JSONArray list = ContactBook.load(preferences, previousSlot);
            JSONArray next = new JSONArray();
            for (int i = 0; i < list.length(); i++) {
                JSONObject item = list.getJSONObject(i);
                if (!name.equals(item.getString("name"))) next.put(item);
            }
            next.put(new JSONObject().put("name", name).put("message", body));
            preferences.edit().putString("contacts-" + previousSlot, next.toString()).apply();
            status.setText("已保存「" + name + "」的文案。");
        } catch (JSONException error) { status.setText("好友文案保存失败。"); }
    }
    private void showContacts() {
        final int slotId = previousSlot;
        JSONArray list = ContactBook.load(preferences, slotId);
        if (list.length() == 0) { status.setText("还没有好友，请先填好会话和文案并保存。"); return; }
        String[] labels = new String[list.length()];
        for (int i = 0; i < list.length(); i++) {
            JSONObject item = list.optJSONObject(i);
            String name = item == null ? "" : item.optString("name");
            labels[i] = name + "\n" + ContactBook.today(preferences, slotId, name);
        }
        new AlertDialog.Builder(this).setTitle("好友与今日记录").setItems(labels, (dialog, index) -> {
            JSONObject selected = list.optJSONObject(index);
            if (selected == null) return;
            String name = selected.optString("name");
            friend.setText(name); message.setText(selected.optString("message"));
            status.setText(name + " · " + ContactBook.today(preferences, slotId, name));
        }).setNegativeButton("关闭", null).show();
    }
    private void showSlot(int slot) {
        previousSlot = slot;
        preferences.edit().putInt("lastSlot", slot).apply();
        for (int index = 0; index < slots.length; index++) {
            boolean selected = index == slot;
            slots[index].setSelected(selected);
            slots[index].setText((index == 0 ? "账号 A" : "账号 B") + (selected ? " · 已选" : ""));
        buttonStyle(slots[index], selected);
        }
        account.setText(preferences.getString(slot + "account", ""));
        handle.setText(preferences.getString(slot + "handle", ""));
        friend.setText(preferences.getString(slot + "friend", ""));
        message.setText(preferences.getString(slot + "message", ""));
    }
    private void save() {
        if (previousSlot < 0) return;
        preferences.edit().putString(previousSlot + "account", value(account)).putString(previousSlot + "handle", value(handle))
            .putString(previousSlot + "friend", value(friend)).putString(previousSlot + "message", value(message)).apply();
    }
    private String value(EditText field) { return field.getText().toString().trim(); }

    private void start(DouyinService.Action action) {
        save();
        if (DouyinService.connected == null) { status.setText("请先在系统设置中开启 douyinswitch 无障碍服务。"); return; }
        String name = value(account), id = value(handle), contact = value(friend), body = value(message);
        Uri uri = action == DouyinService.Action.SAVE ? parseLink(value(link)) : null;
        if (action == DouyinService.Action.SAVE && uri == null) { status.setText("未找到有效的抖音作品链接。"); return; }
        if (action != DouyinService.Action.SAVE && (id.isEmpty() || (action == DouyinService.Action.SWITCH ? name.isEmpty() : contact.isEmpty()) ||
            (action == DouyinService.Action.SEND && body.isEmpty()))) { status.setText("请先填好账号、抖音号以及该操作需要的会话和消息。"); return; }
        if (body.length() > 250) { status.setText("消息最多 250 字。"); return; }
        Intent app = uri == null ? getPackageManager().getLaunchIntentForPackage(DOUYIN) : new Intent(Intent.ACTION_VIEW, uri).setPackage(DOUYIN);
        if (app == null || app.resolveActivity(getPackageManager()) == null) { status.setText("未找到能处理这项操作的抖音 App。"); return; }
        if (action == DouyinService.Action.SEND) {
            new AlertDialog.Builder(this).setTitle("确认本次发送")
                .setMessage("账号：" + name + "\n好友：" + contact + "\n消息：" + body)
                .setNegativeButton("取消", null)
                .setPositiveButton("发送", (dialog, which) -> launchAction(action, name, id, contact, body, app)).show();
            return;
        }
        launchAction(action, name, id, contact, body, app);
    }

    private void launchAction(DouyinService.Action action, String name, String id, String contact, String body, Intent app) {
        if (DouyinService.connected == null) { status.setText("操作服务已关闭，请重新开启。"); return; }
        if (!DouyinService.connected.begin(action, name, id, contact, body, previousSlot)) { status.setText("已有操作在运行。"); return; }
        try { status.setText("正在打开抖音…"); startActivity(app); }
        catch (RuntimeException error) { DouyinService.connected.cancel("无法打开抖音 App。"); status.setText("无法打开抖音 App。"); }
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
