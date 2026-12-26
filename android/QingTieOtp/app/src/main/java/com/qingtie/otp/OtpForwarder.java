package com.qingtie.otp;

import android.content.Context;
import android.os.SystemClock;

import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.Locale;

/** Sends an extracted code to the PC and suppresses duplicate SMS / notification paths. */
public final class OtpForwarder {
    private OtpForwarder() {}

    private static final long DEDUPE_WINDOW_MS = 20_000;
    private static String lastCodeInMemory;
    private static long lastForwardAt;

    public static void forward(
            Context context, String code, String sender, int validForSeconds, Runnable onFinished) {
        final Context appContext = context.getApplicationContext();
        final int safeValidForSeconds = validForSeconds >= 15 && validForSeconds <= 3600
                ? validForSeconds : OtpValidityParser.DEFAULT_SECONDS;
        final long now = SystemClock.elapsedRealtime();
        synchronized (OtpForwarder.class) {
            if (code.equals(lastCodeInMemory) && now - lastForwardAt < DEDUPE_WINDOW_MS) {
                if (onFinished != null) {
                    onFinished.run();
                }
                return;
            }
            lastCodeInMemory = code;
            lastForwardAt = now;
        }

        new Thread(() -> {
            try {
                OtpSender.Result result = OtpSender.sendOtp(appContext, code, sender, safeValidForSeconds);
                if (result.ok) {
                    String time = new SimpleDateFormat("HH:mm:ss", Locale.getDefault()).format(new Date());
                    OtpStore.setLastStatus(appContext, "已发送到电脑 · " + time);
                } else {
                    OtpStore.setLastStatus(appContext, result.message);
                }
                OtpHistoryStore.add(
                        appContext,
                        code,
                        sender,
                        safeValidForSeconds,
                        result.ok,
                        result.ok ? "已发送到电脑" : result.message);
            } catch (Exception ignored) {
                OtpStore.setLastStatus(appContext, "发送失败，请检查手机与电脑是否在同一个 Wi-Fi。");
                OtpHistoryStore.add(
                        appContext,
                        code,
                        sender,
                        safeValidForSeconds,
                        false,
                        "发送失败，请检查手机与电脑是否在同一个 Wi-Fi");
            } finally {
                if (onFinished != null) {
                    onFinished.run();
                }
            }
        }, "qingtie-otp-send").start();
    }
}
