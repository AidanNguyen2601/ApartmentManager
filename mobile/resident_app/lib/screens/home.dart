import 'package:flutter/material.dart';
import 'package:url_launcher/url_launcher.dart';

import '../api.dart';
import '../push.dart';
import '../widgets.dart';
import 'account.dart';
import 'amenities.dart';
import 'invoices.dart';
import 'notices.dart';
import 'others.dart';
import 'tickets.dart';
import 'visits.dart';

typedef Apt = Map<String, dynamic>;

/// Chọn căn hộ (cư dân có thể ở / sở hữu nhiều căn).
class ApartmentGate extends StatelessWidget {
  const ApartmentGate({super.key, this.choose = false});
  final bool choose;

  Future<List<Apt>> _load() async {
    final list = (await api.get('/apartments') as List).cast<Map>().map((e) => Map<String, dynamic>.from(e)).toList();
    return list;
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(title: Text(tr('Chọn căn hộ'))),
        body: AsyncView<List<Apt>>(
          load: _load,
          builder: (context, list, _) {
            if (list.isEmpty) return EmptyState(tr('Tài khoản chưa gắn với căn hộ nào. Liên hệ Ban quản lý.'), icon: Icons.home_outlined);
            WidgetsBinding.instance.addPostFrameCallback((_) async {
              if (!context.mounted) return;
              final saved = await api.savedApartment();
              final pick = list.length == 1 && !choose ? list.first : (!choose ? list.where((a) => a['apartmentId'] == saved).firstOrNull : null);
              if (pick != null && context.mounted) _open(context, pick);
            });
            return ListView(
              children: [
                for (final a in list)
                  ListTile(
                    leading: const CircleAvatar(child: Icon(Icons.home)),
                    title: Text(tr('Căn {0}', [a['code']])),
                    subtitle: Text('${a['projectName']} · ${a['buildingName']}'),
                    trailing: const Icon(Icons.chevron_right),
                    onTap: () => _open(context, a),
                  ),
              ],
            );
          },
        ),
      );

  void _open(BuildContext context, Apt a) {
    api.saveApartment(a['apartmentId'] as String);
    Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (_) => HomeScreen(apt: a)));
  }
}

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key, required this.apt});
  final Apt apt;

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}

class _HomeScreenState extends State<HomeScreen> {
  int _key = 0;
  String get aid => widget.apt['apartmentId'] as String;

  Future<void> _go(Widget page) async {
    await Navigator.of(context).push(MaterialPageRoute(builder: (_) => page));
    if (mounted) setState(() => _key++); // cập nhật số liệu khi quay lại
  }

  @override
  void initState() {
    super.initState();
    // App vừa được mở bằng cách bấm vào thông báo đẩy → mở luôn màn hình Thông báo
    if (Push.consumeOpenPending()) {
      WidgetsBinding.instance.addPostFrameCallback((_) {
        if (mounted) _go(const NotificationsScreen());
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final cs = Theme.of(context).colorScheme;
    return Scaffold(
      appBar: AppBar(
        title: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(tr('Căn {0}', [widget.apt['code']])),
          Text('${widget.apt['projectName']}', style: const TextStyle(fontSize: 12, color: Colors.white70)),
        ]),
        actions: [
          IconButton(icon: const Icon(Icons.notifications_outlined), onPressed: () => _go(const NotificationsScreen())),
          IconButton(icon: const Icon(Icons.account_circle_outlined), onPressed: () => _go(const AccountScreen())),
        ],
      ),
      body: AsyncView<Map<String, dynamic>>(
        key: ValueKey(_key),
        load: () async => Map<String, dynamic>.from(await api.get('/apartments/$aid/home') as Map),
        builder: (context, h, _) {
          final outstanding = (h['outstanding'] as num?) ?? 0;
          final tiles = <(IconData, String, Color, int, Widget)>[
            (Icons.receipt_long, tr('Hoá đơn'), Colors.indigo, h['unpaidInvoices'] as int? ?? 0, InvoicesScreen(apartmentId: aid)),
            (Icons.support_agent, tr('Phản ánh'), Colors.deepOrange, h['openTickets'] as int? ?? 0, TicketsScreen(apartmentId: aid)),
            (Icons.pool, tr('Tiện ích'), Colors.teal, h['upcomingBookings'] as int? ?? 0, AmenitiesScreen(apartmentId: aid)),
            (Icons.campaign, tr('Thông báo BQL'), Colors.purple, h['unreadNotices'] as int? ?? 0, NoticesScreen(apartmentId: aid)),
            (Icons.badge, tr('Khách'), Colors.blue, 0, VisitsScreen(apartmentId: aid)),
            (Icons.inventory_2, tr('Bưu phẩm'), Colors.brown, h['pendingParcels'] as int? ?? 0, ParcelsScreen(apartmentId: aid)),
            (Icons.family_restroom, tr('Hộ gia đình & xe'), Colors.green, 0, HouseholdScreen(apartmentId: aid)),
          ];
          return ListView(padding: const EdgeInsets.all(16), children: [
            Card(
              color: outstanding > 0 ? cs.errorContainer : cs.primaryContainer,
              child: InkWell(
                onTap: () => _go(InvoicesScreen(apartmentId: aid)),
                child: Padding(
                  padding: const EdgeInsets.all(16),
                  child: Row(children: [
                    Icon(outstanding > 0 ? Icons.account_balance_wallet : Icons.check_circle, size: 36),
                    const SizedBox(width: 16),
                    Expanded(
                      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                        Text(outstanding > 0 ? tr('Cần thanh toán') : tr('Không có khoản phải trả')),
                        if (outstanding > 0) Text(money(outstanding), style: const TextStyle(fontSize: 24, fontWeight: FontWeight.w700)),
                      ]),
                    ),
                    if (outstanding > 0) Text(tr('Quét VietQR ›')),
                  ]),
                ),
              ),
            ),
            const SizedBox(height: 12),
            GridView.count(
              crossAxisCount: 3,
              shrinkWrap: true,
              physics: const NeverScrollableScrollPhysics(),
              mainAxisSpacing: 8,
              crossAxisSpacing: 8,
              children: [
                for (final t in tiles)
                  InkWell(
                    borderRadius: BorderRadius.circular(16),
                    onTap: () => _go(t.$5),
                    child: Column(mainAxisAlignment: MainAxisAlignment.center, children: [
                      Badge(
                        isLabelVisible: t.$4 > 0,
                        label: Text('${t.$4}'),
                        child: Container(
                          padding: const EdgeInsets.all(14),
                          decoration: BoxDecoration(color: t.$3.withValues(alpha: .12), borderRadius: BorderRadius.circular(16)),
                          child: Icon(t.$1, color: t.$3, size: 30),
                        ),
                      ),
                      const SizedBox(height: 6),
                      Text(t.$2, textAlign: TextAlign.center, style: const TextStyle(fontSize: 13)),
                    ]),
                  ),
              ],
            ),
            if (widget.apt['hotline'] != null) ...[
              const SizedBox(height: 12),
              ListTile(
                leading: const Icon(Icons.phone_in_talk),
                title: Text(tr('Hotline Ban quản lý')),
                subtitle: Text('${widget.apt['hotline']}'),
                onTap: () => launchUrl(Uri.parse('tel:${widget.apt['hotline'].toString().replaceAll(' ', '')}')),
              ),
            ],
          ]);
        },
      ),
    );
  }
}
