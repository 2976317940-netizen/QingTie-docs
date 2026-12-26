package com.qingtie.otp;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertNotNull;
import static org.junit.Assert.assertNull;

import org.junit.Test;

public final class OtpNotificationExtractorTest {
    @Test
    public void extractsHyperOsAppNumberNotification() {
        String focus = "{\"protocol\":1,\"scene\":\"verifyCode\",\"title\":\"646383\","
                + "\"desc1\":\"[应用号]哔哩哔哩\",\"desc2\":\"验证码\",\"business\":\"verificationCode\"}";
        OtpNotificationExtractor.Result result = OtpNotificationExtractor.extract(
                "[应用号]哔哩哔哩",
                "[2条]…】验证码646383，5分钟内有效，请勿泄漏",
                "[2条]…】验证码646383，5分钟内有效，请勿泄漏",
                "哔哩哔哩: 【哔哩哔哩】验证码646383，5分钟内有效，请勿泄漏",
                focus);
        assertNotNull(result);
        assertEquals("646383", result.code);
        assertEquals("哔哩哔哩", result.sender);
        assertEquals(300, result.validForSeconds);
    }

    @Test
    public void extractsVerificationCodeFromRegularNotificationText() {
        OtpNotificationExtractor.Result result = OtpNotificationExtractor.extract(
                "哔哩哔哩",
                "【哔哩哔哩】验证码613218，5分钟内有效，请勿泄漏",
                null,
                null,
                null);
        assertNotNull(result);
        assertEquals("613218", result.code);
        assertEquals("哔哩哔哩", result.sender);
        assertEquals(300, result.validForSeconds);
    }

    @Test
    public void readsSixMinuteValidityAndBrandFromRegularSmsNotification() {
        OtpNotificationExtractor.Result result = OtpNotificationExtractor.extract(
                "转转",
                "[2条]…信验证码为：7657，用于手机号登录注册，6分钟内有效，请勿泄露。",
                "[2条]…信验证码为：7657，用于手机号登录注册，6分钟内有效，请勿泄露。",
                "转转: 【转转】您的短信验证码为：7657，用于手机号登录注册，6分钟内有效，请勿泄露。",
                null);
        assertNotNull(result);
        assertEquals("7657", result.code);
        assertEquals("转转", result.sender);
        assertEquals(360, result.validForSeconds);
    }

    @Test
    public void ignoresUnrelatedNotification() {
        assertNull(OtpNotificationExtractor.extract(
                "系统更新", "已是最新版本 123456", null, null, null));
    }

    @Test
    public void ignoresFocusPayloadWithWrongSceneOrNonBinaryCode() {
        assertNull(OtpNotificationExtractor.extract(
                "购物", "订单 123456 已发货", null, null,
                "{\"scene\":\"other\",\"title\":\"123456\",\"desc1\":\"购物\"}"));
        assertNull(OtpNotificationExtractor.extract(
                "短信", "提示 123456", null, null,
                "{\"scene\":\"verifyCode\",\"title\":\"12a456\",\"desc1\":\"短信\"}"));
    }
}
