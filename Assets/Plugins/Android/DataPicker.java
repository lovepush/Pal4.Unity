// Pal4.Unity - Copyright (C) 2026. GPL-3.0-or-later.
package com.pal4unity.game;

import android.app.Activity;
import android.app.Fragment;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.os.ParcelFileDescriptor;

/** Lets the player choose the data package. The game reads it through the open descriptor; nothing is copied here. */
@SuppressWarnings("deprecation")
public final class DataPicker extends Fragment {
    private static final int REQUEST = 4104;
    private static volatile int state = 1, descriptor = -1;
    private static volatile String error = "";
    private static ParcelFileDescriptor open;

    public static int state() { return state; }
    public static int descriptor() { return descriptor; }
    public static String error() { return error; }

    public static void open(final Activity activity) {
        state = 0; descriptor = -1; error = "";
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try { activity.getFragmentManager().beginTransaction().add(new DataPicker(), "pal4.data").commitAllowingStateLoss(); }
                catch (RuntimeException e) { finish(String.valueOf(e.getMessage())); }
            }
        });
    }

    private static void finish(String problem) { error = problem == null ? "" : problem; state = 1; }

    @Override public void onCreate(Bundle saved) {
        super.onCreate(saved);
        if (saved != null) { finish(""); return; }
        Intent i = new Intent(Intent.ACTION_OPEN_DOCUMENT);
        i.addCategory(Intent.CATEGORY_OPENABLE);
        i.setType("*/*");
        try { startActivityForResult(i, REQUEST); } catch (RuntimeException e) { finish(String.valueOf(e.getMessage())); }
    }

    @Override public void onActivityResult(int request, int result, Intent data) {
        if (request != REQUEST) return;
        String problem = "";
        Uri uri = result == Activity.RESULT_OK && data != null ? data.getData() : null;
        if (uri != null) try {
            if (open != null) open.close();
            open = getActivity().getContentResolver().openFileDescriptor(uri, "r");
            if (open == null) problem = "no file"; else descriptor = open.getFd();
        } catch (Exception e) { problem = String.valueOf(e.getMessage()); }
        finish(problem);
        getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss();
    }
}
