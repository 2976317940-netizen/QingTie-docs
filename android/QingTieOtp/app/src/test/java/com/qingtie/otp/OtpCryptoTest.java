package com.qingtie.otp;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.fail;

import org.junit.Test;

public final class OtpCryptoTest {
    private static final String KEY =
            "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    @Test
    public void envelopeRoundTrips() throws Exception {
        String plaintext = "{\"type\":\"otp\",\"code\":\"482913\"}";
        String envelope = OtpCrypto.createEnvelope(KEY, plaintext);
        assertFalse(envelope.contains("482913"));
        assertEquals(plaintext, OtpCrypto.openEnvelope(KEY, envelope));
    }

    @Test
    public void wrongKeyCannotOpenEnvelope() throws Exception {
        String envelope = OtpCrypto.createEnvelope(KEY, "{\"code\":\"123456\"}");
        String wrong = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";
        try {
            OtpCrypto.openEnvelope(wrong, envelope);
            fail("Wrong key should not decrypt the envelope");
        } catch (Exception expected) {
            // AES-GCM authentication failure is expected.
        }
    }

    @Test
    public void tamperedEnvelopeIsRejected() throws Exception {
        String envelope = OtpCrypto.createEnvelope(KEY, "{\"code\":\"123456\"}");
        String tampered = envelope.replace("\"v\":1", "\"v\":1").replaceFirst(
                "\"data\":\"[A-Za-z0-9+/]",
                "\"data\":\"" + (envelope.contains("\"data\":\"A") ? "B" : "A"));
        try {
            OtpCrypto.openEnvelope(KEY, tampered);
            fail("Tampered ciphertext should be rejected");
        } catch (Exception expected) {
            // AES-GCM authentication failure is expected.
        }
    }
}
