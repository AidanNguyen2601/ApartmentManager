import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';

import 'api.dart';
import 'i18n.dart';
import 'push.dart';
import 'screens/home.dart';
import 'screens/login.dart';
import 'screens/others.dart';

final navigatorKey = GlobalKey<NavigatorState>();
final messengerKey = GlobalKey<ScaffoldMessengerState>();

void _openNotifications() {
  if (api.token == null) return;
  navigatorKey.currentState?.push(MaterialPageRoute(builder: (_) => const NotificationsScreen()));
}

void main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await loadLanguage();
  await Push.init();
  await api.load();
  api.onUnauthorized = () => navigatorKey.currentState?.pushAndRemoveUntil(
        MaterialPageRoute(builder: (_) => const LoginScreen()),
        (_) => false,
      );
  // Bấm vào thông báo khi app chạy nền → mở màn hình Thông báo
  Push.onOpen = (_) => _openNotifications();
  // Thông báo đến khi đang mở app (hệ điều hành không tự hiện) → SnackBar có nút Xem
  Push.onForeground = (m) {
    final n = m.notification;
    if (n == null) return;
    messengerKey.currentState?.showSnackBar(SnackBar(
      content: Text([n.title, n.body].whereType<String>().where((s) => s.isNotEmpty).join('\n')),
      duration: const Duration(seconds: 6),
      action: SnackBarAction(label: tr('Xem'), onPressed: _openNotifications),
    ));
  };
  if (api.token != null) Push.register(); // cập nhật mã máy (có thể đã đổi) mỗi lần mở app
  runApp(const ResidentApp());
}

class ResidentApp extends StatelessWidget {
  const ResidentApp({super.key});

  @override
  Widget build(BuildContext context) {
    const seed = Color(0xFF0D3B66);
    // Đổi ngôn ngữ → dựng lại MaterialApp (locale cho lịch chọn ngày, nút hệ thống)
    return ValueListenableBuilder<String>(
      valueListenable: appLang,
      builder: (context, lang, _) => MaterialApp(
        title: tr('Cư dân'),
        navigatorKey: navigatorKey,
        scaffoldMessengerKey: messengerKey,
        debugShowCheckedModeBanner: false,
        locale: Locale(lang),
        supportedLocales: const [Locale('vi'), Locale('en')],
        localizationsDelegates: const [
          GlobalMaterialLocalizations.delegate,
          GlobalWidgetsLocalizations.delegate,
          GlobalCupertinoLocalizations.delegate,
        ],
        theme: ThemeData(
          colorScheme: ColorScheme.fromSeed(seedColor: seed),
          useMaterial3: true,
          appBarTheme: const AppBarTheme(backgroundColor: seed, foregroundColor: Colors.white),
          inputDecorationTheme: const InputDecorationTheme(border: OutlineInputBorder()),
        ),
        home: api.token == null ? const LoginScreen() : const ApartmentGate(),
      ),
    );
  }
}
