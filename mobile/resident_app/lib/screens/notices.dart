import 'package:flutter/material.dart';

import '../api.dart';
import '../widgets.dart';

class NoticesScreen extends StatefulWidget {
  const NoticesScreen({super.key, required this.apartmentId});
  final String apartmentId;

  @override
  State<NoticesScreen> createState() => _NoticesScreenState();
}

class _NoticesScreenState extends State<NoticesScreen> {
  int _key = 0;

  Future<void> _open(Map n) async {
    if (n['read'] != true) {
      try {
        await api.post('/apartments/${widget.apartmentId}/notices/${n['id']}/read', {'acknowledge': false});
      } catch (_) {}
    }
    if (!mounted) return;
    await showModalBottomSheet(
      context: context,
      isScrollControlled: true,
      builder: (c) => DraggableScrollableSheet(
        expand: false,
        initialChildSize: .7,
        builder: (c, scroll) => ListView(controller: scroll, padding: const EdgeInsets.all(20), children: [
          Text('${n['title']}', style: Theme.of(c).textTheme.titleLarge),
          Text('${n['categoryName'] ?? tr('notice|Thông báo')} · ${dmy(n['publishedAt'], time: true)}', style: const TextStyle(color: Colors.grey)),
          const SizedBox(height: 16),
          Text('${n['content']}', style: const TextStyle(height: 1.5)),
          const SizedBox(height: 20),
          if (n['requireAck'] == true && n['acknowledged'] != true)
            FilledButton.icon(
              icon: const Icon(Icons.done_all),
              label: Text(tr('Tôi đã đọc và nắm thông tin')),
              onPressed: () async {
                if (await runAction(c, () => api.post('/apartments/${widget.apartmentId}/notices/${n['id']}/read', {'acknowledge': true}), success: tr('Đã xác nhận'))) {
                  if (c.mounted) Navigator.pop(c);
                }
              },
            ),
          if (n['acknowledged'] == true) Text(tr('✓ Bạn đã xác nhận thông báo này'), style: const TextStyle(color: Colors.green)),
        ]),
      ),
    );
    if (mounted) setState(() => _key++);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tr('Thông báo Ban quản lý'))),
        body: AsyncView<List>(
          key: ValueKey(_key),
          load: () async => await api.get('/apartments/${widget.apartmentId}/notices') as List,
          builder: (context, list, _) => list.isEmpty
              ? EmptyState(tr('Chưa có thông báo.'), icon: Icons.campaign_outlined)
              : ListView.separated(
                  itemCount: list.length,
                  separatorBuilder: (_, _) => const Divider(height: 1),
                  itemBuilder: (context, i) {
                    final n = list[i] as Map;
                    return ListTile(
                      leading: Icon(n['isPinned'] == true ? Icons.push_pin : Icons.campaign_outlined, color: n['read'] == true ? Colors.grey : Theme.of(context).colorScheme.primary),
                      title: Text('${n['title']}', style: TextStyle(fontWeight: n['read'] == true ? FontWeight.normal : FontWeight.w700)),
                      subtitle: Text('${dmy(n['publishedAt'])} · ${'${n['content']}'.replaceAll('\n', ' ')}', maxLines: 2, overflow: TextOverflow.ellipsis),
                      trailing: n['requireAck'] == true && n['acknowledged'] != true ? Chip2(tr('Cần xác nhận'), Colors.orange) : null,
                      onTap: () => _open(n),
                    );
                  },
                ),
        ),
      );
}
