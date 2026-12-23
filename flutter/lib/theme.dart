import 'package:flutter/material.dart';

/// Same colours as the desktop app (src/Ui.cs).
abstract final class Aux {
  static const bg = Color(0xFF111217);
  static const card = Color(0xFF1B1D24);
  static const border = Color(0xFF3A3F4E);
  static const fg = Color(0xFFF2F4FA);
  static const dim = Color(0xFF969DB0);
  static const accent = Color(0xFF3DDC97);
  static const accentInk = Color(0xFF0A241A);
  static const gray = Color(0xFF6B7285);
  static const laptop = Color(0xFF8A92A8);
}

ThemeData auxTheme() => ThemeData(
      colorScheme: const ColorScheme.dark(
        primary: Aux.accent,
        onPrimary: Aux.accentInk,
        surface: Aux.bg,
        onSurface: Aux.fg,
      ),
      scaffoldBackgroundColor: Aux.bg,
    );
