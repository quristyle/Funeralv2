import 'dart:io' as io;
import 'dart:math' as math;
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import '../player_shell.dart';
import 'kiosk_controller.dart';
import '../guide/entrance_grid_layout.dart';
import '../../models/device_models.dart';
import '../../widgets/signage_viewport.dart';
import '../../widgets/player_image_budget.dart';

/// [종합 안내 키오스크 뷰 위젯 (KIOSK)]
/// 방문 조문객들을 위한 터치 스크린 방식의 종합 안내판 화면입니다.
/// 장비 데이터 및 미디어를 로드하여 공통 셸(`PlayerShell`) 위에 비율 고정 키오스크 콘텐츠를 렌더링합니다.
class KioskView extends StatefulWidget {
  final String serverBaseUrl; // 통합 서버 Base URL
  final String deviceCode; // 장비 식별 코드
  final VoidCallback onOpenSettings; // 환경 설정 진입 콜백

  const KioskView({
    super.key,
    required this.serverBaseUrl,
    required this.deviceCode,
    required this.onOpenSettings,
  });

  @override
  State<KioskView> createState() => _KioskViewState();
}

class _KioskViewState extends State<KioskView> {
  // 키오스크 데이터를 관리하는 비즈니스 로직 컨트롤러
  final KioskController _controller = KioskController();

  /// [위젯 초기 구동]
  @override
  void initState() {
    super.initState();
    _controller.init(
      widget.serverBaseUrl,
      widget.deviceCode,
      () => setState(() {}), // 배경 비디오 첫 프레임 준비 시 화면을 리프레시합니다.
    );
  }

  /// [자원 소멸]
  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  /// [위젯 설정 갱신 대응]
  @override
  void didUpdateWidget(covariant KioskView oldWidget) {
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
  /// 로딩 상태 분기 및 공통 셸(`PlayerShell`)을 바탕에 입히고 비율 고정 콘텐츠([KioskContent])를 주입합니다.
  @override
  Widget build(BuildContext context) {
    return AnimatedBuilder(
      animation: _controller,
      builder: (context, child) {
        final dev = _controller.device;

        if (_controller.isLoading && dev == null) {
          return const Scaffold(
            backgroundColor: Colors.black,
            body: Center(
              child: CircularProgressIndicator(color: Color(0xFFC5A880)),
            ),
          );
        }
        if (dev == null) {
          return const Scaffold(
            backgroundColor: Colors.black,
            body: Center(
              child: Text(
                "데이터 로드 실패",
                style: TextStyle(color: Colors.white, fontSize: 18),
              ),
            ),
          );
        }

        return PlayerShell(
          device: dev,
          playerService: _controller.playerService,
          onOpenSettings: widget.onOpenSettings,
          debugFileName: 'kiosk_view.dart',
          child: KioskContent(
            device: dev,
            rooms: _controller.rooms,
            parkingPhotos: _controller.parkingPhotos,
            localParkingPhotos: _controller.localParkingPhotos,
            deceasedPhotoPaths: _controller.deceasedPhotoPaths,
            serverBaseUrl: widget.serverBaseUrl,
          ),
        );
      },
    );
  }
}

/// 종합 안내 키오스크 콘텐츠 본문.
/// [SignageViewport] 안에서 기준 해상도(가로 1920×1080, 세로 1080×1920)로 그려져
/// 창 크기나 모니터 해상도가 달라져도 동일한 비율과 배치로 표출되며 터치 인터랙션도 유지된다.
class KioskContent extends StatefulWidget {
  final DeviceDto device;
  final List<EntranceGuideRoomDto> rooms;
  final List<String> parkingPhotos;
  final List<String> localParkingPhotos;
  final Map<String, String> deceasedPhotoPaths;
  final String serverBaseUrl;

  const KioskContent({
    super.key,
    required this.device,
    required this.rooms,
    this.parkingPhotos = const [],
    this.localParkingPhotos = const [],
    this.deceasedPhotoPaths = const {},
    this.serverBaseUrl = '',
  });

  @override
  State<KioskContent> createState() => _KioskContentState();
}

class _KioskContentState extends State<KioskContent> {
  // 현재 선택된 상단 탭 키 ("ROOM_GUIDE" 또는 "PARKING_GUIDE")
  String _selectedTab = "ROOM_GUIDE";

  // 현재 선택된 필터용 층 이름 ("전체" 또는 특정 층 명칭)
  String _selectedFloor = "전체";

  // 호실 그리드 페이징 인덱스 (0-indexed)
  int _currentPage = 0;
  // 한 화면에 표출할 호실 카드의 수 (터치 환경을 고려해 6개로 스로틀)
  static const int _itemsPerPage = 6;

  // 주차 약도 슬라이드를 제어하는 페이지 뷰 컨트롤러
  late PageController _parkingPageController;
  // 현재 슬라이딩된 주차 이미지 인덱스
  int _currentParkingPageIndex = 0;

  @override
  void initState() {
    super.initState();
    _parkingPageController = PageController(initialPage: 0);
  }

  @override
  void didUpdateWidget(covariant KioskContent oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (widget.parkingPhotos.isEmpty) {
      _currentParkingPageIndex = 0;
    } else if (_currentParkingPageIndex >= widget.parkingPhotos.length) {
      _currentParkingPageIndex = widget.parkingPhotos.length - 1;
    }
  }

  @override
  void dispose() {
    _parkingPageController.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final bool isPortrait = widget.device.displayOrientation == 'PORTRAIT';

    return SignageViewport(
      isPortrait: isPortrait,
      child: Scaffold(
        backgroundColor: Colors.transparent, // 배경 비디오 노출을 위해 투명 처리
        body: SafeArea(
          child: Column(
            children: [
              // 1. 상단 타이틀 및 대형 터치형 탭 버튼 바
              _buildHeader(widget.device),
              // 2. 탭에 매핑된 상세 콘텐츠 영역
              Expanded(
                child: _selectedTab == "ROOM_GUIDE"
                    ? _buildRoomGuideContent(isPortrait: isPortrait)
                    : _buildParkingGuideContent(),
              ),
            ],
          ),
        ),
      ),
    );
  }

  /// [상단 헤더 영역 빌더]
  /// 장례식장 명칭과 터치 기반의 2단 대형 탭 버튼("호실안내", "주차안내")을 렌더링합니다.
  Widget _buildHeader(DeviceDto dev) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 40, vertical: 20),
      decoration: BoxDecoration(
        color: Colors.black.withValues(alpha: 0.6),
        border: const Border(
          bottom: BorderSide(color: Color(0xFFC5A880), width: 1.5),
        ),
      ),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Expanded(
            child: Row(
              children: [
                const Icon(Icons.business, color: Color(0xFFC5A880), size: 36),
                const SizedBox(width: 15),
                Expanded(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        dev.buildingName ?? dev.name,
                        maxLines: 1,
                        overflow: TextOverflow.ellipsis,
                        style: const TextStyle(
                          color: Colors.white,
                          fontSize: 24,
                          fontWeight: FontWeight.bold,
                          letterSpacing: 1.2,
                        ),
                      ),
                      const Text(
                        "종합 안내 키오스크",
                        style: TextStyle(color: Colors.white60, fontSize: 13),
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
          const SizedBox(width: 20),
          Row(
            children: [
              _buildTabButton("호실안내(검색)", "ROOM_GUIDE"),
              const SizedBox(width: 20),
              _buildTabButton("주차안내", "PARKING_GUIDE"),
            ],
          ),
        ],
      ),
    );
  }

  /// [개별 탭 전환 버튼 빌더]
  Widget _buildTabButton(String label, String tabKey) {
    final isSelected = _selectedTab == tabKey;
    return InkWell(
      onTap: () {
        setState(() {
          _selectedTab = tabKey;
          _selectedFloor = "전체";
          _currentPage = 0;
        });
      },
      splashColor: const Color(0xFFC5A880).withValues(alpha: 0.3),
      borderRadius: BorderRadius.circular(30),
      child: Container(
        padding: const EdgeInsets.symmetric(horizontal: 35, vertical: 15),
        decoration: BoxDecoration(
          color: isSelected ? const Color(0xFFC5A880) : Colors.white.withValues(alpha: 0.05),
          borderRadius: BorderRadius.circular(30),
          border: Border.all(
            color: isSelected ? const Color(0xFFC5A880) : Colors.white24,
            width: 1.5,
          ),
          boxShadow: isSelected
              ? [
                  BoxShadow(
                    color: const Color(0xFFC5A880).withValues(alpha: 0.4),
                    blurRadius: 10,
                    offset: const Offset(0, 4),
                  )
                ]
              : null,
        ),
        child: Text(
          label,
          style: TextStyle(
            color: isSelected ? Colors.black : Colors.white,
            fontSize: 18,
            fontWeight: FontWeight.bold,
          ),
        ),
      ),
    );
  }

  /// [호실 안내(검색) 콘텐츠 영역 빌더]
  /// 좌측에는 층별 필터 터치 패널을 배치하고, 우측에는 해당 층에 안치된 빈소 카드 그리드를 페이징 컨트롤러와 함께 렌더링합니다.
  Widget _buildRoomGuideContent({required bool isPortrait}) {
    if (widget.rooms.isEmpty) {
      return const Center(
        child: Text(
          "배정된 호실 정보가 없습니다.",
          style: TextStyle(color: Colors.white60, fontSize: 20),
        ),
      );
    }

    final floors = <String>["전체"];
    for (var r in widget.rooms) {
      if (r.floorName.isNotEmpty && !floors.contains(r.floorName)) {
        floors.add(r.floorName);
      }
    }
    floors.sort((a, b) {
      if (a == "전체") return -1;
      if (b == "전체") return 1;
      return a.compareTo(b);
    });

    final filteredRooms = widget.rooms.where((r) {
      if (_selectedFloor == "전체") return true;
      return r.floorName == _selectedFloor;
    }).toList();

    final totalRooms = filteredRooms.length;
    final startIndex = _currentPage * _itemsPerPage;
    final endIndex = (startIndex + _itemsPerPage < totalRooms)
        ? startIndex + _itemsPerPage
        : totalRooms;
    final paginatedRooms = (startIndex < totalRooms)
        ? filteredRooms.sublist(startIndex, endIndex)
        : <EntranceGuideRoomDto>[];

    if (isPortrait) {
      return Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          _buildTopFloorFilterBar(floors),
          Expanded(
            child: _buildGridContentPanel(
              paginatedRooms,
              totalFilteredRooms: totalRooms,
              isPortrait: isPortrait,
            ),
          ),
        ],
      );
    } else {
      return Row(
        children: [
          _buildSideFloorFilterBar(floors),
          Expanded(
            child: _buildGridContentPanel(
              paginatedRooms,
              totalFilteredRooms: totalRooms,
              isPortrait: isPortrait,
            ),
          ),
        ],
      );
    }
  }

  /// [세로 모드 대응 상단 수평 스크롤 층 필터 바 빌더]
  Widget _buildTopFloorFilterBar(List<String> floors) {
    return Container(
      padding: const EdgeInsets.symmetric(vertical: 18, horizontal: 30),
      decoration: BoxDecoration(
        color: Colors.black.withValues(alpha: 0.4),
        border: const Border(
          bottom: BorderSide(color: Colors.white10, width: 1),
        ),
      ),
      child: Row(
        children: [
          const Text(
            "층별 안내",
            style: TextStyle(
              color: Color(0xFFC5A880),
              fontSize: 16,
              fontWeight: FontWeight.bold,
            ),
          ),
          const SizedBox(width: 25),
          Expanded(
            child: SingleChildScrollView(
              scrollDirection: Axis.horizontal,
              child: Row(
                children: floors.map((floorName) {
                  final isSelected = _selectedFloor == floorName;
                  return Padding(
                    padding: const EdgeInsets.only(right: 12),
                    child: InkWell(
                      onTap: () {
                        setState(() {
                          _selectedFloor = floorName;
                          _currentPage = 0;
                        });
                      },
                      borderRadius: BorderRadius.circular(10),
                      child: AnimatedContainer(
                        duration: const Duration(milliseconds: 150),
                        padding: const EdgeInsets.symmetric(vertical: 14, horizontal: 28),
                        decoration: BoxDecoration(
                          color: isSelected
                              ? const Color(0xFFC5A880).withValues(alpha: 0.2)
                              : Colors.white.withValues(alpha: 0.03),
                          borderRadius: BorderRadius.circular(10),
                          border: Border.all(
                            color: isSelected ? const Color(0xFFC5A880) : Colors.white10,
                            width: 1.5,
                          ),
                        ),
                        child: Text(
                          floorName,
                          style: TextStyle(
                            color: isSelected ? const Color(0xFFC5A880) : Colors.white70,
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                      ),
                    ),
                  );
                }).toList(),
              ),
            ),
          ),
        ],
      ),
    );
  }

  /// [가로 모드 대응 좌측 사이드 층 필터 바 빌더]
  Widget _buildSideFloorFilterBar(List<String> floors) {
    return Container(
      width: 220,
      padding: const EdgeInsets.symmetric(vertical: 20, horizontal: 15),
      decoration: BoxDecoration(
        color: Colors.black.withValues(alpha: 0.4),
        border: const Border(
          right: BorderSide(color: Colors.white10, width: 1),
        ),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          const Padding(
            padding: EdgeInsets.only(left: 10, bottom: 15),
            child: Text(
              "층별 안내",
              style: TextStyle(
                color: Color(0xFFC5A880),
                fontSize: 16,
                fontWeight: FontWeight.bold,
              ),
            ),
          ),
          Expanded(
            child: ListView.builder(
              physics: const NeverScrollableScrollPhysics(), // 드래그 억제
              itemCount: floors.length,
              itemBuilder: (context, index) {
                final floorName = floors[index];
                final isSelected = _selectedFloor == floorName;
                return Padding(
                  padding: const EdgeInsets.only(bottom: 12),
                  child: InkWell(
                    onTap: () {
                      setState(() {
                        _selectedFloor = floorName;
                        _currentPage = 0; // 필터링 조건 변경 시 페이지는 0번으로 초기화
                      });
                    },
                    borderRadius: BorderRadius.circular(10),
                    child: AnimatedContainer(
                      duration: const Duration(milliseconds: 150),
                      padding: const EdgeInsets.symmetric(vertical: 18, horizontal: 15),
                      decoration: BoxDecoration(
                        color: isSelected
                            ? const Color(0xFFC5A880).withValues(alpha: 0.2)
                            : Colors.white.withValues(alpha: 0.03),
                        borderRadius: BorderRadius.circular(10),
                        border: Border.all(
                          color: isSelected ? const Color(0xFFC5A880) : Colors.white10,
                          width: 1.5,
                        ),
                      ),
                      child: Center(
                        child: Text(
                          floorName,
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: TextStyle(
                            color: isSelected ? const Color(0xFFC5A880) : Colors.white70,
                            fontSize: 18,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                      ),
                    ),
                  ),
                );
              },
            ),
          ),
        ],
      ),
    );
  }

  /// [메인 그리드 콘텐츠 패널 빌더]
  Widget _buildGridContentPanel(
    List<EntranceGuideRoomDto> paginatedRooms, {
    required int totalFilteredRooms,
    required bool isPortrait,
  }) {
    final maxPage = (totalFilteredRooms / _itemsPerPage).ceil();

    return Container(
      padding: const EdgeInsets.all(30),
      color: Colors.black.withValues(alpha: 0.1),
      child: Column(
        children: [
          Expanded(
            child: paginatedRooms.isEmpty
                ? const Center(
                    child: Text(
                      "해당 층에 운영 중인 빈소가 없습니다.",
                      style: TextStyle(color: Colors.white30, fontSize: 18),
                    ),
                  )
                : LayoutBuilder(
                    builder: (context, c) => _buildRoomGrid(
                      paginatedRooms,
                      c.maxWidth,
                      c.maxHeight,
                      // 쪽이 여럿이면 마지막 쪽도 같은 칸에 싣는다 — 한 장 남은 쪽만 카드가 화면을 채우면 쪽마다 생김새가 갈린다.
                      slots: maxPage > 1 ? _itemsPerPage : paginatedRooms.length,
                    ),
                  ),
          ),
          const SizedBox(height: 20),
          // 이전/다음 페이지네이션 터치 버튼 (페이지가 2개 이상일 때 노출)
          if (maxPage > 1)
            Row(
              mainAxisAlignment: MainAxisAlignment.center,
              children: [
                InkWell(
                  onTap: _currentPage > 0
                      ? () => setState(() => _currentPage--)
                      : null,
                  borderRadius: BorderRadius.circular(10),
                  child: Container(
                    padding: const EdgeInsets.symmetric(horizontal: 25, vertical: 15),
                    decoration: BoxDecoration(
                      color: _currentPage > 0
                          ? Colors.white.withValues(alpha: 0.1)
                          : Colors.white.withValues(alpha: 0.02),
                      borderRadius: BorderRadius.circular(10),
                      border: Border.all(
                        color: _currentPage > 0 ? Colors.white30 : Colors.white10,
                        width: 1,
                      ),
                    ),
                    child: Row(
                      children: [
                        Icon(
                          Icons.arrow_back_ios,
                          size: 16,
                          color: _currentPage > 0 ? Colors.white : Colors.white30,
                        ),
                        const SizedBox(width: 8),
                        Text(
                          "이전",
                          style: TextStyle(
                            color: _currentPage > 0 ? Colors.white : Colors.white30,
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
                const SizedBox(width: 40),
                Text(
                  "${_currentPage + 1} / $maxPage",
                  style: const TextStyle(
                    color: Color(0xFFC5A880),
                    fontSize: 18,
                    fontWeight: FontWeight.bold,
                  ),
                ),
                const SizedBox(width: 40),
                InkWell(
                  onTap: (_currentPage + 1) < maxPage
                      ? () => setState(() => _currentPage++)
                      : null,
                  borderRadius: BorderRadius.circular(10),
                  child: Container(
                    padding: const EdgeInsets.symmetric(horizontal: 25, vertical: 15),
                    decoration: BoxDecoration(
                      color: (_currentPage + 1) < maxPage
                          ? Colors.white.withValues(alpha: 0.1)
                          : Colors.white.withValues(alpha: 0.02),
                      borderRadius: BorderRadius.circular(10),
                      border: Border.all(
                        color: (_currentPage + 1) < maxPage ? Colors.white30 : Colors.white10,
                        width: 1,
                      ),
                    ),
                    child: Row(
                      children: [
                        Text(
                          "다음",
                          style: TextStyle(
                            color: (_currentPage + 1) < maxPage ? Colors.white : Colors.white30,
                            fontSize: 16,
                            fontWeight: FontWeight.bold,
                          ),
                        ),
                        const SizedBox(width: 8),
                        Icon(
                          Icons.arrow_forward_ios,
                          size: 16,
                          color: (_currentPage + 1) < maxPage ? Colors.white : Colors.white30,
                        ),
                      ],
                    ),
                  ),
                ),
              ],
            ),
        ],
      ),
    );
  }

  static const double _gridGap = 18;

  /// 입구 안내와 같은 셈으로 줄을 나눈다(가로 6장 → 3,3 · 세로 → 2,2,2 · 5장 → 3,2).
  /// 줄 수는 장비 방향이 아니라 실제 그릴 칸의 생김새로 가른다.
  Widget _buildRoomGrid(List<EntranceGuideRoomDto> rooms, double width, double height, {required int slots}) {
    final rowCounts = entranceRowCounts(math.max(slots, rooms.length), portrait: height > width);
    final scale = entranceCardScale(width: width, height: height, rowCounts: rowCounts, gap: _gridGap);

    // 덜 든 줄도 가장 많이 든 줄과 같은 칸 수로 나눠 카드 폭을 맞추고, 남는 칸은 오른쪽을 비운다.
    final cols = rowCounts.reduce(math.max);
    final rows = <Widget>[];
    var index = 0;
    for (var r = 0; r < rowCounts.length; r++) {
      final cards = <Widget>[];
      for (var i = 0; i < cols; i++) {
        if (i > 0) cards.add(const SizedBox(width: _gridGap));
        final filled = i < rowCounts[r] && index < rooms.length;
        cards.add(Expanded(
          child: filled ? _buildRoomCard(rooms[index], scale) : const SizedBox.shrink(),
        ));
        if (i < rowCounts[r]) index++;
      }
      if (r > 0) rows.add(const SizedBox(height: _gridGap));
      rows.add(Expanded(child: Row(crossAxisAlignment: CrossAxisAlignment.stretch, children: cards)));
    }
    return Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: rows);
  }

  /// [개별 호실 카드 빌더 (Glassmorphism 적용)]
  /// [s] 는 [entranceCardScale] — 글자·사진·여백이 모두 이것을 곱해 칸 크기를 따라 커진다.
  Widget _buildRoomCard(EntranceGuideRoomDto room, double s) {
    final deceased = room.deceasedDetail;
    final isOccupied = deceased != null;

    return Container(
      decoration: BoxDecoration(
        color: isOccupied ? Colors.white.withValues(alpha: 0.06) : Colors.white.withValues(alpha: 0.02),
        borderRadius: BorderRadius.circular(14 * s),
        border: Border.all(
          color: isOccupied ? const Color(0xFFC5A880).withValues(alpha: 0.6) : Colors.white10,
          width: 1.2,
        ),
        boxShadow: isOccupied
            ? [
                BoxShadow(
                  color: Colors.black.withValues(alpha: 0.3),
                  blurRadius: 10,
                  offset: const Offset(0, 3),
                )
              ]
            : null,
      ),
      child: ClipRRect(
        borderRadius: BorderRadius.circular(14 * s),
        child: Column(
          children: [
            // 1) 호실명 띠
            Container(
              padding: EdgeInsets.symmetric(horizontal: 20 * s, vertical: 12 * s),
              decoration: BoxDecoration(
                color: isOccupied
                    ? const Color(0xFFC5A880).withValues(alpha: 0.15)
                    : Colors.white.withValues(alpha: 0.02),
                border: Border(
                  bottom: BorderSide(
                    color: isOccupied ? const Color(0xFFC5A880).withValues(alpha: 0.3) : Colors.white10,
                    width: 1,
                  ),
                ),
              ),
              child: Row(
                children: [
                  Icon(Icons.door_sliding, color: const Color(0xFFC5A880), size: 30 * s),
                  SizedBox(width: 10 * s),
                  Expanded(
                    child: Text(
                      room.roomName,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyle(color: Colors.white, fontSize: 30 * s, fontWeight: FontWeight.bold),
                    ),
                  ),
                  SizedBox(width: 8 * s),
                  Container(
                    padding: EdgeInsets.symmetric(horizontal: 10 * s, vertical: 3 * s),
                    decoration: BoxDecoration(
                      color: isOccupied
                          ? const Color(0xFFC5A880).withValues(alpha: 0.3)
                          : Colors.white.withValues(alpha: 0.05),
                      borderRadius: BorderRadius.circular(5 * s),
                    ),
                    child: Text(
                      isOccupied ? "사용 중" : "준비 중",
                      style: TextStyle(
                        color: isOccupied ? const Color(0xFFC5A880) : Colors.white30,
                        fontSize: 18 * s,
                        fontWeight: FontWeight.bold,
                      ),
                    ),
                  ),
                ],
              ),
            ),
            // 2) 영정 사진 + 인적사항
            Expanded(
              child: Padding(
                padding: EdgeInsets.all(18 * s),
                child: isOccupied
                    ? LayoutBuilder(builder: (context, c) => _buildDeceasedBody(deceased, s, c.maxWidth, c.maxHeight))
                    : Center(
                        child: Text(
                          "현재 사용 대기 중인 호실입니다.",
                          textAlign: TextAlign.center,
                          style: TextStyle(color: Colors.white24, fontSize: 22 * s),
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

  /// 성함 · 상주 · 발인/장지. 상주 줄 수는 남은 높이에 맞춰 잘라 카드를 넘치지 않게 한다.
  Widget _buildDeceasedInfo(DeceasedDto deceased, double s, {required bool centered}) {
    final mourners = _getMournersString(deceased.mourners);
    final mournerFont = 22 * s;

    return Column(
      mainAxisAlignment: MainAxisAlignment.center,
      crossAxisAlignment: centered ? CrossAxisAlignment.center : CrossAxisAlignment.start,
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
              Text(deceased.name, maxLines: 1, style: TextStyle(color: Colors.white, fontSize: 42 * s, fontWeight: FontWeight.bold)),
              SizedBox(width: 10 * s),
              Text(
                deceased.genderLabel.isEmpty ? "${deceased.age}" : "${deceased.genderLabel}/${deceased.age}",
                style: TextStyle(color: Colors.white70, fontSize: 20 * s),
              ),
            ],
          ),
        ),
        SizedBox(height: 12 * s),
        Flexible(
          child: LayoutBuilder(
            builder: (context, c) => Text(
              mourners,
              textAlign: centered ? TextAlign.center : TextAlign.start,
              maxLines: math.max(1, (c.maxHeight / (mournerFont * 1.35)).floor()),
              overflow: TextOverflow.ellipsis,
              style: TextStyle(color: Colors.white60, fontSize: mournerFont, height: 1.35),
            ),
          ),
        ),
        if (deceased.funeralDate != null || deceased.burialDate != null) SizedBox(height: 8 * s),
        if (deceased.funeralDate != null)
          _buildInfoRow("발인", _formatDateTimeString(deceased.funeralDate!), s, centered),
        if (deceased.burialDate != null)
          _buildInfoRow("장지", deceased.burialDate ?? '', s, centered),
      ],
    );
  }

  /// [고인 보정 영정 이미지 컴포넌트 빌더]
  Widget _buildMemorialPhoto(DeceasedDto deceased, double width, double height, double s) {
    final photoUrl = deceased.memorialEditedPhotoUrl ?? deceased.memorialPhotoUrl;
    final localPath = widget.deceasedPhotoPaths[deceased.id];
    final hasNetworkUrl = photoUrl != null && photoUrl.isNotEmpty;

    return Container(
      width: width,
      height: height,
      decoration: BoxDecoration(
        border: Border.all(color: const Color(0xFFC5A880), width: 1.5),
        borderRadius: BorderRadius.circular(8 * s),
        color: Colors.black38,
      ),
      child: ClipRRect(
        borderRadius: BorderRadius.circular(7 * s),
        child: (localPath != null && localPath.isNotEmpty && !kIsWeb)
            ? Image.file(
                io.File(localPath),
                cacheWidth: PlayerImageBudget.maxDecodeWidth,
                fit: BoxFit.cover,
                errorBuilder: (c, e, st) => hasNetworkUrl
                    ? Image.network(
                        "${widget.serverBaseUrl}$photoUrl",
                        cacheWidth: PlayerImageBudget.maxDecodeWidth,
                        fit: BoxFit.cover,
                        errorBuilder: (context, error, stackTrace) => _buildPlaceholderPhoto(s),
                      )
                    : _buildPlaceholderPhoto(s),
              )
            : hasNetworkUrl
                ? Image.network(
                    "${widget.serverBaseUrl}$photoUrl",
                    cacheWidth: PlayerImageBudget.maxDecodeWidth,
                    fit: BoxFit.cover,
                    errorBuilder: (context, error, stackTrace) => _buildPlaceholderPhoto(s),
                  )
                : _buildPlaceholderPhoto(s),
      ),
    );
  }

  /// [영정 실루엣 플레이스홀더]
  Widget _buildPlaceholderPhoto(double s) {
    return Center(
      child: Icon(Icons.person_outline, color: const Color(0xFFC5A880), size: 64 * s),
    );
  }

  /// [카드 내부 한 줄 세부일정 항목 빌더]
  Widget _buildInfoRow(String label, String value, double s, bool centered) {
    return Padding(
      padding: EdgeInsets.only(top: 5 * s),
      child: Row(
        mainAxisSize: centered ? MainAxisSize.min : MainAxisSize.max,
        children: [
          Container(
            padding: EdgeInsets.symmetric(horizontal: 6 * s, vertical: 2 * s),
            decoration: BoxDecoration(
              color: Colors.black45,
              borderRadius: BorderRadius.circular(4 * s),
            ),
            child: Text(
              label,
              style: TextStyle(color: const Color(0xFFC5A880), fontSize: 16 * s, fontWeight: FontWeight.bold),
            ),
          ),
          SizedBox(width: 8 * s),
          Flexible(
            child: Text(
              value,
              style: TextStyle(color: Colors.white, fontSize: 21 * s),
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
            ),
          ),
        ],
      ),
    );
  }

  /// [상주 관계형 라인 텍스트 압축화 포맷터]
  String _getMournersString(List<MournerDto> mourners) {
    if (mourners.isEmpty) return "등록된 상주 정보 없음";

    final sorted = List<MournerDto>.from(mourners);
    sorted.sort((a, b) {
      if (a.isChief && !b.isChief) return -1;
      if (!a.isChief && b.isChief) return 1;
      return 0;
    });

    final List<String> parts = [];
    for (var m in sorted) {
      if (m.name != null && m.name!.isNotEmpty) {
        final rel = (m.relationName != null && m.relationName!.isNotEmpty) ? m.relationName : (m.relation ?? '');
        if (m.isChief) {
          parts.add("[상주] ${m.name}($rel)");
        } else {
          parts.add("${m.name}($rel)");
        }
      }
    }
    return parts.join(", ");
  }

  /// [일정 날짜/시간 가공 헬퍼]
  String _formatDateTimeString(String dateTimeStr) {
    try {
      final dt = DateTime.parse(dateTimeStr).toLocal();
      final weekdays = ["월", "화", "수", "목", "금", "토", "일"];
      final yyyy = dt.year.toString();
      final mm = dt.month.toString().padLeft(2, '0');
      final dd = dt.day.toString().padLeft(2, '0');
      final e = weekdays[dt.weekday - 1];
      final hh = dt.hour.toString().padLeft(2, '0');
      final min = dt.minute.toString().padLeft(2, '0');
      return "$yyyy-$mm-$dd ($e) $hh:$min";
    } catch (e) {
      return dateTimeStr;
    }
  }

  /// [주차 안내 탭 콘텐츠 영역 빌더]
  /// 서버에 등록된 주차 약도 사진 목록을 PageView 기반 터치 슬라이더(좌우 넘김 화살표 제공)로 매핑합니다.
  Widget _buildParkingGuideContent() {
    final parkingPhotos = widget.parkingPhotos;

    if (parkingPhotos.isEmpty) {
      return Center(
        child: Container(
          margin: const EdgeInsets.symmetric(horizontal: 100, vertical: 50),
          padding: const EdgeInsets.all(50),
          decoration: BoxDecoration(
            color: Colors.white.withValues(alpha: 0.03),
            borderRadius: BorderRadius.circular(20),
            border: Border.all(color: const Color(0xFFC5A880).withValues(alpha: 0.3), width: 1.5),
          ),
          child: const Column(
            mainAxisSize: MainAxisSize.min,
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Icon(Icons.local_parking, size: 100, color: Color(0xFFC5A880)),
              SizedBox(height: 30),
              Text(
                "주차안내 준비",
                style: TextStyle(
                  color: Colors.white,
                  fontSize: 32,
                  fontWeight: FontWeight.bold,
                  letterSpacing: 2,
                ),
              ),
              SizedBox(height: 15),
              Text(
                "서비스 준비 중입니다. 이용에 불편을 드려 죄송합니다.",
                style: TextStyle(color: Colors.white30, fontSize: 16),
              ),
            ],
          ),
        ),
      );
    }

    return Stack(
      children: [
        // 1) 대형 약도 이미지 롤링 뷰어 (PageView 적용, 터치 슬라이딩 스와이프 제어)
        Positioned.fill(
          child: Container(
            color: Colors.black45,
            padding: const EdgeInsets.symmetric(horizontal: 100, vertical: 40),
            child: PageView.builder(
              controller: _parkingPageController,
              physics: const NeverScrollableScrollPhysics(), // 드래그 완전 방지
              itemCount: parkingPhotos.length,
              onPageChanged: (index) {
                setState(() {
                  _currentParkingPageIndex = index;
                });
              },
              itemBuilder: (context, index) {
                final photoUrl = parkingPhotos[index];
                final localPath = widget.localParkingPhotos.length > index
                    ? widget.localParkingPhotos[index]
                    : null;

                return ClipRRect(
                  borderRadius: BorderRadius.circular(15),
                  child: Container(
                    decoration: BoxDecoration(
                      border: Border.all(color: const Color(0xFFC5A880).withValues(alpha: 0.5), width: 1.5),
                    ),
                    child: (localPath != null && localPath.isNotEmpty && !kIsWeb)
                        ? Image.file(
                            io.File(localPath),
                            cacheWidth: PlayerImageBudget.maxDecodeWidth,
                            fit: BoxFit.contain,
                            errorBuilder: (c, e, s) => Image.network(
                              "${widget.serverBaseUrl}$photoUrl",
                              cacheWidth: PlayerImageBudget.maxDecodeWidth,
                              fit: BoxFit.contain,
                              errorBuilder: (context, error, stackTrace) => const Center(
                                child: Icon(Icons.broken_image, size: 80, color: Colors.white24),
                              ),
                            ),
                          )
                        : Image.network(
                            "${widget.serverBaseUrl}$photoUrl",
                            cacheWidth: PlayerImageBudget.maxDecodeWidth,
                            fit: BoxFit.contain,
                            errorBuilder: (context, error, stackTrace) => const Center(
                              child: Icon(Icons.broken_image, size: 80, color: Colors.white24),
                            ),
                          ),
                  ),
                );
              },
            ),
          ),
        ),

        // 2) 이전 이미지 터치 화살표 (첫 페이지 아닐 때 표출)
        if (_currentParkingPageIndex > 0)
          Positioned(
            left: 30,
            top: 0,
            bottom: 0,
            child: Center(
              child: InkWell(
                onTap: () {
                  _parkingPageController.previousPage(
                    duration: const Duration(milliseconds: 300),
                    curve: Curves.easeInOut,
                  );
                },
                borderRadius: BorderRadius.circular(50),
                child: Container(
                  width: 60,
                  height: 60,
                  decoration: BoxDecoration(
                    color: Colors.black.withValues(alpha: 0.6),
                    shape: BoxShape.circle,
                    border: Border.all(color: const Color(0xFFC5A880), width: 1.5),
                  ),
                  child: const Icon(Icons.arrow_back_ios_new, color: Color(0xFFC5A880), size: 28),
                ),
              ),
            ),
          ),

        // 3) 다음 이미지 터치 화살표 (마지막 페이지 아닐 때 표출)
        if (_currentParkingPageIndex < parkingPhotos.length - 1)
          Positioned(
            right: 30,
            top: 0,
            bottom: 0,
            child: Center(
              child: InkWell(
                onTap: () {
                  _parkingPageController.nextPage(
                    duration: const Duration(milliseconds: 300),
                    curve: Curves.easeInOut,
                  );
                },
                borderRadius: BorderRadius.circular(50),
                child: Container(
                  width: 60,
                  height: 60,
                  decoration: BoxDecoration(
                    color: Colors.black.withValues(alpha: 0.6),
                    shape: BoxShape.circle,
                    border: Border.all(color: const Color(0xFFC5A880), width: 1.5),
                  ),
                  child: const Icon(Icons.arrow_forward_ios, color: Color(0xFFC5A880), size: 28),
                ),
              ),
            ),
          ),

        // 4) 하단 페이지 네비게이션 뱃지 오버레이
        Positioned(
          bottom: 25,
          left: 0,
          right: 0,
          child: Center(
            child: Container(
              padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 8),
              decoration: BoxDecoration(
                color: Colors.black.withValues(alpha: 0.7),
                borderRadius: BorderRadius.circular(20),
                border: Border.all(color: const Color(0xFFC5A880).withValues(alpha: 0.4), width: 1),
              ),
              child: Text(
                "${_currentParkingPageIndex + 1} / ${parkingPhotos.length}",
                style: const TextStyle(
                  color: Color(0xFFC5A880),
                  fontSize: 16,
                  fontWeight: FontWeight.bold,
                  letterSpacing: 1.5,
                ),
              ),
            ),
          ),
        ),
      ],
    );
  }
}
