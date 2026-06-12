package com.homesync.app;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Intent;
import android.os.Build;
import android.os.CountDownTimer;
import android.os.IBinder;
import android.util.Log;
import androidx.core.app.NotificationCompat;

public class TimerService extends Service {
    private static final String TAG = "TimerService";
    private static final String CHANNEL_ID = "homesync_timer_v2";
    private static final String CHANNEL_DONE_ID = "homesync_timer_done";
    private static final int NOTIFICATION_ID = 1001;
    private static final int DONE_NOTIFICATION_ID = 1002;

    private CountDownTimer countDownTimer;
    private int totalSeconds;
    private int remainingSeconds;
    private String timerMessage;

    @Override
    public void onCreate() {
        super.onCreate();
        Log.d(TAG, "TimerService onCreate");
        createNotificationChannels();
    }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        Log.d(TAG, "onStartCommand called");

        if (intent == null) {
            Log.w(TAG, "Intent is null, stopping");
            stopSelf();
            return START_NOT_STICKY;
        }

        String action = intent.getAction();
        if ("STOP".equals(action)) {
            Log.d(TAG, "Stopping timer");
            stopTimer();
            return START_NOT_STICKY;
        }

        totalSeconds = intent.getIntExtra("seconds", 0);
        remainingSeconds = totalSeconds;
        timerMessage = intent.getStringExtra("message");
        if (timerMessage == null) timerMessage = "Timer de Receita";

        Log.d(TAG, "Starting timer for " + totalSeconds + " seconds: " + timerMessage);

        if (totalSeconds <= 0) {
            stopSelf();
            return START_NOT_STICKY;
        }

        // CRITICAL: Call startForeground immediately with type on API 34+ to prevent MissingForegroundServiceTypeException
        Notification notification = buildNotification();
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            startForeground(NOTIFICATION_ID, notification, android.content.pm.ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE);
        } else {
            startForeground(NOTIFICATION_ID, notification);
        }
        Log.d(TAG, "startForeground called successfully");

        startCountdown();
        return START_NOT_STICKY;
    }

    private void startCountdown() {
        if (countDownTimer != null) {
            countDownTimer.cancel();
        }

        countDownTimer = new CountDownTimer(remainingSeconds * 1000L, 1000) {
            @Override
            public void onTick(long millisUntilFinished) {
                remainingSeconds = (int) Math.ceil(millisUntilFinished / 1000.0);
                updateNotification();
            }

            @Override
            public void onFinish() {
                Log.d(TAG, "Timer finished!");
                remainingSeconds = 0;
                NotificationManager manager = (NotificationManager) getSystemService(NOTIFICATION_SERVICE);
                if (manager != null) {
                    manager.notify(DONE_NOTIFICATION_ID, buildCompletionNotification());
                }
                stopForeground(true);
                stopSelf();
            }
        };
        countDownTimer.start();
    }

    private void stopTimer() {
        if (countDownTimer != null) {
            countDownTimer.cancel();
            countDownTimer = null;
        }
        stopForeground(true);
        stopSelf();
    }

    private void createNotificationChannels() {
        NotificationManager manager = (NotificationManager) getSystemService(NOTIFICATION_SERVICE);
        if (manager == null) {
            Log.e(TAG, "NotificationManager is null!");
            return;
        }

        // Ongoing timer channel (default importance = shows in status bar, no sound)
        NotificationChannel timerChannel = new NotificationChannel(
            CHANNEL_ID,
            "Cronômetro de Receita",
            NotificationManager.IMPORTANCE_DEFAULT
        );
        timerChannel.setDescription("Mostra o cronômetro ativo durante receitas");
        timerChannel.setShowBadge(false);
        timerChannel.setSound(null, null);
        manager.createNotificationChannel(timerChannel);

        // Completion channel (high importance = sound + popup)
        NotificationChannel doneChannel = new NotificationChannel(
            CHANNEL_DONE_ID,
            "Timer Concluído",
            NotificationManager.IMPORTANCE_HIGH
        );
        doneChannel.setDescription("Avisa quando o timer de receita termina");
        doneChannel.enableVibration(true);
        doneChannel.setVibrationPattern(new long[]{0, 500, 250, 500, 250, 500});
        manager.createNotificationChannel(doneChannel);

        Log.d(TAG, "Notification channels created");
    }

    private Notification buildNotification() {
        // Tap to open app
        Intent openIntent = new Intent(this, MainActivity.class);
        openIntent.setFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        PendingIntent openPending = PendingIntent.getActivity(
            this, 0, openIntent,
            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE
        );

        // Stop action button
        Intent stopIntent = new Intent(this, TimerService.class);
        stopIntent.setAction("STOP");
        PendingIntent stopPending = PendingIntent.getService(
            this, 1, stopIntent,
            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE
        );

        int minutes = remainingSeconds / 60;
        int seconds = remainingSeconds % 60;
        String timeText = String.format("%d:%02d", minutes, seconds);

        NotificationCompat.Builder builder = new NotificationCompat.Builder(this, CHANNEL_ID)
            .setContentTitle(timeText)
            .setContentText(timerMessage)
            .setSmallIcon(android.R.drawable.ic_menu_recent_history)
            .setOngoing(true)
            .setOnlyAlertOnce(true)
            .setSilent(true)
            .setContentIntent(openPending)
            .addAction(android.R.drawable.ic_delete, "Parar", stopPending)
            .setCategory(NotificationCompat.CATEGORY_STOPWATCH)
            .setVisibility(NotificationCompat.VISIBILITY_PUBLIC)
            .setColor(0xFFFF6B35)
            .setForegroundServiceBehavior(NotificationCompat.FOREGROUND_SERVICE_IMMEDIATE);

        // Use native chronometer countdown for live timer display
        builder.setUsesChronometer(true)
               .setChronometerCountDown(true)
               .setWhen(System.currentTimeMillis() + remainingSeconds * 1000L);

        return builder.build();
    }

    private Notification buildCompletionNotification() {
        Intent openIntent = new Intent(this, MainActivity.class);
        openIntent.setFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        PendingIntent openPending = PendingIntent.getActivity(
            this, 0, openIntent,
            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE
        );

        return new NotificationCompat.Builder(this, CHANNEL_DONE_ID)
            .setContentTitle("⏰ Tempo esgotado!")
            .setContentText(timerMessage)
            .setSmallIcon(android.R.drawable.ic_menu_recent_history)
            .setContentIntent(openPending)
            .setAutoCancel(true)
            .setCategory(NotificationCompat.CATEGORY_ALARM)
            .setDefaults(NotificationCompat.DEFAULT_ALL)
            .setPriority(NotificationCompat.PRIORITY_HIGH)
            .setVisibility(NotificationCompat.VISIBILITY_PUBLIC)
            .setColor(0xFFEF4444)
            .build();
    }

    private void updateNotification() {
        NotificationManager manager = (NotificationManager) getSystemService(NOTIFICATION_SERVICE);
        if (manager != null) {
            manager.notify(NOTIFICATION_ID, buildNotification());
        }
    }

    @Override
    public IBinder onBind(Intent intent) {
        return null;
    }

    @Override
    public void onDestroy() {
        Log.d(TAG, "TimerService onDestroy");
        if (countDownTimer != null) {
            countDownTimer.cancel();
        }
        super.onDestroy();
    }
}
