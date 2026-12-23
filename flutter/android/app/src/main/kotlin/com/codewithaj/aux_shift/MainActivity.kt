package com.codewithaj.aux_shift

import android.Manifest
import android.app.StatusBarManager
import android.content.ComponentName
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.drawable.Icon
import android.os.Build
import android.provider.Settings
import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodChannel

class MainActivity : FlutterActivity() {
    private val permissionRequest = 1
    private var waiting: MethodChannel.Result? = null
    private var couldAsk = false

    /** Used by lib/quick_controls.dart. Every call answers with the current status. */
    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, "auxshift/quick").setMethodCallHandler { call, result ->
            when (call.method) {
                "status" -> {
                    ModeNotification.refresh(this)
                    result.success(status())
                }
                "notification" -> setNotification(call.arguments as Boolean, result)
                "addTile" -> addTile(result)
                else -> result.notImplemented()
            }
        }
    }

    private fun status() = mapOf(
        "notification" to (ModeNotification.wanted(this) && ModeNotification.allowed(this)),
        "tile" to ModeTile.added(this),
        "canAddTile" to (Build.VERSION.SDK_INT >= 33),
    )

    private fun setNotification(on: Boolean, result: MethodChannel.Result) {
        ModeNotification.setWanted(this, on)
        if (!on || ModeNotification.allowed(this)) {
            result.success(status())
        } else if (Build.VERSION.SDK_INT >= 33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED && waiting == null) {
            waiting = result
            couldAsk = shouldShowRequestPermissionRationale(Manifest.permission.POST_NOTIFICATIONS)
            requestPermissions(arrayOf(Manifest.permission.POST_NOTIFICATIONS), permissionRequest)
        } else {
            openNotificationSettings()
            result.success(status())
        }
    }

    override fun onRequestPermissionsResult(requestCode: Int, permissions: Array<out String>, grantResults: IntArray) {
        super.onRequestPermissionsResult(requestCode, permissions, grantResults)
        if (requestCode != permissionRequest) return
        val granted = grantResults.firstOrNull() == PackageManager.PERMISSION_GRANTED
        if (granted) {
            ModeNotification.refresh(this)
        } else if (!couldAsk && !shouldShowRequestPermissionRationale(Manifest.permission.POST_NOTIFICATIONS) && asked()) {
            openNotificationSettings() // Android no longer shows its question after two refusals
        } else {
            ModeNotification.setWanted(this, false)
        }
        getPreferences(MODE_PRIVATE).edit().putBoolean("asked", true).apply()
        waiting?.success(status())
        waiting = null
    }

    private fun asked() = getPreferences(MODE_PRIVATE).getBoolean("asked", false)

    private fun openNotificationSettings() =
        startActivity(Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE, packageName))

    private fun addTile(result: MethodChannel.Result) {
        if (Build.VERSION.SDK_INT < 33) {
            result.success(status())
            return
        }
        getSystemService(StatusBarManager::class.java).requestAddTileService(
            ComponentName(this, ModeTile::class.java), "AuxShift", Icon.createWithResource(this, R.drawable.ic_both), mainExecutor
        ) { answer ->
            if (answer == StatusBarManager.TILE_ADD_REQUEST_RESULT_TILE_ADDED || answer == StatusBarManager.TILE_ADD_REQUEST_RESULT_TILE_ALREADY_ADDED)
                ModeTile.setAdded(this, true)
            result.success(status())
        }
    }
}
