import 'dart:async';

import 'package:flutter/foundation.dart';

import 'desktop.dart';

/// Keeps the screen in step with the desktop app. Taps show at once and are corrected by the next answer.
class Remote extends ChangeNotifier {
  Remote(this._desktop);

  final Desktop _desktop;
  final _waiting = <String, String>{}; // newest value per action, not sent yet
  Timer? _timer;
  bool _sending = false, _polling = false;
  int _changes = 0;
  int _missed = 0; // failures in a row

  /// Null until the desktop app answers, and again when it stops answering.
  DesktopState? state;

  /// False until the first answer or failure.
  bool checked = false;

  void start() {
    _timer ??= Timer.periodic(const Duration(seconds: 1), (_) => refresh());
    refresh();
  }

  void stop() {
    _timer?.cancel();
    _timer = null;
  }

  Future<void> refresh() async {
    if (_polling || _sending) return;
    _polling = true;
    final before = _changes;
    DesktopState? answer;
    try {
      answer = await _desktop.state();
    } catch (_) {
      // not reachable
    }
    _polling = false;
    if (before != _changes) return; // a tap made this answer old
    if (answer == null && state != null && ++_missed < 2) return; // one lost answer is no lost connection
    _show(answer);
  }

  void setOn(bool value) => _change('on', value ? '1' : '0', (s) => s.copyWith(on: value));
  void setMode(Mode m) => _change('mode', _name(m), (s) => s.copyWith(mode: m));
  void setMic(MicSource m) => _change('mic', _name(m), (s) => s.copyWith(mic: m));
  void setPhoneLevel(int v) => _change('phone', '$v', (s) => s.copyWith(phoneLevel: v));
  void setLaptopLevel(int v) => _change('laptop', '$v', (s) => s.copyWith(laptopLevel: v));

  static String _name(Enum e) => e.name[0].toUpperCase() + e.name.substring(1);

  void _change(String action, String value, DesktopState Function(DesktopState) apply) {
    final s = state;
    if (s == null) return;
    _changes++;
    state = apply(s);
    notifyListeners();
    _waiting[action] = value; // while dragging a slider only the newest value matters
    _flush();
  }

  Future<void> _flush() async {
    if (_sending) return;
    _sending = true;
    DesktopState? answer;
    while (_waiting.isNotEmpty) {
      final action = _waiting.keys.first;
      try {
        answer = await _desktop.send(action, _waiting.remove(action)!);
      } on Refused {
        answer = null;
      } catch (_) {
        _waiting.clear();
        answer = null;
        _missed++;
      }
    }
    _sending = false;
    if (answer != null) {
      _show(answer);
    } else {
      await refresh(); // the tap did not work: show what the laptop really does
    }
  }

  void _show(DesktopState? s) {
    state = s;
    checked = true;
    _missed = 0;
    notifyListeners();
  }

  @override
  void dispose() {
    stop();
    super.dispose();
  }
}
