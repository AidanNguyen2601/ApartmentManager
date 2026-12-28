import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:shared_preferences/shared_preferences.dart';

import 'i18n.dart';
import 'push.dart';

export 'i18n.dart'; // màn hình nào import api.dart cũng dùng được tr()

/// Lỗi nghiệp vụ trả về từ máy chủ ({message}).
class ApiException implements Exception {
  ApiException(this.message, [this.status = 0]);
  final String message;
  final int status;
  @override
  String toString() => message;
}

/// Gọi REST API /api/v1 của hệ thống quản lý chung cư (JWT Bearer).
class Api {
  Api._();
  static final Api instance = Api._();

  String baseUrl = 'http://10.0.2.2:8170';
  String? token;
  Map<String, dynamic>? user;
  void Function()? onUnauthorized;

  /// Kèm ngôn ngữ app để máy chủ trả thông báo lỗi đúng ngôn ngữ.
  Map<String, String> get authHeaders => {'Accept-Language': appLang.value, if (token != null) 'Authorization': 'Bearer $token'};

  Future<void> load() async {
    final p = await SharedPreferences.getInstance();
    baseUrl = p.getString('baseUrl') ?? baseUrl;
    token = p.getString('token');
    final u = p.getString('user');
    if (u != null) user = jsonDecode(u) as Map<String, dynamic>;
    if (token != null) {
      try {
        user = Map<String, dynamic>.from(await get('/me') as Map);
      } catch (_) {
        await logout(remote: false);
      }
    }
  }

  Uri _uri(String path, [Map<String, String>? query]) {
    final base = baseUrl.endsWith('/') ? baseUrl.substring(0, baseUrl.length - 1) : baseUrl;
    return Uri.parse('$base/api/v1$path').replace(queryParameters: query);
  }

  String url(String path, [Map<String, String>? query]) => _uri(path, query).toString();

  /// Đường dẫn ngoài /api/v1 (VD /files/{id} để xem file đính kèm).
  String root(String path) => '${baseUrl.endsWith('/') ? baseUrl.substring(0, baseUrl.length - 1) : baseUrl}$path';

  Future<dynamic> _handle(http.Response r) async {
    if (r.statusCode == 401) {
      await logout(remote: false); // phiên đã hết hạn: máy chủ không nhận lệnh huỷ thiết bị nữa
      onUnauthorized?.call();
      throw ApiException(tr('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.'), 401);
    }
    final body = r.body.isEmpty ? null : jsonDecode(utf8.decode(r.bodyBytes));
    if (r.statusCode >= 400) {
      final msg = body is Map && body['message'] != null ? body['message'].toString() : tr('Lỗi máy chủ ({0}).', [r.statusCode]);
      throw ApiException(msg, r.statusCode);
    }
    return body;
  }

  Future<dynamic> get(String path, [Map<String, String>? query]) async {
    try {
      return _handle(await http.get(_uri(path, query), headers: authHeaders).timeout(const Duration(seconds: 20)));
    } on ApiException {
      rethrow;
    } catch (_) {
      throw ApiException(tr('Không kết nối được máy chủ. Kiểm tra mạng hoặc địa chỉ máy chủ.'));
    }
  }

  Future<dynamic> post(String path, [Object? data]) async {
    try {
      return _handle(await http
          .post(_uri(path), headers: {...authHeaders, 'Content-Type': 'application/json'}, body: jsonEncode(data ?? {}))
          .timeout(const Duration(seconds: 20)));
    } on ApiException {
      rethrow;
    } catch (_) {
      throw ApiException(tr('Không kết nối được máy chủ. Kiểm tra mạng hoặc địa chỉ máy chủ.'));
    }
  }

  Future<void> login(String server, String phone, String password) async {
    baseUrl = server.trim();
    final r = await post('/auth/login', {'userName': phone.trim(), 'password': password});
    token = r['token'] as String;
    user = Map<String, dynamic>.from(r['user'] as Map);
    final p = await SharedPreferences.getInstance();
    await p.setString('baseUrl', baseUrl);
    await p.setString('token', token!);
    await p.setString('user', jsonEncode(user));
  }

  /// Đăng xuất. [remote] = true: báo máy chủ thôi gửi thông báo đẩy về máy này.
  Future<void> logout({bool remote = true}) async {
    if (remote && token != null) await Push.unregister(authHeaders);
    token = null;
    user = null;
    final p = await SharedPreferences.getInstance();
    await p.remove('token');
    await p.remove('user');
    await p.remove('apartmentId');
  }

  Future<String?> savedApartment() async => (await SharedPreferences.getInstance()).getString('apartmentId');
  Future<void> saveApartment(String id) async => (await SharedPreferences.getInstance()).setString('apartmentId', id);
}

final api = Api.instance;

/// Định dạng tiền: 1.234.000 đ (tiếng Anh: 1,234,000 VND)
String money(dynamic v) {
  final n = (v is num ? v : num.tryParse('$v') ?? 0).round();
  final s = n.abs().toString();
  final b = StringBuffer();
  for (var i = 0; i < s.length; i++) {
    if (i > 0 && (s.length - i) % 3 == 0) b.write(isEnglish ? ',' : '.');
    b.write(s[i]);
  }
  return '${n < 0 ? '-' : ''}$b ${tr('đ')}';
}

/// "2026-12-15" hoặc ISO datetime (UTC) → "15/12/2026" (giờ VN nếu có giờ).
String dmy(dynamic v, {bool time = false}) {
  if (v == null) return '';
  final s = v.toString();
  var d = DateTime.tryParse(s);
  if (d == null) return s;
  if (s.contains('T')) d = d.toUtc().add(const Duration(hours: 7));
  String two(int x) => x.toString().padLeft(2, '0');
  final date = '${two(d.day)}/${two(d.month)}/${d.year}';
  return time ? '${two(d.hour)}:${two(d.minute)} $date' : date;
}

String periodText(dynamic p) {
  final n = p is int ? p : int.tryParse('$p') ?? 0;
  return '${(n % 100).toString().padLeft(2, '0')}/${n ~/ 100}';
}

String isoDate(DateTime d) => '${d.year}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';
