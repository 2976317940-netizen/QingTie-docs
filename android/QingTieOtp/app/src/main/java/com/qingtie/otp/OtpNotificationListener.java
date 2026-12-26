package com.qingtie.otp;

import android.app.Notification;
import android.app.NotificationManager;
import android.os.Bundle;
import android.service.notification.NotificationListenerService;
import android.service.notification.StatusBarNotification;
import android.util.Log;

import java.util.Arrays;
import java.util.HashSet;
import java.util.Set;

/**
 * Fallback path for CI (应用号) / system verification-code notifications that
 * are not stored in the normal SMS inbox and never emit SMS_RECEIVED.
 */
public final class OtpNotificationListener extends NotificationListenerService {
    private static final String TAG = "QingTieOtpRelay";
    private static final Set<String> SMS_APPS = new HashSet<>(Arrays.asList(
            "com.android.mms",
            "com.android.messaging",
            "com.google.android.apps.messaging",
            "com.samsung.android.messaging",
            "com.huawei.message",
            "com.coloros.mms",
            "com.oppo.mms",
            "com.vivo.mms"
    ));

    @Override
    public void onNotificationPosted(StatusBarNotification sbn) {
        if (sbn == null || sbn.getNotification() == null) {
            return;
        }
        Log.d(TAG, "posted pkg=" + sbn.getPackageName() + " id=" + sbn.getId());
        if (!SMS_APPS.contains(sbn.getPackageName())) {
            return;
        }
        if (!OtpStore.isEnabled(this) || OtpStore.loadPairing(this) == null) {
            return;
        }
        Notification notification = sbn.getNotification();
        if ((notification.flags & Notification.FLAG_GROUP_SUMMARY) != 0) {
            Log.d(TAG, "skip group summary");
            return;
        }

        Bundle extras = notification.extras;
        if (extras == null) {
            Log.d(TAG, "extras null");
            return;
        }
        String title = textOf(extras.getCharSequence(Notification.EXTRA_TITLE));
        String text = textOf(extras.getCharSequence(Notification.EXTRA_TEXT));
        String bigText = textOf(extras.getCharSequence(Notification.EXTRA_BIG_TEXT));
        String ticker = textOf(notification.tickerText);
        String miuiFocus = extras.getString("miui.focus.param");

        OtpNotificationExtractor.Result result =
                OtpNotificationExtractor.extract(title, text, bigText, ticker, miuiFocus);
        String masked = text == null ? "null" : text.replaceAll("\\d", "#");
        Log.d(TAG, "title=" + title + " text=" + masked
                + " focusLen=" + (miuiFocus == null ? 0 : miuiFocus.length())
                + " extracted=" + (result != null));
        if (result == null) {
            return;
        }
        OtpForwarder.forward(
                getApplicationContext(), result.code, result.sender, result.validForSeconds, null);
    }

    private static String textOf(CharSequence value) {
        return value == null ? null : value.toString();
    }
}
