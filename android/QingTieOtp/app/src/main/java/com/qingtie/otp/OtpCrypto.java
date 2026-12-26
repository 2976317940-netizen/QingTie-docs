package com.qingtie.otp;

import org.json.JSONObject;

import java.nio.charset.StandardCharsets;
import java.security.SecureRandom;
import java.util.Base64;

import javax.crypto.Cipher;
import javax.crypto.spec.GCMParameterSpec;
import javax.crypto.spec.SecretKeySpec;

/** AES-256-GCM envelope compatible with QingTie's PhoneRelayProtocol. */
public final class OtpCrypto {
    private OtpCrypto() {}

    private static final int NONCE_BYTES = 12;
    private static final int TAG_BITS = 128;
    private static final SecureRandom RANDOM = new SecureRandom();

    public static String createEnvelope(String keyHex, String plaintext) throws Exception {
        byte[] key = hexToBytes(keyHex);
        if (key == null || key.length != 32) {
            throw new IllegalArgumentException("Invalid key");
        }
        byte[] nonce = new byte[NONCE_BYTES];
        RANDOM.nextBytes(nonce);
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.ENCRYPT_MODE, new SecretKeySpec(key, "AES"), new GCMParameterSpec(TAG_BITS, nonce));
        byte[] encrypted = cipher.doFinal(plaintext.getBytes(StandardCharsets.UTF_8));
        JSONObject envelope = new JSONObject();
        envelope.put("v", 1);
        envelope.put("nonce", Base64.getEncoder().encodeToString(nonce));
        envelope.put("data", Base64.getEncoder().encodeToString(encrypted));
        return envelope.toString();
    }

    public static String openEnvelope(String keyHex, String envelopeText) throws Exception {
        byte[] key = hexToBytes(keyHex);
        if (key == null || key.length != 32) {
            throw new IllegalArgumentException("Invalid key");
        }
        JSONObject envelope = new JSONObject(envelopeText);
        if (envelope.optInt("v", 0) != 1) {
            throw new IllegalArgumentException("Unsupported envelope version");
        }
        byte[] nonce = Base64.getDecoder().decode(envelope.getString("nonce"));
        if (nonce.length != NONCE_BYTES) {
            throw new IllegalArgumentException("Invalid nonce");
        }
        byte[] encrypted = Base64.getDecoder().decode(envelope.getString("data"));
        Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
        cipher.init(Cipher.DECRYPT_MODE, new SecretKeySpec(key, "AES"), new GCMParameterSpec(TAG_BITS, nonce));
        return new String(cipher.doFinal(encrypted), StandardCharsets.UTF_8);
    }

    private static byte[] hexToBytes(String hex) {
        if (hex == null || hex.length() != 64) {
            return null;
        }
        byte[] result = new byte[hex.length() / 2];
        for (int i = 0; i < hex.length(); i += 2) {
            int hi = Character.digit(hex.charAt(i), 16);
            int lo = Character.digit(hex.charAt(i + 1), 16);
            if (hi < 0 || lo < 0) {
                return null;
            }
            result[i / 2] = (byte) ((hi << 4) | lo);
        }
        return result;
    }
}
