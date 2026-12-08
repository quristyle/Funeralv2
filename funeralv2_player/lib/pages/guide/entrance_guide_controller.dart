import 'package:flutter/material.dart';
import '../../models/device_models.dart';
import '../../services/api/api_service.dart';
import '../../services/player/media_player_service.dart';
import '../../services/cache/cache_manager.dart';
import '../../services/cache/local_db_service.dart';
import '../../services/device_update_bus.dart';
import 'dart:convert';

/// [입구 종합 안내 컨트롤러]
/// 장례식장 입구 종합 안내판(ENTRANCE_GUIDE) 화면에 표출할 데이터와 미디어를 로드하고 관리합니다.
class EntranceGuideController extends ChangeNotifier with DeviceAutoSync {
  final ApiService _apiService = ApiService(); // 서버 API 서비스
  final MediaPlayerService playerService = MediaPlayerService(); // 미디어 재생 서비스
  final CacheManager _cacheManager = CacheManager(); // 미디어 캐시 매니저
  final LocalDbService _dbService = LocalDbService(); // 로컬 DB 캐시 서비스

  DeviceDto? device; // 장비 설정 정보
  List<EntranceGuideRoomDto> guideRooms = []; // 입구 안내판에 노출할 빈소/호실 목록 데이터
  bool isLoading = false; // 로딩 여부 플래그
  bool _isDisposed = false; // 메모리 릭 방지를 위한 Dispose 감지용 플래그

  // 고인 ID별 로컬 영정사진 파일 경로 매핑 테이블
  Map<String, String> deceasedPhotoPaths = {};
  String? _localVideoPath; // 지금 재생 중인 배경 영상의 로컬 경로

  /// [자원 해제]
  /// 컨트롤러가 제거될 때 자원 누수를 막기 위해 미디어 재생기도 함께 파괴합니다.
  @override
  void dispose() {
    _isDisposed = true;
    unbindAutoSync(); // 전역 설정 변경 버스 구독 해제
    playerService.dispose();
    super.dispose();
  }

  /// [자동 재동기화 진입점] 전역 버스 신호 수신 시 자신의 서버 동기화 루틴을 재실행합니다.
  @override
  Future<void> runAutoSync(String serverBaseUrl, String deviceCode, Function() onRefresh) =>
      _syncWithServer(serverBaseUrl, deviceCode, onRefresh);

  /// [UI 갱신 전파]
  /// Dispose된 위젯에서 리스너 갱신을 전파하다 오동작(Exception)이 발생하는 것을 막기 위해 안전 장치를 얹어 재정의합니다.
  @override
  void notifyListeners() {
    if (!_isDisposed) super.notifyListeners();
  }

  /// [안내판 데이터 및 미디어 초기화 루틴 (Cache-First)]
  /// 우선 로컬 DB 캐시에서 장비 사양 및 호실 데이터를 파싱하여 즉각 화면에 표출하고 비디오를 구동합니다.
  /// 그 뒤 백그라운드 비동기로 서버 최신 정보 동기화를 수행합니다.
  Future<void> init(String serverBaseUrl, String deviceCode, Function() onVideoInitialized) async {
    if (_isDisposed) return;
    isLoading = true;
    notifyListeners();

    // 1. [Cache-First] 로컬 DB 즉시 로딩
    final cachedDevice = await _dbService.getDevice(deviceCode);
    if (cachedDevice != null && !_isDisposed) {
      device = cachedDevice;

      // 로컬 입구 안내 JSON 로드 및 역직렬화
      final cachedJson = await _dbService.getEntranceGuide(deviceCode);
      if (cachedJson != null) {
        try {
          final decoded = jsonDecode(cachedJson);
          List<dynamic> resultList = [];
          if (decoded.containsKey('data') && decoded['data'] is Map && decoded['data'].containsKey('result')) {
            resultList = decoded['data']['result'] as List;
          }
          guideRooms = resultList.map((item) => EntranceGuideRoomDto.fromJson(item)).toList();
        } catch (e) {
          debugPrint('[EntranceGuideController] 캐시 파싱 에러: $e');
        }
      }

      // 로컬 고인별 영정사진 캐시 즉시 구성
      deceasedPhotoPaths.clear();
      for (var room in guideRooms) {
        final dec = room.deceasedDetail;
        if (dec != null) {
          final photoPath = dec.displayPhotoUrl;
          if (photoPath != null && photoPath.isNotEmpty) {
            final lp = await _cacheManager.getLocalFile(photoPath);
            if (lp != null) {
              deceasedPhotoPaths[dec.id] = lp;
            }
          }
        }
      }

      // 로컬 비디오 캐시 재생 가동
      if (device!.isVideoEnabled && device!.videoId != null) {
        final cachedVideoPath = await _dbService.getSourcePath(device!.videoId!);
        if (cachedVideoPath != null) {
          final cachedLocalVideo = await _cacheManager.getLocalFile(cachedVideoPath);
          if (cachedLocalVideo != null && !_isDisposed) {
            _localVideoPath = cachedLocalVideo;
            await playerService.playVideo(cachedLocalVideo, onVideoInitialized);
          }
        }
      }

      // 로딩 해제하고 먼저 화면 렌더링
      isLoading = false;
      notifyListeners();
    }

    // 2. 백그라운드 서버 동기화 작업 기동
    _syncWithServer(serverBaseUrl, deviceCode, onVideoInitialized);

    // 3. 전역 설정 변경 버스 구독 (SignalR 수신 시 뷰 재생성 없이 제자리 재동기화)
    bindAutoSync(serverBaseUrl, deviceCode, onVideoInitialized);
  }

  /// [백그라운드 비동기 서버 동기화 루틴]
  Future<void> _syncWithServer(String serverBaseUrl, String deviceCode, Function() onVideoInitialized) async {
    try {
      debugPrint('[EntranceGuideController] [Background Sync] 시작');
      final fetchedDevice = await _apiService.fetchDevice(serverBaseUrl, deviceCode);
      if (fetchedDevice != null && !_isDisposed) {
        final fetchedRooms = await _apiService.fetchEntranceGuideRooms(serverBaseUrl, deviceCode);

        final bool isChanged = device == null ||
            !device!.signageEquals(fetchedDevice) ||
            !EntranceGuideRoomDto.listSignageEquals(guideRooms, fetchedRooms);
        // 정보가 같아도 캐시에 없는 파일은 받아 채운다. 사진 없이 저장된 채 굳은 기기가 이 길로 풀린다.
        final bool needsFill = !isChanged && _hasMissingMedia();

        if (isChanged || needsFill) {
          debugPrint(isChanged
              ? '[EntranceGuideController] [Background Sync] 변경점 발견 -> UI 리프레시'
              : '[EntranceGuideController] [Background Sync] 캐시에 없는 미디어 -> 내려받기');
          device = fetchedDevice;
          guideRooms = fetchedRooms;

          // 고인 영정사진 캐시 다운로드 및 맵 갱신
          deceasedPhotoPaths.clear();
          for (var room in guideRooms) {
            final dec = room.deceasedDetail;
            if (dec != null) {
              final photoPath = dec.displayPhotoUrl;
              if (photoPath != null && photoPath.isNotEmpty) {
                final lp = await _cacheManager.getCachedFileByPath(serverBaseUrl, photoPath);
                if (lp != null) {
                  deceasedPhotoPaths[dec.id] = lp;
                }
              }
            }
          }

          // 비디오 재생 갱신
          if (device!.isVideoEnabled && device!.videoId != null) {
            final sourcePath = await _apiService.fetchSourcePath(serverBaseUrl, device!.videoId!);
            final localVideoPath = await _cacheManager.getCachedFileByPath(serverBaseUrl, sourcePath);
            // 같은 영상이면 다시 틀지 않는다. 고인 정보만 바뀌어도 이 길을 타므로 매번 틀면 영상이 처음으로 돌아간다.
            if (localVideoPath != null && !_isDisposed && localVideoPath != _localVideoPath) {
              _localVideoPath = localVideoPath;
              await playerService.playVideo(localVideoPath, onVideoInitialized);
            }
          } else {
            await playerService.stopVideo();
            _localVideoPath = null;
          }

          notifyListeners();
        } else {
          debugPrint('[EntranceGuideController] [Background Sync] 변동 사항 없음 -> 기존 뷰 유지');
        }
      }
    } catch (e) {
      debugPrint('[EntranceGuideController] [Background Sync] 에러: $e');
    } finally {
      if (!_isDisposed) {
        isLoading = false;
        notifyListeners();
      }
    }
  }

  /// 지금 설정으로 띄워야 하는데 로컬 경로가 비어 있는 미디어가 있는가.
  bool _hasMissingMedia() {
    final d = device;
    if (d == null) return false;
    if (d.isVideoEnabled && d.videoId != null && _localVideoPath == null) return true;
    return guideRooms.any((room) {
      final dec = room.deceasedDetail;
      final photoUrl = dec?.displayPhotoUrl;
      return dec != null && photoUrl != null && photoUrl.isNotEmpty && !deceasedPhotoPaths.containsKey(dec.id);
    });
  }
}
