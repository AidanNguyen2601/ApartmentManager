import 'package:flutter/material.dart';

import '../api.dart';
import '../widgets.dart';

class ParcelsScreen extends StatelessWidget {
  const ParcelsScreen({super.key, required this.apartmentId});
  final String apartmentId;

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tr('Bưu phẩm'))),
        body: AsyncView<List>(
          load: () async => await api.get('/apartments/$apartmentId/parcels') as List,
          builder: (context, list, _) => list.isEmpty
              ? EmptyState(tr('Không có bưu phẩm.'), icon: Icons.inventory_2_outlined)
              : ListView(children: [
                  for (final p in list.cast<Map>())
                    ListTile(
                      leading: Icon(Icons.inventory_2, color: p['status'] == 'Received' ? Colors.orange : Colors.grey),
                      title: Text('${p['carrier'] ?? tr('item|Bưu phẩm')}${p['description'] != null ? ' · ${p['description']}' : ''}'),
                      subtitle: Text('${tr('Nhận lúc {0}', [dmy(p['receivedAt'], time: true)])}${p['trackingNo'] != null ? ' · ${p['trackingNo']}' : ''}'
                          '${p['pickedUpBy'] != null ? '\n${tr('Đã giao cho {0} {1}', [p['pickedUpBy'], dmy(p['pickedUpAt'], time: true)])}' : ''}'),
                      trailing: p['status'] == 'Received' ? Chip2(tr('Chờ nhận tại quầy'), Colors.orange) : Chip2(tr('Đã nhận'), Colors.green),
                    ),
                ]),
        ),
      );
}

class HouseholdScreen extends StatelessWidget {
  const HouseholdScreen({super.key, required this.apartmentId});
  final String apartmentId;

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tr('Hộ gia đình & phương tiện'))),
        body: AsyncView<Map>(
          load: () async => await api.get('/apartments/$apartmentId/household') as Map,
          builder: (context, h, _) => ListView(padding: const EdgeInsets.all(8), children: [
            ListTile(title: Text(tr('Nhân khẩu'), style: const TextStyle(fontWeight: FontWeight.w700))),
            for (final m in (h['members'] as List).cast<Map>())
              ListTile(
                leading: Icon(m['isHouseholder'] == true ? Icons.person : Icons.person_outline),
                title: Text('${m['fullName']}'),
                subtitle: Text('${m['role']}${m['isHouseholder'] == true ? ' · ${tr('chủ hộ')}' : ''}'),
                trailing: m['hasAppAccount'] == true ? const Icon(Icons.phone_android, color: Colors.green) : null,
              ),
            ListTile(title: Text(tr('Phương tiện'), style: const TextStyle(fontWeight: FontWeight.w700))),
            for (final v in (h['vehicles'] as List).cast<Map>())
              ListTile(
                leading: Icon(v['type'] == 'Ô tô' ? Icons.directions_car : Icons.two_wheeler),
                title: Text('${v['plate']}'.isEmpty ? '${v['type']}' : '${v['plate']}'),
                subtitle: Text('${v['type']} · ${v['brand'] ?? ''} ${v['color'] ?? ''}${v['cardNo'] != null ? ' · ${tr('thẻ {0}', [v['cardNo']])}' : ''}'),
              ),
            Padding(
              padding: const EdgeInsets.all(16),
              child: Text(tr('Cần thay đổi nhân khẩu hoặc đăng ký xe? Liên hệ Ban quản lý hoặc gửi Phản ánh loại "Bãi xe".'), style: const TextStyle(color: Colors.grey)),
            ),
          ]),
        ),
      );
}

class NotificationsScreen extends StatefulWidget {
  const NotificationsScreen({super.key});

  @override
  State<NotificationsScreen> createState() => _NotificationsScreenState();
}

class _NotificationsScreenState extends State<NotificationsScreen> {
  int _key = 0;

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tr('Thông báo')), actions: [
          TextButton(
            onPressed: () async {
              await runAction(context, () => api.post('/notifications/read-all'));
              setState(() => _key++);
            },
            child: Text(tr('Đọc hết'), style: const TextStyle(color: Colors.white)),
          ),
        ]),
        body: AsyncView<Map>(
          key: ValueKey(_key),
          load: () async => await api.get('/notifications', {'page': '1'}) as Map,
          builder: (context, data, reload) {
            final items = (data['items'] as List).cast<Map>();
            if (items.isEmpty) return EmptyState(tr('Chưa có thông báo.'), icon: Icons.notifications_none);
            return ListView.separated(
              itemCount: items.length,
              separatorBuilder: (_, _) => const Divider(height: 1),
              itemBuilder: (context, i) {
                final n = items[i];
                final read = n['isRead'] == true;
                return ListTile(
                  leading: Icon(switch ('${n['module']}') {
                    'billing' => Icons.receipt_long,
                    'helpdesk' => Icons.support_agent,
                    'amenity' => Icons.pool,
                    'notice' => Icons.campaign,
                    'security' => Icons.badge,
                    _ => Icons.notifications,
                  }, color: read ? Colors.grey : Theme.of(context).colorScheme.primary),
                  title: Text('${n['title']}', style: TextStyle(fontWeight: read ? FontWeight.normal : FontWeight.w700)),
                  subtitle: Text('${n['message']}\n${dmy(n['createdAt'], time: true)}'),
                  isThreeLine: true,
                  onTap: read
                      ? null
                      : () async {
                          await runAction(context, () => api.post('/notifications/${n['id']}/read'));
                          await reload();
                        },
                );
              },
            );
          },
        ),
      );
}
