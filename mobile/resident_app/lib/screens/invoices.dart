import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../api.dart';
import '../widgets.dart';

(String, Color) invoiceStatus(String s) => switch (s) {
      'Paid' => ('Đã thanh toán', Colors.green),
      'Partial' => ('Thanh toán một phần', Colors.blue),
      'Cancelled' => ('Đã huỷ', Colors.grey),
      _ => ('Chưa thanh toán', Colors.orange),
    };

class InvoicesScreen extends StatelessWidget {
  const InvoicesScreen({super.key, required this.apartmentId});
  final String apartmentId;

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Hoá đơn')),
        body: AsyncView<List>(
          load: () async => await api.get('/apartments/$apartmentId/invoices') as List,
          builder: (context, list, reload) => list.isEmpty
              ? const EmptyState('Chưa có hoá đơn.')
              : ListView.separated(
                  itemCount: list.length,
                  separatorBuilder: (_, _) => const Divider(height: 1),
                  itemBuilder: (context, i) {
                    final v = list[i] as Map;
                    final (label, color) = invoiceStatus('${v['status']}');
                    final remain = (v['total'] as num) - (v['paid'] as num);
                    return ListTile(
                      title: Text('Kỳ ${periodText(v['period'])}'),
                      subtitle: Text('Hạn ${dmy(v['dueDate'])}${v['hasPendingPayment'] == true ? ' · chờ BQL xác nhận CK' : ''}'),
                      trailing: Column(mainAxisAlignment: MainAxisAlignment.center, crossAxisAlignment: CrossAxisAlignment.end, children: [
                        Text(money(remain > 0 ? remain : v['total']), style: const TextStyle(fontWeight: FontWeight.w700)),
                        const SizedBox(height: 4),
                        Chip2(label, color),
                      ]),
                      onTap: () async {
                        await Navigator.of(context).push(MaterialPageRoute(builder: (_) => InvoiceScreen(id: '${v['id']}')));
                        await reload();
                      },
                    );
                  },
                ),
        ),
      );
}

class InvoiceScreen extends StatefulWidget {
  const InvoiceScreen({super.key, required this.id});
  final String id;

  @override
  State<InvoiceScreen> createState() => _InvoiceScreenState();
}

class _InvoiceScreenState extends State<InvoiceScreen> {
  int _key = 0;

  Future<Map<String, dynamic>> _load() async {
    final inv = Map<String, dynamic>.from(await api.get('/invoices/${widget.id}') as Map);
    Map? qr;
    if ((inv['remaining'] as num) > 0) {
      try {
        qr = await api.get('/invoices/${widget.id}/qr') as Map;
      } on ApiException {
        qr = null;
      }
    }
    return {'inv': inv, 'qr': qr};
  }

  Future<void> _report(Map inv) async {
    final amount = TextEditingController(text: '${(inv['remaining'] as num).round()}');
    final ref = TextEditingController();
    final ok = await showDialog<bool>(
      context: context,
      builder: (c) => AlertDialog(
        title: const Text('Báo đã chuyển khoản'),
        content: Column(mainAxisSize: MainAxisSize.min, children: [
          TextField(controller: amount, keyboardType: TextInputType.number, decoration: const InputDecoration(labelText: 'Số tiền đã chuyển', suffixText: 'đ')),
          const SizedBox(height: 12),
          TextField(controller: ref, decoration: const InputDecoration(labelText: 'Mã giao dịch (nếu có)')),
          const SizedBox(height: 8),
          const Text('Kế toán BQL sẽ đối chiếu sao kê và xác nhận.', style: TextStyle(fontSize: 12, color: Colors.grey)),
        ]),
        actions: [
          TextButton(onPressed: () => Navigator.pop(c, false), child: const Text('Huỷ')),
          FilledButton(onPressed: () => Navigator.pop(c, true), child: const Text('Gửi')),
        ],
      ),
    );
    if (ok != true || !mounted) return;
    final value = num.tryParse(amount.text.replaceAll('.', '').replaceAll(',', '').trim()) ?? 0;
    if (await runAction(context, () => api.post('/invoices/${widget.id}/report-transfer', {'amount': value, 'reference': ref.text, 'note': null}),
        success: 'Đã gửi BQL. Hoá đơn sẽ cập nhật khi kế toán xác nhận.')) {
      setState(() => _key++);
    }
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: const Text('Chi tiết hoá đơn')),
        body: AsyncView<Map<String, dynamic>>(
          key: ValueKey(_key),
          load: _load,
          builder: (context, d, _) {
            final inv = d['inv'] as Map;
            final qr = d['qr'] as Map?;
            final (label, color) = invoiceStatus('${inv['status']}');
            final payments = (inv['payments'] as List).cast<Map>();
            final pending = payments.any((p) => p['status'] == 'PendingConfirm');
            return ListView(padding: const EdgeInsets.all(16), children: [
              Row(children: [
                Expanded(child: Text('Kỳ ${periodText(inv['period'])} · căn ${inv['apartmentCode']}', style: Theme.of(context).textTheme.titleMedium)),
                Chip2(label, color),
              ]),
              Text('Mã ${inv['code']} · hạn ${dmy(inv['dueDate'])}', style: const TextStyle(color: Colors.grey)),
              const SizedBox(height: 12),
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(12),
                  child: Column(children: [
                    for (final l in (inv['lines'] as List).cast<Map>())
                      Padding(
                        padding: const EdgeInsets.symmetric(vertical: 4),
                        child: Row(children: [Expanded(child: Text('${l['description']}')), Text(money(l['amount']))]),
                      ),
                    const Divider(),
                    Row(children: [const Expanded(child: Text('Tổng cộng', style: TextStyle(fontWeight: FontWeight.w700))), Text(money(inv['total']), style: const TextStyle(fontWeight: FontWeight.w700))]),
                    if ((inv['paid'] as num) > 0) Row(children: [const Expanded(child: Text('Đã thanh toán')), Text(money(inv['paid']))]),
                    Row(children: [
                      const Expanded(child: Text('Còn phải trả', style: TextStyle(fontWeight: FontWeight.w700))),
                      Text(money(inv['remaining']), style: TextStyle(fontWeight: FontWeight.w700, color: (inv['remaining'] as num) > 0 ? Colors.red : null)),
                    ]),
                  ]),
                ),
              ),
              if (qr != null) ...[
                const SizedBox(height: 12),
                Card(
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Column(children: [
                      const Text('Quét mã bằng app ngân hàng', style: TextStyle(fontWeight: FontWeight.w600)),
                      const SizedBox(height: 8),
                      AuthImage(api.url('/invoices/${widget.id}/qr.png')),
                      const SizedBox(height: 8),
                      _copyRow(context, 'Ngân hàng', '${qr['bankName']}'),
                      _copyRow(context, 'Số tài khoản', '${qr['accountNo']}', copy: true),
                      _copyRow(context, 'Chủ tài khoản', '${qr['accountName']}'),
                      _copyRow(context, 'Số tiền', money(qr['amount'])),
                      _copyRow(context, 'Nội dung', '${qr['content']}', copy: true),
                      const SizedBox(height: 8),
                      const Text('Giữ nguyên nội dung chuyển khoản để BQL đối chiếu nhanh.', style: TextStyle(fontSize: 12, color: Colors.grey)),
                    ]),
                  ),
                ),
              ],
              if ((inv['remaining'] as num) > 0 && !pending) ...[
                const SizedBox(height: 12),
                FilledButton.icon(onPressed: () => _report(inv), icon: const Icon(Icons.check), label: const Text('Tôi đã chuyển khoản')),
              ],
              if (payments.isNotEmpty) ...[
                const SizedBox(height: 16),
                Text('Thanh toán', style: Theme.of(context).textTheme.titleMedium),
                for (final p in payments)
                  ListTile(
                    contentPadding: EdgeInsets.zero,
                    title: Text(money(p['amount'])),
                    subtitle: Text('${dmy(p['paidDate'])}${p['rejectReason'] != null ? ' · ${p['rejectReason']}' : ''}'),
                    trailing: Chip2(
                      switch ('${p['status']}') { 'Confirmed' => 'Đã xác nhận', 'Rejected' => 'Từ chối', _ => 'Chờ xác nhận' },
                      switch ('${p['status']}') { 'Confirmed' => Colors.green, 'Rejected' => Colors.red, _ => Colors.orange },
                    ),
                  ),
              ],
              if (inv['note'] != null) Padding(padding: const EdgeInsets.only(top: 12), child: Text('${inv['note']}', style: const TextStyle(color: Colors.grey))),
            ]);
          },
        ),
      );

  Widget _copyRow(BuildContext context, String label, String value, {bool copy = false}) => Row(children: [
        SizedBox(width: 110, child: Text(label, style: const TextStyle(color: Colors.grey))),
        Expanded(child: Text(value, style: const TextStyle(fontWeight: FontWeight.w600))),
        if (copy)
          IconButton(
            icon: const Icon(Icons.copy, size: 18),
            onPressed: () {
              Clipboard.setData(ClipboardData(text: value));
              ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('Đã chép $label')));
            },
          ),
      ]);
}
