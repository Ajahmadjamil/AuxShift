package com.codewithaj.aux_shift

import android.content.Context
import android.graphics.drawable.Icon
import android.os.Handler
import android.os.Looper
import android.service.quicksettings.Tile
import android.service.quicksettings.TileService

/** Quick Settings tile. Each tap goes to the next mode: Laptop, Phone, Both. */
class ModeTile : TileService() {
    private val main = Handler(Looper.getMainLooper())

    companion object {
        fun added(c: Context) = c.getSharedPreferences("quick", MODE_PRIVATE).getBoolean("tile", false)
        fun setAdded(c: Context, on: Boolean) = c.getSharedPreferences("quick", MODE_PRIVATE).edit().putBoolean("tile", on).apply()
    }

    override fun onTileAdded() = setAdded(this, true)
    override fun onTileRemoved() = setAdded(this, false)

    override fun onStartListening() {
        setAdded(this, true)
        Laptop.worker.execute { show(Laptop.state()) }
    }

    override fun onClick() = Laptop.worker.execute {
        val now = Laptop.state()
        val next = when {
            now == null -> null
            !now.on -> Laptop.setOn(true)
            !now.connected -> now
            else -> Laptop.setMode(Laptop.modes[(Laptop.modes.indexOf(now.mode) + 1) % Laptop.modes.size])
        }
        show(next)
        ModeNotification.update(applicationContext, next)
    }

    private fun show(s: Laptop.State?) = main.post {
        val t = qsTile ?: return@post
        val live = s != null && s.on && s.connected
        t.label = "AuxShift"
        t.subtitle = when {
            s == null -> "Not connected"
            !s.on -> "Off"
            live -> s.mode
            else -> "Not connected"
        }
        t.state = if (s != null && !s.on) Tile.STATE_INACTIVE else if (live) Tile.STATE_ACTIVE else Tile.STATE_UNAVAILABLE
        t.icon = Icon.createWithResource(this, Laptop.icon(if (live) s!!.mode else "Both"))
        t.updateTile()
    }
}
