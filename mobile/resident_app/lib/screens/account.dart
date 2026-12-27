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
      ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('Mật khẩu nhập lại không khớp.')));
      return;
    }
    final ok = await runAction(context, () => api.post('/me/password', {'currentPassword': _cur.text, 'newPassword': _new.text}),
        success: 'Đã đổi mật khẩu. Vui lòng đăng nhập lại.');
    if (ok && mounted) {
      await api.logout();
      if (!mounted) return;
      Navigator.of(context).pushAndRemoveUntil(MaterialPageRoute(builder: (_) => const LoginScreen()), (_) => false);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Đổi mật khẩu')),
        body: ListView(padding: const EdgeInsets.all(20), children: [
          if (widget.firstLogin)
            const Padding(padding: EdgeInsets.only(bottom: 16), child: Text('Đây là lần đăng nhập đầu tiên, vui lòng đổi mật khẩu tạm do Ban quản lý cấp.')),
          TextField(controller: _cur, obscureText: true, decoration: const InputDecoration(labelText: 'Mật khẩu hiện tại')),
          const SizedBox(height: 12),
          TextField(controller: _new, obscureText: true, decoration: const InputDecoration(labelText: 'Mật khẩu mới', helperText: 'Ít nhất 8 ký tự, có chữ và số')),
          const SizedBox(height: 12),
          TextField(controller: _again, obscureText: true, decoration: const InputDecoration(labelText: 'Nhập lại mật khẩu mới')),
          const SizedBox(height: 20),
          FilledButton(onPressed: _save, child: const Text('Đổi mật khẩu')),
          if (widget.firstLogin)
            TextButton(
              onPressed: () => Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (_) => const ApartmentGate())),
              child: const Text('Để sau'),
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
      appBar: AppBar(title: const Text('Tài khoản')),
      body: ListView(children: [
        ListTile(leading: const CircleAvatar(child: Icon(Icons.person)), title: Text('${u['fullName'] ?? ''}'), subtitle: Text('${u['phone'] ?? u['userName'] ?? ''}')),
        const Divider(),
        ListTile(
          leading: const Icon(Icons.swap_horiz),
          title: const Text('Đổi căn hộ'),
          onTap: () => Navigator.of(context).pushAndRemoveUntil(MaterialPageRoute(builder: (_) => const ApartmentGate(choose: true)), (_) => false),
        ),
        ListTile(
          leading: const Icon(Icons.lock_reset),
          title: const Text('Đổi mật khẩu'),
          onTap: () => Navigator.of(context).push(MaterialPageRoute(builder: (_) => const ChangePasswordScreen())),
        ),
        ListTile(
          leading: const Icon(Icons.logout, color: Colors.red),
          title: const Text('Đăng xuất', style: TextStyle(color: Colors.red)),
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
