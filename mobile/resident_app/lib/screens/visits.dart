import 'package:flutter/material.dart';

import '../api.dart';
import '../widgets.dart';

(String, Color) visitStatus(String s) => switch (s) {
      'Registered' => (tr('Chờ đến'), Colors.blue),
      'CheckedIn' => (tr('Đang trong toà'), Colors.orange),
      'CheckedOut' => (tr('Đã ra'), Colors.green),
      'Cancelled' => (tr('Đã huỷ'), Colors.grey),
      _ => (tr('Hết hạn'), Colors.grey),
    };

class VisitsScreen extends StatefulWidget {
  const VisitsScreen({super.key, required this.apartmentId});
  final String apartmentId;

  @override
  State<VisitsScreen> createState() => _VisitsScreenState();
}

class _VisitsScreenState extends State<VisitsScreen> {
  int _key = 0;

  void _showCode(Map v) => showDialog(
        context: context,
        builder: (c) => AlertDialog(
          title: Text('${v['visitorName']}'),
          content: Column(mainAxisSize: MainAxisSize.min, children: [
            AuthImage(api.url('/qr.png', {'text': '${v['accessCode']}'}), size: 200),
            const SizedBox(height: 8),
            SelectableText('${v['accessCode']}', style: const TextStyle(fontSize: 28, letterSpacing: 6, fontWeight: FontWeight.w700)),
            const SizedBox(height: 8),
            Text(tr('Hiệu lực {0}', ['${dmy(v['visitDate'])}${v['validUntil'] != null ? ' → ${dmy(v['validUntil'])}' : ''}']), style: const TextStyle(color: Colors.grey)),
            Text(tr('Gửi mã này cho khách; bảo vệ quét hoặc nhập mã để cho vào.'), textAlign: TextAlign.center, style: const TextStyle(fontSize: 12)),
          ]),
          actions: [TextButton(onPressed: () => Navigator.pop(c), child: Text(tr('Đóng')))],
        ),
      );

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tr('Khách đến căn hộ'))),
        floatingActionButton: FloatingActionButton.extended(
          icon: const Icon(Icons.person_add),
          label: Text(tr('Đăng ký khách')),
          onPressed: () async {
            final v = await Navigator.of(context).push<Map>(MaterialPageRoute(builder: (_) => NewVisitScreen(apartmentId: widget.apartmentId)));
            if (v != null) {
              setState(() => _key++);
              _showCode(v);
            }
          },
        ),
        body: AsyncView<List>(
          key: ValueKey(_key),
          load: () async => await api.get('/apartments/${widget.apartmentId}/visits') as List,
          builder: (context, list, reload) => list.isEmpty
              ? EmptyState(tr('Chưa đăng ký khách. Đăng ký trước để khách vào toà nhanh hơn.'), icon: Icons.badge_outlined)
              : ListView.separated(
                  padding: const EdgeInsets.only(bottom: 80),
                  itemCount: list.length,
                  separatorBuilder: (_, _) => const Divider(height: 1),
                  itemBuilder: (context, i) {
                    final v = list[i] as Map;
                    final (label, color) = visitStatus('${v['status']}');
                    return ListTile(
                      leading: const Icon(Icons.qr_code_2),
                      title: Text('${v['visitorName']}${(v['groupSize'] as int? ?? 1) > 1 ? ' (${tr('{0} người', [v['groupSize']])})' : ''}'),
                      subtitle: Text('${dmy(v['visitDate'])}${v['validUntil'] != null ? ' → ${dmy(v['validUntil'])}' : ''} · ${tr('mã {0}', [v['accessCode']])}'
                          '${v['checkInAt'] != null ? '\n${tr('Vào {0}', [dmy(v['checkInAt'], time: true)])}' : ''}'),
                      trailing: Chip2(label, color),
                      onTap: () => _showCode(v),
                      onLongPress: v['status'] == 'Registered'
                          ? () async {
                              if (await confirmDialog(context, tr('Huỷ đăng ký khách {0}?', [v['visitorName']])) && context.mounted &&
                                  await runAction(context, () => api.post('/visits/${v['id']}/cancel'), success: tr('Đã huỷ'))) {
                                await reload();
                              }
                            }
                          : null,
                    );
                  },
                ),
        ),
      );
}

class NewVisitScreen extends StatefulWidget {
  const NewVisitScreen({super.key, required this.apartmentId});
  final String apartmentId;

  @override
  State<NewVisitScreen> createState() => _NewVisitScreenState();
}

class _NewVisitScreenState extends State<NewVisitScreen> {
  final _name = TextEditingController();
  final _phone = TextEditingController();
  final _plate = TextEditingController();
  final _note = TextEditingController();
  int _group = 1;
  DateTime _date = DateTime.now();
  DateTime? _until;
  String? _purpose;

  Future<void> _save() async {
    Map? created;
    final ok = await runAction(context, () async {
      created = await api.post('/visits', {
        'apartmentId': widget.apartmentId,
        'visitorName': _name.text,
        'phone': _phone.text.isEmpty ? null : _phone.text,
        'groupSize': _group,
        'vehiclePlate': _plate.text.isEmpty ? null : _plate.text,
        'purposeId': _purpose,
        'note': _note.text.isEmpty ? null : _note.text,
        'visitDate': isoDate(_date),
        'validUntil': _until == null ? null : isoDate(_until!),
      }) as Map;
    });
    if (ok && mounted) Navigator.of(context).pop(created);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tr('Đăng ký khách'))),
        body: AsyncView<List>(
          load: () async => await api.get('/catalog/VisitPurpose') as List,
          builder: (context, purposes, _) => ListView(padding: const EdgeInsets.all(16), children: [
            TextField(controller: _name, decoration: InputDecoration(labelText: tr('Họ tên khách'))),
            const SizedBox(height: 12),
            TextField(controller: _phone, keyboardType: TextInputType.phone, decoration: InputDecoration(labelText: tr('Số điện thoại khách'))),
            const SizedBox(height: 12),
            DropdownButtonFormField<String>(
              initialValue: _purpose,
              decoration: InputDecoration(labelText: tr('Mục đích')),
              items: [for (final p in purposes.cast<Map>()) DropdownMenuItem(value: '${p['id']}', child: Text('${p['name']}'))],
              onChanged: (v) => setState(() => _purpose = v),
            ),
            const SizedBox(height: 12),
            Row(children: [
              Text(tr('Số người')),
              IconButton(onPressed: _group > 1 ? () => setState(() => _group--) : null, icon: const Icon(Icons.remove_circle_outline)),
              Text('$_group'),
              IconButton(onPressed: () => setState(() => _group++), icon: const Icon(Icons.add_circle_outline)),
            ]),
            TextField(controller: _plate, decoration: InputDecoration(labelText: tr('Biển số xe (nếu gửi xe)'))),
            const SizedBox(height: 12),
            ListTile(
              contentPadding: EdgeInsets.zero,
              leading: const Icon(Icons.event),
              title: Text(tr('Ngày đến: {0}', [dmy(isoDate(_date))])),
              onTap: () async {
                final d = await showDatePicker(context: context, initialDate: _date, firstDate: DateTime.now(), lastDate: DateTime.now().add(const Duration(days: 30)));
                if (d != null) setState(() => _date = d);
              },
            ),
            SwitchListTile(
              contentPadding: EdgeInsets.zero,
              title: Text(tr('Khách nhiều ngày (giúp việc, thợ thi công)')),
              value: _until != null,
              onChanged: (v) => setState(() => _until = v ? _date.add(const Duration(days: 30)) : null),
            ),
            if (_until != null)
              ListTile(
                contentPadding: EdgeInsets.zero,
                leading: const Icon(Icons.event_repeat),
                title: Text(tr('Hiệu lực đến: {0}', [dmy(isoDate(_until!))])),
                onTap: () async {
                  final d = await showDatePicker(context: context, initialDate: _until!, firstDate: _date, lastDate: _date.add(const Duration(days: 90)));
                  if (d != null) setState(() => _until = d);
                },
              ),
            TextField(controller: _note, decoration: InputDecoration(labelText: tr('Ghi chú cho bảo vệ'))),
            const SizedBox(height: 20),
            FilledButton(onPressed: _save, child: Text(tr('Đăng ký & lấy mã'))),
          ]),
        ),
      );
}
