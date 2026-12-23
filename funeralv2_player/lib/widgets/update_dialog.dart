import 'dart:io';

import 'package:flutter/material.dart';

import '../services/update/update_service.dart';
import 'signage_viewport.dart';

/// [새 버전 확인 · 업데이트 팝업]
///
/// 환경 설정 화면의「업데이트」버튼·버전 행·머리줄 아이콘으로 연다.
/// 확인 → 내려받기 → SHA-256 무결성 검증 → 플랫폼별 자동 적용까지 한 흐름으로 처리한다.
class UpdateDialog extends StatefulWidget {
  /// 팝업용 기준 설계 해상도 (가로 16:9, 세로 9:16).
  /// 환경설정 화면과 같은 화면 비율로 맞춰 창 크기·해상도가 달라져도 동일한 비율을 유지한다.
  static const Size landscapeDialogDesignSize = Size(1280, 720);
  static const Size portraitDialogDesignSize = Size(720, 1280);

  const UpdateDialog({
    super.key,
    this.initial,
    this.onCheckUpdated,
  });

  /// 설정 화면이 이미 확인해 둔 결과가 있으면 그것으로 시작한다.
  final UpdateCheck? initial;

  /// 팝업 안에서 다시 확인했을 때 부모 화면의 상태도 함께 갱신한다.
  final ValueChanged<UpdateCheck>? onCheckUpdated;

  /// 팝업을 띄운다. 화면 회전([quarterTurns])과 비율 고정 뷰포트([SignageViewport])를
  /// 함께 적용해 세로 패널·축소 창·고해상도 모니터에서도 동일한 비율로 표출한다.
  static Future<UpdateCheck?> show(
    BuildContext context, {
    UpdateCheck? initial,
    int quarterTurns = 0,
    ValueChanged<UpdateCheck>? onCheckUpdated,
  }) {
    final bool isPortrait = quarterTurns % 2 == 1;
    return showDialog<UpdateCheck>(
      context: context,
      barrierColor: Colors.black87,
      builder: (_) => RotatedBox(
        quarterTurns: quarterTurns,
        child: SignageViewport(
          isPortrait: isPortrait,
          followScreenScale: false,
          designSize: isPortrait
              ? portraitDialogDesignSize
              : landscapeDialogDesignSize,
          child: UpdateDialog(
            initial: initial,
            onCheckUpdated: onCheckUpdated,
          ),
        ),
      ),
    );
  }

  @override
  State<UpdateDialog> createState() => _UpdateDialogState();
}

/// 팝업이 지금 무엇을 하고 있는지
enum _Phase {
  checking,
  result,
  downloading,
  verifying,
  downloaded,
  working,
  failed,
}

class _UpdateDialogState extends State<UpdateDialog>
    with WidgetsBindingObserver {
  static const Color _gold = Color(0xFFC0A060);

  _Phase _phase = _Phase.checking;
  UpdateCheck? _check;

  /// 내려받기 진행률 (0.0 ~ 1.0). 전체 크기를 모르면 null.
  double? _progress;
  int _received = 0;
  int _total = 0;

  /// 내려받아 둔 파일
  File? _file;

  /// 자동 설치가 불가능하거나 실패해 수동 안내를 보여 주어야 하는지
  bool _needsManualGuide = false;

  /// 안드로이드에서 "알 수 없는 앱 설치" 권한 허용을 기다리는 중인지
  bool _waitingInstallPermission = false;

  /// 화면 아래에 보여 줄 안내 · 오류 문구
  String? _message;

  bool get _isBusy =>
      _phase == _Phase.checking ||
      _phase == _Phase.downloading ||
      _phase == _Phase.verifying ||
      _phase == _Phase.working;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    if (widget.initial != null && !widget.initial!.failed) {
      _check = widget.initial;
      _phase = _Phase.result;
    } else {
      _runCheck();
    }
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    // 안드로이드 "알 수 없는 앱 설치" 설정 화면에서 돌아오면 권한을 다시 확인한다.
    if (state == AppLifecycleState.resumed &&
        _waitingInstallPermission &&
        _file != null &&
        UpdateService.canInstallInPlace) {
      _recheckAndroidPermission();
    }
  }

  Future<void> _recheckAndroidPermission() async {
    final allowed = await UpdateService.installAllowed();
    if (!mounted || !_waitingInstallPermission) return;
    if (allowed) {
      _waitingInstallPermission = false;
      await _installAndroid();
    }
  }

  Future<void> _runCheck() async {
    setState(() {
      _phase = _Phase.checking;
      _message = null;
      _needsManualGuide = false;
      _waitingInstallPermission = false;
    });
    final result = await UpdateService.check();
    if (!mounted) return;
    widget.onCheckUpdated?.call(result);
    setState(() {
      _check = result;
      _phase = result.failed ? _Phase.failed : _Phase.result;
      _message = result.error;
    });
  }

  /// 내려받기 → SHA-256 무결성 검증 → 플랫폼별 자동 적용까지 한 번에 진행한다.
  Future<void> _startUpdate() async {
    final check = _check;
    final asset = check?.asset;
    if (check == null || asset == null) return;

    setState(() {
      _phase = _Phase.downloading;
      _progress = null;
      _received = 0;
      _total = asset.size;
      _message = null;
      _needsManualGuide = false;
      _waitingInstallPermission = false;
    });

    final File file;
    try {
      file = await UpdateService.download(
        asset,
        onProgress: (received, total) {
          if (!mounted) return;
          setState(() {
            _received = received;
            _total = total > 0 ? total : asset.size;
            _progress =
                _total > 0 ? (received / _total).clamp(0.0, 1.0).toDouble() : null;
          });
        },
      );
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _phase = _Phase.failed;
        _message = '설치 파일 내려받기에 실패했습니다. ($e)';
      });
      return;
    }

    if (!mounted) return;
    setState(() {
      _file = file;
      _phase = _Phase.verifying;
      _message = '설치 파일의 무결성(SHA-256)을 확인하고 있습니다...';
    });

    final verify = await UpdateService.verifySha256(
      file,
      asset,
      checksumsUrl: check.checksumsUrl,
    );
    if (!mounted) return;

    if (verify.status == Sha256VerifyStatus.mismatch) {
      setState(() {
        _file = null;
        _phase = _Phase.failed;
        _message = '설치 파일이 손상되었거나 체크섬이 일치하지 않습니다.\n'
            '깨진 파일을 삭제했으니 다시 시도해 주세요.';
      });
      return;
    }

    // 무결성 검증 통과 → 플랫폼별 자동 적용 단계로 이어간다.
    if (Platform.isAndroid) {
      await _installAndroid();
    } else if (Platform.isWindows) {
      await _replaceWindows();
    } else if (Platform.isLinux) {
      await _installLinux();
    } else {
      setState(() {
        _phase = _Phase.downloaded;
        _needsManualGuide = true;
        _message = '설치 파일을 내려받았습니다. 수동으로 설치해 주세요.';
      });
    }
  }

  /// [안드로이드 설치] FileProvider 로 시스템 패키지 설치 화면을 띄운다.
  Future<void> _installAndroid() async {
    final file = _file;
    if (file == null) return;

    setState(() {
      _phase = _Phase.working;
      _message = '설치 화면을 준비하는 중입니다...';
    });

    try {
      if (!await UpdateService.installAllowed()) {
        if (!mounted) return;
        setState(() {
          _phase = _Phase.downloaded;
          _waitingInstallPermission = true;
          _message = '이 앱에 "알 수 없는 앱 설치" 가 허용되어 있지 않습니다.\n'
              '아래 단추로 설정 화면을 열어 허용하면 자동으로 설치를 이어갑니다.';
        });
        return;
      }

      _waitingInstallPermission = false;
      await UpdateService.installApk(file);
      if (!mounted) return;
      setState(() {
        _phase = _Phase.downloaded;
        _message = '설치 화면을 띄웠습니다. 화면의 확인을 눌러 주세요.\n'
            '(TV 박스는 리모컨으로 누릅니다)';
      });
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _phase = _Phase.downloaded;
        _message = '설치 화면을 띄우지 못했습니다. ($e)';
      });
    }
  }

  /// [윈도우 제자리 교체] 도우미 스크립트를 분리 실행하고 앱을 종료한다.
  Future<void> _replaceWindows() async {
    final file = _file;
    if (file == null) return;

    if (!await UpdateService.canReplaceInPlace()) {
      if (!mounted) return;
      setState(() {
        _phase = _Phase.downloaded;
        _needsManualGuide = true;
        _message = '설치 폴더에 쓸 권한이 없어 자동 교체할 수 없습니다.\n'
            '아래 안내대로 수동으로 교체해 주세요.';
      });
      return;
    }

    if (!mounted) return;
    setState(() {
      _phase = _Phase.working;
      _needsManualGuide = false;
      _message = '업데이트를 적용합니다. 프로그램이 곧 종료되고 새 버전으로 다시 시작됩니다.\n'
          '(실패하면 이전 버전으로 자동 복구됩니다 — 기록: %TEMP%\\jsini_player_update.log)';
    });
    // 안내 문구를 읽을 시간을 잠시 둔 뒤 교체를 시작한다. 이 호출은 돌아오지 않는다.
    await Future.delayed(const Duration(milliseconds: 1500));
    await UpdateService.installWindowsUpdate(file);
  }

  /// [리눅스 자동 설치] sudoers 로 허용된 root 도우미를 systemd-run 으로 실행한다.
  Future<void> _installLinux() async {
    final file = _file;
    if (file == null) return;

    if (!await UpdateService.canInstallLinuxInPlace()) {
      if (!mounted) return;
      setState(() {
        _phase = _Phase.downloaded;
        _needsManualGuide = true;
        _message = '자동 업데이트 구성이 없는 환경입니다 (.deb 설치본에서 지원).\n'
            '아래 안내대로 수동으로 설치해 주세요.';
      });
      return;
    }

    setState(() {
      _phase = _Phase.working;
      _needsManualGuide = false;
      _message = '패키지 설치를 시작하고 있습니다...';
    });

    final fail = await UpdateService.installLinuxUpdate(file);
    if (!mounted) return;
    if (fail != null) {
      setState(() {
        _phase = _Phase.downloaded;
        _needsManualGuide = true;
        _message = fail;
      });
      return;
    }

    setState(() {
      _phase = _Phase.downloaded;
      _needsManualGuide = false;
      _message = '업데이트 설치가 시작되었습니다. 잠시 후 프로그램이 새 버전으로 자동 재시작됩니다.\n'
          '(기록: journalctl -u funeralv2-player-update)';
    });
  }

  // ── 화면 ────────────────────────────────────────────────────────────────

  @override
  Widget build(BuildContext context) {
    final check = _check;
    final String latestText;
    if (_phase == _Phase.checking) {
      latestText = '확인 중...';
    } else if (check == null || check.latestVersion.isEmpty) {
      latestText = '-';
    } else if (check.publishedDateText.isNotEmpty) {
      latestText = '${check.latestVersion}  (${check.publishedDateText})';
    } else {
      latestText = check.latestVersion;
    }

    return PopScope(
      canPop: !_isBusy,
      child: AlertDialog(
        backgroundColor: const Color(0xFF141414),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
        titlePadding: const EdgeInsets.fromLTRB(20, 16, 12, 0),
        contentPadding: const EdgeInsets.fromLTRB(20, 12, 20, 0),
        title: Row(
          children: [
            const Icon(Icons.system_update, color: _gold, size: 20),
            const SizedBox(width: 10),
            const Expanded(
              child: Text(
                '프로그램 업데이트',
                style: TextStyle(
                  color: Colors.white,
                  fontSize: 16,
                  fontWeight: FontWeight.bold,
                ),
              ),
            ),
            IconButton(
              icon: const Icon(Icons.refresh, size: 18, color: Colors.white54),
              tooltip: '다시 확인',
              onPressed: _isBusy ? null : _runCheck,
            ),
          ],
        ),
        content: SizedBox(
          width: 420,
          child: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                _buildStatusBar(),
                const SizedBox(height: 14),
                _buildRow('현재 버전', check?.currentVersion ?? '확인 중...'),
                _buildRow('최신 버전', latestText),
                _buildRow('이 장비', check?.target.label ?? '-'),
                if (check?.asset != null)
                  _buildRow(
                    '설치 파일',
                    '${check!.asset!.name}  (${check.asset!.sizeText})',
                    mono: true,
                  ),
                if (_phase == _Phase.downloading) ...[
                  const SizedBox(height: 12),
                  LinearProgressIndicator(
                    value: _progress,
                    minHeight: 6,
                    backgroundColor: Colors.white12,
                    valueColor: const AlwaysStoppedAnimation(_gold),
                  ),
                  const SizedBox(height: 6),
                  Text(
                    _progress == null
                        ? '${(_received / 1024 / 1024).toStringAsFixed(1)} MB 받는 중...'
                        : '${(_progress! * 100).toStringAsFixed(0)} %  '
                            '(${(_received / 1024 / 1024).toStringAsFixed(1)}'
                            '${_total > 0 ? ' / ${(_total / 1024 / 1024).toStringAsFixed(1)}' : ''} MB)',
                    style: const TextStyle(color: Colors.white54, fontSize: 12),
                  ),
                ],
                if (_phase == _Phase.verifying || _phase == _Phase.working) ...[
                  const SizedBox(height: 12),
                  const LinearProgressIndicator(
                    minHeight: 6,
                    backgroundColor: Colors.white12,
                    valueColor: AlwaysStoppedAnimation(_gold),
                  ),
                ],
                if (_message != null) ...[
                  const SizedBox(height: 12),
                  Text(
                    _message!,
                    style: const TextStyle(
                      color: Colors.white70,
                      fontSize: 12,
                      height: 1.5,
                    ),
                  ),
                ],
                if (_phase == _Phase.downloaded && _needsManualGuide)
                  _buildManualGuide(),
                const SizedBox(height: 4),
              ],
            ),
          ),
        ),
        actions: _buildActions(),
      ),
    );
  }

  /// 위쪽 상태 띠. 설정 화면의 서버 연결 상태 띠와 같은 모양으로 맞췄다.
  Widget _buildStatusBar() {
    final (Color color, IconData icon, String text) = switch (_phase) {
      _Phase.checking => (Colors.orangeAccent, Icons.sync, '최신 버전을 확인하는 중...'),
      _Phase.failed => (
          Colors.redAccent,
          Icons.error,
          _check?.failed == true ? (_check!.error ?? '확인 실패') : '업데이트 실패',
        ),
      _Phase.downloading => (_gold, Icons.download, '설치 파일을 내려받는 중...'),
      _Phase.verifying => (_gold, Icons.verified_user, '설치 파일 무결성을 확인하는 중...'),
      _Phase.working => (_gold, Icons.settings, '최신 버전으로 업데이트를 적용하는 중...'),
      _Phase.downloaded => (
          Colors.greenAccent,
          Icons.check_circle,
          _needsManualGuide ? '설치 파일을 받았습니다 (수동 적용 필요)' : '업데이트가 준비되었습니다',
        ),
      _Phase.result when _check!.currentUnknown => (
          Colors.orangeAccent,
          Icons.help,
          '현재 버전을 읽지 못했습니다 (최신은 ${_check!.latestVersion})'
        ),
      _Phase.result when _check!.missingAsset => (
          Colors.orangeAccent,
          Icons.help,
          '새 버전이 있지만 이 장비용 파일이 릴리스에 없습니다'
        ),
      _Phase.result when _check!.hasUpdate => (
          _gold,
          Icons.new_releases,
          '새 버전 ${_check!.latestVersion} 이 있습니다'
        ),
      _Phase.result => (Colors.greenAccent, Icons.check_circle, '최신 버전을 쓰고 있습니다'),
    };

    return Container(
      padding: const EdgeInsets.symmetric(vertical: 8, horizontal: 12),
      decoration: BoxDecoration(
        color: color.withValues(alpha: 0.08),
        borderRadius: BorderRadius.circular(6),
        border: Border.all(color: color.withValues(alpha: 0.2)),
      ),
      child: Row(
        children: [
          Icon(icon, color: color, size: 18),
          const SizedBox(width: 10),
          Expanded(
            child: Text(
              text,
              style: TextStyle(
                color: color,
                fontSize: 13,
                fontWeight: FontWeight.bold,
              ),
            ),
          ),
        ],
      ),
    );
  }

  Widget _buildRow(String label, String value, {bool mono = false}) {
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 4),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SizedBox(
            width: 76,
            child: Text(
              label,
              style: const TextStyle(color: Colors.white38, fontSize: 13),
            ),
          ),
          Expanded(
            child: Text(
              value,
              style: TextStyle(
                color: Colors.white70,
                fontSize: mono ? 11 : 13,
                fontWeight: FontWeight.bold,
                fontFamily: mono ? 'Consolas' : null,
              ),
            ),
          ),
        ],
      ),
    );
  }

  /// 자동 적용이 막힌 환경(권한 제한 폴더 · tar.gz 배포 등)에서 사람이 할 일.
  Widget _buildManualGuide() {
    final path = _file?.path ?? '';
    final isDeb = path.endsWith('.deb');
    return Padding(
      padding: const EdgeInsets.only(top: 12),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Text(
            '받은 곳',
            style: TextStyle(
              color: _gold,
              fontSize: 12,
              fontWeight: FontWeight.bold,
            ),
          ),
          const SizedBox(height: 4),
          SelectableText(
            path,
            style: const TextStyle(
              color: Colors.white70,
              fontSize: 11,
              fontFamily: 'Consolas',
            ),
          ),
          const SizedBox(height: 8),
          Text(
            isDeb
                ? '설치: sudo apt install ./${path.split(Platform.pathSeparator).last}\n'
                    '설치 후 sudo systemctl restart funeral-player 또는 재부팅'
                : '압축을 풀어 지금 실행 중인 폴더의 파일을 덮어쓴 뒤 다시 실행합니다.\n'
                    '(실행 중에는 덮어쓸 수 없으므로 프로그램을 먼저 종료합니다)',
            style: const TextStyle(
              color: Colors.white38,
              fontSize: 11,
              height: 1.5,
            ),
          ),
        ],
      ),
    );
  }

  List<Widget> _buildActions() {
    return [
      TextButton(
        onPressed: _isBusy ? null : () => Navigator.of(context).pop(_check),
        style: TextButton.styleFrom(foregroundColor: Colors.white54),
        child: const Text('닫기'),
      ),
      // 확인·내려받기·검증 실패 시 재시도 버튼
      if (_phase == _Phase.failed)
        ElevatedButton(
          onPressed: (_check != null && !_check!.failed && _check!.asset != null)
              ? _startUpdate
              : _runCheck,
          style: ElevatedButton.styleFrom(
            backgroundColor: _gold,
            foregroundColor: Colors.black,
          ),
          child: const Text(
            '다시 시도',
            style: TextStyle(fontWeight: FontWeight.bold),
          ),
        ),
      // 안드로이드에서 설치 허용이 막혀 있을 때만 나오는 단추
      if (_phase == _Phase.downloaded &&
          UpdateService.canInstallInPlace &&
          _waitingInstallPermission)
        TextButton(
          onPressed: UpdateService.openInstallSettings,
          style: TextButton.styleFrom(foregroundColor: _gold),
          child: const Text('설치 허용 설정 열기'),
        ),
      if (_phase == _Phase.downloaded && UpdateService.canInstallInPlace)
        ElevatedButton(
          onPressed: _installAndroid,
          style: ElevatedButton.styleFrom(
            backgroundColor: _gold,
            foregroundColor: Colors.black,
          ),
          child: const Text(
            '설치',
            style: TextStyle(fontWeight: FontWeight.bold),
          ),
        ),
      // 윈도우/리눅스에서 수동 안내로 내려온 경우에도 권한 확보 후 다시 시도할 수 있게 둔다.
      if (_phase == _Phase.downloaded && Platform.isWindows && _needsManualGuide)
        ElevatedButton(
          onPressed: _replaceWindows,
          style: ElevatedButton.styleFrom(
            backgroundColor: _gold,
            foregroundColor: Colors.black,
          ),
          child: const Text(
            '지금 교체',
            style: TextStyle(fontWeight: FontWeight.bold),
          ),
        ),
      if (_phase == _Phase.downloaded && Platform.isLinux && _needsManualGuide)
        ElevatedButton(
          onPressed: _installLinux,
          style: ElevatedButton.styleFrom(
            backgroundColor: _gold,
            foregroundColor: Colors.black,
          ),
          child: const Text(
            '지금 설치',
            style: TextStyle(fontWeight: FontWeight.bold),
          ),
        ),
      // 새 버전이 있거나 현재 버전을 못 읽은 경우 원클릭 업데이트 시작
      if (_phase == _Phase.result &&
          (_check!.hasUpdate || _check!.currentUnknown) &&
          _check!.asset != null)
        ElevatedButton.icon(
          onPressed: _startUpdate,
          style: ElevatedButton.styleFrom(
            backgroundColor: _gold,
            foregroundColor: Colors.black,
          ),
          icon: const Icon(Icons.system_update, size: 18),
          label: const Text(
            '최신 버전 업데이트',
            style: TextStyle(fontWeight: FontWeight.bold),
          ),
        ),
    ];
  }
}
