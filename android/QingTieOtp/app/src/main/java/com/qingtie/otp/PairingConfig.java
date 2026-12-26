package com.qingtie.otp;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

/** Pairing payload scanned from the QR shown by QingTie on the PC. */
public final class PairingConfig {
    public final List<String> hosts;
    public final int port;
    public final String keyHex;

    private PairingConfig(List<String> hosts, int port, String keyHex) {
        this.hosts = Collections.unmodifiableList(hosts);
        this.port = port;
        this.keyHex = keyHex;
    }

    public static PairingConfig parse(String json) throws JSONException {
        JSONObject root = new JSONObject(json);
        if (!"qingtie-otp".equals(root.optString("app")) || root.optInt("v") != 1) {
            throw new IllegalArgumentException("Not a QingTie pairing code");
        }
        JSONArray array = root.optJSONArray("hosts");
        if (array == null) {
            throw new IllegalArgumentException("Missing host list");
        }
        List<String> hosts = new ArrayList<>();
        for (int i = 0; i < array.length(); i++) {
            String host = array.optString(i, "").trim();
            if (!host.isEmpty()) {
                hosts.add(host);
            }
        }
        int port = root.optInt("port");
        String keyHex = root.optString("key");
        if (hosts.isEmpty() || port < 1 || port > 65535 || keyHex == null || keyHex.length() != 64) {
            throw new IllegalArgumentException("Incomplete pairing code");
        }
        return new PairingConfig(hosts, port, keyHex);
    }
}
