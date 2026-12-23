package com.codewithaj.aux_shift

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.graphics.drawable.Icon

/**
 * Notification with Laptop / Phone / Both buttons, shown while the phone is connected.
 * The desktop app reports every change (see [LaptopReceiver]), so nothing runs in the background here.
 */
object ModeNotification {
    private const val CHANNEL = "mode"
    private const val ID = 1
    private const val CHOOSE = "com.codewithaj.aux_shift.CHOOSE"
    private const val DISMISSED = "com.codewithaj.aux_shift.DISMISSED"

    // The laptop repeats its report every minute. Without one the connection is gone, and so is the notification.
    private const val TIMEOUT_MS = 150_000L

    private fun prefs(c: Context) = c.getSharedPreferences("quick", Context.MODE_PRIVATE)
    private fun manager(c: Context) = c.getSystemService(NotificationManager::class.java)

    fun wanted(c: Context) = prefs(c).getBoolean("notification", false)
    fun allowed(c: Context) = manager(c).areNotificationsEnabled()

    fun setWanted(c: Context, on: Boolean) {
        prefs(c).edit().putBoolean("notification", on).apply()
        if (on) refresh(c) else manager(c).cancel(ID)
    }

    /** Asks the laptop, then shows the notification again even if it was swiped away. */
    fun refresh(c: Context) {
        val app = c.applicationContext
        if (wanted(app)) Laptop.worker.execute { update(app, Laptop.state(), fresh = true) }
    }

    /** [fresh]: a new connection, which brings back a notification the user swiped away. */
    fun update(c: Context, s: Laptop.State?, fresh: Boolean = false) {
        if (!wanted(c)) return
        if (s == null || !s.on || !s.connected || s.mode !in Laptop.modes) {
            manager(c).cancel(ID)
            return
        }
        if (fresh) prefs(c).edit().putBoolean("dismissed", false).apply()
        if (prefs(c).getBoolean("dismissed", false)) return

        manager(c).createNotificationChannel(
            NotificationChannel(CHANNEL, "Sound controls", NotificationManager.IMPORTANCE_LOW).apply { setShowBadge(false) })
        val open = PendingIntent.getActivity(c, 0, Intent(c, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE)
        val b = Notification.Builder(c, CHANNEL)
            .setSmallIcon(Laptop.icon(s.mode))
            .setColor(c.getColor(R.color.icon))
            .setContentTitle(if (s.mode == "Both") "Laptop and phone" else s.mode)
            .setContentText(Laptop.hint(s.mode))
            .setContentIntent(open)
            .setDeleteIntent(broadcast(c, 10, Intent(DISMISSED)))
            .setOngoing(true)
            .setOnlyAlertOnce(true)
            .setShowWhen(false)
            .setLocalOnly(true)
            .setVisibility(Notification.VISIBILITY_PUBLIC)
            .setTimeoutAfter(TIMEOUT_MS)
        Laptop.modes.forEachIndexed { i, m ->
            val tap = broadcast(c, i, Intent(CHOOSE).putExtra("mode", m))
            b.addAction(Notification.Action.Builder(Icon.createWithResource(c, Laptop.icon(m)), if (m == s.mode) "\u2713 $m" else m, tap).build())
        }
        manager(c).notify(ID, b.build())
    }

    private fun broadcast(c: Context, code: Int, i: Intent) = PendingIntent.getBroadcast(
        c, code, i.setClass(c, ButtonReceiver::class.java), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)

    /** Taps on the notification's buttons. */
    class ButtonReceiver : BroadcastReceiver() {
        override fun onReceive(c: Context, i: Intent) {
            if (i.action == DISMISSED) prefs(c).edit().putBoolean("dismissed", true).apply()
            val mode = i.getStringExtra("mode") ?: return
            val pending = goAsync()
            Laptop.worker.execute {
                try { update(c, Laptop.setMode(mode)) } finally { pending.finish() }
            }
        }
    }
}

/** Reports from the desktop app, sent through adb. The manifest lets only the adb shell send them. */
class LaptopReceiver : BroadcastReceiver() {
    override fun onReceive(c: Context, i: Intent) {
        val connected = i.getBooleanExtra("connected", false)
        val state = Laptop.State(connected, i.getStringExtra("mode") ?: "", connected)
        ModeNotification.update(c, state, i.getBooleanExtra("fresh", false))
    }
}
