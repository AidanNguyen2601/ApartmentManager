import 'dart:convert';
import 'dart:io' show Platform;

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;

import 'api.dart';

/// Thông báo đẩy qua Firebase Cloud Messaging.
///
/// - App chưa cấu hình Firebase (chưa chạy `flutterfire configure`) → mọi hàm tự bỏ qua, app chạy bình thường.
/// - Máy chủ chưa có khoá Firebase → vẫn đăng ký được, chỉ là không có thông báo gửi về.
/// - Khi app chạy nền / đã tắt: hệ điều hành tự hiện thông báo; bấm vào → mở màn hình Thông báo.
/// - Khi app đang mở: hiện SnackBar (xem [onForeground]).
class Push {
  Push._();

  static bool _ready = false;
  static String? _token;
  static bool _openPending = false;

  /// Bấm vào thông báo khi app đang chạy nền.
  static void Function(RemoteMessage message)? onOpen;

  /// Thông báo đến khi app đang mở trên màn hình.
  static void Function(RemoteMessage message)? onForeground;

  static Future<void> init() async {
    if (kIsWeb) return;
    try {
      await Firebase.initializeApp();
      _ready = true;
    } catch (e) {
      debugPrint('Thông báo đẩy: Firebase chưa cấu hình cho app ($e)');
      return;
    }
    try {
      FirebaseMessaging.onMessage.listen((m) => onForeground?.call(m));
      FirebaseMessaging.onMessageOpenedApp.listen((m) => onOpen?.call(m));
      FirebaseMessaging.instance.onTokenRefresh.listen((t) {
        _token = t;
        _send(t);
      });
      // App mở lên do bấm vào thông báo khi đang tắt hẳn → mở màn hình Thông báo khi vào tới trang chủ
      _openPending = await FirebaseMessaging.instance.getInitialMessage() != null;
    } catch (e) {
      debugPrint('Thông báo đẩy: lỗi khởi tạo ($e)');
    }
  }

  /// Trang chủ gọi khi mở: true nếu app vừa được mở từ một thông báo (chỉ trả true một lần).
  static bool consumeOpenPending() {
    final v = _openPending;
    _openPending = false;
    return v;
  }

  /// Sau khi đăng nhập, khi mở app còn phiên, khi đổi ngôn ngữ: xin quyền, lấy mã máy và gửi lên máy chủ
  /// (máy chủ lưu kèm ngôn ngữ app để gửi thông báo đúng ngôn ngữ).
  static Future<void> register() async {
    if (!_ready || api.token == null) return;
    try {
      final settings = await FirebaseMessaging.instance.requestPermission();
      if (settings.authorizationStatus == AuthorizationStatus.denied) return;
      final t = await FirebaseMessaging.instance.getToken();
      if (t == null) return;
      _token = t;
      await _send(t);
    } catch (e) {
      debugPrint('Thông báo đẩy: không đăng ký được ($e)');
    }
  }

  static Future<void> _send(String t) async {
    if (api.token == null) return;
    try {
      await api.post('/devices', {'token': t, 'platform': Platform.isIOS ? 'ios' : 'android'});
    } catch (e) {
      debugPrint('Thông báo đẩy: máy chủ chưa nhận mã máy ($e)');
    }
  }

  /// Đăng xuất: thôi nhận thông báo ở máy này. Gọi thẳng HTTP (không qua xử lý 401 của [Api]) để không lặp vô hạn.
  static Future<void> unregister(Map<String, String> headers) async {
    if (!_ready) return;
    try {
      final t = _token ?? await FirebaseMessaging.instance.getToken();
      if (t == null) return;
      await http
          .post(Uri.parse(api.url('/devices/unregister')),
              headers: {...headers, 'Content-Type': 'application/json'}, body: jsonEncode({'token': t}))
          .timeout(const Duration(seconds: 5));
    } catch (_) {}
  }
}
