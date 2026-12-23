import 'dart:io' as io;
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import '../player_shell.dart';
import 'room_guide_controller.dart';
import '../../models/device_models.dart';
import '../../widgets/signage_viewport.dart';
import '../../widgets/player_image_budget.dart';

/// [층별/호실 안내 뷰 위젯 (ROOM_GUIDE)]
/// 장비 데이터 및 미디어를 로드하여 공통 셸(`PlayerShell`) 위에 비율 고정 콘텐츠를 렌더링합니다.
class RoomGuideView extends StatefulWidget {
  final String serverBaseUrl;
  final String deviceCode;
  final VoidCallback onOpenSettings;

  const RoomGuideView({
    super.key,
    required this.serverBaseUrl,
    required this.deviceCode,
    required this.onOpenSettings,
  });

  @override
  State<RoomGuideView> createState() => _RoomGuideViewState();
}

class _RoomGuideViewState extends State<RoomGuideView> {
  final RoomGuideController _controller = RoomGuideController();

  @override
  void initState() {
    super.initState();
    _controller.init(
      widget.serverBaseUrl,
      widget.deviceCode,
      () => setState(() {}),
    );
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  void didUpdateWidget(covariant RoomGuideView oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.deviceCode != widget.deviceCode || oldWidget.serverBaseUrl != widget.serverBaseUrl) {
      _controller.init(
        widget.serverBaseUrl,
        widget.deviceCode,
        () => setState(() {}),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    return AnimatedBuilder(
      animation: _controller,
      builder: (context, child) {
        final dev = _controller.device;

        if (_controller.isLoading && dev == null) {
          return const Center(child: CircularProgressIndicator(color: Color(0xFFC0A060)));
        }
        if (dev == null) {
          return const Center(child: Text("장비 데이터 로드 실패", style: TextStyle(color: Colors.white)));
        }

        return PlayerShell(
          device: dev,
          playerService: _controller.playerService,
          onOpenSettings: widget.onOpenSettings,
          debugFileName: 'room_guide_view.dart',
          child: RoomGuideContent(
            device: dev,
            deceased: _controller.deceased,
            deceasedPhotoPath: _controller.deceasedPhotoPath,
          ),
        );
      },
    );
  }
}

/// 층별/호실 안내 콘텐츠 본문.
/// [SignageViewport] 안에서 기준 해상도(가로 1920×1080, 세로 1080×1920)로 그려져
/// 창 크기나 모니터 해상도가 달라져도 동일한 비율과 배치로 표출된다.
class RoomGuideContent extends StatelessWidget {
  final DeviceDto device;
  final DeceasedDto? deceased;
  final String? deceasedPhotoPath;

  const RoomGuideContent({
    super.key,
    required this.device,
    this.deceased,
    this.deceasedPhotoPath,
  });

  @override
  Widget build(BuildContext context) {
    final bool isPortrait = device.displayOrientation == 'PORTRAIT';

    return SignageViewport(
      isPortrait: isPortrait,
      child: _buildContent(device, deceased, isPortrait: isPortrait),
    );
  }

  Widget _buildContent(DeviceDto dev, DeceasedDto? dec, {required bool isPortrait}) {
    if (dec == null) {
      return const Center(
        child: Text("빈소 준비 중입니다.", style: TextStyle(color: Colors.white70, fontSize: 32)),
      );
    }

    return Padding(
      padding: const EdgeInsets.all(40.0),
      child: Column(
        children: [
          Container(
            padding: const EdgeInsets.symmetric(vertical: 12, horizontal: 40),
            decoration: BoxDecoration(
              color: const Color(0xFFC0A060).withValues(alpha: 0.8),
              borderRadius: BorderRadius.circular(50),
            ),
            child: Text(
              dev.roomName ?? dev.name,
              maxLines: 1,
              overflow: TextOverflow.ellipsis,
              style: const TextStyle(color: Colors.black, fontSize: 36, fontWeight: FontWeight.w900),
            ),
          ),
          const SizedBox(height: 40),
          Expanded(
            child: isPortrait ? _buildVerticalContent(dev, dec) : _buildHorizontalContent(dev, dec),
          ),
        ],
      ),
    );
  }

  Widget _buildHorizontalContent(DeviceDto dev, DeceasedDto dec) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        if (dev.isMemorialPhotoEnabled) ...[
          Expanded(flex: 4, child: _buildPhotoSection()),
          const SizedBox(width: 40),
        ],
        Expanded(
          flex: 6,
          child: Column(
            crossAxisAlignment: dev.isMemorialPhotoEnabled ? CrossAxisAlignment.start : CrossAxisAlignment.center,
            children: [
              _buildDeceasedName(dec, isCentered: !dev.isMemorialPhotoEnabled),
              const Divider(color: Colors.white24, thickness: 1.5, height: 40),
              Expanded(
                child: Align(
                  alignment: dev.isMemorialPhotoEnabled ? Alignment.topLeft : Alignment.topCenter,
                  child: _buildInfoSection(dec, width: dev.isMemorialPhotoEnabled ? double.infinity : 700),
                ),
              ),
            ],
          ),
        ),
      ],
    );
  }

  Widget _buildVerticalContent(DeviceDto dev, DeceasedDto dec) {
    return Column(
      children: [
        _buildDeceasedName(dec, isCentered: true),
        const SizedBox(height: 30),
        if (dev.isMemorialPhotoEnabled) ...[
          Expanded(
            flex: 5,
            child: _buildPhotoSection(),
          ),
          const SizedBox(height: 40),
          Expanded(
            flex: 4,
            child: Align(
              alignment: Alignment.topCenter,
              child: _buildInfoSection(dec, width: 700),
            ),
          ),
        ] else
          Expanded(
            child: Align(
              alignment: Alignment.topCenter,
              child: _buildInfoSection(dec, width: 700),
            ),
          ),
      ],
    );
  }

  Widget _buildInfoSection(DeceasedDto dec, {required double width}) {
    String mournerDisplay = "-";
    if (dec.mourners.isNotEmpty) {
      final Map<String, List<String>> grouped = {};
      for (var m in dec.mourners) {
        if (m.name == null || m.name!.isEmpty) continue;
        final relName = m.relationName ?? m.relation ?? '';
        grouped.putIfAbsent(relName, () => []).add(m.isChief ? "[상주] ${m.name}" : m.name!);
      }
      if (grouped.isNotEmpty) {
        mournerDisplay = grouped.entries.map((e) => "${e.key}: ${e.value.join(', ')}").join("\n");
      }
    } else if (dec.chiefMourner != null) {
      mournerDisplay = dec.chiefMourner!;
    }

    return SizedBox(
      width: width,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Flexible(child: _buildInfoRow("상 주", mournerDisplay, clipOverflow: true)),
          _buildInfoRow("발 인", _formatDate(dec.funeralDate)),
          _buildInfoRow("장 지", dec.burialDate != null ? _formatDate(dec.burialDate!) : "-"),
        ],
      ),
    );
  }

  Widget _buildPhotoSection() {
    final path = deceasedPhotoPath;
    const placeholder = Center(child: Icon(Icons.person, size: 200, color: Colors.white10));
    return Container(
      decoration: BoxDecoration(
        border: Border.all(color: const Color(0xFFC0A060), width: 4),
        boxShadow: const [BoxShadow(color: Colors.black87, blurRadius: 20)],
      ),
      child: path == null
          ? placeholder
          : kIsWeb
              ? Image.network(path, cacheWidth: PlayerImageBudget.maxDecodeWidth, fit: BoxFit.contain, errorBuilder: (context, error, stackTrace) => placeholder)
              : Image.file(io.File(path), cacheWidth: PlayerImageBudget.maxDecodeWidth, fit: BoxFit.contain, errorBuilder: (context, error, stackTrace) => placeholder),
    );
  }

  Widget _buildDeceasedName(DeceasedDto dec, {bool isCentered = false}) {
    return Column(
      crossAxisAlignment: isCentered ? CrossAxisAlignment.center : CrossAxisAlignment.start,
      children: [
        FittedBox(
          fit: BoxFit.scaleDown,
          child: Text(
            "故 ${dec.name} 님",
            style: const TextStyle(color: Colors.white, fontSize: 54, fontWeight: FontWeight.bold),
          ),
        ),
        const SizedBox(height: 8),
        Text(
          "${dec.genderLabel.isEmpty ? '' : '${dec.genderLabel} / '}향년 ${dec.age}세${(dec.religion != null && dec.religion != 'NONE') ? ' / ${dec.religion}' : ''}",
          style: const TextStyle(color: Colors.white70, fontSize: 24),
        ),
      ],
    );
  }

  Widget _buildInfoRow(String label, String value, {bool clipOverflow = false}) {
    final textWidget = Text(
      value,
      style: const TextStyle(color: Colors.white, fontSize: 26, fontWeight: FontWeight.w500, height: 1.4),
    );

    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 12.0),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Container(
            width: 100,
            padding: const EdgeInsets.symmetric(vertical: 4, horizontal: 8),
            decoration: BoxDecoration(border: Border.all(color: const Color(0xFFC0A060))),
            child: Text(
              label,
              textAlign: TextAlign.center,
              style: const TextStyle(color: Color(0xFFC0A060), fontSize: 20, fontWeight: FontWeight.bold),
            ),
          ),
          const SizedBox(width: 20),
          Expanded(
            child: clipOverflow
                ? SingleChildScrollView(
                    physics: const NeverScrollableScrollPhysics(),
                    child: textWidget,
                  )
                : textWidget,
          ),
        ],
      ),
    );
  }

  String _formatDate(String? dateStr) {
    if (dateStr == null || dateStr.isEmpty) return "-";
    try {
      final date = DateTime.parse(dateStr).toLocal();
      return "${date.year}년 ${date.month}월 ${date.day}일";
    } catch (_) {
      return dateStr;
    }
  }
}
