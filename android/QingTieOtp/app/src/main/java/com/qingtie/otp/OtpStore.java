package com.qingtie.otp;

import android.content.Context;
import android.content.SharedPreferences;

/** Small preference store: only pairing info and status, never SMS content. */
public final class OtpStore {
    private OtpStore() {}

    private static final String PREFS = "qingtie_otp";
    private static final String KEY_PAIRING = "pairing";
    private static final String KEY_ENABLED = "enabled";
    private static final String KEY_LAST_STATUS = "last_status";

    private static SharedPreferences prefs(Context context) {
        return context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
    }

    public static String getPairingJson(Context context) {
        return prefs(context).getString(KEY_PAIRING, null);
    }

    public static PairingConfig loadPairing(Context context) {
        String raw = getPairingJson(context);
        if (raw == null) {
            return null;
        }
        try {
            return PairingConfig.parse(raw);
        } catch (Exception ignored) {
            return null;
        }
    }

    public static void savePairing(Context context, String json) {
        prefs(context).edit().putString(KEY_PAIRING, json).apply();
    }

    public static void clearPairing(Context context) {
        prefs(context).edit().remove(KEY_PAIRING).putBoolean(KEY_ENABLED, false).apply();
    }

    public static boolean isEnabled(Context context) {
        return prefs(context).getBoolean(KEY_ENABLED, true);
    }

    public static void setEnabled(Context context, boolean enabled) {
        prefs(context).edit().putBoolean(KEY_ENABLED, enabled).apply();
    }

    public static String getLastStatus(Context context) {
        return prefs(context).getString(KEY_LAST_STATUS, "还没有发送记录");
    }

    public static void setLastStatus(Context context, String status) {
        prefs(context).edit().putString(KEY_LAST_STATUS, status).apply();
    }
}
