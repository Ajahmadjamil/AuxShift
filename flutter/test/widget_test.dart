import 'dart:async';

import 'package:aux_shift/desktop.dart';
import 'package:aux_shift/main.dart';
import 'package:aux_shift/remote.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

class FakeDesktop implements Desktop {
  bool reachable = true, refuse = false;
  final sent = <String>[];
  Completer<void>? hold;
  DesktopState now = const DesktopState(
      on: true, mode: Mode.phone, connected: true, status: 'Phone connected over Wi-Fi', phoneLevel: 100, laptopLevel: 40,
      mic: MicSource.laptop, micNote: "Using the laptop's own mic", cableInstalled: true);

  @override
  Future<DesktopState> state() async => reachable ? now : throw Exception('unreachable');

  @override
  Future<DesktopState> send(String action, String value) async {
    if (!reachable) throw Exception('unreachable');
    if (refuse) throw const Refused(400);
    sent.add('$action=$value');
    await hold?.future;
    return now = switch (action) {
      'on' => now.copyWith(on: value == '1'),
      'mode' => now.copyWith(mode: Mode.values.byName(value.toLowerCase())),
      'mic' => now.copyWith(mic: MicSource.values.byName(value.toLowerCase())),
      'phone' => now.copyWith(phoneLevel: int.parse(value)),
      _ => now.copyWith(laptopLevel: int.parse(value)),
    };
  }
}

void main() {
  late FakeDesktop desktop;
  Future<Remote> open(WidgetTester t) async {
    t.view.physicalSize = const Size(1080, 2400);
    t.view.devicePixelRatio = 2.625;
    addTearDown(t.view.reset);
    final remote = Remote(desktop);
    await t.pumpWidget(AuxShiftApp(remote: remote));
    await t.pump();
    return remote;
  }

  Future<void> close(WidgetTester t) => t.pumpWidget(const SizedBox());
  setUp(() => desktop = FakeDesktop());

  testWidgets('sends taps and shows the result', (t) async {
    final remote = await open(t);
    expect(find.text('Phone is playing. Laptop apps are muted.'), findsOneWidget);
    await t.tap(find.text('Both'));
    await t.tap(find.text('Headset'));
    await t.pumpAndSettle();
    expect(desktop.sent, ['mode=Both', 'mic=Headset']);
    expect(remote.state!.mode, Mode.both);
    expect(find.text('Laptop and phone are both playing.'), findsOneWidget);
    await close(t);
  });

  testWidgets('a drag sends only the newest level while busy', (t) async {
    final remote = await open(t);
    desktop.hold = Completer();
    for (final v in [90, 70, 55]) {
      remote.setPhoneLevel(v);
    }
    expect(remote.state!.phoneLevel, 55);
    desktop.hold!.complete();
    await t.pumpAndSettle();
    expect(desktop.sent, ['phone=90', 'phone=55']);
    await t.drag(find.byType(Slider).last, const Offset(400, 0));
    await t.pumpAndSettle();
    expect(desktop.now.laptopLevel, 100);
    await close(t);
  });

  testWidgets('shows help when unreachable and recovers by itself', (t) async {
    desktop.reachable = false;
    await open(t);
    expect(find.text('Not connected'), findsOneWidget);
    expect(find.text('To connect'), findsOneWidget);
    desktop.reachable = true;
    await t.pump(const Duration(seconds: 1));
    await t.pump();
    expect(find.text('Phone connected over Wi-Fi'), findsOneWidget);
    await close(t);
  });

  testWidgets('one lost answer is ignored, two mean not connected', (t) async {
    await open(t);
    desktop.reachable = false;
    await t.pump(const Duration(seconds: 1));
    await t.pump();
    expect(find.text('Not connected'), findsNothing);
    await t.pump(const Duration(seconds: 1));
    await t.pump();
    expect(find.text('Not connected'), findsOneWidget);
    await close(t);
  });

  testWidgets('a tap without connection shows that at once', (t) async {
    await open(t);
    desktop.reachable = false;
    await t.tap(find.text('Both'));
    await t.pumpAndSettle();
    expect(find.text('Not connected'), findsOneWidget);
    await close(t);
  });

  testWidgets('a refused command goes back to the real state', (t) async {
    final remote = await open(t);
    desktop.refuse = true;
    await t.tap(find.text('Both'));
    await t.pumpAndSettle();
    expect(remote.state!.mode, Mode.phone);
    expect(find.text('Phone connected over Wi-Fi'), findsOneWidget);
    await close(t);
  });

  testWidgets('says the laptop plays while the phone is out of reach', (t) async {
    desktop.now = const DesktopState(on: true, mode: Mode.phone, connected: false, status: 'Phone out of reach', phoneLevel: 1, laptopLevel: 1, mic: MicSource.laptop, micNote: '', cableInstalled: true);
    await open(t);
    expect(find.text('Laptop audio stays on until the phone is back.'), findsOneWidget);
    await close(t);
  });

  testWidgets('phone microphone needs the cable', (t) async {
    const n = "Using the laptop's own mic";
    desktop.now = const DesktopState(on: true, mode: Mode.laptop, connected: true, status: 'x', phoneLevel: 1, laptopLevel: 1, mic: MicSource.laptop, micNote: n, cableInstalled: false);
    await open(t);
    await t.tap(find.text('Phone').last);
    await t.pumpAndSettle();
    expect(desktop.sent, isEmpty);
    await close(t);
  });

  testWidgets('fits a small screen with large text', (t) async {
    t.platformDispatcher.textScaleFactorTestValue = 2;
    addTearDown(t.platformDispatcher.clearTextScaleFactorTestValue);
    await open(t);
    t.view.physicalSize = const Size(720, 1280);
    t.view.devicePixelRatio = 2.25;
    await t.pump();
    expect(t.takeException(), isNull);
    await close(t);
  });

  testWidgets('turns on the notification and adds the tile', (t) async {
    final status = {'notification': false, 'tile': false, 'canAddTile': true};
    const channel = MethodChannel('auxshift/quick');
    t.binding.defaultBinaryMessenger.setMockMethodCallHandler(channel, (call) async {
      if (call.method == 'notification') status['notification'] = call.arguments as bool;
      if (call.method == 'addTile') status['tile'] = true;
      return status;
    });
    addTearDown(() => t.binding.defaultBinaryMessenger.setMockMethodCallHandler(channel, null));
    await open(t);
    await t.pump();
    await t.tap(find.widgetWithText(SwitchListTile, 'Notification controls'));
    await t.pumpAndSettle();
    expect(t.widget<SwitchListTile>(find.widgetWithText(SwitchListTile, 'Notification controls')).value, isTrue);
    await t.tap(find.text('Add'));
    await t.pumpAndSettle();
    expect(find.text('Add'), findsNothing);
    expect(find.byIcon(Icons.check), findsOneWidget);
    await close(t);
  });

  testWidgets('the master switch turns AuxShift off and on', (t) async {
    final remote = await open(t);
    expect(find.text('Find the phone and play its sound'), findsOneWidget);
    await t.tap(find.widgetWithText(SwitchListTile, 'AuxShift'));
    await t.pumpAndSettle();
    expect(desktop.sent, ['on=0']);
    expect(remote.state!.on, isFalse);
    expect(find.text('AuxShift is off. Laptop and phone sound play as usual. Turn it on to start again.'), findsOneWidget);
    expect(find.text('Both'), findsNothing);
    await t.tap(find.widgetWithText(SwitchListTile, 'AuxShift'));
    await t.pumpAndSettle();
    expect(desktop.sent, ['on=0', 'on=1']);
    expect(remote.state!.on, isTrue);
    expect(find.text('Both'), findsOneWidget);
    await close(t);
  });
}
