package com.homesync.app;

import android.Manifest;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.os.Build;
import android.util.Log;
import androidx.core.app.ActivityCompat;
import androidx.core.content.ContextCompat;
import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;
import com.getcapacitor.annotation.Permission;

@CapacitorPlugin(
    name = "TimerService",
    permissions = {
        @Permission(
            alias = "notifications",
            strings = { "android.permission.POST_NOTIFICATIONS" }
        )
    }
)
public class TimerPlugin extends Plugin {
    private static final String TAG = "TimerPlugin";

    @PluginMethod
    public void startTimer(PluginCall call) {
        Integer seconds = call.getInt("seconds");
        String message = call.getString("message", "Timer de Receita");

        Log.d(TAG, "startTimer called with seconds=" + seconds + " message=" + message);

        if (seconds == null || seconds <= 0) {
            call.reject("Parâmetro 'seconds' inválido");
            return;
        }

        // Ensure notification permission on Android 13+
        if (Build.VERSION.SDK_INT >= 33) {
            int permResult = ContextCompat.checkSelfPermission(
                getContext(), Manifest.permission.POST_NOTIFICATIONS
            );
            Log.d(TAG, "POST_NOTIFICATIONS permission: " + (permResult == PackageManager.PERMISSION_GRANTED ? "GRANTED" : "DENIED"));
            if (permResult != PackageManager.PERMISSION_GRANTED) {
                Log.w(TAG, "Requesting POST_NOTIFICATIONS permission");
                ActivityCompat.requestPermissions(
                    getActivity(),
                    new String[]{ Manifest.permission.POST_NOTIFICATIONS },
                    1001
                );
                // Still try to start the service
            }
        }

        try {
            Intent intent = new Intent(getContext(), TimerService.class);
            intent.putExtra("seconds", (int) seconds);
            intent.putExtra("message", message);

            Log.d(TAG, "Starting foreground service...");
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                getContext().startForegroundService(intent);
            } else {
                getContext().startService(intent);
            }
            Log.d(TAG, "Foreground service started successfully");

            call.resolve();
        } catch (Exception e) {
            Log.e(TAG, "Error starting timer service", e);
            call.reject("Erro ao iniciar timer: " + e.getMessage());
        }
    }

    @PluginMethod
    public void stopTimer(PluginCall call) {
        Log.d(TAG, "stopTimer called");
        try {
            Intent intent = new Intent(getContext(), TimerService.class);
            intent.setAction("STOP");
            getContext().startService(intent);
            call.resolve();
        } catch (Exception e) {
            Log.e(TAG, "Error stopping timer service", e);
            call.reject("Erro ao parar timer: " + e.getMessage());
        }
    }

    @PluginMethod
    public void requestNotificationPermission(PluginCall call) {
        Log.d(TAG, "requestNotificationPermission called");
        if (Build.VERSION.SDK_INT >= 33) {
            if (ContextCompat.checkSelfPermission(getContext(), Manifest.permission.POST_NOTIFICATIONS)
                    != PackageManager.PERMISSION_GRANTED) {
                ActivityCompat.requestPermissions(
                    getActivity(),
                    new String[]{ Manifest.permission.POST_NOTIFICATIONS },
                    1001
                );
            }
        }
        call.resolve();
    }
}
