// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
package com.pal4unity.game;

import android.app.Activity;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.content.pm.PackageInstaller;
import android.os.Build;
import java.io.File;
import java.io.FileInputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;

/**
 * Hands a new version of the game to the system. The system asks the player, and takes only a package
 * that is signed like the one that is installed; saves and data stay.
 */
@SuppressWarnings("deprecation")
public final class Installer {
    private static final String ACTION = "com.pal4unity.game.INSTALLED";
    private static volatile int state = 1;
    private static volatile String error = "";
    private static BroadcastReceiver ear;

    /** 0 while the system is busy with it or the player is asked. */
    public static int state() { return state; }
    /** Empty when the player has said no. */
    public static String error() { return error; }

    private static void finish(String problem) { error = problem == null ? "" : problem; state = 1; }
    private static String text(Exception e) { return e.getMessage() == null ? e.getClass().getSimpleName() : e.getMessage(); }

    public static void install(final Activity activity, final String path) {
        state = 0; error = "";
        new Thread(new Runnable() {
            @Override public void run() {
                try { hand(activity, new File(path)); } catch (Exception e) { finish(text(e)); }
            }
        }, "pal4.install").start();
    }

    private static void hand(final Activity activity, File file) throws IOException {
        final Context app = activity.getApplicationContext();
        PackageInstaller installer = app.getPackageManager().getPackageInstaller();
        for (PackageInstaller.SessionInfo old : installer.getMySessions()) {
            try { installer.abandonSession(old.getSessionId()); } catch (RuntimeException e) { /* it is over already */ }
        }
        listen(activity, app);
        PackageInstaller.SessionParams p = new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
        p.setAppPackageName(app.getPackageName());
        p.setSize(file.length());
        int id = installer.createSession(p);
        try (PackageInstaller.Session s = installer.openSession(id)) {
            try (InputStream from = new FileInputStream(file); OutputStream to = s.openWrite("base.apk", 0, file.length())) {
                byte[] b = new byte[1 << 17];
                for (int n; (n = from.read(b)) > 0; ) to.write(b, 0, n);
                s.fsync(to);
            }
            /* the system adds its answer to the intent */
            int flags = PendingIntent.FLAG_UPDATE_CURRENT | (Build.VERSION.SDK_INT >= 31 ? PendingIntent.FLAG_MUTABLE : 0);
            Intent answer = new Intent(ACTION).setPackage(app.getPackageName()).putExtra("pal4.id", id);
            s.commit(PendingIntent.getBroadcast(app, id, answer, flags).getIntentSender());
        }
    }

    private static synchronized void listen(final Activity activity, Context app) {
        if (ear != null) app.unregisterReceiver(ear);
        ear = new BroadcastReceiver() {
            @Override public void onReceive(Context c, Intent i) {
                int status = i.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE);
                if (status == PackageInstaller.STATUS_PENDING_USER_ACTION) {
                    Intent ask = i.getParcelableExtra(Intent.EXTRA_INTENT);
                    if (ask == null) { finish("no confirmation"); return; }
                    try { activity.startActivity(ask); } catch (RuntimeException e) { finish(text(e)); }
                    return;
                }
                if (status == PackageInstaller.STATUS_SUCCESS || status == PackageInstaller.STATUS_FAILURE_ABORTED) { finish(""); return; }
                String s = i.getStringExtra(PackageInstaller.EXTRA_STATUS_MESSAGE);
                finish(s == null || s.isEmpty() ? "status " + status : s);
            }
        };
        IntentFilter f = new IntentFilter(ACTION);
        if (Build.VERSION.SDK_INT >= 33) app.registerReceiver(ear, f, Context.RECEIVER_NOT_EXPORTED); else app.registerReceiver(ear, f);
    }
}
