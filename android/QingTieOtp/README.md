# 轻贴验证码 · 安卓伴生端

把安卓手机收到的验证码（普通短信，以及小米 / 红米 HyperOS 的「应用号」验证码通知）发送到同一 Wi-Fi 下的轻贴电脑端。电脑端会在当前屏幕右下角弹出一张验证码卡片，按短信里写的实际有效期倒计时，并显示是哪个软件发来的。当前版本：**1.1.1**。

## 安装与配对

1. 在电脑轻贴主界面左下角打开「手机验证码」→「开启手机验证码接力」，电脑会显示二维码。
2. 把发布包内的 `QingTieOtp.apk` 传到安卓手机并安装（Android 8.0+，使用调试签名，适合自用测试）。
3. 打开「轻贴验证码」→「扫码配对」，扫描电脑上的二维码；配对成功后按提示允许「接收短信」，再点页面上的「**开启通知使用权（读取应用号验证码）**」，在系统页面开启「轻贴验证码」的通知使用权。
4. 点「发送测试验证码」可向电脑发送 `123456` 测试弹窗；真实验证码到达时无需打开 App。
5. 主界面「查看转发记录与日志」可查看本机保存的最近 100 条转发记录与发送结果；新版本安装后开始累积。点「发送测试验证码」发出的 `123456` 也会记录，来源显示「轻贴测试」。

## 行为

- 普通短信通过 `SmsReceiver`（`SMS_RECEIVED`）触发，用 `OtpParser` 提取 4–8 位验证码；不转发整条短信。
- 验证码通知通过 `OtpNotificationListener`（`NotificationListenerService`）读取，只处理系统短信 / 信息应用（如 `com.android.mms`）的通知。优先读取 MIUI 验证码焦点通知的 `miui.focus.param`，否则从通知标题 / 正文中识别验证码。**小米「应用号」验证码不会进入普通短信数据库，也不会触发 `SMS_RECEIVED`，必须开启通知使用权。**
- 短信广播和通知通道共用 `OtpForwarder`，同一验证码 20 秒内只发送一次。
- 从短信 / 通知里识别「6 分钟内有效」「有效期 10 分钟」「30 秒内有效」「valid for 10 minutes」等有效期写法，并按实际时长发送给电脑端（找不到时按 5 分钟）；同时优先从【短信签名】、通知标题 / 焦点通知来源提取发送方品牌，例如「转转」「哔哩哔哩」，随密文一起发送。
- 配对信息（电脑的局域网地址、端口、随机 256 位密钥）保存在手机本地 SharedPreferences。手机不保存短信 / 通知正文，但**转发记录（时间、来源软件、验证码、有效期、发送成功 / 失败原因）会保存在本机，最多 100 条**，可在「查看转发记录与日志」中查看、复制或清空。
- 1.1.1 起「发送测试验证码」也会写入转发记录（`123456`、来源「轻贴测试」、有效期 5 分钟）；电脑端同样会记录测试验证码。1.1.0 及之前未记录的旧测试发送不会补录。
- 每条消息使用 AES-256-GCM 加密封装后发到电脑端 TCP 端口；配对密钥不在局域网中传输。
- 电脑端弹窗按短信里的实际有效期倒计时（未注明时 5 分钟），点「仅复制」或「复制并粘贴」成功后自动收起；到达有效期（倒计时 0:00）后会自动关闭，不再保留过期卡片。
- 1.0.2 起新增**前台常驻服务**（`OtpKeepAliveService`）：自动转发开启时在状态栏保留低优先级通知「轻贴验证码正在后台运行」，防止 HyperOS 的 Greezer 后台冻结导致短信广播和通知监听不触发；关闭自动转发或解除配对时停止。
- 手机端可在设置区暂停「收到短信时自动转发」，或解除配对。解除后需要重新扫描新的二维码。

## 权限

- `INTERNET`：连接同一局域网内的电脑。
- `RECEIVE_SMS`：读取手机收到的验证码短信。首次使用需在系统弹窗中允许；本应用不是默认短信应用，也不会修改或发送短信。
- `CAMERA`：仅用于扫描电脑上的配对二维码（由 ZXing 扫码库申请）。
- 系统「**通知使用权**」（`NotificationListenerService`）：读取系统短信 / 信息应用的验证码通知，是小米「应用号」验证码的必要通道。必须由用户在系统页面手动（或由 adb）开启；应用内「开启通知使用权」按钮会跳到该页面。
- `FOREGROUND_SERVICE` / `FOREGROUND_SERVICE_SPECIAL_USE`：后台常驻转发服务（`OtpKeepAliveService`）。
- `POST_NOTIFICATIONS`：Android 13+ 显示「轻贴验证码正在后台运行」的常驻通知；配对后 App 会弹出一次权限请求。拒绝也不影响转发服务运行。

## 小米 / 红米 HyperOS 特别注意

1. 「设置 → 应用设置 → 应用管理 → 轻贴验证码 → 权限管理 → **其他权限 → 通知类短信 → 始终允许**」。它不在「短信」权限列表里。找不到时，可在开启 USB 调试并连接电脑后运行：

   ```powershell
   adb shell appops set com.qingtie.otp 10018 allow
   ```

2. 「轻贴验证码」页面 →「开启通知使用权（读取应用号验证码）」，或「设置 → 通知管理 / 通知使用权 → 轻贴验证码 → 允许」。也可用 adb 仅授权本应用：

   ```powershell
   adb shell cmd notification allow_listener com.qingtie.otp/com.qingtie.otp.OtpNotificationListener
   ```

3. 重新安装或升级 APK 后，小米可能重置「通知类短信」权限。若再次收不到，请重做第 1 步并重新打开「轻贴验证码」。普通手机号的短信只依赖短信权限；服务号 / 应用号 / 验证码通知需要两项权限都开启。

4. HyperOS 的 **Greezer 后台冻结**会让后台 App 收不到短信广播和通知回调（日志里可见 `Greezer Denial`）。请额外确认：
   - 「设置 → 应用设置 → 应用管理 → 轻贴验证码 → 自启动」已开启；
   - 「设置 → 应用设置 → 应用管理 → 轻贴验证码 → 电量详情 → 省电策略」选「**无限制**」；
   - 允许「轻贴验证码」发送通知，状态栏保留「轻贴验证码正在后台运行」常驻通知；
   - **不要在最近任务里把「轻贴验证码」向上划掉**；只是按 Home 或切到其他 App 不会影响。
   - 若通过 USB 调试修复，可在启动 App 后执行（只修改轻贴验证码这一项）：

   ```powershell
   adb shell appops set com.qingtie.otp 10018 allow
   adb shell appops set com.qingtie.otp 10008 allow
   adb shell cmd deviceidle whitelist +com.qingtie.otp
   ```

   真正解除 Greezer 冻结还需要在系统电池策略页把「轻贴验证码」设为「无限制」，或在系统设置里确认它出现在「无限制应用」名单中。

## 构建

要求 JDK 17、Android SDK Platform 34、Build-Tools 34.0.0。Gradle 项目没有内置 wrapper，请使用 Gradle 8.7 或兼容版本：

```powershell
$env:JAVA_HOME = 'C:\path\to\jdk-17'
$env:ANDROID_HOME = 'C:\path\to\android-sdk'
$env:GRADLE_USER_HOME = 'C:\path\to\gradle-home'
$env:Path = "$env:JAVA_HOME\bin;$env:Path"
gradle -p android/QingTieOtp testDebugUnitTest assembleDebug --no-daemon
```

APK 输出：`android/QingTieOtp/app/build/outputs/apk/debug/app-debug.apk`。发布包中的安装文件名为 `QingTieOtp.apk`，构建类型为 debug、使用 Android 调试证书签名；不需要登录账号，也不依赖 Google Play 服务。

如果后续要做应用商店分发：需要换用正式发布证书、核对各应用商店对 `RECEIVE_SMS`、通知监听和前台服务的上架政策。当前版本定位为自用侧载安装包。

## 测试

```powershell
gradle -p android/QingTieOtp testDebugUnitTest --no-daemon
```

共 26 项 JVM 单元测试：

- `OtpParserTest`（10）：中文银行 / 登录 / 英文 / 全角数字 / 验证码在关键词前后的模板，过滤手机号、卡号尾号、金额、有效时长等误识别。
- `OtpCryptoTest`（3）：AES-256-GCM 往返、错误密钥拒绝、篡改拒绝。
- `PairingConfigTest`（3）：二维码配对数据解析、无关二维码拒绝、空主机列表拒绝。
- `OtpNotificationExtractorTest`（5）：HyperOS 应用号验证码通知（`miui.focus.param`）、普通通知文本、无关通知与错误场景过滤、来源与 6 分钟有效期解析。
- `OtpValidityAndSourceTest`（5）：中文 / 英文有效期（分钟、秒、全角数字）与默认回退；短信【签名】、通知标题、`[应用号]` 前缀与焦点通知来源提取。

**真机实测（Xiaomi 15 / HyperOS 3.0.307 / Android 16）**：在授予「通知使用权」并开启 MIUI「通知类短信」后，16:38:40 的「应用号」哔哩哔哩验证码通知被成功提取并发送；手机端「最近转发」显示「已发送到电脑 · 16:38:40」，电脑右下角出现弹窗。  
1.0.2 起排查并修复了后台冻结：17:01 前后台失败时系统日志出现 `Greezer Denial: SMS_RECEIVED`，把轻贴验证码加入电池「无限制」仍不足，随后加入前台常驻服务；1.0.3 在手机处于桌面 / 其他 App 时，17:08:18 的验证码成功由后台转发（手机端「已发送到电脑 · 17:08:18」，用户确认电脑收到弹窗）。  
1.1.0 新增本机转发记录与日志对话框。其他手机品牌 / 短信应用的通知样式可能需要后续适配；其他应用商店对 `RECEIVE_SMS`、通知监听与前台服务的上架政策也各不相同。
