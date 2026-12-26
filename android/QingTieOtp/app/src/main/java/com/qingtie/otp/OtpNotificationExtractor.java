package com.qingtie.otp;

import org.json.JSONObject;

/** Extracts OTPs from SMS app notifications, including HyperOS "应用号" notifications. */
public final class OtpNotificationExtractor {
    private OtpNotificationExtractor() {}

    public static final class Result {
        public final String code;
        public final String sender;
        public final int validForSeconds;

        Result(String code, String sender, int validForSeconds) {
            this.code = code;
            this.sender = sender;
            this.validForSeconds = validForSeconds;
        }
    }

    /**
     * @param miuiFocusParam value of the "miui.focus.param" notification extra
     *                       (HyperOS attaches a verified code here for 应用号 / 验证码 messages)
     */
    public static Result extract(
            String title, String text, String bigText, String ticker, String miuiFocusParam) {
        StringBuilder combined = new StringBuilder();
        if (title != null) {
            combined.append(title).append(' ');
        }
        if (text != null) {
            combined.append(text).append(' ');
        }
        if (bigText != null && !bigText.equals(text)) {
            combined.append(bigText).append(' ');
        }
        if (ticker != null) {
            combined.append(ticker);
        }
        String combinedText = combined.toString();
        int validForSeconds = OtpValidityParser.extractSecondsOrDefault(combinedText);

        if (miuiFocusParam != null && miuiFocusParam.trim().startsWith("{")) {
            try {
                JSONObject focus = new JSONObject(miuiFocusParam);
                String scene = focus.optString("scene", "");
                String business = focus.optString("business", "");
                String code = focus.optString("title", "").trim();
                if (("verifyCode".equals(scene) || "verificationCode".equals(business))
                        && isVerificationCode(code)) {
                    String sender = OtpSourceParser.forNotification(
                            title, combinedText, focus.optString("desc1", ""));
                    return new Result(code, sender, validForSeconds);
                }
            } catch (Exception ignored) {
                // Fall back to scanning the visible notification text.
            }
        }

        String code = OtpParser.extract(combinedText);
        if (code == null) {
            return null;
        }
        String sender = OtpSourceParser.forNotification(title, combinedText, "");
        return new Result(code, sender, validForSeconds);
    }

    private static boolean isVerificationCode(String value) {
        if (value.length() < 4 || value.length() > 8) {
            return false;
        }
        for (int i = 0; i < value.length(); i++) {
            if (!Character.isDigit(value.charAt(i))) {
                return false;
            }
        }
        return true;
    }
}
