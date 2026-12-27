import 'package:flutter/material.dart';

import '../api.dart';
import '../widgets.dart';
import 'home.dart';
import 'login.dart';

class ChangePasswordScreen extends StatefulWidget {
  const ChangePasswordScreen({super.key, this.firstLogin = false});
  final bool firstLogin;

  @override
  State<ChangePasswordScreen> createState() => _ChangePasswordScreenState();
}

class _ChangePasswordScreenState extends State<ChangePasswordScreen> {
  final _cur = TextEditingController();
  final _new = TextEditingController();
  final _again = TextEditingController();

  Future<void> _save() async {
    if (_new.text != _again.text) {
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(tr('Mật khẩu nhập lại không khớp.'))));
      return;
    }
    final ok = await runAction(context, () => api.post('/me/password', {'currentPassword': _cur.text, 'newPassword': _new.text}),
        success: tr('Đã đổi mật khẩu. Vui lòng đăng nhập lại.'));
    if (ok && mounted) {
      await api.logout();
      if (!mounted) return;
      Navigator.of(context).pushAndRemoveUntil(MaterialPageRoute(builder: (_) => const LoginScreen()), (_) => false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tr('Đổi mật khẩu'))),
        body: ListView(padding: const EdgeInsets.all(20), children: [
          if (widget.firstLogin)
            Padding(padding: const EdgeInsets.only(bottom: 16), child: Text(tr('Đây là lần đăng nhập đầu tiên, vui lòng đổi mật khẩu tạm do Ban quản lý cấp.'))),
          TextField(controller: _cur, obscureText: true, decoration: InputDecoration(labelText: tr('Mật khẩu hiện tại'))),
          const SizedBox(height: 12),
          TextField(controller: _new, obscureText: true, decoration: InputDecoration(labelText: tr('Mật khẩu mới'), helperText: tr('Ít nhất 8 ký tự, có chữ và số'))),
          const SizedBox(height: 12),
          TextField(controller: _again, obscureText: true, decoration: InputDecoration(labelText: tr('Nhập lại mật khẩu mới'))),
          const SizedBox(height: 20),
          FilledButton(onPressed: _save, child: Text(tr('Đổi mật khẩu'))),
          if (widget.firstLogin)
            TextButton(
              onPressed: () => Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (_) => const ApartmentGate())),
              child: Text(tr('Để sau')),
            ),
        ]),
      );
}

class AccountScreen extends StatelessWidget {
  const AccountScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final u = api.user ?? {};
    return Scaffold(
      appBar: AppBar(title: Text(tr('Tài khoản'))),
      body: ListView(children: [
        ListTile(leading: const CircleAvatar(child: Icon(Icons.person)), title: Text('${u['fullName'] ?? ''}'), subtitle: Text('${u['phone'] ?? u['userName'] ?? ''}')),
        const Divider(),
        ListTile(
          leading: const Icon(Icons.language),
          title: Text(tr('Ngôn ngữ')),
          // Đổi ngôn ngữ → mở lại app từ đầu (vào thẳng căn hộ đang chọn) để mọi màn hình hiện ngôn ngữ mới
          trailing: LanguageSwitch(
            onChanged: () => Navigator.of(context).pushAndRemoveUntil(MaterialPageRoute(builder: (_) => const ApartmentGate()), (_) => false),
          ),
        ),
        ListTile(
          leading: const Icon(Icons.swap_horiz),
          title: Text(tr('Đổi căn hộ')),
          onTap: () => Navigator.of(context).pushAndRemoveUntil(MaterialPageRoute(builder: (_) => const ApartmentGate(choose: true)), (_) => false),
        ),
        ListTile(
          leading: const Icon(Icons.lock_reset),
          title: Text(tr('Đổi mật khẩu')),
          onTap: () => Navigator.of(context).push(MaterialPageRoute(builder: (_) => const ChangePasswordScreen())),
        ),
        ListTile(
          leading: const Icon(Icons.logout, color: Colors.red),
          title: Text(tr('Đăng xuất'), style: const TextStyle(color: Colors.red)),
          onTap: () async {
            await api.logout();
            if (!context.mounted) return;
            Navigator.of(context).pushAndRemoveUntil(MaterialPageRoute(builder: (_) => const LoginScreen()), (_) => false);
          },
        ),
      ]),
    );
  }
}
