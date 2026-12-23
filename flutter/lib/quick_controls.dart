import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import 'theme.dart';

/// Switches for the notification and the Quick Settings tile. The Android side is in MainActivity.kt.
class QuickControls extends StatefulWidget {
  const QuickControls({super.key});

  @override
  State<QuickControls> createState() => _QuickControlsState();
}

class _QuickControlsState extends State<QuickControls> {
  static const _channel = MethodChannel('auxshift/quick');
  late final AppLifecycleListener _lifecycle;
  Map<String, dynamic>? _status; // null where Android's controls do not exist

  @override
  void initState() {
    super.initState();
    _lifecycle = AppLifecycleListener(onShow: () => _call('status')); // may have changed in Android's settings
    _call('status');
  }

  @override
  void dispose() {
    _lifecycle.dispose();
    super.dispose();
  }

  Future<void> _call(String method, [Object? argument]) async {
    try {
      final s = await _channel.invokeMapMethod<String, dynamic>(method, argument);
      if (mounted) setState(() => _status = s);
    } on MissingPluginException {
      // not Android
    }
  }

  @override
  Widget build(BuildContext context) {
    final s = _status;
    if (s == null) return const SizedBox.shrink();
    final notification = s['notification'] as bool, tile = s['tile'] as bool, canAdd = s['canAddTile'] as bool;
    return Padding(
      padding: const EdgeInsets.only(top: 14),
      child: Material(
        color: Aux.card,
        borderRadius: BorderRadius.circular(18),
        clipBehavior: Clip.antiAlias,
        child: Column(children: [
          SwitchListTile(
            title: const Text('Notification controls'),
            subtitle: const Text('Switch from the notification panel', style: TextStyle(color: Aux.dim)),
            value: notification,
            onChanged: (on) => _call('notification', on),
          ),
          const Divider(height: 1, indent: 16, endIndent: 16, color: Aux.border),
          ListTile(
            title: const Text('Quick Settings tile'),
            subtitle: Text(
                tile
                    ? 'Added. Tap it to go to the next mode'
                    : canAdd
                        ? 'Switch with one tap'
                        : 'Edit Quick Settings and drag AuxShift in',
                style: const TextStyle(color: Aux.dim)),
            trailing: tile
                ? const Icon(Icons.check, color: Aux.accent)
                : canAdd
                    ? OutlinedButton(onPressed: () => _call('addTile'), child: const Text('Add'))
                    : null,
          ),
        ]),
      ),
    );
  }
}
