import 'package:flutter/material.dart';
import 'package:http/http.dart' as http;
import 'package:http_parser/http_parser.dart';
import 'package:image_picker/image_picker.dart';

import '../api.dart';
import '../widgets.dart';

(String, Color) ticketStatus(String s) => switch (s) {
      'New' => (tr('Mới gửi'), Colors.orange),
      'Assigned' => (tr('Đã tiếp nhận'), Colors.blue),
      'InProgress' => (tr('Đang xử lý'), Colors.indigo),
      'Resolved' => (tr('Đã xử lý - chờ đánh giá'), Colors.teal),
      'Closed' => (tr('Hoàn tất'), Colors.green),
      _ => (tr('Từ chối'), Colors.grey),
    };

class TicketsScreen extends StatefulWidget {
  const TicketsScreen({super.key, required this.apartmentId});
  final String apartmentId;

  @override
  State<TicketsScreen> createState() => _TicketsScreenState();
}

class _TicketsScreenState extends State<TicketsScreen> {
  int _key = 0;

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tr('Phản ánh - Yêu cầu'))),
        floatingActionButton: FloatingActionButton.extended(
          icon: const Icon(Icons.add),
          label: Text(tr('Gửi phản ánh')),
          onPressed: () async {
            final created = await Navigator.of(context).push<bool>(MaterialPageRoute(builder: (_) => NewTicketScreen(apartmentId: widget.apartmentId)));
            if (created == true) setState(() => _key++);
          },
        ),
        body: AsyncView<List>(
          key: ValueKey(_key),
          load: () async => await api.get('/apartments/${widget.apartmentId}/tickets') as List,
          builder: (context, list, reload) => list.isEmpty
              ? EmptyState(tr('Chưa có phản ánh nào.'), icon: Icons.support_agent)
              : ListView.separated(
                  padding: const EdgeInsets.only(bottom: 80),
                  itemCount: list.length,
                  separatorBuilder: (_, _) => const Divider(height: 1),
                  itemBuilder: (context, i) {
                    final t = list[i] as Map;
                    final (label, color) = ticketStatus('${t['status']}');
                    return ListTile(
                      title: Text('${t['title']}'),
                      subtitle: Text('${t['code']} · ${dmy(t['createdAt'], time: true)}'),
                      trailing: Chip2(label, color),
                      onTap: () async {
                        await Navigator.of(context).push(MaterialPageRoute(builder: (_) => TicketScreen(id: '${t['id']}')));
                        await reload();
                      },
                    );
                  },
                ),
        ),
      );
}

class NewTicketScreen extends StatefulWidget {
  const NewTicketScreen({super.key, required this.apartmentId});
  final String apartmentId;

  @override
  State<NewTicketScreen> createState() => _NewTicketScreenState();
}

class _NewTicketScreenState extends State<NewTicketScreen> {
  final _title = TextEditingController();
  final _desc = TextEditingController();
  final _loc = TextEditingController();
  String? _cat;
  String _priority = 'Normal';
  bool _busy = false;

  Future<void> _send() async {
    setState(() => _busy = true);
    final ok = await runAction(context, () => api.post('/tickets', {
          'apartmentId': widget.apartmentId,
          'categoryId': _cat,
          'title': _title.text,
          'description': _desc.text,
          'location': _loc.text.isEmpty ? null : _loc.text,
          'priority': _priority,
        }), success: tr('Đã gửi phản ánh tới Ban quản lý.'));
    if (mounted) setState(() => _busy = false);
    if (ok && mounted) Navigator.of(context).pop(true);
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tr('Gửi phản ánh'))),
        body: AsyncView<List>(
          load: () async => await api.get('/catalog/TicketCategory') as List,
          builder: (context, cats, _) => ListView(padding: const EdgeInsets.all(16), children: [
            DropdownButtonFormField<String>(
              initialValue: _cat,
              decoration: InputDecoration(labelText: tr('Loại phản ánh')),
              items: [for (final c in cats.cast<Map>()) DropdownMenuItem(value: '${c['id']}', child: Text('${c['name']}'))],
              onChanged: (v) => setState(() => _cat = v),
            ),
            const SizedBox(height: 12),
            TextField(controller: _title, decoration: InputDecoration(labelText: tr('Tiêu đề'))),
            const SizedBox(height: 12),
            TextField(controller: _desc, maxLines: 5, decoration: InputDecoration(labelText: tr('Mô tả chi tiết'))),
            const SizedBox(height: 12),
            TextField(controller: _loc, decoration: InputDecoration(labelText: tr('Vị trí (nếu ở khu vực chung)'))),
            const SizedBox(height: 12),
            SegmentedButton<String>(
              segments: [
                ButtonSegment(value: 'Low', label: Text(tr('Thấp'))),
                ButtonSegment(value: 'Normal', label: Text(tr('Bình thường'))),
                ButtonSegment(value: 'High', label: Text(tr('Gấp'))),
              ],
              selected: {_priority},
              onSelectionChanged: (s) => setState(() => _priority = s.first),
            ),
            const SizedBox(height: 20),
            FilledButton(onPressed: _busy ? null : _send, child: Text(tr('Gửi'))),
            const SizedBox(height: 8),
            Text(tr('Sau khi gửi, bạn có thể đính kèm ảnh ở màn hình chi tiết phản ánh.'), style: const TextStyle(color: Colors.grey, fontSize: 12)),
          ]),
        ),
      );
}

class TicketScreen extends StatefulWidget {
  const TicketScreen({super.key, required this.id});
  final String id;

  @override
  State<TicketScreen> createState() => _TicketScreenState();
}

class _TicketScreenState extends State<TicketScreen> {
  int _key = 0;
  final _comment = TextEditingController();

  void _refresh() => setState(() => _key++);

  Future<void> _rate() async {
    var stars = 5;
    final note = TextEditingController();
    final ok = await showDialog<bool>(
      context: context,
      builder: (c) => StatefulBuilder(
        builder: (c, set) => AlertDialog(
          title: Text(tr('Đánh giá kết quả xử lý')),
          content: Column(mainAxisSize: MainAxisSize.min, children: [
            Row(mainAxisAlignment: MainAxisAlignment.center, children: [
              for (var i = 1; i <= 5; i++)
                IconButton(icon: Icon(i <= stars ? Icons.star : Icons.star_border, color: Colors.amber, size: 32), onPressed: () => set(() => stars = i)),
            ]),
            TextField(controller: note, decoration: InputDecoration(labelText: tr('Góp ý (không bắt buộc)'))),
            const SizedBox(height: 8),
            Text(tr('Dưới 3 sao: phản ánh được mở lại để BQL xử lý tiếp.'), style: const TextStyle(fontSize: 12, color: Colors.grey)),
          ]),
          actions: [
            TextButton(onPressed: () => Navigator.pop(c, false), child: Text(tr('Huỷ'))),
            FilledButton(onPressed: () => Navigator.pop(c, true), child: Text(tr('Gửi đánh giá'))),
          ],
        ),
      ),
    );
    if (ok == true && mounted && await runAction(context, () => api.post('/tickets/${widget.id}/rate', {'rating': stars, 'comment': note.text}), success: tr('Cảm ơn bạn đã đánh giá!'))) {
      _refresh();
    }
  }

  Future<void> _send() async {
    if (_comment.text.trim().isEmpty) return;
    if (await runAction(context, () => api.post('/tickets/${widget.id}/comments', {'content': _comment.text}))) {
      _comment.clear();
      _refresh();
    }
  }

  /// Chụp / chọn ảnh hiện trường và gửi kèm phản ánh.
  Future<void> _addPhoto() async {
    final source = await showModalBottomSheet<ImageSource>(
      context: context,
      builder: (c) => SafeArea(
        child: Wrap(children: [
          ListTile(leading: const Icon(Icons.photo_camera), title: Text(tr('Chụp ảnh')), onTap: () => Navigator.pop(c, ImageSource.camera)),
          ListTile(leading: const Icon(Icons.photo_library), title: Text(tr('Chọn từ thư viện')), onTap: () => Navigator.pop(c, ImageSource.gallery)),
        ]),
      ),
    );
    if (source == null) return;
    final x = await ImagePicker().pickImage(source: source, maxWidth: 1920, imageQuality: 80);
    if (x == null || !mounted) return;
    if (await runAction(context, () async {
      final bytes = await x.readAsBytes();
      final isPng = x.name.toLowerCase().endsWith('.png');
      final req = http.MultipartRequest('POST', Uri.parse(api.url('/tickets/${widget.id}/photos')))
        ..headers.addAll(api.authHeaders)
        ..files.add(http.MultipartFile.fromBytes('file', bytes, filename: x.name, contentType: MediaType('image', isPng ? 'png' : 'jpeg')));
      final res = await req.send();
      if (res.statusCode >= 400) throw ApiException(tr('Không gửi được ảnh ({0}).', [res.statusCode]));
    }, success: tr('Đã gửi ảnh'))) {
      _refresh();
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tr('Chi tiết phản ánh'))),
        body: AsyncView<Map>(
          key: ValueKey(_key),
          load: () async => await api.get('/tickets/${widget.id}') as Map,
          builder: (context, t, _) {
            final (label, color) = ticketStatus('${t['status']}');
            final open = !['Closed', 'Rejected'].contains(t['status']);
            return ListView(padding: const EdgeInsets.all(16), children: [
              Row(children: [Expanded(child: Text('${t['title']}', style: Theme.of(context).textTheme.titleLarge)), Chip2(label, color)]),
              Text('${t['code']} · ${t['categoryName'] ?? ''} · ${dmy(t['createdAt'], time: true)}', style: const TextStyle(color: Colors.grey)),
              const SizedBox(height: 12),
              Text('${t['description']}'),
              if (t['location'] != null) Padding(padding: const EdgeInsets.only(top: 6), child: Text(tr('Vị trí: {0}', [t['location']]), style: const TextStyle(color: Colors.grey))),
              if (t['handler'] != null) Padding(padding: const EdgeInsets.only(top: 6), child: Text(tr('Người xử lý: {0}', [t['handler']]))),
              if (t['resolution'] != null)
                Card(color: Colors.green.shade50, child: Padding(padding: const EdgeInsets.all(12), child: Text(tr('Kết quả: {0}', [t['resolution']])))),
              if (t['status'] == 'Resolved')
                Padding(padding: const EdgeInsets.only(top: 8), child: FilledButton.icon(onPressed: _rate, icon: const Icon(Icons.star), label: Text(tr('Đánh giá kết quả')))),
              if (t['rating'] != null) Text(tr('Bạn đã đánh giá {0}★ {1}', [t['rating'], t['ratingComment'] ?? ''])),
              const SizedBox(height: 12),
              Row(children: [
                Text(tr('Ảnh / file ({0})', [(t['attachments'] as List).length]), style: Theme.of(context).textTheme.titleSmall),
                const Spacer(),
                if (open) TextButton.icon(onPressed: _addPhoto, icon: const Icon(Icons.add_a_photo), label: Text(tr('Thêm ảnh'))),
              ]),
              Wrap(spacing: 8, runSpacing: 8, children: [
                for (final a in (t['attachments'] as List).cast<Map>())
                  ClipRRect(
                    borderRadius: BorderRadius.circular(8),
                    child: Image.network(api.root('/files/${a['id']}?inline=true'), headers: api.authHeaders, width: 96, height: 96, fit: BoxFit.cover,
                        errorBuilder: (_, _, _) => const SizedBox(width: 96, height: 96, child: Icon(Icons.insert_drive_file))),
                  ),
              ]),
              const Divider(height: 32),
              Text(tr('Trao đổi'), style: Theme.of(context).textTheme.titleSmall),
              for (final c in (t['comments'] as List).cast<Map>())
                c['systemEvent'] != null
                    ? Padding(padding: const EdgeInsets.symmetric(vertical: 4), child: Text('• ${c['content']}  ${dmy(c['createdAt'], time: true)}', style: const TextStyle(color: Colors.grey, fontSize: 12)))
                    : Align(
                        alignment: c['fromResident'] == true ? Alignment.centerRight : Alignment.centerLeft,
                        child: Card(
                          color: c['fromResident'] == true ? Theme.of(context).colorScheme.primaryContainer : null,
                          child: Padding(
                            padding: const EdgeInsets.all(10),
                            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                              Text(c['fromResident'] == true ? tr('Bạn') : tr('Ban quản lý'), style: const TextStyle(fontWeight: FontWeight.w600, fontSize: 12)),
                              Text('${c['content']}'),
                              Text(dmy(c['createdAt'], time: true), style: const TextStyle(fontSize: 11, color: Colors.grey)),
                            ]),
                          ),
                        ),
                      ),
              if (open) ...[
                const SizedBox(height: 8),
                Row(children: [
                  Expanded(child: TextField(controller: _comment, decoration: InputDecoration(hintText: tr('Nhắn Ban quản lý...')))),
                  IconButton.filled(onPressed: _send, icon: const Icon(Icons.send)),
                ]),
              ],
            ]);
          },
        ),
      );
}
