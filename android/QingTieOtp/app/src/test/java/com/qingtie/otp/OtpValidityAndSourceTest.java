package com.qingtie.otp;

import static org.junit.Assert.assertEquals;

import org.junit.Test;

public final class OtpValidityAndSourceTest {
    @Test
    public void readsMinuteValidityFromZhuanzhuanSms() {
        assertEquals(360, OtpValidityParser.extractSecondsOrDefault(
                "【转转】您的短信验证码为：3703，用于手机号登录注册，6分钟内有效，请勿泄露。"));
    }

    @Test
    public void readsCommonChineseValidityPhrases() {
        assertEquals(300, OtpValidityParser.extractSecondsOrDefault("验证码 123456，5 分钟内有效"));
        assertEquals(600, OtpValidityParser.extractSecondsOrDefault("验证码有效期：10分钟"));
        assertEquals(120, OtpValidityParser.extractSecondsOrDefault("请在2分钟内使用验证码"));
        assertEquals(30, OtpValidityParser.extractSecondsOrDefault("验证码 123456，30秒内有效"));
    }

    @Test
    public void readsEnglishValidityAndFallsBackWhenAbsent() {
        assertEquals(600, OtpValidityParser.extractSecondsOrDefault(
                "Your verification code is 736251. This code is valid for 10 minutes."));
        assertEquals(0, OtpValidityParser.extractSeconds("您的验证码为 123456，请勿泄露。"));
        assertEquals(300, OtpValidityParser.extractSecondsOrDefault("您的验证码为 123456，请勿泄露。"));
        assertEquals(0, OtpValidityParser.extractSeconds("有效期 999 分钟"));
    }

    @Test
    public void prefersSmsSignatureAsSender() {
        assertEquals("转转", OtpSourceParser.forSms(
                "【转转】您的短信验证码为：3703，6分钟内有效", "10690000"));
        assertEquals("哔哩哔哩", OtpSourceParser.forSms(
                "【哔哩哔哩】验证码646383，5分钟内有效", "10690000"));
        assertEquals("10690000", OtpSourceParser.forSms("您的验证码是123456", "10690000"));
        assertEquals("手机短信", OtpSourceParser.forSms("您的验证码是123456", ""));
    }

    @Test
    public void cleansHyperOsAppNumberAndNotificationTitleSender() {
        assertEquals("哔哩哔哩", OtpSourceParser.clean("[应用号]哔哩哔哩"));
        assertEquals("哔哩哔哩", OtpSourceParser.forNotification(
                "[应用号]哔哩哔哩", "【哔哩哔哩】验证码646383，5分钟内有效", "[应用号]哔哩哔哩"));
        assertEquals("转转", OtpSourceParser.forNotification(
                "转转", "转转: 【转转】您的短信验证码为：7657，6分钟内有效", ""));
        assertEquals("手机短信", OtpSourceParser.forNotification(
                "信息", "验证码123456，5分钟内有效", ""));
    }
}
