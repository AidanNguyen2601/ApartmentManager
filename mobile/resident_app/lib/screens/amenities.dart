import 'package:flutter/material.dart';

import '../api.dart';
import '../widgets.dart';

(String, Color) bookingStatus(String s) => switch (s) {
      'Pending' => (tr('Chờ duyệt'), Colors.orange),
      'Approved' => (tr('Đã xác nhận'), Colors.green),
      'Rejected' => (tr('Từ chối'), Colors.red),
      _ => (tr('Đã huỷ'), Colors.grey),
    };

String hm(dynamic t) => '$t'.length >= 5 ? '$t'.substring(0, 5) : '$t';

class AmenitiesScreen extends StatefulWidget {
  const AmenitiesScreen({super.key, required this.apartmentId});
  final String apartmentId;

  @override
  State<AmenitiesScreen> createState() => _AmenitiesScreenState();
}

class _AmenitiesScreenState extends State<AmenitiesScreen> {
  int _key = 0;

  @override
  Widget build(BuildContext context) => DefaultTabController(
        length: 2,
        child: Scaffold(
          appBar: AppBar(
            title: Text(tr('Tiện ích')),
            bottom: TabBar(labelColor: Colors.white, unselectedLabelColor: Colors.white70, indicatorColor: Colors.white,
                tabs: [Tab(text: tr('Đặt chỗ')), Tab(text: tr('Lượt đặt của tôi'))]),
          ),
          body: TabBarView(children: [
            AsyncView<List>(
              load: () async => await api.get('/apartments/${widget.apartmentId}/amenities') as List,
              builder: (context, list, _) => list.isEmpty
                  ? EmptyState(tr('Dự án chưa mở đặt tiện ích.'))
                  : ListView(children: [
                      for (final a in list.cast<Map>())
                        ListTile(
                          leading: const CircleAvatar(child: Icon(Icons.event_available)),
                          title: Text('${a['name']}'),
                          subtitle: Text('${a['location'] ?? ''}\n${hm(a['openTime'])}–${hm(a['closeTime'])} · '
                              '${(a['feePerSlot'] as num) > 0 ? tr('{0}/{1} phút', [money(a['feePerSlot']), a['slotMinutes']]) : tr('Miễn phí')}'
                              '${a['requiresApproval'] == true ? ' · ${tr('cần BQL duyệt')}' : ''}'),
                          isThreeLine: true,
                          trailing: const Icon(Icons.chevron_right),
                          onTap: () async {
                            final ok = await Navigator.of(context).push<bool>(MaterialPageRoute(builder: (_) => BookScreen(apartmentId: widget.apartmentId, amenity: a)));
                            if (ok == true) setState(() => _key++);
                          },
                        ),
                    ]),
            ),
            AsyncView<List>(
              key: ValueKey(_key),
              load: () async => await api.get('/apartments/${widget.apartmentId}/bookings') as List,
              builder: (context, list, reload) => list.isEmpty
                  ? EmptyState(tr('Chưa có lượt đặt.'))
                  : ListView(children: [
                      for (final b in list.cast<Map>())
                        Builder(builder: (context) {
                          final (label, color) = bookingStatus('${b['status']}');
                          final start = DateTime.tryParse('${b['startLocal']}');
                          final vn = DateTime.now().toUtc().add(const Duration(hours: 7));
                          final nowVn = DateTime(vn.year, vn.month, vn.day, vn.hour, vn.minute);
                          final canCancel = ['Pending', 'Approved'].contains(b['status']) && start != null && start.isAfter(nowVn.add(const Duration(hours: 2)));
                          return ListTile(
                            title: Text('${b['amenityName']}'),
                            subtitle: Text('${_fmtLocal(b['startLocal'])} – ${hm('${b['endLocal']}'.split('T').last)}'
                                '${(b['fee'] as num) > 0 ? ' · ${money(b['fee'])}' : ''}${b['rejectReason'] != null ? '\n${b['rejectReason']}' : ''}'),
                            trailing: Column(mainAxisAlignment: MainAxisAlignment.center, children: [
                              Chip2(label, color),
                              if (canCancel)
                                InkWell(
                                  onTap: () async {
                                    if (await confirmDialog(context, tr('Huỷ lượt đặt này?'), yes: tr('Huỷ lượt')) && context.mounted &&
                                        await runAction(context, () => api.post('/bookings/${b['id']}/cancel'), success: tr('Đã huỷ'))) {
                                      await reload();
                                    }
                                  },
                                  child: Padding(padding: const EdgeInsets.only(top: 4), child: Text(tr('Huỷ'), style: const TextStyle(color: Colors.red))),
                                ),
                            ]),
                          );
                        }),
                    ]),
            ),
          ]),
        ),
      );

  static String _fmtLocal(dynamic v) {
    final d = DateTime.tryParse('$v');
    if (d == null) return '$v';
    String two(int x) => x.toString().padLeft(2, '0');
    return '${two(d.hour)}:${two(d.minute)} ${two(d.day)}/${two(d.month)}';
  }
}

class BookScreen extends StatefulWidget {
  const BookScreen({super.key, required this.apartmentId, required this.amenity});
  final String apartmentId;
  final Map amenity;

  @override
  State<BookScreen> createState() => _BookScreenState();
}

class _BookScreenState extends State<BookScreen> {
  DateTime _date = DateTime.now();
  final Set<String> _picked = {};
  int _guests = 1;
  final _note = TextEditingController();
  int _key = 0;

  int get maxSlots => widget.amenity['maxSlotsPerBooking'] as int? ?? 1;

  /// Chọn các khung liền nhau (tối đa theo cấu hình tiện ích).
  void _toggle(List<Map> slots, int i) {
    final s = '${slots[i]['start']}';
    setState(() {
      if (_picked.contains(s)) {
        _picked.clear();
      } else {
        final idx = _picked.map((p) => slots.indexWhere((x) => '${x['start']}' == p)).toList()..sort();
        final contiguous = idx.isEmpty || i == idx.first - 1 || i == idx.last + 1;
        if (!contiguous || _picked.length >= maxSlots) _picked.clear();
        _picked.add(s);
      }
    });
  }

  Future<void> _book(List<Map> slots) async {
    final starts = slots.where((s) => _picked.contains('${s['start']}')).map((s) => '${s['start']}').toList()..sort();
    final ok = await runAction(context, () => api.post('/bookings', {
          'amenityId': widget.amenity['id'],
          'apartmentId': widget.apartmentId,
          'date': isoDate(_date),
          'start': starts.first,
          'slots': starts.length,
          'guests': _guests,
          'note': _note.text.isEmpty ? null : _note.text,
        }), success: widget.amenity['requiresApproval'] == true ? tr('Đã gửi yêu cầu, chờ BQL duyệt.') : tr('Đặt chỗ thành công!'));
    if (ok && mounted) Navigator.of(context).pop(true);
    if (!ok && mounted) setState(() { _picked.clear(); _key++; });
  }

  @override
  Widget build(BuildContext context) {
    final a = widget.amenity;
    return Scaffold(
      appBar: AppBar(title: Text('${a['name']}')),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        if (a['rules'] != null) Card(child: Padding(padding: const EdgeInsets.all(12), child: Text('${a['rules']}'))),
        ListTile(
          contentPadding: EdgeInsets.zero,
          leading: const Icon(Icons.calendar_month),
          title: Text(tr('Ngày {0}', [dmy(isoDate(_date))])),
          trailing: Text(tr('Đổi ngày')),
          onTap: () async {
            final d = await showDatePicker(context: context, initialDate: _date, firstDate: DateTime.now(),
                lastDate: DateTime.now().add(Duration(days: a['maxAdvanceDays'] as int? ?? 14)));
            if (d != null) setState(() { _date = d; _picked.clear(); _key++; });
          },
        ),
        SizedBox(
          height: 360,
          child: AsyncView<List>(
            key: ValueKey('$_key-${isoDate(_date)}'),
            load: () async => await api.get('/amenities/${a['id']}/slots', {'apartmentId': widget.apartmentId, 'date': isoDate(_date)}) as List,
            builder: (context, raw, _) {
              final slots = raw.cast<Map>();
              return ListView(children: [
                Wrap(spacing: 8, runSpacing: 8, children: [
                  for (var i = 0; i < slots.length; i++)
                    ChoiceChip(
                      label: Text('${hm(slots[i]['start'])}–${hm(slots[i]['end'])}'),
                      selected: _picked.contains('${slots[i]['start']}'),
                      onSelected: slots[i]['available'] == true && slots[i]['past'] != true ? (_) => _toggle(slots, i) : null,
                    ),
                ]),
                const SizedBox(height: 8),
                Text(tr('Chọn tối đa {0} khung liền nhau. Khung mờ: đã có người đặt hoặc đã qua.', [maxSlots]), style: const TextStyle(fontSize: 12, color: Colors.grey)),
                const SizedBox(height: 12),
                Row(children: [
                  Text(tr('Số khách')),
                  IconButton(onPressed: _guests > 0 ? () => setState(() => _guests--) : null, icon: const Icon(Icons.remove_circle_outline)),
                  Text('$_guests'),
                  IconButton(onPressed: () => setState(() => _guests++), icon: const Icon(Icons.add_circle_outline)),
                ]),
                TextField(controller: _note, decoration: InputDecoration(labelText: tr('Ghi chú cho BQL'))),
                const SizedBox(height: 16),
                FilledButton(
                  onPressed: _picked.isEmpty ? null : () => _book(slots),
                  child: Text(_picked.isEmpty
                      ? tr('Chọn khung giờ')
                      : '${tr('Đặt {0} khung', [_picked.length])}${(a['feePerSlot'] as num) > 0 ? ' · ${tr('{0} (tính vào hoá đơn)', [money((a['feePerSlot'] as num) * _picked.length)])}' : ''}'),
                ),
              ]);
            },
          ),
        ),
      ]),
    );
  }
}
