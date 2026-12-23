import 'dart:convert';
import 'dart:io';

enum Mode { laptop, phone, both }

enum MicSource { phone, laptop, headset }

/// What the desktop app reports about itself.
class DesktopState {
  const DesktopState({
    required this.on,
    required this.mode,
    required this.connected,
    required this.status,
    required this.phoneLevel,
    required this.laptopLevel,
    required this.mic,
    required this.micNote,
    required this.cableInstalled,
  });

  factory DesktopState.fromJson(Map<String, dynamic> j) => DesktopState(
        on: j['on'] as bool,
        mode: Mode.values.byName((j['mode'] as String).toLowerCase()),
        connected: j['connected'] as bool,
        status: j['status'] as String,
        phoneLevel: j['phone'] as int,
        laptopLevel: j['laptop'] as int,
        mic: MicSource.values.byName((j['mic'] as String).toLowerCase()),
        micNote: j['micNote'] as String,
        cableInstalled: j['cable'] as bool,
      );

  /// Master switch: when false the laptop has stopped finding the phone and restored normal sound.
  final bool on;
  final Mode mode;
  final bool connected;
  final String status;
  final int phoneLevel, laptopLevel;
  final MicSource mic;
  final String micNote;

  /// VB-CABLE is installed on the laptop, so the phone can be its microphone.
  final bool cableInstalled;

  DesktopState copyWith({bool? on, Mode? mode, MicSource? mic, int? phoneLevel, int? laptopLevel}) => DesktopState(
        on: on ?? this.on,
        mode: mode ?? this.mode,
        connected: connected,
        status: status,
        phoneLevel: phoneLevel ?? this.phoneLevel,
        laptopLevel: laptopLevel ?? this.laptopLevel,
        mic: mic ?? this.mic,
        micNote: micNote,
        cableInstalled: cableInstalled,
      );
}

/// The desktop app answered, but did not accept the command.
class Refused implements Exception {
  const Refused(this.status);

  final int status;
}

/// The connection to the desktop app. Both calls throw when it cannot be reached.
abstract interface class Desktop {
  Future<DesktopState> state();

  /// Runs one command, such as `mode=Phone` or `laptop=40`, and returns the new state.
  /// Throws [Refused] if the desktop app does not accept it.
  Future<DesktopState> send(String action, String value);
}

/// Talks to src/WebRemote.cs. While the phone is connected, adb carries port 8765 on the phone to the laptop.
class HttpDesktop implements Desktop {
  HttpDesktop({this.port = 8765});

  final int port;
  final _client = HttpClient()..connectionTimeout = const Duration(seconds: 3);

  @override
  Future<DesktopState> state() => _call('GET', '/state');

  @override
  Future<DesktopState> send(String action, String value) => _call('POST', '/do', '$action=$value');

  Future<DesktopState> _call(String method, String path, [String? body]) =>
      _request(method, path, body).timeout(const Duration(seconds: 4));

  Future<DesktopState> _request(String method, String path, String? body) async {
    final request = await _client.open(method, '127.0.0.1', port, path);
    request.headers.set(HttpHeaders.hostHeader, 'localhost:8765'); // the only name the desktop app answers to
    if (body != null) {
      request.headers.set('X-AuxShift', '1');
      final bytes = ascii.encode(body);
      request.contentLength = bytes.length;
      request.add(bytes);
    }
    final response = await request.close();
    final text = await utf8.decodeStream(response);
    if (response.statusCode != 200) throw Refused(response.statusCode);
    return DesktopState.fromJson(jsonDecode(text) as Map<String, dynamic>);
  }
}
