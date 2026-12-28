import 'package:flutter/material.dart';

import 'api.dart';
import 'i18n.dart';
import 'push.dart';

/// Tải dữ liệu bằng Future, có vòng chờ, báo lỗi + thử lại, kéo để làm mới.
class AsyncView<T> extends StatefulWidget {
  const AsyncView({super.key, required this.load, required this.builder});
  final Future<T> Function() load;
  final Widget Function(BuildContext context, T data, Future<void> Function() reload) builder;

  @override
  State<AsyncView<T>> createState() => _AsyncViewState<T>();
}

class _AsyncViewState<T> extends State<AsyncView<T>> {
  late Future<T> _future = widget.load();

  Future<void> _reload() async {
    final f = widget.load();
    setState(() => _future = f);
    try {
      await f;
    } catch (_) {}
  }

  @override
  Widget build(BuildContext context) {
    return FutureBuilder<T>(
      future: _future,
      builder: (context, snap) {
        if (snap.connectionState != ConnectionState.done) return const Center(child: CircularProgressIndicator());
        if (snap.hasError) {
          return Center(
            child: Padding(
              padding: const EdgeInsets.all(24),
              child: Column(mainAxisSize: MainAxisSize.min, children: [
                const Icon(Icons.cloud_off, size: 48, color: Colors.grey),
                const SizedBox(height: 12),
                Text('${snap.error}', textAlign: TextAlign.center),
                const SizedBox(height: 12),
                FilledButton.tonal(onPressed: _reload, child: Text(tr('Thử lại'))),
              ]),
            ),
          );
        }
        return RefreshIndicator(onRefresh: _reload, child: widget.builder(context, snap.data as T, _reload));
      },
    );
  }
}

class EmptyState extends StatelessWidget {
  const EmptyState(this.text, {super.key, this.icon = Icons.inbox_outlined});
  final String text;
  final IconData icon;

  @override
  Widget build(BuildContext context) => ListView(children: [
        const SizedBox(height: 80),
        Icon(icon, size: 56, color: Colors.grey),
        const SizedBox(height: 12),
        Text(text, textAlign: TextAlign.center, style: const TextStyle(color: Colors.grey)),
      ]);
}

class Chip2 extends StatelessWidget {
  const Chip2(this.text, this.color, {super.key});
  final String text;
  final Color color;

  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 3),
        decoration: BoxDecoration(color: color.withValues(alpha: .12), borderRadius: BorderRadius.circular(12)),
        child: Text(text, style: TextStyle(color: color, fontSize: 12, fontWeight: FontWeight.w600)),
      );
}

/// Chạy thao tác, báo lỗi/thành công bằng SnackBar. Trả về true nếu thành công.
Future<bool> runAction(BuildContext context, Future<void> Function() action, {String? success}) async {
  final messenger = ScaffoldMessenger.of(context);
  try {
    await action();
    if (success != null) messenger.showSnackBar(SnackBar(content: Text(success)));
    return true;
  } on ApiException catch (e) {
    messenger.showSnackBar(SnackBar(content: Text(e.message), backgroundColor: Colors.red.shade700));
  } catch (e) {
    messenger.showSnackBar(SnackBar(content: Text('$e'), backgroundColor: Colors.red.shade700));
  }
  return false;
}

Future<bool> confirmDialog(BuildContext context, String message, {String? yes}) async =>
    await showDialog<bool>(
      context: context,
      builder: (c) => AlertDialog(
        content: Text(message),
        actions: [
          TextButton(onPressed: () => Navigator.pop(c, false), child: Text(tr('Huỷ'))),
          FilledButton(onPressed: () => Navigator.pop(c, true), child: Text(yes ?? tr('Đồng ý'))),
        ],
      ),
    ) ==
    true;

/// Nút chuyển ngôn ngữ Tiếng Việt / English (lưu trên máy, gửi kèm mọi yêu cầu lên máy chủ).
class LanguageSwitch extends StatelessWidget {
  const LanguageSwitch({super.key, this.onChanged});
  final VoidCallback? onChanged;

  @override
  Widget build(BuildContext context) => SegmentedButton<String>(
        showSelectedIcon: false,
        style: const ButtonStyle(visualDensity: VisualDensity.compact),
        segments: const [
          ButtonSegment(value: 'vi', label: Text('Tiếng Việt')),
          ButtonSegment(value: 'en', label: Text('English')),
        ],
        selected: {appLang.value},
        onSelectionChanged: (s) async {
          await setLanguage(s.first);
          Push.register(); // máy chủ gửi thông báo đẩy theo ngôn ngữ mới (chưa đăng nhập thì bỏ qua)
          onChanged?.call();
        },
      );
}

/// Ảnh từ API cần token (mã VietQR, QR mã khách).
class AuthImage extends StatelessWidget {
  const AuthImage(this.url, {super.key, this.size = 240});
  final String url;
  final double size;

  @override
  Widget build(BuildContext context) => Image.network(
        url,
        headers: api.authHeaders,
        width: size,
        height: size,
        filterQuality: FilterQuality.none,
        errorBuilder: (_, _, _) => SizedBox(width: size, height: size, child: const Center(child: Icon(Icons.qr_code_2, size: 64, color: Colors.grey))),
      );
}
