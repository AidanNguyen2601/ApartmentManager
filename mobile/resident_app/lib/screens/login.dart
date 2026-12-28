import 'package:flutter/material.dart';

import '../api.dart';
import '../push.dart';
import '../widgets.dart';
import 'account.dart';
import 'home.dart';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key});

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _server = TextEditingController(text: api.baseUrl);
  final _phone = TextEditingController();
  final _pwd = TextEditingController();
  bool _busy = false, _showServer = false, _hide = true;
  String? _error;

  Future<void> _login() async {
    setState(() { _busy = true; _error = null; });
    try {
      await api.login(_server.text, _phone.text, _pwd.text);
      Push.register(); // xin quyền + gửi mã máy nhận thông báo đẩy (không chờ)
      if (!mounted) return;
      final mustChange = api.user?['mustChangePassword'] == true;
      Navigator.of(context).pushReplacement(MaterialPageRoute(
          builder: (_) => mustChange ? const ChangePasswordScreen(firstLogin: true) : const ApartmentGate()));
    } on ApiException catch (e) {
      setState(() => _error = e.message);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    return Scaffold(
      body: SafeArea(
        child: Center(
          child: SingleChildScrollView(
            padding: const EdgeInsets.all(24),
            child: ConstrainedBox(
              constraints: const BoxConstraints(maxWidth: 420),
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                Align(alignment: Alignment.centerRight, child: LanguageSwitch(onChanged: () => setState(() {}))),
                Icon(Icons.apartment, size: 64, color: cs.primary),
                const SizedBox(height: 8),
                Text(tr('Cư dân'), textAlign: TextAlign.center, style: Theme.of(context).textTheme.headlineMedium?.copyWith(fontWeight: FontWeight.w700)),
                Text(tr('Hoá đơn, phản ánh, tiện ích và thông báo của toà nhà'), textAlign: TextAlign.center),
                const SizedBox(height: 28),
                TextField(controller: _phone, keyboardType: TextInputType.phone, decoration: InputDecoration(labelText: tr('Số điện thoại'), prefixIcon: const Icon(Icons.phone))),
                const SizedBox(height: 12),
                TextField(
                  controller: _pwd,
                  obscureText: _hide,
                  onSubmitted: (_) => _login(),
                  decoration: InputDecoration(
                    labelText: tr('Mật khẩu'),
                    prefixIcon: const Icon(Icons.lock_outline),
                    suffixIcon: IconButton(icon: Icon(_hide ? Icons.visibility : Icons.visibility_off), onPressed: () => setState(() => _hide = !_hide)),
                  ),
                ),
                if (_showServer) ...[
                  const SizedBox(height: 12),
                  TextField(controller: _server, keyboardType: TextInputType.url, decoration: InputDecoration(labelText: tr('Địa chỉ máy chủ'), helperText: tr('VD {0}', ['http://192.168.1.10:8170']))),
                ],
                if (_error != null) Padding(padding: const EdgeInsets.only(top: 12), child: Text(_error!, style: TextStyle(color: cs.error))),
                const SizedBox(height: 20),
                FilledButton(
                  onPressed: _busy ? null : _login,
                  style: FilledButton.styleFrom(padding: const EdgeInsets.symmetric(vertical: 14)),
                  child: _busy ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2)) : Text(tr('Đăng nhập')),
                ),
                TextButton(onPressed: () => setState(() => _showServer = !_showServer), child: Text(tr('Cài đặt máy chủ'))),
                const SizedBox(height: 8),
                Text(tr('Chưa có tài khoản? Liên hệ Ban quản lý để được cấp tài khoản theo số điện thoại.'), textAlign: TextAlign.center, style: const TextStyle(color: Colors.grey)),
              ]),
            ),
          ),
        ),
      ),
    );
  }
}
