package com.qingtie.otp;

import android.content.Context;
import android.os.Build;

import org.json.JSONObject;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.nio.charset.StandardCharsets;

/** Sends an encrypted OTP to the paired QingTie instance on the local network. */
public final class OtpSender {
    private OtpSender() {}

    public static final class Result {
        public final boolean ok;
        public final String message;

        Result(boolean ok, String message) {
            this.ok = ok;
            this.message = message;
        }
    }

    public static Result sendOtp(Context context, String code, String sender) {
        return sendOtp(context, code, sender, OtpValidityParser.DEFAULT_SECONDS);
    }

    public static Result sendOtp(Context context, String code, String sender, int validForSeconds) {
        PairingConfig config = OtpStore.loadPairing(context);
        if (config == null) {
            return new Result(false, "尚未配对电脑，请先扫码。");
        }
        try {
            JSONObject payload = new JSONObject();
            payload.put("type", "otp");
            payload.put("code", code);
            payload.put("sender", truncate(sender == null ? "" : sender.trim(), 32));
            payload.put("device", truncate((Build.MANUFACTURER + " " + Build.MODEL).trim(), 32));
            payload.put("ttl", validForSeconds);
            payload.put("ts", System.currentTimeMillis());
            String envelope = OtpCrypto.createEnvelope(config.keyHex, payload.toString());
            String request = envelope + "\n";

            for (String host : config.hosts) {
                try (Socket socket = new Socket()) {
                    socket.connect(new InetSocketAddress(host, config.port), 2500);
                    socket.setSoTimeout(4500);
                    OutputStream out = socket.getOutputStream();
                    out.write(request.getBytes(StandardCharsets.UTF_8));
                    out.flush();
                    BufferedReader reader = new BufferedReader(
                            new InputStreamReader(socket.getInputStream(), StandardCharsets.UTF_8));
                    String response = reader.readLine();
                    if (response == null) {
                        throw new IllegalStateException("No response from PC");
                    }
                    String ack = OtpCrypto.openEnvelope(config.keyHex, response);
                    if (new JSONObject(ack).optBoolean("ok", false)) {
                        return new Result(true, "已发送到电脑");
                    }
                } catch (Exception ignored) {
                    // Try the next local address from the QR payload.
                }
            }
        } catch (Exception ignored) {
        }

        return new Result(false,
                "发送失败：请确认电脑上的「手机验证码」已开启，并且手机和电脑在同一个 Wi-Fi。");
    }

    private static String truncate(String value, int maxLength) {
        return value.length() <= maxLength ? value : value.substring(0, maxLength);
    }
}
