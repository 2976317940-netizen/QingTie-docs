package com.qingtie.otp;

import static org.junit.Assert.assertEquals;
import static org.junit.Assert.fail;

import org.junit.Test;

public final class PairingConfigTest {
    private static final String KEY =
            "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    @Test
    public void parsesQrPayload() throws Exception {
        PairingConfig config = PairingConfig.parse(
                "{\"app\":\"qingtie-otp\",\"v\":1,\"hosts\":[\"192.168.1.8\",\"10.0.0.2\"],\"port\":48123,\"key\":\""
                        + KEY + "\"}");
        assertEquals(2, config.hosts.size());
        assertEquals("192.168.1.8", config.hosts.get(0));
        assertEquals(48123, config.port);
        assertEquals(KEY, config.keyHex);
    }

    @Test
    public void rejectsUnrelatedQrCode() {
        try {
            PairingConfig.parse("{\"app\":\"other\",\"v\":1,\"hosts\":[\"1.2.3.4\"],\"port\":1,\"key\":\"" + KEY + "\"}");
            fail("Unrelated QR should be rejected");
        } catch (Exception expected) {
            // Expected.
        }
    }

    @Test
    public void rejectsMissingHost() {
        try {
            PairingConfig.parse("{\"app\":\"qingtie-otp\",\"v\":1,\"hosts\":[],\"port\":48123,\"key\":\"" + KEY + "\"}");
            fail("Empty host list should be rejected");
        } catch (Exception expected) {
            // Expected.
        }
    }
}
