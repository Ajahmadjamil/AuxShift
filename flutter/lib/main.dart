import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import 'desktop.dart';
import 'home_page.dart';
import 'remote.dart';
import 'theme.dart';

void main() {
  WidgetsFlutterBinding.ensureInitialized();
  SystemChrome.setSystemUIOverlayStyle(SystemUiOverlayStyle.light);
  runApp(AuxShiftApp(remote: Remote(HttpDesktop())));
}

class AuxShiftApp extends StatelessWidget {
  const AuxShiftApp({super.key, required this.remote});

  final Remote remote;

  @override
  Widget build(BuildContext context) => MaterialApp(
        title: 'AuxShift',
        debugShowCheckedModeBanner: false,
        theme: auxTheme(),
        home: HomePage(remote: remote),
      );
}
