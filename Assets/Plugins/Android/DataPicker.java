// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
package com.pal4unity.game;

import android.app.Activity;
import android.app.Fragment;
import android.content.ContentResolver;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.os.ParcelFileDescriptor;
import android.provider.OpenableColumns;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;

/**
 * The file chooser of the system. The large data package is read through the open descriptor and never copied;
 * packs and saves are copied to the cache with their names; a file of the game can be written to a place outside.
 */
@SuppressWarnings("deprecation")
public final class DataPicker extends Fragment {
    private static final int REQUEST = 4104;
    private static final int OPEN = 0, COPY = 1, SAVE = 2;
    private static volatile int state = 1, descriptor = -1, saved = 0;
    private static volatile String error = "", path = "";
    private static int way;
    private static String source, name;
    private static ParcelFileDescriptor open;

    public static int state() { return state; }
    public static int descriptor() { return descriptor; }
    public static int saved() { return saved; }
    public static String error() { return error; }
    public static String path() { return path; }

    public static void open(Activity activity) { start(activity, OPEN); }
    public static void copy(Activity activity) { start(activity, COPY); }
    public static void save(Activity activity, String file, String title) { source = file; name = title; start(activity, SAVE); }

    private static void start(final Activity activity, int how) {
        state = 0; descriptor = -1; saved = 0; error = ""; path = ""; way = how;
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try { activity.getFragmentManager().beginTransaction().add(new DataPicker(), "pal4.data").commitAllowingStateLoss(); }
                catch (RuntimeException e) { finish(text(e)); }
            }
        });
    }

    private static String text(Exception e) { return e.getMessage() == null ? e.getClass().getSimpleName() : e.getMessage(); }
    private static void finish(String problem) { error = problem == null ? "" : problem; state = 1; }

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        if (state != null) { finish(""); return; }
        Intent i = new Intent(way == SAVE ? Intent.ACTION_CREATE_DOCUMENT : Intent.ACTION_OPEN_DOCUMENT);
        i.addCategory(Intent.CATEGORY_OPENABLE);
        i.setType(way == SAVE ? "application/zip" : "*/*");
        if (way == SAVE) i.putExtra(Intent.EXTRA_TITLE, name);
        try { startActivityForResult(i, REQUEST); } catch (RuntimeException e) { finish(text(e)); }
    }

    @Override public void onActivityResult(int request, int result, Intent data) {
        if (request != REQUEST) return;
        final Uri uri = result == Activity.RESULT_OK && data != null ? data.getData() : null;
        final ContentResolver files = getActivity().getContentResolver();
        final File cache = new File(getActivity().getCacheDir(), "in");
        getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
        if (uri == null) { finish(""); return; }
        if (way == OPEN) {
            String problem = "";
            try {
                if (open != null) open.close();
                open = files.openFileDescriptor(uri, "r");
                if (open == null) problem = "no file"; else descriptor = open.getFd();
            } catch (Exception e) { problem = text(e); }
            finish(problem);
            return;
        }
        new Thread(new Runnable() {
            @Override public void run() {
                try {
                    if (way == SAVE) {
                        try (InputStream from = new FileInputStream(source); OutputStream to = files.openOutputStream(uri, "wt")) { pump(from, to); }
                        saved = 1;
                    } else {
                        File[] old = cache.listFiles();
                        if (old != null) for (File f : old) f.delete();
                        if (!cache.isDirectory() && !cache.mkdirs()) throw new IOException("no cache folder");
                        File to = new File(cache, title(files, uri));
                        try (InputStream from = files.openInputStream(uri); OutputStream out = new FileOutputStream(to)) { pump(from, out); }
                        path = to.getAbsolutePath();
                    }
                    finish("");
                } catch (Exception e) { finish(text(e)); }
            }
        }, "pal4.copy").start();
    }

    private static void pump(InputStream from, OutputStream to) throws IOException {
        if (from == null || to == null) throw new IOException("no file");
        byte[] b = new byte[1 << 17];
        for (int n; (n = from.read(b)) > 0; ) to.write(b, 0, n);
        to.flush();
    }

    /** The name that the player sees, without anything that would lead out of the folder. */
    private static String title(ContentResolver files, Uri uri) {
        String s = null;
        try (Cursor c = files.query(uri, new String[] { OpenableColumns.DISPLAY_NAME }, null, null, null)) { if (c != null && c.moveToFirst()) s = c.getString(0); }
        catch (RuntimeException e) { s = null; }
        if (s == null || s.isEmpty()) s = "file.zip";
        s = s.replace('/', '_').replace('\\', '_');
        return s.startsWith(".") ? "_" + s : s;
    }
}
