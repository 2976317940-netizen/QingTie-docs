package com.qingtie.otp;

import android.content.Context;
import android.content.SharedPreferences;

import org.json.JSONArray;
import org.json.JSONObject;

import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.Locale;

/** Local forwarding history shown in the "转发记录与日志" dialog. */
public final class OtpHistoryStore {
    private OtpHistoryStore() {}

    private static final String PREFS = "qingtie_otp";
    private static final String KEY_HISTORY = "otp_history";
    private static final int MAX_ENTRIES = 100;

    private static SharedPreferences prefs(Context context) {
        return context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
    }

    public static void add(
            Context context,
            String code,
            String sender,
            int validForSeconds,
            boolean ok,
            String message) {
        synchronized (OtpHistoryStore.class) {
            try {
                JSONArray current = loadArray(context);
                JSONObject entry = new JSONObject();
                entry.put("at", System.currentTimeMillis());
                entry.put("ok", ok);
                entry.put("code", code == null ? "" : code);
                entry.put("sender", sender == null ? "" : sender);
                entry.put("ttl", validForSeconds);
                entry.put("message", message == null ? "" : message);

                JSONArray next = new JSONArray();
                next.put(entry);
                for (int i = 0; i < current.length() && i < MAX_ENTRIES - 1; i++) {
                    next.put(current.get(i));
                }
                prefs(context).edit().putString(KEY_HISTORY, next.toString()).apply();
            } catch (Exception ignored) {
            }
        }
    }

    public static void clear(Context context) {
        prefs(context).edit().remove(KEY_HISTORY).apply();
    }

    public static String formatForDialog(Context context) {
        JSONArray array = loadArray(context);
        if (array.length() == 0) {
            return "还没有转发记录。\n\n收到验证码并尝试转发后，这里会显示时间、来源软件、验证码、有效期和发送结果。\n\n记录只保存在本机，最多保留最近 100 条。";
        }
        SimpleDateFormat format = new SimpleDateFormat("MM-dd HH:mm:ss", Locale.getDefault());
        StringBuilder builder = new StringBuilder();
        builder.append("记录只保存在本机，最多保留最近 100 条，最新的在最上面。\n\n");
        for (int i = 0; i < array.length(); i++) {
            JSONObject entry = array.optJSONObject(i);
            if (entry == null) {
                continue;
            }
            boolean ok = entry.optBoolean("ok", false);
            long at = entry.optLong("at", 0L);
            String sender = entry.optString("sender", "");
            String code = entry.optString("code", "");
            int ttl = entry.optInt("ttl", OtpValidityParser.DEFAULT_SECONDS);
            String message = entry.optString("message", "");

            builder.append(ok ? "【已发送】 " : "【发送失败】 ")
                    .append(format.format(new Date(at))).append('\n')
                    .append("来源：").append(sender.isEmpty() ? "未知" : sender)
                    .append(" · 验证码：").append(code)
                    .append(" · 有效期：").append(describeValidity(ttl)).append('\n');
            if (!ok && !message.isEmpty()) {
                builder.append("原因：").append(message).append('\n');
            }
            builder.append('\n');
        }
        return builder.toString().trim();
    }

    private static JSONArray loadArray(Context context) {
        String raw = prefs(context).getString(KEY_HISTORY, "");
        if (raw == null || raw.trim().isEmpty()) {
            return new JSONArray();
        }
        try {
            return new JSONArray(raw);
        } catch (Exception ignored) {
            return new JSONArray();
        }
    }

    private static String describeValidity(int seconds) {
        if (seconds >= 15 && seconds <= 3600 && seconds % 60 == 0) {
            return (seconds / 60) + " 分钟";
        }
        return seconds >= 15 && seconds <= 3600 ? seconds + " 秒" : "5 分钟";
    }
}
