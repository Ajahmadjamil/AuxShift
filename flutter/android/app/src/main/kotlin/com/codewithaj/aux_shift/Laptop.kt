package com.codewithaj.aux_shift

import org.json.JSONObject
import java.net.HttpURLConnection
import java.net.URL
import java.util.concurrent.Executors

/** The desktop app, for the tile and the notification. The Flutter screen has its own client (lib/desktop.dart). */
object Laptop {
    val modes = listOf("Laptop", "Phone", "Both")

    /** Runs requests one after another, off the main thread. */
    val worker = Executors.newSingleThreadExecutor()

    data class State(val on: Boolean, val mode: String, val connected: Boolean)

    /** Null when the laptop does not answer. */
    fun state(): State? = call("/state", null)

    fun setOn(on: Boolean): State? = call("/do", "on=${if (on) 1 else 0}")

    fun setMode(mode: String): State? = call("/do", "mode=$mode")

    private fun call(path: String, body: String?): State? = try {
        val c = URL("http://localhost:8765$path").openConnection() as HttpURLConnection
        try {
            c.connectTimeout = 2000
            c.readTimeout = 3000
            if (body != null) {
                c.requestMethod = "POST"
                c.setRequestProperty("X-AuxShift", "1")
                c.setFixedLengthStreamingMode(body.length)
                c.doOutput = true
                c.outputStream.use { it.write(body.toByteArray()) }
            }
            val j = JSONObject(c.inputStream.bufferedReader().use { it.readText() })
            State(j.getBoolean("on"), j.getString("mode"), j.getBoolean("connected"))
        } finally {
            c.disconnect()
        }
    } catch (_: Exception) {
        null
    }

    fun hint(mode: String) = when (mode) {
        "Laptop" -> "Laptop is playing. Phone is paused or muted."
        "Phone" -> "Phone is playing. Laptop apps are muted."
        else -> "Laptop and phone are both playing."
    }

    fun icon(mode: String) = when (mode) {
        "Laptop" -> R.drawable.ic_laptop
        "Phone" -> R.drawable.ic_phone
        else -> R.drawable.ic_both
    }
}
