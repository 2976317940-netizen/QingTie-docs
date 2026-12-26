package com.qingtie.otp;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.provider.Telephony;
import android.telephony.SmsMessage;

/** Receives incoming SMS broadcasts, extracts an OTP and forwards only the code. */
public final class SmsReceiver extends BroadcastReceiver {
    @Override
    public void onReceive(Context context, Intent intent) {
        if (intent == null || !Telephony.Sms.Intents.SMS_RECEIVED_ACTION.equals(intent.getAction())) {
            return;
        }
        if (!OtpStore.isEnabled(context) || OtpStore.loadPairing(context) == null) {
            return;
        }

        SmsMessage[] messages;
        try {
            messages = Telephony.Sms.Intents.getMessagesFromIntent(intent);
        } catch (Exception ignored) {
            return;
        }
        if (messages == null || messages.length == 0) {
            return;
        }

        StringBuilder body = new StringBuilder();
        String sender = "";
        for (SmsMessage message : messages) {
            if (message == null) {
                continue;
            }
            try {
                String address = message.getDisplayOriginatingAddress();
                if (sender.isEmpty() && address != null) {
                    sender = address;
                }
                String part = message.getDisplayMessageBody();
                if (part == null) {
                    part = message.getMessageBody();
                }
                if (part != null) {
                    body.append(part);
                }
            } catch (Exception ignored) {
            }
        }

        String code = OtpParser.extract(body.toString());
        if (code == null) {
            return;
        }

        String bodyText = body.toString();
        final String safeSender = OtpSourceParser.forSms(bodyText, sender);
        final String safeCode = code;
        final int validForSeconds = OtpValidityParser.extractSecondsOrDefault(bodyText);
        final PendingResult pending = goAsync();
        final Context appContext = context.getApplicationContext();
        OtpForwarder.forward(appContext, safeCode, safeSender, validForSeconds, pending::finish);
    }
}
