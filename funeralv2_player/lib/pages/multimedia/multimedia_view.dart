import 'dart:io' as io;
import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import '../player_shell.dart';
import 'multimedia_controller.dart';
import '../../models/device_models.dart';
import '../../widgets/signage_viewport.dart';
import '../../widgets/player_image_budget.dart';
import '../../widgets/signage_flip.dart';

/// [멀티미디어 추모 롤링 뷰 위젯 (MULTIMEDIA)]
/// 빈소 안쪽에 조문객들이 고인의 생전 추억을 돌아볼 수 있도록 설치하는 추모 액자 사이니지 화면입니다.
/// 장비 데이터 및 미디어를 로드하여 공통 셸(`PlayerShell`) 위에 비율 고정 콘텐츠를 렌더링합니다.
class MultimediaView extends StatefulWidget {
  final String serverBaseUrl; // 통합 서버 Base URL
  final String deviceCode; // 장비 식별 코드
  final VoidCallback onOpenSettings; // 환경 설정 진입 콜백

  const MultimediaView({
    super.key,
    required this.serverBaseUrl,
    required this.deviceCode,
    required this.onOpenSettings,
  });

  @override
  State<MultimediaView> createState() => _MultimediaViewState();
}

class _MultimediaViewState extends State<MultimediaView> {
  // 슬라이드 루프 제어 및 미디어 리소스 상태 컨트롤러
  final MultimediaController _controller = MultimediaController();

  /// [위젯 초기화]
  @override
  void initState() {
    super.initState();
    _controller.init(
      widget.serverBaseUrl,
      widget.deviceCode,
      () => setState(() {}), // 배경 비디오 기동 시 리프레시 처리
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
  void didUpdateWidget(covariant MultimediaView oldWidget) {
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
          return const Center(child: Text("데이터 로드 실패", style: TextStyle(color: Colors.white)));
        }

        return PlayerShell(
          device: dev,
          playerService: _controller.playerService,
          onOpenSettings: widget.onOpenSettings,
          debugFileName: 'multimedia_view.dart',
          child: MultimediaContent(
            device: dev,
            deceased: _controller.deceased,
            serverBaseUrl: widget.serverBaseUrl,
            localPhotoPaths: _controller.localPhotoPaths,
            currentPhotoIndex: _controller.currentPhotoIndex,
            localBackgroundPath: _controller.localBackgroundPath,
          ),
        );
      },
    );
  }
}

/// 멀티미디어 추모 사진 콘텐츠 본문.
/// [SignageViewport] 안에서 기준 해상도(가로 1920×1080, 세로 1080×1920)로 그려져
/// 창 크기나 모니터 해상도가 달라져도 동일한 비율과 전환 범위로 표출된다.
class MultimediaContent extends StatelessWidget {
  final DeviceDto device;
  final DeceasedDto? deceased;
  final String serverBaseUrl;
  final List<String> localPhotoPaths;
  final int currentPhotoIndex;
  final String? localBackgroundPath;

  const MultimediaContent({
    super.key,
    required this.device,
    this.deceased,
    this.serverBaseUrl = '',
    this.localPhotoPaths = const [],
    this.currentPhotoIndex = 0,
    this.localBackgroundPath,
  });

  @override
  Widget build(BuildContext context) {
    final bool isPortrait = device.displayOrientation == 'PORTRAIT';

    return SignageViewport(
      isPortrait: isPortrait,
      child: Stack(
        fit: StackFit.expand,
        children: [
          _buildBackgroundImageLayer(device),
          _buildPhotoLayer(device, deceased),
        ],
      ),
    );
  }

  bool get _hasBackground => device.isBackgroundImageEnabled && localBackgroundPath != null;

  /// 사진 아래에 까는 배경 이미지. 영정사진 화면과 같은 방향 보정을 쓴다.
  Widget _buildBackgroundImageLayer(DeviceDto dev) {
    final path = localBackgroundPath;
    if (!_hasBackground || path == null) return const SizedBox();

    int turns = 0;
    switch (dev.backgroundOrientation) {
      // 관리 화면은 'VERTICAL' 만 보내므로 'VERTICAL_LEFT' 와 같게 본다.
      case 'VERTICAL':
      case 'VERTICAL_LEFT': turns = 3; break;
      case 'VERTICAL_RIGHT': turns = 1; break;
      case 'INVERTED': turns = 2; break;
      default: turns = 0; break;
    }

    final Widget image = kIsWeb
        ? Image.network(path, cacheWidth: PlayerImageBudget.maxDecodeWidth, fit: BoxFit.fill, errorBuilder: (c, e, s) => const SizedBox())
        : Image.file(io.File(path), cacheWidth: PlayerImageBudget.maxDecodeWidth, fit: BoxFit.fill, errorBuilder: (c, e, s) => const SizedBox());

    return SizedBox.expand(
      child: rotatedWithFlip(
        quarterTurns: turns,
        flipHorizontal: dev.backgroundFlipHorizontal,
        flipVertical: dev.backgroundFlipVertical,
        child: image,
      ),
    );
  }

  /// [사진 슬라이드 롤링 레이어 구성]
  /// 고인에게 매핑된 사진 배열이 없으면 빈 안내 문구를 표출하고,
  /// 사진이 있을 경우 설정된 화면 전환 이펙트(`memorialPhotoEffect`)를 판별하여
  /// `AnimatedSwitcher` 아래에 페이드(Fade) 또는 슬라이드(Slide) 애니메이션 트랜지션을 생성해 렌더링합니다.
  Widget _buildPhotoLayer(DeviceDto dev, DeceasedDto? dec) {
    if (dec == null || dec.familyPhotos.isEmpty) {
      // 배경이 있으면 빈 안내로 배경을 가리지 않는다
      if (_hasBackground) return const SizedBox();
      return const Center(child: Text("추모 사진이 없습니다.", style: TextStyle(color: Colors.white54, fontSize: 24)));
    }

    final safeIndex = currentPhotoIndex.clamp(0, dec.familyPhotos.length - 1);

    // 현재 인덱스의 로컬 파일 경로 확인
    final localPath = localPhotoPaths.length > safeIndex
        ? localPhotoPaths[safeIndex]
        : null;

    // 현재 인덱스에 해당하는 패밀리 포토 이미지 서버 주소 획득
    final imageUrl = "$serverBaseUrl${dec.familyPhotos[safeIndex]}";
    // 영정사진과 같은 설정값(비율 유지)을 따른다
    final BoxFit fit = dev.isMemorialPhotoKeepAspectRatio ? BoxFit.contain : BoxFit.fill;

    // 1) SLIDE 효과 분기 처리 (우측에서 좌측으로 흐름)
    if (dev.memorialPhotoEffect == 'SLIDE') {
      return AnimatedSwitcher(
        duration: const Duration(milliseconds: 1000), // 1.0초간 이동 애니메이션
        transitionBuilder: (Widget child, Animation<double> animation) {
          return SlideTransition(
            position: Tween<Offset>(
              begin: const Offset(1.0, 0.0), // 가로 방향으로 밖에서 안으로 인입
              end: Offset.zero,
            ).animate(animation),
            child: child,
          );
        },
        // 이미지 객체의 갱신 및 스위칭 감지를 위해 ValueKey 주입
        child: _buildImage(localPath, imageUrl, ValueKey(safeIndex), fit),
      );
    } else {
      // 2) 기본값 FADE 교차 효과 처리 (불투명도가 점점 살아남)
      return AnimatedSwitcher(
        duration: const Duration(milliseconds: 1500), // 1.5초간 서서히 노출
        transitionBuilder: (Widget child, Animation<double> animation) {
          return FadeTransition(
            opacity: animation,
            child: child,
          );
        },
        child: _buildImage(localPath, imageUrl, ValueKey(safeIndex), fit),
      );
    }
  }

  /// [이미지 렌더러 구성]
  /// 로컬 파일 캐시 경로([localPath])가 존재하는 경우 `Image.file`로 렌더링하고,
  /// 없거나 로딩 실패 시 네트워크 이미지([networkUrl])로 폴백합니다.
  Widget _buildImage(String? localPath, String networkUrl, Key key, BoxFit fit) {
    if (localPath != null && localPath.isNotEmpty && !kIsWeb) {
      return SizedBox.expand(
        key: key,
        child: Image.file(
          io.File(localPath),
          cacheWidth: PlayerImageBudget.maxDecodeWidth,
          fit: fit,
          errorBuilder: (c, e, s) => Image.network(
            networkUrl,
            cacheWidth: PlayerImageBudget.maxDecodeWidth,
            fit: fit,
            errorBuilder: (c, e, s) => const Icon(Icons.broken_image, size: 100, color: Colors.white10),
          ),
        ),
      );
    }

    return SizedBox.expand(
      key: key,
      child: Image.network(
        networkUrl,
        cacheWidth: PlayerImageBudget.maxDecodeWidth,
        fit: fit,
        errorBuilder: (c, e, s) => const Icon(Icons.broken_image, size: 100, color: Colors.white10),
      ),
    );
  }
}
