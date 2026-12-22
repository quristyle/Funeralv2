# 영상 없는 경량 플레이어 빌드 (`PLAYER_NO_VIDEO`)

X96 Mini(Amlogic S905W · 1GB RAM · 8GB eMMC · Armbian bookworm arm64)처럼
**영상을 돌릴 수 없는 장비**에 올리는 갈래다. 대상 역할은 `FUNERAL_PORTRAIT`(영정)·
`ROOM_GUIDE`(호실안내)처럼 이미지와 글자만 쓰는 것이다.

## 1. 왜 영상을 들어내나

Linux 는 media_kit 의 하드웨어 렌더링 경로가 깨져 **S/W 렌더링으로 고정**되어 있다
(까닭은 `lib/services/player/media_player_service_mpv.dart` 의 `_useHardwareVideoRendering`
주석에 있다). 그 상태의 CPU 사용률이 Pi 4(A72 1.5GHz) 기준 약 310% 다.
S905W 는 A53 1.2GHz 넷이라 코어당 성능이 Pi 4 의 절반 수준이고, 1080p 를
소프트웨어로 디코드·스케일할 여력이 없다. 영상을 끄는 설정(`isVideoEnabled=false`)만으로는
**libmpv 가 여전히 링크되어 메모리에 올라오고** .deb 가 그것을 의존한다.

## 2. 런타임 if 가 아니라 왜 빌드를 가르나

목표는 **최종 바이너리와 .deb 의존에서 libmpv 가 사라지는 것**이다.
그러려면 세 겹을 모두 끊어야 한다.

| 겹 | 무엇이 정하나 | 런타임 `if` 로 끊기나 |
|---|---|---|
| Dart 코드 | 엔트리포인트에서 닿는 라이브러리 | ✗ (`import` 는 남는다) |
| 네이티브 플러그인 | `pubspec.yaml` → `generated_plugin_registrant.cc` | ✗ |
| `.deb` Depends | `packaging/build_deb.sh` | ✗ |

조건부 import(`if (dart.library.*)`)는 **빌드 플래그로 가를 수 없다** — 조건에 쓸 수 있는
것은 컴파일러가 심는 `dart.library.*` 뿐이고, `--dart-define` 은 Flutter 에서 import 조건
해석에 닿지 않는다. 설령 닿더라도 둘째 겹이 남는다: 네이티브 플러그인 등록 코드는
**엔트리포인트가 아니라 `pubspec.yaml` 에서 생성**되므로, Dart 쪽에서 아무도 안 써도
CMake 가 `media_kit_video` 플러그인을 링크하고 거기서 libmpv 를 끌어온다.

그래서 세 겹을 각각 끊는다.

1. **별도 엔트리포인트** `lib/main_novideo.dart` — `package:media_kit` 를 전이적으로
   한 번도 import 하지 않는다. 공통 부분은 `lib/app.dart` 로 뺐고, 두 `main` 은
   엔진을 꽂느냐 마느냐만 다르다.
2. **pubspec 걷어내기** — `packaging/build_novideo.sh` 가 `pubspec.yaml` 의
   `# >>> media-engine` ~ `# <<< media-engine` 구간(그리고 조선 글꼴 구간)을 지운 사본으로
   빌드하고 끝나면 되돌린다. 표식 사이만 지우므로 pubspec 정본은 하나다.
3. **Depends** — `build_deb.sh` 에 `PLAYER_NO_VIDEO=1` 을 주면 `libmpv1`/`libmpv2` 를
   뺀 Depends 를 쓰고 파일 이름에 `-novideo` 를 붙인다.

`--dart-define=PLAYER_NO_VIDEO=1` 는 **런타임 쪽 한 겹**을 맡는다. 이것만 줘도
`MediaKit.ensureInitialized()` 와 영상 위젯은 돌지 않는다(바이너리는 그대로 크다).
정식 엔트리포인트(`lib/main.dart`)로 빌드해도 이 플래그를 존중하므로,
장비에서 "영상만 빼고" 재어 보는 실험이 가능하다.

## 3. 추모곡(BGM)도 함께 빠진다

media_kit 는 리눅스에서 **영상과 오디오가 같은 libmpv 를 쓴다**
(`media_kit_libs_video` 든 `..._audio` 든 리눅스에서는 `media_kit_libs_linux` 로 모인다).
libmpv 를 떼면 BGM 재생도 함께 사라진다 — 이 갈래에서는 `isMusicEnabled` 가 켜져 있어도
소리가 나지 않는다. 영정 장비에서 추모곡이 필요하면 **이 빌드를 쓰면 안 된다.**

화면에는 숨기지 않고 알린다 — 환경설정의 「앱 버전」 줄에 `경량(영상·추모곡 없음)` 이 붙는다.

## 4. 이름 규칙과 자동 업데이트

bookworm arm64 에는 **짝이 둘** 올라간다. 영상을 돌릴 수 있는 보드와 못 돌리는
보드가 같은 배포판이라, 갈래를 이름으로만 가른다.

```
funeralv2-player_<버전>_debian12_arm64.deb              영상 있음 (libmpv1 의존)
funeralv2_player-<버전>-debian12-arm64.tar.gz
funeralv2-player_<버전>_debian12-novideo_arm64.deb      영상 없음
funeralv2_player-<버전>-debian12-novideo-arm64.tar.gz
```

**dpkg 패키지 이름은 `funeralv2-player` 그대로 둔다.** 바꾸면 둘이 깨진다.

- `/usr/lib/funeralv2-player/apply-update` 가 설치 전에 `dpkg-deb -f ... Package` 를
  검증한다 — 이름이 다르면 앱이 스스로 내려받은 새 판을 **거부한다.**
- 같은 장비에 영상판과 경량판이 동시에 깔릴 일이 없다. 패키지 이름이 같아야
  `apt install ./...deb` 가 갈아끼우기로 동작한다.

대신 **자산을 고르는 쪽**이 갈래를 안다. `PlayerTarget` 에 `variant` 가 생겼고,
리눅스 자산 고르기는 배포판·아키텍처에 더해 **이름의 `novideo` 유무가 내 빌드와 같아야**
통과한다. 이것이 없으면 debian12/arm64 장비에서 영상판과 경량판 자산이 **둘 다 걸려**
아무거나 받게 된다.

`update_service.dart` 의 `_linuxDistroTag()` 는 bookworm(`ID=debian`, `VERSION_ID=12`)을
`debian12` 로 판정한다. Armbian 은 `ID=debian` 을 그대로 쓰므로 그대로 맞는다
(`ID=armbian` 인 판이면 `debian13` 으로 떨어진다 — 장비에서 `/etc/os-release` 를 확인할 것).

## 5. 메모리 다이어트

- **글꼴** — 조선일보 글꼴 3종(36MB)은 원본 그대로 실어야 하는 조건이라 서브셋이 금지다.
  경량 빌드에서는 **자산에서 아예 뺀다**(`PLAYER_LITE_FONTS=1`). 나눔고딕 2종(9MB)만 남고,
  설정 화면의 「글꼴」에는 「시스템」만 나온다. 전에 명조를 골라 둔 기기는
  `PlayerFont.fromKey` 가 없는 글꼴을 거르고 「시스템」으로 돌린다 — 두부가 되지 않는다.
- **이미지 디코드 상한** — `Image.file`/`Image.network` 가 모두 원본 해상도로 디코드했다.
  4000×3000 JPEG 한 장이 RGBA 로 48MB 다. `PlayerImageBudget.maxDecodeWidth`
  (화면 긴 변의 물리 픽셀, 상한 2560)를 `cacheWidth` 로 건다. **전 플랫폼 공통**이다 —
  라즈베리파이·윈도우에서도 그만큼 덜 쓴다.
- `--tree-shake-icons` · `--split-debug-info` 를 경량 빌드에 건다.
- 영상 파일을 **내려받지도 않는다**. 엔진이 없으면 `device.playsVideo` 가 거짓이라
  캐시 매니저가 mp4 를 집지 않는다 — 8GB eMMC 에서 이것이 크다.

## 6. 만드는 법

```bash
# 장비와 같은 환경(debian:bookworm arm64)에서
bash packaging/build_novideo.sh 1.0.7
```

릴리스는 `.github/workflows/release.yml` 의 `linux-debian12-novideo-arm64` job 이
`container: debian:bookworm` 으로 같은 일을 한다. 그 옆의 `linux-debian12-arm64` 는
**같은 bookworm 에서 영상까지 들어간 정식 빌드**를 만든다 — 둘은 짝이다. bookworm 은 GCC 12 라
`libstdc++-12-dev` 를 쓰고, **`libmpv-dev` 는 설치하지 않는다**(쓰지 않으니 넣을 이유가 없고,
실수로 링크되면 바로 드러난다).
