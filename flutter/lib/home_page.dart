import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import 'desktop.dart';
import 'quick_controls.dart';
import 'remote.dart';
import 'theme.dart';

class HomePage extends StatefulWidget {
  const HomePage({super.key, required this.remote});

  final Remote remote;

  @override
  State<HomePage> createState() => _HomePageState();
}

class _HomePageState extends State<HomePage> {
  late final AppLifecycleListener _lifecycle;

  @override
  void initState() {
    super.initState();
    widget.remote.start();
    // No traffic while the app is not on screen.
    _lifecycle = AppLifecycleListener(onShow: widget.remote.start, onHide: widget.remote.stop);
  }

  @override
  void dispose() {
    _lifecycle.dispose();
    widget.remote.stop();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        body: SafeArea(
          child: Center(
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 480),
              child: ListenableBuilder(
                listenable: widget.remote,
                builder: (context, _) {
                  final s = widget.remote.state;
                  return ListView(
                    padding: const EdgeInsets.fromLTRB(16, 20, 16, 24),
                    children: [
                      _Header(state: s, checked: widget.remote.checked),
                      const SizedBox(height: 18),
                      if (s != null) ...[
                        _Power(on: s.on, onChanged: widget.remote.setOn),
                        const SizedBox(height: 14),
                        if (s.on) ..._controls(s) else const _Off(),
                      ] else if (widget.remote.checked)
                        const _Help(),
                      const QuickControls(),
                    ],
                  );
                },
              ),
            ),
          ),
        ),
      );

  List<Widget> _controls(DesktopState s) {
    final r = widget.remote;
    return [
      _Card(
        padding: 6,
        child: Row(children: [
          _Choice(label: 'Laptop', icon: Icons.laptop, tall: true, selected: s.mode == Mode.laptop, onTap: () => r.setMode(Mode.laptop)),
          _Choice(label: 'Phone', icon: Icons.smartphone, tall: true, selected: s.mode == Mode.phone, onTap: () => r.setMode(Mode.phone)),
          _Choice(label: 'Both', icon: Icons.devices, tall: true, selected: s.mode == Mode.both, onTap: () => r.setMode(Mode.both)),
        ]),
      ),
      const SizedBox(height: 14),
      _Card(
        child: Column(children: [
          _Level(label: 'Phone', value: s.phoneLevel, color: Aux.accent, onChanged: r.setPhoneLevel),
          _Level(label: 'Laptop', value: s.laptopLevel, color: Aux.laptop, onChanged: r.setLaptopLevel),
        ]),
      ),
      const SizedBox(height: 14),
      _Card(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          const Text('Microphone', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
          const SizedBox(height: 2),
          Text(s.cableInstalled ? s.micNote : '${s.micNote}. Phone needs VB-CABLE on the laptop',
              style: const TextStyle(fontSize: 14, color: Aux.dim)),
          const SizedBox(height: 12),
          Container(
            padding: const EdgeInsets.all(5),
            decoration: BoxDecoration(color: Aux.bg, borderRadius: BorderRadius.circular(14)),
            child: Row(children: [
              _Choice(label: 'Phone', icon: Icons.smartphone, selected: s.mic == MicSource.phone, onTap: s.cableInstalled ? () => r.setMic(MicSource.phone) : null),
              _Choice(label: 'Laptop', icon: Icons.laptop, selected: s.mic == MicSource.laptop, onTap: () => r.setMic(MicSource.laptop)),
              _Choice(label: 'Headset', icon: Icons.headset_mic, selected: s.mic == MicSource.headset, onTap: () => r.setMic(MicSource.headset)),
            ]),
          ),
        ]),
      ),
    ];
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.state, required this.checked});

  final DesktopState? state;
  final bool checked;

  @override
  Widget build(BuildContext context) {
    final s = state;
    final title = s?.status ?? (checked ? 'Not connected' : 'Connecting...');
    final hint = switch (s?.mode) {
      Mode() when s != null && !s.on => 'Turn it on to find the phone and start sound.',
      Mode() when !s!.connected => 'Laptop audio stays on until the phone is back.',
      Mode.laptop => 'Laptop is playing. Phone is paused or muted.',
      Mode.phone => 'Phone is playing. Laptop apps are muted.',
      Mode.both => 'Laptop and phone are both playing.',
      null => checked ? 'AuxShift on the laptop is not answering.' : '',
    };
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 4),
      child: Row(children: [
        Container(
          width: 10,
          height: 10,
          decoration: BoxDecoration(shape: BoxShape.circle, color: s?.connected ?? false ? Aux.accent : Aux.gray),
        ),
        const SizedBox(width: 12),
        Expanded(
          child: Semantics(
            liveRegion: true,
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(title, style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w600)),
              const SizedBox(height: 2),
              Text(hint, style: const TextStyle(fontSize: 14, color: Aux.dim)),
            ]),
          ),
        ),
      ]),
    );
  }
}

class _Power extends StatelessWidget {
  const _Power({required this.on, required this.onChanged});

  final bool on;
  final ValueChanged<bool> onChanged;

  @override
  Widget build(BuildContext context) => Material(
        color: Aux.card,
        borderRadius: BorderRadius.circular(18),
        clipBehavior: Clip.antiAlias,
        child: SwitchListTile(
          title: const Text('AuxShift'),
          subtitle: Text(on ? 'Find the phone and play its sound' : 'Off. Sound is back to normal.', style: const TextStyle(color: Aux.dim)),
          value: on,
          onChanged: onChanged,
        ),
      );
}

class _Off extends StatelessWidget {
  const _Off();

  @override
  Widget build(BuildContext context) => const _Card(
        child: Text('AuxShift is off. Laptop and phone sound play as usual. Turn it on to start again.', style: TextStyle(color: Aux.dim, height: 1.4)),
      );
}

class _Help extends StatelessWidget {
  const _Help();

  static const _steps = [
    'Turn on the laptop and check that AuxShift is running near the clock.',
    'Connect both to the same Wi-Fi, or plug in the USB cable.',
    'In AuxShift, open Settings > Phone remote and check that it is on.',
  ];

  @override
  Widget build(BuildContext context) => _Card(
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          const Text('To connect', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
          for (final (i, step) in _steps.indexed)
            Padding(
              padding: const EdgeInsets.only(top: 12),
              child: Row(crossAxisAlignment: CrossAxisAlignment.start, children: [
                SizedBox(width: 24, child: Text('${i + 1}.', style: const TextStyle(color: Aux.accent, fontWeight: FontWeight.w600))),
                Expanded(child: Text(step, style: const TextStyle(color: Aux.dim, height: 1.4))),
              ]),
            ),
          const SizedBox(height: 14),
          const Text('This screen connects by itself.', style: TextStyle(color: Aux.dim)),
        ]),
      );
}

class _Card extends StatelessWidget {
  const _Card({required this.child, this.padding = 16});

  final Widget child;
  final double padding;

  @override
  Widget build(BuildContext context) => Container(
        padding: EdgeInsets.all(padding),
        decoration: BoxDecoration(color: Aux.card, borderRadius: BorderRadius.circular(18)),
        child: child,
      );
}

/// One option of a three-way switch.
class _Choice extends StatelessWidget {
  const _Choice({required this.label, required this.icon, required this.selected, required this.onTap, this.tall = false});

  final String label;
  final IconData icon;
  final bool selected, tall;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final color = selected ? Aux.accentInk : (onTap == null ? Aux.gray : Aux.fg);
    final radius = BorderRadius.circular(tall ? 14 : 10);
    final text = Text(label, maxLines: 1, style: TextStyle(fontSize: tall ? 16 : 15, fontWeight: FontWeight.w600, color: color));
    return Expanded(
      child: Semantics(
        button: true,
        selected: selected,
        enabled: onTap != null,
        inMutuallyExclusiveGroup: true,
        child: Material(
          color: Colors.transparent,
          child: AnimatedContainer(
            duration: const Duration(milliseconds: 160),
            decoration: BoxDecoration(color: selected ? Aux.accent : Aux.accent.withValues(alpha: 0), borderRadius: radius),
            child: InkWell(
              borderRadius: radius,
              onTap: onTap == null
                  ? null
                  : () {
                      HapticFeedback.selectionClick();
                      onTap!();
                    },
              child: SizedBox(
                height: tall ? 104 : 50,
                child: FittedBox(
                  fit: BoxFit.scaleDown, // keeps large font sizes inside the button
                  child: Padding(
                    padding: const EdgeInsets.symmetric(horizontal: 6),
                    child: tall
                        ? Column(mainAxisSize: MainAxisSize.min, children: [Icon(icon, size: 30, color: color), const SizedBox(height: 8), text])
                        : Row(mainAxisSize: MainAxisSize.min, children: [Icon(icon, size: 19, color: color), const SizedBox(width: 7), text]),
                  ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

class _Level extends StatelessWidget {
  const _Level({required this.label, required this.value, required this.color, required this.onChanged});

  final String label;
  final int value;
  final Color color;
  final ValueChanged<int> onChanged;

  @override
  Widget build(BuildContext context) => Row(children: [
        SizedBox(width: 60, child: FittedBox(fit: BoxFit.scaleDown, alignment: Alignment.centerLeft, child: Text(label, style: const TextStyle(fontSize: 16)))),
        Expanded(
          child: SliderTheme(
            data: SliderThemeData(
              trackHeight: 10,
              activeTrackColor: color,
              inactiveTrackColor: Aux.border,
              thumbColor: color,
              overlayColor: color.withValues(alpha: 0.15),
              thumbShape: const RoundSliderThumbShape(enabledThumbRadius: 13, elevation: 0, pressedElevation: 0),
              trackShape: const RoundedRectSliderTrackShape(),
            ),
            child: Slider(
              max: 100,
              value: value.toDouble(),
              semanticFormatterCallback: (v) => '$label volume ${v.round()}',
              onChanged: (v) {
                if (v.round() != value) onChanged(v.round());
              },
            ),
          ),
        ),
        SizedBox(
          width: 34,
          child: Text('$value', textAlign: TextAlign.right, maxLines: 1, textScaler: TextScaler.noScaling,
              style: const TextStyle(fontSize: 16, color: Aux.dim, fontFeatures: [FontFeature.tabularFigures()])),
        ),
      ]);
}
