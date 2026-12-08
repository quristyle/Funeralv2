import 'package:flutter/foundation.dart' show listEquals;
import 'package:flutter/material.dart';
import '../../models/device_models.dart';
import '../../services/api/api_service.dart';
import '../../services/player/media_player_service.dart';
import '../../services/cache/cache_manager.dart';
import '../../services/cache/local_db_service.dart';
import '../../services/device_update_bus.dart';
import 'dart:convert';

/// [종합 안내 키오스크 뷰 컨트롤러]
/// 대고객 터치형 종합 키오스크(KIOSK) 화면에 표출할 전체 호실 현황, 약도 및 주차장 미디어 경로를 
/// 서버로부터 로드하고, 캐싱 및 실시간 동기화 상태를 제어합니다.
class KioskController extends ChangeNotifier with DeviceAutoSync {
  final ApiService _apiService = ApiService(); // 서버 API 서비스
  final MediaPlayerService playerService = MediaPlayerService(); // 비디오/사운드 재생 서비스
  final CacheManager _cacheManager = CacheManager(); // 미디어 캐시 매니저
  final LocalDbService _dbService = LocalDbService(); // 로컬 DB 캐시 서비스

  DeviceDto? device; // 장비 설정 정보
  List<EntranceGuideRoomDto> rooms = []; // 전체 호실 정보 보관 리스트
  List<String> buildingPhotos = []; // 건물 층별 약도/층 안내 이미지 경로 리스트
  List<String> parkingPhotos = []; // 주차장 및 오시는 길 이미지 경로 리스트
  bool isLoading = false; // 데이터 조회 상태 플래그
  bool _isDisposed = false; // 위젯 생명주기 이탈 제어 플래그

  // 로컬 캐시 미디어 파일 경로 목록
  Map<String, String> deceasedPhotoPaths = {};
  List<String> localBuildingPhotos = [];
  List<String> localParkingPhotos = [];
  String? _localVideoPath; // 지금 재생 중인 배경 영상의 로컬 경로

  /// [자원 해제]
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

  /// [UI 갱신 알림 재정의]
  @override
  void notifyListeners() {
    if (!_isDisposed) super.notifyListeners();
  }

  /// [키오스크 데이터 및 미디어 초기화 루틴 (Cache-First)]
  /// 시동 즉시 로컬 캐시 DB에서 키오스크 레이아웃 및 약도 데이터를 불러와 렌더링하고 비디오를 실행합니다.
  /// 그 뒤 백그라운드 비동기로 최신 정보 동기화를 수행합니다.
  Future<void> init(String serverBaseUrl, String deviceCode, Function() onVideoInitialized) async {
    if (_isDisposed) return;
    isLoading = true;
    notifyListeners();

    // 1. [Cache-First] 로컬 DB에서 즉시 데이터 로딩
    final cachedDevice = await _dbService.getDevice(deviceCode);
    if (cachedDevice != null && !_isDisposed) {
      device = cachedDevice;

      // 로컬 키오스크 안내 데이터 로드
      final cachedJson = await _dbService.getKioskGuide(deviceCode);
      if (cachedJson != null) {
        try {
          final decoded = jsonDecode(cachedJson);
          Map<String, dynamic>? targetMap;
          if (decoded.containsKey('data') && decoded['data'] is Map) {
            final dataMap = decoded['data'] as Map<String, dynamic>;
            if (dataMap.containsKey('result') && dataMap['result'] is List) {
              final list = dataMap['result'] as List;
              if (list.isNotEmpty && list[0] is Map) {
                targetMap = list[0] as Map<String, dynamic>;
              }
            }
            targetMap ??= dataMap;
          }
          if (targetMap != null) {
            final kioskData = KioskGuideResponseDto.fromJson(targetMap);
            rooms = kioskData.rooms;
            buildingPhotos = kioskData.buildingPhotos;
            parkingPhotos = kioskData.parkingPhotos;
          }
        } catch (e) {
          debugPrint('[KioskController] 캐시 파싱 에러: $e');
        }
      }

      // 로컬 영정사진 캐시 즉시 구성
      deceasedPhotoPaths.clear();
      for (var room in rooms) {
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

      // 약도 및 주차장 사진 로컬 캐시 즉시 구성
      localBuildingPhotos.clear();
      for (var photoPath in buildingPhotos) {
        final lp = await _cacheManager.getLocalFile(photoPath);
        localBuildingPhotos.add(lp ?? '');
      }

      localParkingPhotos.clear();
      for (var photoPath in parkingPhotos) {
        final lp = await _cacheManager.getLocalFile(photoPath);
        localParkingPhotos.add(lp ?? '');
      }

      // 로컬 비디오 캐시 즉시 구동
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
      debugPrint('[KioskController] [Background Sync] 시작');
      final fetchedDevice = await _apiService.fetchDevice(serverBaseUrl, deviceCode);
      if (fetchedDevice != null && !_isDisposed) {
        final kioskData = await _apiService.fetchKioskRooms(serverBaseUrl, deviceCode);

        final bool isChanged = device == null ||
            !device!.signageEquals(fetchedDevice) ||
            !EntranceGuideRoomDto.listSignageEquals(rooms, kioskData.rooms) ||
            !listEquals(buildingPhotos, kioskData.buildingPhotos) ||
            !listEquals(parkingPhotos, kioskData.parkingPhotos);
        // 정보가 같아도 캐시에 없는 파일은 받아 채운다. 사진 없이 저장된 채 굳은 기기가 이 길로 풀린다.
        final bool needsFill = !isChanged && _hasMissingMedia();

        if (isChanged || needsFill) {
          debugPrint(isChanged
              ? '[KioskController] [Background Sync] 변경점 발견 -> UI 리프레시'
              : '[KioskController] [Background Sync] 캐시에 없는 미디어 -> 내려받기');
          device = fetchedDevice;
          rooms = kioskData.rooms;
          buildingPhotos = kioskData.buildingPhotos;
          parkingPhotos = kioskData.parkingPhotos;

          // 고인 영정사진 캐시 다운로드 및 맵 갱신
          deceasedPhotoPaths.clear();
          for (var room in rooms) {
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

          // 약도 및 주차장 사진 캐시 갱신
          localBuildingPhotos.clear();
          for (var photoPath in buildingPhotos) {
            final lp = await _cacheManager.getCachedFileByPath(serverBaseUrl, photoPath);
            localBuildingPhotos.add(lp ?? '');
          }

          localParkingPhotos.clear();
          for (var photoPath in parkingPhotos) {
            final lp = await _cacheManager.getCachedFileByPath(serverBaseUrl, photoPath);
            localParkingPhotos.add(lp ?? '');
          }

          // 비디오 갱신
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
          debugPrint('[KioskController] [Background Sync] 변동 사항 없음 -> 기존 뷰 유지');
        }
      }
    } catch (e) {
      debugPrint('[KioskController] [Background Sync] 에러: $e');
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
    final photoMissing = rooms.any((room) {
      final dec = room.deceasedDetail;
      final photoUrl = dec?.displayPhotoUrl;
      return dec != null && photoUrl != null && photoUrl.isNotEmpty && !deceasedPhotoPaths.containsKey(dec.id);
    });
    if (photoMissing) return true;
    bool anyEmpty(List<String> urls, List<String> locals) {
      for (int i = 0; i < urls.length; i++) {
        if (urls[i].isNotEmpty && (i >= locals.length || locals[i].isEmpty)) return true;
      }
      return false;
    }
    return anyEmpty(buildingPhotos, localBuildingPhotos) || anyEmpty(parkingPhotos, localParkingPhotos);
  }
}
