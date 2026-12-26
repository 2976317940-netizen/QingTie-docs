package com.qingtie.otp;

import java.util.Locale;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/** Extracts a 4–8 digit verification code from an SMS body. */
public final class OtpParser {
    private OtpParser() {}

    private static final String KEYWORDS =
            "验证码|校验码|动态码|动态密码|确认码|安全码|验证代码|短信密码|登录码|认证码"
                    + "|verification\\s+code|security\\s+code|one[\\s-]?time\\s+code"
                    + "|passcode|verification|otp|code";
    private static final Pattern KEYWORD =
            Pattern.compile(KEYWORDS, Pattern.CASE_INSENSITIVE);
    private static final Pattern AFTER_KEYWORD = Pattern.compile(
            "(?:" + KEYWORDS + ")\\s*(?:为|是|is)?\\s*[:：]?\\s*[【\\[（(“\"]?\\s*(\\d{4,8})(?!\\d)",
            Pattern.CASE_INSENSITIVE);
    private static final Pattern BEFORE_KEYWORD = Pattern.compile(
            "(?<!\\d)(\\d{4,8})(?!\\d)\\s*[】\\]）)]?\\s*(?:(?:是|为)\\s*)?(?:您的|your\\s+)?\\(?"
                    + "(?:" + KEYWORDS + ")",
            Pattern.CASE_INSENSITIVE);
    private static final Pattern STANDALONE =
            Pattern.compile("(?<!\\d)(\\d{4,8})(?!\\d)");

    /**
     * Returns the best verification-code candidate, or null when the text does
     * not look like an OTP SMS (no keyword, only a phone number, etc.).
     */
    public static String extract(String message) {
        if (message == null) {
            return null;
        }

        String text = normalize(message);
        if (text.isEmpty()) {
            return null;
        }

        Matcher after = AFTER_KEYWORD.matcher(text);
        if (after.find()) {
            return after.group(1);
        }

        Matcher before = BEFORE_KEYWORD.matcher(text);
        if (before.find()) {
            return before.group(1);
        }

        if (!KEYWORD.matcher(text).find()) {
            return null;
        }

        // Last-resort path for long templates such as "验证码已发送，请查收 847291".
        // Prefer a six-digit candidate close to the keyword and ignore contexts
        // that visibly belong to a card number, phone number, amount, date or duration.
        Matcher candidate = STANDALONE.matcher(text);
        String best = null;
        int bestScore = Integer.MAX_VALUE;
        while (candidate.find()) {
            String code = candidate.group(1);
            int start = candidate.start(1);
            int end = candidate.end(1);
            if (looksLikeNonCode(text, start, end)) {
                continue;
            }

            int gap = nearestKeywordGap(text, start, end);
            if (gap > 70) {
                continue;
            }

            int score = gap + (code.length() == 6 ? -15 : (code.length() == 4 || code.length() == 8 ? 5 : 0));
            if (score < bestScore) {
                bestScore = score;
                best = code;
            }
        }
        return best;
    }

    private static String normalize(String message) {
        StringBuilder builder = new StringBuilder(message.length());
        for (int i = 0; i < message.length(); i++) {
            char ch = message.charAt(i);
            if (ch >= '\uFF10' && ch <= '\uFF19') {
                builder.append((char) ('0' + (ch - '\uFF10')));
            } else if (ch == '\uFF1A') {
                builder.append(':');
            } else if (ch == '\u00A0' || ch == '\u3000') {
                builder.append(' ');
            } else if (ch == '\u200B' || ch == '\u200C' || ch == '\u200D' || ch == '\uFEFF') {
                // Invisible formatting characters are dropped.
            } else {
                builder.append(ch);
            }
        }
        return builder.toString().trim();
    }

    private static int nearestKeywordGap(String text, int codeStart, int codeEnd) {
        Matcher keyword = KEYWORD.matcher(text);
        int best = Integer.MAX_VALUE;
        while (keyword.find()) {
            int gap = keyword.start() >= codeEnd
                    ? keyword.start() - codeEnd
                    : (codeStart >= keyword.end() ? codeStart - keyword.end() : 0);
            if (gap < best) {
                best = gap;
            }
        }
        return best;
    }

    private static boolean looksLikeNonCode(String text, int start, int end) {
        String before = text.substring(Math.max(0, start - 5), start).replaceAll("\\s+", "");
        String after = text.substring(end, Math.min(text.length(), end + 4)).replaceAll("\\s+", "");
        String[] badPrefixes = {"尾号", "卡号", "账号", "手机号", "号码", "订单号", "单号", "余额"};
        for (String prefix : badPrefixes) {
            if (before.endsWith(prefix) || before.endsWith(prefix + "为")
                    || before.endsWith(prefix + "是") || before.endsWith(prefix + ":")) {
                return true;
            }
        }

        String lowerAfter = after.toLowerCase(Locale.ROOT);
        String[] badSuffixes = {"年", "月", "日", "元", "分钟", "小时", "秒", "天", "%", "％", "mb", "gb"};
        for (String suffix : badSuffixes) {
            if (lowerAfter.startsWith(suffix)) {
                return true;
            }
        }
        return false;
    }
}
