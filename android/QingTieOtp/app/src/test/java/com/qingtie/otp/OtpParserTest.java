package com.qingtie.otp;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertNull;

import org.junit.Test;

public final class OtpParserTest {
    @Test
    public void parsesChineseBankTemplate() {
        assertEquals("847291", OtpParser.extract(
                "【某银行】尾号1234账户验证码：847291，请在5分钟内使用。"));
    }

    @Test
    public void parsesCodeAfterKeywordWithConnector() {
        assertEquals("482913", OtpParser.extract("您的验证码为 482913，请勿泄露给他人。"));
        assertEquals("482913", OtpParser.extract("【轻贴】验证码 482913，有效期5分钟。"));
        assertEquals("123456", OtpParser.extract("验证码为：123456"));
        assertEquals("123456", OtpParser.extract("验证码：【123456】"));
    }

    @Test
    public void parsesCodeBeforeKeyword() {
        assertEquals("123456", OtpParser.extract("123456是您的验证码，请勿泄露。"));
        assertEquals("654321", OtpParser.extract("654321（动态密码）"));
    }

    @Test
    public void parsesEnglishTemplates() {
        assertEquals("736251", OtpParser.extract(
                "Your verification code is 736251. Do not share it."));
        assertEquals("482913", OtpParser.extract(
                "G-482913 is your Google verification code."));
    }

    @Test
    public void parsesTemplateWhereCodeIsSeparatedFromKeyword() {
        assertEquals("847291", OtpParser.extract("您的验证码已发送，请查收：847291"));
    }

    @Test
    public void normalizesFullWidthDigits() {
        assertEquals("123456", OtpParser.extract("验证码：１２３４５６"));
    }

    @Test
    public void rejectsMessagesWithoutAKeyword() {
        assertNull(OtpParser.extract("订单 123456 已发货，请注意查收。"));
        assertNull(OtpParser.extract("本月流量包1000MB仅需19元，回复TD退订"));
    }

    @Test
    public void rejectsPhoneNumberAndCardTail() {
        assertNull(OtpParser.extract("验证码已发送至手机13800001234，请查收。"));
        assertNull(OtpParser.extract("验证码已发送至您尾号1234的手机，5分钟内有效。"));
    }

    @Test
    public void rejectsValidityDurationAsCode() {
        assertNull(OtpParser.extract("验证码将在 5 分钟后失效，请重新获取。"));
    }

    @Test
    public void ignoresHandbookOrderNumberWhenRealCodeExists() {
        assertEquals("123456", OtpParser.extract("你的验证码是 123456，订单号 654321 已发货"));
    }
}
