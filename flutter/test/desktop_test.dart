import 'dart:convert';
import 'dart:io';

import 'package:aux_shift/desktop.dart';
import 'package:flutter_test/flutter_test.dart';

/// Checks the exact requests that src/WebRemote.cs accepts.
void main() {
  test('speaks the desktop protocol', () async {
    final server = await HttpServer.bind(InternetAddress.loopbackIPv4, 0);
    final seen = <String>[];
    server.listen((r) async {
      final body = await utf8.decodeStream(r);
      seen.add('${r.method} ${r.uri} ${r.headers.value('host')} ${r.headers.value('x-auxshift')} ${r.headers.contentLength} $body');
      r.response.statusCode = body == 'mode=Nope' ? 400 : 200;
      r.response.write('{"on":true,"mode":"Both","connected":true,"status":"ok","phone":100,"laptop":0,"mic":"Headset","micNote":"","cable":true}');
      await r.response.close();
    });
    final d = HttpDesktop(port: server.port);
    final s = await d.state();
    expect((s.on, s.mode, s.mic, s.phoneLevel, s.laptopLevel), (true, Mode.both, MicSource.headset, 100, 0));
    await d.send('mode', 'Phone');
    await expectLater(d.send('mode', 'Nope'), throwsA(isA<Refused>()));
    expect(seen.take(2), ['GET /state localhost:8765 null -1 ', 'POST /do localhost:8765 1 10 mode=Phone']);
    await server.close(force: true);
    await expectLater(d.state(), throwsA(anything));
  });
}
