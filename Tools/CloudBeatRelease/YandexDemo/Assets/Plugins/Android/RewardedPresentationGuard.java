package com.dogmaruz.cloudbeat;

import android.app.Activity;
import android.app.Application;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.util.Log;

public final class RewardedPresentationGuard implements Application.ActivityLifecycleCallbacks {
    public interface TimeoutListener {
        void onTimeout();
    }

    private static final String SDK_AD_ACTIVITY = "com.yandex.mobile.ads.common.AdActivity";
    private static final long IMPRESSION_TIMEOUT_MS = 15_000;
    private static final long DISMISS_TIMEOUT_MS = 90_000;
    private static final Handler MAIN = new Handler(Looper.getMainLooper());
    private static RewardedPresentationGuard active;

    private final int request;
    private final Application application;
    private final TimeoutListener listener;
    private final Runnable timeout = this::onTimeout;
    private Activity adActivity;
    private boolean hasImpression;

    private RewardedPresentationGuard(Activity host, int request, TimeoutListener listener) {
        this.application = host.getApplication();
        this.request = request;
        this.listener = listener;
    }

    public static void arm(Activity host, int request, TimeoutListener listener) {
        MAIN.post(() -> {
            if (active != null) active.stop();
            active = new RewardedPresentationGuard(host, request, listener);
            active.application.registerActivityLifecycleCallbacks(active);
            MAIN.postDelayed(active.timeout, IMPRESSION_TIMEOUT_MS);
        });
    }

    public static void markImpression(int request) {
        MAIN.post(() -> {
            RewardedPresentationGuard guard = active;
            if (guard == null || guard.request != request || guard.hasImpression) return;
            guard.hasImpression = true;
            MAIN.removeCallbacks(guard.timeout);
            MAIN.postDelayed(guard.timeout, DISMISS_TIMEOUT_MS);
        });
    }

    public static void disarm(int request) {
        MAIN.post(() -> {
            if (active != null && active.request == request) active.stop();
        });
    }

    private void stop() {
        MAIN.removeCallbacks(timeout);
        application.unregisterActivityLifecycleCallbacks(this);
        if (active == this) active = null;
    }

    private void onTimeout() {
        if (active != this) return;
        stop();
        Log.w("FloodedRuinsAds", hasImpression
                ? "Rewarded ad did not dismiss."
                : "Rewarded ad did not report an impression.");
        try {
            listener.onTimeout();
        } finally {
            if (adActivity != null && !adActivity.isFinishing() && !adActivity.isDestroyed())
                adActivity.finish();
        }
    }

    @Override public void onActivityCreated(Activity activity, Bundle state) {
        if (SDK_AD_ACTIVITY.equals(activity.getClass().getName())) adActivity = activity;
    }

    @Override public void onActivityDestroyed(Activity activity) {
        if (adActivity == activity) adActivity = null;
    }

    @Override public void onActivityStarted(Activity activity) {}
    @Override public void onActivityResumed(Activity activity) {
        if (SDK_AD_ACTIVITY.equals(activity.getClass().getName())) adActivity = activity;
    }
    @Override public void onActivityPaused(Activity activity) {}
    @Override public void onActivityStopped(Activity activity) {}
    @Override public void onActivitySaveInstanceState(Activity activity, Bundle state) {}
}
