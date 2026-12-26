package com.qingtie.otp;

import android.Manifest;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.os.Build;
import android.os.Bundle;
import android.provider.Settings;
import android.view.View;
import android.widget.Button;
import android.widget.TextView;
import android.widget.Toast;

import androidx.annotation.NonNull;
import androidx.appcompat.app.AlertDialog;
import androidx.appcompat.app.AppCompatActivity;
import androidx.appcompat.widget.SwitchCompat;
import androidx.core.app.ActivityCompat;
import androidx.core.app.NotificationManagerCompat;
import androidx.core.content.ContextCompat;

import com.google.zxing.integration.android.IntentIntegrator;
import com.google.zxing.integration.android.IntentResult;

public final class MainActivity extends AppCompatActivity {
    private static final int SMS_PERMISSION_REQUEST = 4101;
    private static final int NOTIFICATION_PERMISSION_REQUEST = 4102;

    private TextView pairingText;
    private TextView permissionText;
    private TextView lastStatusText;
    private SwitchCompat enabledSwitch;
    private Button pairButton;
    private Button permissionButton;
    private Button notificationPermissionButton;
    private Button testButton;
    private Button disconnectButton;
    private Button historyButton;
    private boolean hasSmsPermission;
    private boolean hasNotificationAccess;
    private boolean notificationPermissionAsked;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        setContentView(R.layout.activity_main);

        pairingText = findViewById(R.id.tv_pairing);
        permissionText = findViewById(R.id.tv_permission);
        lastStatusText = findViewById(R.id.tv_last_status);
        enabledSwitch = findViewById(R.id.switch_enabled);
        pairButton = findViewById(R.id.btn_pair);
        permissionButton = findViewById(R.id.btn_permission);
        notificationPermissionButton = findViewById(R.id.btn_notification_permission);
        testButton = findViewById(R.id.btn_test);
        disconnectButton = findViewById(R.id.btn_disconnect);
        historyButton = findViewById(R.id.btn_history);

        pairButton.setOnClickListener(v -> startScanner());
        permissionButton.setOnClickListener(v -> requestSmsPermission());
        notificationPermissionButton.setOnClickListener(v -> openNotificationAccessSettings());
        testButton.setOnClickListener(v -> sendTest());
        disconnectButton.setOnClickListener(v -> confirmDisconnect());
        historyButton.setOnClickListener(v -> showHistoryDialog());
        enabledSwitch.setOnCheckedChangeListener((buttonView, isChecked) -> {
            if (buttonView.isPressed()) {
                OtpStore.setEnabled(this, isChecked);
                refreshUi();
            }
        });
    }

    @Override
    protected void onResume() {
        super.onResume();
        refreshUi();
    }

    private void refreshUi() {
        PairingConfig config = OtpStore.loadPairing(this);
        hasSmsPermission = ContextCompat.checkSelfPermission(this, Manifest.permission.RECEIVE_SMS)
                == PackageManager.PERMISSION_GRANTED;
        hasNotificationAccess = NotificationManagerCompat.getEnabledListenerPackages(this)
                .contains(getPackageName());
        boolean paired = config != null;

        if (paired) {
            String host = config.hosts.get(0);
            pairingText.setText("已配对 · " + host + ":" + config.port);
            enabledSwitch.setEnabled(true);
            enabledSwitch.setChecked(OtpStore.isEnabled(this));
            pairButton.setText("重新扫码配对");
        } else {
            pairingText.setText("未配对电脑");
            enabledSwitch.setEnabled(false);
            enabledSwitch.setChecked(false);
            pairButton.setText("扫码配对");
        }

        permissionText.setText("短信权限：" + (hasSmsPermission ? "已允许" : "未允许")
                + " · 通知使用权：" + (hasNotificationAccess ? "已开启" : "未开启"));
        permissionButton.setVisibility(hasSmsPermission ? View.GONE : View.VISIBLE);
        notificationPermissionButton.setVisibility(hasNotificationAccess ? View.GONE : View.VISIBLE);
        testButton.setEnabled(paired && OtpStore.isEnabled(this));
        disconnectButton.setEnabled(paired);
        lastStatusText.setText("最近转发：" + OtpStore.getLastStatus(this));
        syncKeepAliveService(paired && OtpStore.isEnabled(this));
        if (Build.VERSION.SDK_INT >= 33
                && hasSmsPermission
                && !notificationPermissionAsked
                && paired
                && OtpStore.isEnabled(this)
                && ContextCompat.checkSelfPermission(this, Manifest.permission.POST_NOTIFICATIONS)
                != PackageManager.PERMISSION_GRANTED) {
            notificationPermissionAsked = true;
            ActivityCompat.requestPermissions(
                    this,
                    new String[] { Manifest.permission.POST_NOTIFICATIONS },
                    NOTIFICATION_PERMISSION_REQUEST);
        }
    }

    private void syncKeepAliveService(boolean shouldRun) {
        Intent intent = new Intent(this, OtpKeepAliveService.class);
        if (shouldRun) {
            try {
                ContextCompat.startForegroundService(this, intent);
            } catch (Exception ignored) {
                // The notification listener still works if the OEM blocks FGS start.
            }
        } else {
            stopService(intent);
        }
    }

    private void startScanner() {
        IntentIntegrator integrator = new IntentIntegrator(this);
        integrator.setDesiredBarcodeFormats(IntentIntegrator.QR_CODE);
        integrator.setPrompt("扫描电脑上的配对二维码");
        integrator.setBeepEnabled(false);
        integrator.setBarcodeImageEnabled(false);
        integrator.setOrientationLocked(true);
        integrator.initiateScan();
    }

    @Override
    protected void onActivityResult(int requestCode, int resultCode, Intent data) {
        IntentResult result = IntentIntegrator.parseActivityResult(requestCode, resultCode, data);
        if (result == null) {
            super.onActivityResult(requestCode, resultCode, data);
            return;
        }
        String contents = result.getContents();
        if (contents == null) {
            return;
        }
        try {
            PairingConfig.parse(contents);
            OtpStore.savePairing(this, contents);
            OtpStore.setEnabled(this, true);
            OtpStore.setLastStatus(this, "配对成功，等待手机收到验证码");
            Toast.makeText(this, "配对成功", Toast.LENGTH_LONG).show();
            if (!hasSmsPermission) {
                requestSmsPermission();
            }
            refreshUi();
        } catch (Exception ignored) {
            Toast.makeText(this, "这不是轻贴电脑上的配对二维码，请再试一次", Toast.LENGTH_LONG).show();
        }
    }

    private void requestSmsPermission() {
        if (ContextCompat.checkSelfPermission(this, Manifest.permission.RECEIVE_SMS)
                == PackageManager.PERMISSION_GRANTED) {
            refreshUi();
            return;
        }
        ActivityCompat.requestPermissions(
                this,
                new String[] { Manifest.permission.RECEIVE_SMS },
                SMS_PERMISSION_REQUEST);
    }

    private void openNotificationAccessSettings() {
        try {
            startActivity(new Intent(Settings.ACTION_NOTIFICATION_LISTENER_SETTINGS));
        } catch (Exception ignored) {
            Toast.makeText(this, "请在系统设置中搜索「通知使用权」并开启轻贴验证码", Toast.LENGTH_LONG).show();
        }
    }

    @Override
    public void onRequestPermissionsResult(int requestCode, @NonNull String[] permissions,
                                           @NonNull int[] grantResults) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults);
        if (requestCode == SMS_PERMISSION_REQUEST) {
            boolean granted = grantResults.length > 0
                    && grantResults[0] == PackageManager.PERMISSION_GRANTED;
            Toast.makeText(this,
                    granted ? "短信权限已允许，手机收到验证码后会自动转发"
                            : "尚未允许短信权限，手机收到验证码后无法读取",
                    Toast.LENGTH_LONG).show();
            refreshUi();
        }
    }

    private void sendTest() {
        if (!testButton.isEnabled()) {
            return;
        }
        testButton.setEnabled(false);
        new Thread(() -> {
            OtpSender.Result result = OtpSender.sendOtp(getApplicationContext(), "123456", "轻贴测试");
            OtpStore.setLastStatus(getApplicationContext(),
                    result.ok ? "测试验证码已发送到电脑" : result.message);
            OtpHistoryStore.add(
                    getApplicationContext(),
                    "123456",
                    "轻贴测试",
                    OtpValidityParser.DEFAULT_SECONDS,
                    result.ok,
                    result.ok ? "测试验证码 · 已发送到电脑" : result.message);
            runOnUiThread(() -> {
                Toast.makeText(this,
                        result.ok ? "测试验证码已发送到电脑，右下角应该出现弹窗"
                                : "发送失败：请检查电脑端是否开启、手机和电脑是否在同一 Wi-Fi",
                        Toast.LENGTH_LONG).show();
                refreshUi();
            });
        }, "qingtie-otp-test").start();
    }

    private void confirmDisconnect() {
        new AlertDialog.Builder(this)
                .setTitle("解除配对？")
                .setMessage("解除后电脑不会再收到这台手机发来的验证码。需要重新扫描电脑上的二维码才能再次使用。")
                .setNegativeButton("取消", null)
                .setPositiveButton("解除配对", (dialog, which) -> {
                    OtpStore.clearPairing(this);
                    Toast.makeText(this, "已解除配对", Toast.LENGTH_SHORT).show();
                    refreshUi();
                })
                .show();
    }

    private void showHistoryDialog() {
        String text = OtpHistoryStore.formatForDialog(this);
        new AlertDialog.Builder(this)
                .setTitle("转发记录与日志")
                .setMessage(text)
                .setPositiveButton("关闭", null)
                .setNeutralButton("复制全部", (dialog, which) -> copyTextToClipboard(text))
                .setNegativeButton("清空记录", (dialog, which) -> {
                    OtpHistoryStore.clear(this);
                    OtpStore.setLastStatus(this, "还没有发送记录");
                    Toast.makeText(this, "已清空转发记录", Toast.LENGTH_SHORT).show();
                    refreshUi();
                })
                .show();
    }

    private void copyTextToClipboard(String text) {
        ClipboardManager clipboard = (ClipboardManager) getSystemService(Context.CLIPBOARD_SERVICE);
        if (clipboard != null) {
            clipboard.setPrimaryClip(ClipData.newPlainText("轻贴验证码转发记录", text));
            Toast.makeText(this, "已复制全部记录", Toast.LENGTH_SHORT).show();
        }
    }
}
