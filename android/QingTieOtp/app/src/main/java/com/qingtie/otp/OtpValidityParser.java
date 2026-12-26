package com.qingtie.otp;

import java.util.regex.Matcher;
import java.util.regex.Pattern;

/** Reads the validity window stated in a verification SMS / notification. */
public final class OtpValidityParser {
    private OtpValidityParser() {}

    public static final int DEFAULT_SECONDS = 300;
    private static final int MIN_SECONDS = 15;
    private static final int MAX_SECONDS = 3600;

    private static final Pattern[] PATTERNS = {
        Pattern.compile("(?:有效|有效时间|有效期|有效期限)\\s*(?:为|是|:|：)?\\s*(\\d{1,3})\\s*(分钟|秒)\\s*(?:内)?\\s*(?:有效|过期|失效)?"),
        Pattern.compile("(\\d{1,3})\\s*(分钟|秒)\\s*(?:内|之内)?\\s*(?:有效|过期|失效)"),
        Pattern.compile("(?:请在|在|于|请于)\\s*(\\d{1,3})\\s*(分钟|秒)\\s*(?:内|之内)"),
        Pattern.compile("(?:valid\\s+for|expires?\\s+in|within)\\s+(\\d{1,3})\\s*(minutes?|mins?|seconds?|secs?)", Pattern.CASE_INSENSITIVE),
        Pattern.compile("(\\d{1,3})\\s*(minutes?|mins?|seconds?|secs?)\\s*(?:valid|to\\s+use|before)", Pattern.CASE_INSENSITIVE)
    };

    /** Returns seconds, or 0 when no valid duration is stated. */
    public static int extractSeconds(String text) {
        if (text == null || text.trim().isEmpty()) {
            return 0;
        }
        String normalized = normalize(text);
        for (Pattern pattern : PATTERNS) {
            Matcher matcher = pattern.matcher(normalized);
            while (matcher.find()) {
                try {
                    int value = Integer.parseInt(matcher.group(1));
                    String unit = matcher.group(2);
                    int seconds = value * (unit.startsWith("分") || unit.toLowerCase().startsWith("min") ? 60 : 1);
                    if (seconds >= MIN_SECONDS && seconds <= MAX_SECONDS) {
                        return seconds;
                    }
                } catch (NumberFormatException ignored) {
                }
            }
        }
        return 0;
    }

    public static int extractSecondsOrDefault(String text) {
        int seconds = extractSeconds(text);
        return seconds > 0 ? seconds : DEFAULT_SECONDS;
    }

    private static String normalize(String text) {
        StringBuilder builder = new StringBuilder(text.length());
        for (int i = 0; i < text.length(); i++) {
            char ch = text.charAt(i);
            if (ch >= '\uFF10' && ch <= '\uFF19') {
                builder.append((char) ('0' + (ch - '\uFF10')));
            } else if (ch == '\uFF1A') {
                builder.append(':');
            } else if (ch == '\u00A0' || ch == '\u3000') {
                builder.append(' ');
            } else if (ch == '\u200B' || ch == '\u200C' || ch == '\u200D' || ch == '\uFEFF') {
                // Drop invisible formatting characters.
            } else {
                builder.append(ch);
            }
        }
        return builder.toString();
    }
}
