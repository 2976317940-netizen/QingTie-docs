package com.qingtie.otp;

import java.util.regex.Matcher;
import java.util.regex.Pattern;

/** Determines which service sent an OTP so the PC card can name it clearly. */
public final class OtpSourceParser {
    private OtpSourceParser() {}

    private static final Pattern BRACKET_NAME = Pattern.compile("【([^】]{1,20})】");
    private static final String[] GENERIC = {
        "验证码", "校验码", "动态码", "动态密码", "短信", "信息", "通知", "提醒",
        "安全提醒", "新消息", "系统通知", "手机短信", "手机验证码", "应用号"
    };

    /** Extracts a brand/service name from an SMS signature such as 【转转】. */
    public static String extractBracketName(String text) {
        if (text == null) {
            return "";
        }
        Matcher matcher = BRACKET_NAME.matcher(text);
        int examined = 0;
        while (matcher.find() && examined < 8) {
            examined++;
            String name = clean(matcher.group(1));
            if (isUsable(name)) {
                return name;
            }
        }
        return "";
    }

    public static String forSms(String body, String address) {
        String fromBody = extractBracketName(body);
        if (!fromBody.isEmpty()) {
            return fromBody;
        }
        String cleaned = clean(address);
        return cleaned.isEmpty() ? "手机短信" : cleaned;
    }

    public static String forNotification(String title, String combined, String focusSender) {
        String cleanedFocus = clean(focusSender);
        if (isUsable(cleanedFocus)) {
            return cleanedFocus;
        }
        String fromText = extractBracketName(combined);
        if (!fromText.isEmpty()) {
            return fromText;
        }
        String cleanedTitle = clean(title);
        return isUsable(cleanedTitle) ? cleanedTitle : "手机短信";
    }

    public static String clean(String raw) {
        if (raw == null) {
            return "";
        }
        String cleaned = raw.trim();
        cleaned = cleaned.replaceFirst("^[\\[【（(]?\\s*应用号\\s*[\\]】）)]?\\s*[:：·\\-]?\\s*", "");
        cleaned = cleaned.replaceAll("[\\r\\n\\t]+", " ").trim();
        return cleaned.length() > 24 ? cleaned.substring(0, 24) : cleaned;
    }

    private static boolean isUsable(String name) {
        if (name == null || name.length() < 2 || name.length() > 24) {
            return false;
        }
        for (String generic : GENERIC) {
            if (generic.equals(name)) {
                return false;
            }
        }
        return !name.contains("验证码");
    }
}
