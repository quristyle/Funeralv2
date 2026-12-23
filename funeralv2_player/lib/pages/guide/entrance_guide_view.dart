import 'dart:io' as io;
import 'dart:math' as math;
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import '../player_shell.dart';
import 'entrance_guide_controller.dart';
import 'entrance_grid_layout.dart';
import '../../models/device_models.dart';
import '../../widgets/signage_viewport.dart';
import '../../widgets/player_image_budget.dart';

/// [입구 종합 안내 뷰 위젯 (ENTRANCE_GUIDE)]
/// 장례식장 로비나 층별 입구에 배치되는 대형 사이니지 화면입니다.
/// 장비 데이터 및 미디어를 로드하여 공통 셸(`PlayerShell`) 위에 비율 고정 콘텐츠를 렌더링합니다.
class EntranceGuideView extends StatefulWidget {
  final String serverBaseUrl; // 통합 서버 Base URL
  final String deviceCode; // 장비 식별 코드
  final VoidCallback onOpenSettings; // 환경 설정 진입 콜백

  const EntranceGuideView({
    super.key,
    required this.serverBaseUrl,
    required this.deviceCode,
    required this.onOpenSettings,
  });

  @override
  State<EntranceGuideView> createState() => _EntranceGuideViewState();
}

class _EntranceGuideViewState extends State<EntranceGuideView> {
  // 화면 데이터 및 미디어를 총괄 제어하는 컨트롤러 인스턴스
  final EntranceGuideController _controller = EntranceGuideController();
  // 실시간 현재 시각 렌더링을 위한 1초 단위 타이머 스트림
  late Stream<DateTime> _timeStream;

  /// [위젯 초기 상태 셋업]
  /// 컨트롤러의 `init`을 기동하여 데이터를 조회하고, 매 1초마다 이벤트를 방출하는 날짜/시간 스트림을 생성합니다.
  @override
  void initState() {
    super.initState();
    debugPrint('[EntranceView] initState() 호출');
    _controller.init(
      widget.serverBaseUrl,
      widget.deviceCode,
      () => setState(() {}), // 백그라운드 비디오 첫 프레임 로드 완료 시 화면을 갱신합니다.
    );
    _timeStream = Stream.periodic(const Duration(seconds: 1), (_) => DateTime.now());
  }

  /// [자원 해제]
  @override
  void dispose() {
    debugPrint('[EntranceView] dispose() 호출');
    _controller.dispose();
    super.dispose();
  }

  /// [위젯 설정 갱신 대응]
  @override
  void didUpdateWidget(covariant EntranceGuideView oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.deviceCode != widget.deviceCode || oldWidget.serverBaseUrl != widget.serverBaseUrl) {
      _controller.init(
        widget.serverBaseUrl,
        widget.deviceCode,
        () => setState(() {}),
      );
    }
  }

  /// [위젯 빌드]
  /// 컨트롤러 상태 변경에 맞춰 뼈대 셸(`PlayerShell`)을 두르고,
  /// 비율 고정 콘텐츠([EntranceGuideContent])를 주입합니다.
  @override
  Widget build(BuildContext context) {
    return AnimatedBuilder(
      animation: _controller,
      builder: (context, child) {
        final dev = _controller.device;
        debugPrint('[EntranceView] build() - isLoading=${_controller.isLoading}, hasDevice=${dev != null}, roomsCount=${_controller.guideRooms.length}');

        if (_controller.isLoading && dev == null) {
          return const Center(child: CircularProgressIndicator(color: Color(0xFFC0A060)));
        }

        if (dev == null) {
          return const Center(child: Text("장치 정보 없음", style: TextStyle(color: Colors.red, fontSize: 20)));
        }

        return PlayerShell(
          device: dev,
          playerService: _controller.playerService,
          onOpenSettings: widget.onOpenSettings,
          debugFileName: 'entrance_guide_view.dart',
          child: EntranceGuideContent(
            device: dev,
            guideRooms: _controller.guideRooms,
            deceasedPhotoPaths: _controller.deceasedPhotoPaths,
            serverBaseUrl: widget.serverBaseUrl,
            timeStream: _timeStream,
          ),
        );
      },
    );
  }
}

/// 입구 종합 안내 콘텐츠 본문.
/// [SignageViewport] 안에서 기준 해상도(가로 1920×1080, 세로 1080×1920)로 그려져
/// 창 크기나 모니터 해상도가 달라져도 동일한 비율과 배치로 표출된다.
class EntranceGuideContent extends StatelessWidget {
  final DeviceDto device;
  final List<EntranceGuideRoomDto> guideRooms;
  final Map<String, String> deceasedPhotoPaths;
  final String serverBaseUrl;
  final Stream<DateTime>? timeStream;
  final DateTime? currentTime;

  static const List<String> _weekdays = ['월', '화', '수', '목', '금', '토', '일'];

  const EntranceGuideContent({
    super.key,
    required this.device,
    required this.guideRooms,
    this.deceasedPhotoPaths = const {},
    this.serverBaseUrl = '',
    this.timeStream,
    this.currentTime,
  });

  /// [날짜 포맷 헬퍼]
  /// DateTime 객체를 'YYYY년 MM월 DD일 (요일)' 형태의 문자열로 변환합니다.
  String _formatDate(DateTime dt) {
    final weekdayStr = _weekdays[dt.weekday - 1];
    return "${dt.year}년 ${dt.month.toString().padLeft(2, '0')}월 ${dt.day.toString().padLeft(2, '0')}일 ($weekdayStr)";
  }

  /// [시각 포맷 헬퍼]
  /// DateTime 객체를 'HH:MM:SS' 형태의 초 단위 시각 문자열로 변환합니다.
  String _formatTime(DateTime dt) {
    return "${dt.hour.toString().padLeft(2, '0')}:${dt.minute.toString().padLeft(2, '0')}:${dt.second.toString().padLeft(2, '0')}";
  }

  /// [행사 날짜 포맷 헬퍼]
  /// ISO8601 포맷 날짜 문자열을 시각 정보를 제외하고 'YYYY년 MM월 DD일'로 단축 가공합니다.
  String _formatDateTimeString(String dtStr) {
    try {
      final parsed = DateTime.parse(dtStr).toLocal();
      return "${parsed.year}년 ${parsed.month.toString().padLeft(2, '0')}월 ${parsed.day.toString().padLeft(2, '0')}일";
    } catch (_) {
      return dtStr;
    }
  }

  static const double _gridGap = 20;

  @override
  Widget build(BuildContext context) {
    final bool isPortrait = device.displayOrientation == 'PORTRAIT';

    return SignageViewport(
      isPortrait: isPortrait,
      child: Container(
        padding: const EdgeInsets.all(24.0),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            // 1. 헤더 영역 (현재 위치 타이틀 및 실시간 시계)
            _buildHeader(device),
            const SizedBox(height: 24),

            // 2. 층의 호실 전부를 한 화면에 채운다
            Expanded(
              child: guideRooms.isEmpty
                  ? const Center(
                      child: Text(
                        "안내할 호실 정보가 없습니다.",
                        style: TextStyle(color: Colors.white60, fontSize: 32),
                      ),
                    )
                  : LayoutBuilder(builder: (context, c) => _buildRoomGrid(c.maxWidth, c.maxHeight)),
            ),
          ],
        ),
      ),
    );
  }

  /// 줄 수는 장비 방향이 아니라 실제 그릴 칸의 생김새로 가른다 — 창 비율을 따라 캔버스가 늘어나기 때문이다.
  Widget _buildRoomGrid(double width, double height) {
    final rowCounts = entranceRowCounts(guideRooms.length, portrait: height > width);
    final scale = entranceCardScale(width: width, height: height, rowCounts: rowCounts, gap: _gridGap);

    // 덜 든 줄도 가장 많이 든 줄과 같은 칸 수로 나눠 카드 폭을 맞추고, 남는 칸은 오른쪽을 비운다.
    final cols = rowCounts.reduce(math.max);
    final rows = <Widget>[];
    var index = 0;
    for (var r = 0; r < rowCounts.length; r++) {
      final cards = <Widget>[];
      for (var i = 0; i < cols; i++) {
        if (i > 0) cards.add(const SizedBox(width: _gridGap));
        cards.add(Expanded(
          child: i < rowCounts[r] ? _buildRoomCard(guideRooms[index++], scale) : const SizedBox.shrink(),
        ));
      }
      if (r > 0) rows.add(const SizedBox(height: _gridGap));
      rows.add(Expanded(child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: cards)));
    }
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: rows);
  }

  /// [헤더 영역 컴포넌트 빌더]
  /// 장비 설정(층 또는 건물)에 맞는 대메뉴 타이틀과 Stream 기반 실시간 시간 정보를 렌더링합니다.
  Widget _buildHeader(DeviceDto dev) {
    String locationTitle = "";
    if (dev.floorId != null && dev.floorId!.isNotEmpty) {
      locationTitle = dev.floorName ?? "층";
    } else if (dev.buildingId != null && dev.buildingId!.isNotEmpty) {
      locationTitle = dev.buildingName ?? "건물";
    } else {
      locationTitle = dev.name;
    }

    return Row(
      mainAxisAlignment: MainAxisAlignment.spaceBetween,
      children: [
        Expanded(
          child: Row(
            children: [
              Container(
                width: 8,
                height: 40,
                decoration: BoxDecoration(
                  color: const Color(0xFFC5A880),
                  borderRadius: BorderRadius.circular(4),
                ),
              ),
              const SizedBox(width: 14),
              Flexible(
                child: Text(
                  "$locationTitle 안내",
                  maxLines: 1,
                  overflow: TextOverflow.ellipsis,
                  style: const TextStyle(color: Colors.white, fontSize: 36, fontWeight: FontWeight.bold, letterSpacing: 1.5),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(width: 24),
        if (timeStream != null)
          StreamBuilder<DateTime>(
            stream: timeStream,
            builder: (context, snapshot) {
              final now = snapshot.data ?? currentTime ?? DateTime.now();
              return _buildClock(now);
            },
          )
        else
          _buildClock(currentTime ?? DateTime.now()),
      ],
    );
  }

  Widget _buildClock(DateTime now) {
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Text(_formatDate(now), style: const TextStyle(color: Colors.white70, fontSize: 22)),
        const SizedBox(width: 16),
        Text(
          _formatTime(now),
          style: const TextStyle(
            color: Color(0xFFC5A880),
            fontSize: 28,
            fontWeight: FontWeight.bold,
            fontFeatures: [FontFeature.tabularFigures()],
          ),
        ),
      ],
    );
  }

  /// [호실 안내 카드 빌더]
  /// [s] 는 [entranceCardScale] — 글자·사진·여백이 모두 이것을 곱해 칸 크기를 따라 커진다.
  Widget _buildRoomCard(EntranceGuideRoomDto room, double s) {
    final hasDeceased = room.deceasedDetail != null;
    final deceased = room.deceasedDetail;

    return Container(
      decoration: BoxDecoration(
        color: const Color(0xAA1F2937),
        borderRadius: BorderRadius.circular(16 * s),
        border: Border.all(color: hasDeceased ? const Color(0x4DC5A880) : Colors.white10, width: 1.5),
        boxShadow: [BoxShadow(color: Colors.black.withValues(alpha: 0.3), blurRadius: 10, offset: const Offset(0, 4))],
      ),
      child: ClipRRect(
        borderRadius: BorderRadius.circular(16 * s),
        child: Column(
          children: [
            // 카드의 상단 헤더 (호실 명칭 및 현황 태그)
            Container(
              width: double.infinity,
              padding: EdgeInsets.symmetric(horizontal: 20 * s, vertical: 12 * s),
              color: hasDeceased ? const Color(0xFF1E2530) : const Color(0xFF111827),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                children: [
                  Expanded(
                    child: Text(
                      room.roomName,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(color: Colors.white, fontSize: 30 * s, fontWeight: FontWeight.bold),
                    ),
                  ),
                  SizedBox(width: 8 * s),
                  if (hasDeceased)
                    Container(
                      padding: EdgeInsets.symmetric(horizontal: 10 * s, vertical: 3 * s),
                      decoration: BoxDecoration(
                        color: const Color(0xFFC5A880).withValues(alpha: 0.2),
                        borderRadius: BorderRadius.circular(5 * s),
                        border: Border.all(color: const Color(0xFFC5A880), width: 1),
                      ),
                      child: Text("사용 중", style: TextStyle(color: const Color(0xFFC5A880), fontSize: 18 * s, fontWeight: FontWeight.bold)),
                    )
                  else
                    Text("빈 소", style: TextStyle(color: Colors.white38, fontSize: 20 * s, fontWeight: FontWeight.bold)),
                ],
              ),
            ),
            // 카드의 내용부 (고인/상주 신원 및 일정)
            Expanded(
              child: Padding(
                padding: EdgeInsets.all(18 * s),
                child: hasDeceased && deceased != null
                    ? LayoutBuilder(builder: (context, c) => _buildDeceasedBody(deceased, s, c.maxWidth, c.maxHeight))
                    : Center(
                        child: Text(
                          "사용 가능한 장례가 없습니다.",
                          textAlign: TextAlign.center,
                          style: TextStyle(color: Colors.white30, fontSize: 22 * s),
                        ),
                      ),
              ),
            ),
          ],
        ),
      ),
    );
  }

  /// 영정 사진은 카드 높이를 다 쓰도록 키운다. 넓은 카드는 사진을 왼쪽에, 좁고 긴 카드는 위에 둔다.
  Widget _buildDeceasedBody(DeceasedDto deceased, double s, double w, double h) {
    const photoAspect = 0.78; // 영정 사진의 가로/세로
    final gap = 18 * s;

    if (w >= h * 1.1) {
      var photoH = h;
      var photoW = photoH * photoAspect;
      if (photoW > w * 0.42) {
        photoW = w * 0.42;
        photoH = photoW / photoAspect;
      }
      return Row(
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          _buildMemorialPhoto(deceased, photoW, photoH, s),
          SizedBox(width: gap),
          Expanded(child: _buildDeceasedInfo(deceased, s, centered: false)),
        ],
      );
    }

    var photoH = h * 0.5;
    var photoW = photoH * photoAspect;
    if (photoW > w * 0.8) {
      photoW = w * 0.8;
      photoH = photoW / photoAspect;
    }
    return Column(
      children: [
        _buildMemorialPhoto(deceased, photoW, photoH, s),
        SizedBox(height: gap),
        Expanded(child: _buildDeceasedInfo(deceased, s, centered: true)),
      ],
    );
  }

  /// 성함 · 상주 · 발인/장지를 사진 옆(또는 아래) 가운데에 모은다. 상주 줄 수는 남은 높이에 맞춰 잘라 카드를 넘치지 않게 한다.
  Widget _buildDeceasedInfo(DeceasedDto deceased, double s, {bool centered = false}) {
    final mourners = _getMournersString(deceased.mourners);
    final mournerFont = 24 * s;
    final cross = centered ? CrossAxisAlignment.center : CrossAxisAlignment.start;

    return Column(
      mainAxisAlignment: MainAxisAlignment.center,
      crossAxisAlignment: cross,
      children: [
        // 이름이 말줄임으로 사라지지 않게 줄 전체를 줄여 맞춘다.
        FittedBox(
          fit: BoxFit.scaleDown,
          alignment: centered ? Alignment.center : Alignment.centerLeft,
          child: Row(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.baseline,
            textBaseline: TextBaseline.alphabetic,
            children: [
              Text("故 ", style: TextStyle(color: Colors.white54, fontSize: 30 * s, fontWeight: FontWeight.bold)),
              Text(deceased.name, maxLines: 1, style: TextStyle(color: Colors.white, fontSize: 44 * s, fontWeight: FontWeight.bold)),
              SizedBox(width: 10 * s),
              Text(
                deceased.genderLabel.isEmpty ? "(${deceased.age}세)" : "(${deceased.age}세/${deceased.genderLabel})",
                style: TextStyle(color: Colors.white70, fontSize: 22 * s),
              ),
            ],
          ),
        ),
        if (mourners.isNotEmpty) ...[
          SizedBox(height: 14 * s),
          Flexible(
            child: Row(
              mainAxisSize: centered ? MainAxisSize.min : MainAxisSize.max,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Container(
                  padding: EdgeInsets.symmetric(horizontal: 6 * s, vertical: 2 * s),
                  margin: EdgeInsets.only(top: 4 * s),
                  decoration: BoxDecoration(
                    color: const Color(0xFFC5A880).withValues(alpha: 0.1),
                    border: Border.all(color: const Color(0xFFC5A880).withValues(alpha: 0.5)),
                    borderRadius: BorderRadius.circular(4 * s),
                  ),
                  child: Text("상주", style: TextStyle(color: const Color(0xFFC5A880), fontSize: 17 * s, fontWeight: FontWeight.bold)),
                ),
                SizedBox(width: 10 * s),
                Flexible(
                  child: LayoutBuilder(
                    builder: (context, c) => Text(
                      mourners,
                      maxLines: math.max(1, (c.maxHeight / (mournerFont * 1.4)).floor()),
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(color: Colors.white70, fontSize: mournerFont, height: 1.4),
                    ),
                  ),
                ),
              ],
            ),
          ),
        ],
        if (deceased.funeralDate != null || deceased.burialDate != null) SizedBox(height: 10 * s),
        if (deceased.funeralDate != null) _buildInfoRow("발인", _formatDateTimeString(deceased.funeralDate!), s, centered),
        if (deceased.burialDate != null) _buildInfoRow("장지", _formatDateTimeString(deceased.burialDate!), s, centered),
      ],
    );
  }

  /// [고인 영정사진 위젯 빌드]
  /// 보정된 편집 이미지([memorialEditedPhotoUrl])를 우선하여 띄우며,
  /// 엑박이 나거나 주소가 없을 경우 실루엣 아이콘 플레이스홀더를 매핑합니다.
  Widget _buildMemorialPhoto(DeceasedDto deceased, double width, double height, double s) {
    final photoUrl = deceased.memorialEditedPhotoUrl ?? deceased.memorialPhotoUrl;
    final localPath = deceasedPhotoPaths[deceased.id];
    final hasNetworkUrl = photoUrl != null && photoUrl.isNotEmpty;
    final placeholder = _buildPlaceholderPhoto(width * 0.5);

    return Container(
      width: width,
      height: height,
      decoration: BoxDecoration(border: Border.all(color: const Color(0xFFC5A880), width: 2), borderRadius: BorderRadius.circular(10 * s), color: Colors.black26),
      child: ClipRRect(
        borderRadius: BorderRadius.circular(8 * s),
        child: (localPath != null && localPath.isNotEmpty && !kIsWeb)
            ? Image.file(
                io.File(localPath),
                cacheWidth: PlayerImageBudget.maxDecodeWidth,
                fit: BoxFit.cover,
                errorBuilder: (c, e, st) => hasNetworkUrl
                    ? Image.network(
                        "$serverBaseUrl$photoUrl",
                        cacheWidth: PlayerImageBudget.maxDecodeWidth,
                        fit: BoxFit.cover,
                        errorBuilder: (c, e, st) => placeholder,
                      )
                    : placeholder,
              )
            : hasNetworkUrl
                ? Image.network("$serverBaseUrl$photoUrl", cacheWidth: PlayerImageBudget.maxDecodeWidth, fit: BoxFit.cover, errorBuilder: (c, e, st) => placeholder)
                : placeholder,
      ),
    );
  }

  /// [이미지 플레이스홀더 아이콘 빌드]
  Widget _buildPlaceholderPhoto(double size) {
    return Center(child: Icon(Icons.person_outline, color: const Color(0xFFC5A880), size: size));
  }

  /// [카드 하단 일정 정보 행(Row) 구성]
  Widget _buildInfoRow(String label, String value, double s, bool centered) {
    return Padding(
      padding: EdgeInsets.only(top: 6 * s),
      child: Row(
        mainAxisSize: centered ? MainAxisSize.min : MainAxisSize.max,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Container(
            padding: EdgeInsets.symmetric(horizontal: 6 * s, vertical: 2 * s),
            decoration: BoxDecoration(color: Colors.black45, borderRadius: BorderRadius.circular(4 * s)),
            child: Text(label, style: TextStyle(color: const Color(0xFFC5A880), fontSize: 18 * s, fontWeight: FontWeight.bold)),
          ),
          SizedBox(width: 10 * s),
          Flexible(child: Text(value, style: TextStyle(color: Colors.white, fontSize: 23 * s), maxLines: 1, overflow: TextOverflow.ellipsis)),
        ],
      ),
    );
  }

  /// [상주 관계형 목록 문자열 포맷팅]
  /// 전체 상주 리스트를 순회하여 관계(상주, 자, 녀, 사위 등)별로 그룹핑한 뒤,
  /// '관계: 이름1, 이름2' 포맷의 줄바꿈 목록 텍스트로 합산합니다.
  String _getMournersString(List<MournerDto> mourners) {
    if (mourners.isEmpty) return "";
    final Map<String, List<String>> grouped = {};
    for (var m in mourners) {
      if (m.name == null || m.name!.isEmpty) continue;
      final relName = m.relationName ?? m.relation ?? '';
      // 대표 상주일 경우 이름 앞에 강조 표식을 삽입합니다.
      grouped.putIfAbsent(relName, () => []).add(m.isChief ? "[상주] ${m.name}" : m.name!);
    }
    return grouped.entries.map((e) => "${e.key}: ${e.value.join(', ')}").join("\n");
  }
}
