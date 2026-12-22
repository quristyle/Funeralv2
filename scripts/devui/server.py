#!/usr/bin/env python3
"""
JSini 개발 서버 제어판 — backend_run_ubuntu.sh(Windows 에서는 dev.bat)를 감싸는 로컬 웹 UI.

이 서버는 서비스 목록을 스스로 갖지 않는다. 그 스크립트의 서비스 표를
읽어서 쓴다. 표가 이 파일과 스크립트 양쪽에 있으면 반드시 어긋나기 때문이다.
기동·중지도 전부 그 스크립트에 넘긴다. 이 파일은 버튼과 상태 표시만 한다.

작업은 **서비스마다 따로** 돈다. 하나를 재기동하는 동안에도 다른 것을 만질 수 있다.
겹치는 것을 막는 규칙은 Runner 주석에 적었다.

서비스는 DEV_BACKGROUND=1 로 띄운다 — 터미널 창이 뜨지 않고, 출력은
logs/<이름>.log 에 쌓여 이 화면의 "로그" 단추로 본다.

실행:  python3 scripts/devui/server.py        (127.0.0.1:5600)
       python scripts/devui/server.py --detach   창 없이 떼어 띄우고 바로 돌아온다(devui.cmd)
"""
import html
import json
import os
import re
import signal
import subprocess
import sys
import threading
import time
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import parse_qs, urlparse

IS_WIN = os.name == "nt"
ROOT = Path(__file__).resolve().parents[2]
SCRIPT = ROOT / ("dev.bat" if IS_WIN else "backend_run_ubuntu.sh")
LOG_DIR = ROOT / "logs"
PORT = int(os.environ.get("DEVUI_PORT", "5600"))
MAX_LINES = 4000          # 작업 하나당 보관할 출력 줄 수
MAX_JOBS = 30             # 끝난 작업을 이만큼만 남긴다
TAIL_BYTES = 64 * 1024    # 서비스 로그를 처음 열 때 거슬러 올라가는 양
STALL_TAIL_BYTES = 8 * 1024   # 주차 표시를 찾느라 읽는 로그 끝
# 포트가 안 열린 채 이만큼 지나면 화면이 빨갛게 바꿔 말한다. 포털 셸은 빌드에만
# 1~2분이 걸려서, 정상 기동을 넘어짐으로 부르지 않으려면 그보다 넉넉해야 한다.
BOOT_SLOW_SEC = 180
# 프로세스 목록을 볼 수 없는 Windows 에서, 기동 작업이 끝난 뒤 이만큼까지는
# 포트가 닫혀 있어도 「기동 중」으로 본다. 넘기면 그때는 넘어진 것으로 가른다.
WIN_BOOT_GRACE_SEC = 300


# ---------------------------------------------------------------- 서비스 표

def is_front(path):
    """화면이 있는 것인가. 프론트만 카드에 「열기」 단추가 붙는다.

    web/ 아래가 프론트이고, 플레이어 브라우저판도 눈으로 보는 화면이라 그쪽이다
    (그것만 저장소 뿌리에 있어 경로 규칙 하나로는 안 걸린다).
    """
    return path.startswith("web/") or path.startswith("funeralv2_player")


def load_services():
    """backend_run_ubuntu.sh 의 SERVICES 배열을 읽는다. 형식: 이름|표시이름|경로|포트|SERVER_NAME

    그룹은 표에 없으므로 경로로 판정한다 — 화면이 있는 것이면 프론트, 나머지는 백엔드.
    스크립트 안의 `# ── 프론트 ──` 주석 대신 경로를 쓰는 것은, 주석 문구는
    누가 고쳐도 조용히 어긋나지만 디렉터리 구조는 그렇지 않기 때문이다.
    """
    if IS_WIN:
        return load_services_bat()
    text = SCRIPT.read_text(encoding="utf-8")
    m = re.search(r"^SERVICES=\((.*?)^\)", text, re.S | re.M)
    if not m:
        sys.exit(f"{SCRIPT} 에서 SERVICES 표를 찾지 못했습니다.")
    out = []
    for key, label, path, port, name in re.findall(
        r'"([^"|]+)\|([^"|]*)\|([^"|]*)\|(\d+)\|([^"]*)"', m.group(1)
    ):
        out.append({"key": key, "label": label, "path": path,
                    "port": int(port), "name": name,
                    "group": "front" if is_front(path) else "back"})
    if not out:
        sys.exit("SERVICES 표가 비어 있습니다.")
    return out


def load_services_bat():
    """dev.bat 의 서비스 표. SVC_KEYS 가 순서를, `set "SVC_<이름>=표시이름|경로|포트|SERVER_NAME|명령"` 이 내용을 준다."""
    text = SCRIPT.read_text(encoding="utf-8")
    m = re.search(r'^set "SVC_KEYS=([^"]*)"', text, re.M)
    if not m:
        sys.exit(f"{SCRIPT} 에서 SVC_KEYS 를 찾지 못했습니다.")
    rows = dict(re.findall(r'^set "SVC_(\w+)=([^"|]*\|[^"]*)"', text, re.M))
    out = []
    for key in m.group(1).split():
        parts = rows.get(key, "").split("|")
        if len(parts) < 4 or not parts[2].isdigit():
            continue
        label, path, port, name = parts[0], parts[1].replace("\\", "/"), parts[2], parts[3]
        out.append({"key": key, "label": label, "path": path,
                    "port": int(port), "name": name,
                    "group": "front" if is_front(path) else "back"})
    if not out:
        sys.exit("dev.bat 의 서비스 표가 비어 있습니다.")
    return out


def load_apps():
    """backend_run_ubuntu.sh 의 APPS 표 — 서비스가 아닌 데스크톱 앱(지금은 플레이어).

    형식: 이름|표시이름|상대경로. 포트가 없어 켜짐/꺼짐은 프로세스로 가르고,
    전체 재기동·전체 중지에 들지 않는다. 표가 없는 스크립트(backend_run_mac.sh)
    에서는 칸 자체가 안 나온다.
    """
    if IS_WIN:
        return load_apps_bat()
    text = SCRIPT.read_text(encoding="utf-8")
    m = re.search(r"^APPS=\((.*?)^\)", text, re.S | re.M)
    if not m:
        return []
    return [{"key": key, "label": label, "path": path, "group": "app"}
            for key, label, path in
            re.findall(r'"([^"|]+)\|([^"|]*)\|([^"]*)"', m.group(1))]


def load_apps_bat():
    """dev.bat 의 APP_KEYS 와 `set "APP_<이름>=표시이름|경로"`."""
    text = SCRIPT.read_text(encoding="utf-8")
    m = re.search(r'^set "APP_KEYS=([^"]*)"', text, re.M)
    if not m:
        return []
    rows = dict(re.findall(r'^set "APP_(\w+)=([^"]*)"', text, re.M))
    out = []
    for key in m.group(1).split():
        parts = rows.get(key, "").split("|")
        if len(parts) >= 2:
            out.append({"key": key, "label": parts[0],
                        "path": parts[1].replace("\\", "/"), "group": "app"})
    return out


# 플랫폼마다 빌드 폴더와 빌드 명령이 갈린다. 스크립트(dev.bat · backend_run_ubuntu.sh)
# 가 보는 자리와 같아야 한다 — 어긋나면 카드가 "빌드 없음" 으로만 남는다.
APP_BUILD_OS = "windows" if IS_WIN else "linux"
APP_BUILD_CMD = f"flutter build {APP_BUILD_OS} --release"


def app_help(app):
    """앱 카드의 ? 가 펼치는 명령 꾸러미 — 손으로 빌드하고 띄우는 길.

    제어판은 제가 떠 있는 장비를 제어하므로 **지금 돌고 있는 쪽의 명령만** 담는다.
    두 벌을 나란히 적으면 보는 사람에게는 절반이 늘 틀린 안내다.
    """
    d = app["path"]
    name = Path(d).name
    call = SCRIPT.name if IS_WIN else f"./{SCRIPT.name}"
    key = app["key"]
    if IS_WIN:
        win = d.replace("/", "\\")
        return {
            "title": f"{key} 빌드·실행 명령 (Windows)",
            "cmds": [
                {"t": "빌드", "c": f"cd {win} && flutter build windows --release"},
                {"t": "바로 실행",
                 "c": f"cd {win}\\build\\windows\\x64\\runner\\Release && {name}.exe"},
                {"t": "빌드 후 띄우기", "c": f"{call} {key} build"},
                {"t": "띄우기", "c": f"{call} {key}"},
                {"t": "닫기", "c": f"{call} stop {key}"},
            ],
            "notes": [
                "플레이어는 보는 창이라 숨겨 띄우지 않습니다. 빌드된 것 중 새것"
                "(Release·Debug)을 띄웁니다.",
                "배포 꾸러미(.deb)는 리눅스에서만 만듭니다 — packaging/build_deb.sh.",
            ],
        }
    return {
        "title": f"{key} 빌드·실행 명령 (리눅스)",
        "cmds": [
            {"t": "빌드", "c": f"cd {d} && flutter build linux --release"},
            {"t": "바로 실행", "c": f"cd {d}/build/linux/x64/release/bundle && ./{name}"},
            {"t": "빌드 후 띄우기", "c": f"{call} {key} build"},
            {"t": "띄우기", "c": f"{call} {key}"},
            {"t": "닫기", "c": f"{call} stop {key}"},
            {"t": "배포 꾸러미", "c": "bash packaging/build_deb.sh <버전>"},
        ],
        "notes": [
            "화면이 없으면 뜨지 않습니다 — DISPLAY·WAYLAND_DISPLAY 가 둘 다 비면"
            " 스크립트가 띄우지 않습니다(SSH 로 들어간 자리).",
            "빌드한 장비의 glibc 가 그대로 조건이 됩니다 — Debian 13 에서 빌드한 것은"
            " Ubuntu 24.04 에서 안 돕니다(반대는 됩니다). 그래서 .deb 이름에 배포판이"
            " 박힙니다. 자세한 것은 packaging/build_deb.sh 머리말에 있습니다.",
        ],
    }


def service_help():
    """서비스 카드의 ? 가 펼치는 것. 지금은 브라우저판 플레이어 하나뿐이다.

    이 카드만 도움말이 필요한 까닭은 **주소에 장비코드를 붙여야 화면이 뜨기**
    때문이다. 그냥 열면 장비를 고르라는 환경설정 화면이 나와서, 「열기」 단추만
    보고는 무엇을 더 적어야 하는지 알 길이 없다.
    """
    call = SCRIPT.name if IS_WIN else f"./{SCRIPT.name}"
    return {
        "playerweb": {
            "title": "playerweb — 브라우저판 플레이어 여는 법",
            "sub": "주소 끝에 장비코드를 붙여야 그 장비의 화면이 뜹니다.",
            "cmds": [
                {"t": "장비 화면", "c": "http://localhost:5555/?device=MLB-06-0002"},
                {"t": "세로 회전", "c": "http://localhost:5555/?device=MLB-06-0002&rotate=1"},
                {"t": "띄우기", "c": f"{call} playerweb"},
                {"t": "끄기", "c": f"{call} stop playerweb"},
            ],
            "notes": [
                "`?device=` 에 포털에 등록한 장비코드를 적습니다(예: MLB-06-0002)."
                " 빼고 열면 장비를 고르라는 환경설정 화면이 뜹니다.",
                "장비코드는 포털의 장례식장 → 기기 관리에서 봅니다.",
                "`&rotate=0~3` 은 화면을 90° 단위로 돌립니다 — 세로로 거는 영정 화면을"
                " 가로 모니터에서 볼 때 씁니다.",
                "포트 5555 는 바꾸면 안 됩니다. 디버그 웹 빌드는 게이트웨이(:5265)를"
                " 직접 부르는데 게이트웨이 CORS 가 그 출처 하나만 허용합니다 —"
                " 바꾸면 화면은 떠도 API 가 전부 막힙니다.",
                "고친 것은 핫 리로드로 바로 반영됩니다. 다시 띄울 필요가 없습니다.",
            ],
        },
    }


def offline_help():
    """제어판이 꺼졌을 때 화면이 띄우는 띠에 담는 명령 — 다시 띄우는 길.

    제어판은 저를 켜지 못한다. 꺼진 서버에는 단추를 누를 자리가 없으므로,
    해 줄 수 있는 것은 사람이 손으로 칠 명령을 보여 주는 것까지다.
    ?(app_help) 와 같이 지금 돌고 있는 쪽의 명령만 담는다.
    """
    env = "" if PORT == 5600 else f"DEVUI_PORT={PORT} "
    notes = [
        f"저장소 뿌리({ROOT})에서 칩니다.",
        "꺼진 것은 제어판뿐이라 개발 서버들은 그대로 돌고 있습니다 — "
        "다시 띄우면 지금 상태가 그대로 보입니다.",
        "이 창은 그대로 두어도 됩니다. 서버가 돌아오면 저절로 이어집니다.",
    ]
    if IS_WIN:
        pre = "" if PORT == 5600 else f"set DEVUI_PORT={PORT} && "
        return {"cmds": [{"t": "다시 띄우기", "c": f"{pre}devui.cmd"},
                         {"t": "까닭 보기", "c": "type logs\\devui.log"}],
                "notes": notes}
    return {"cmds": [{"t": "다시 띄우기", "c": f"{env}./devui.sh"},
                     {"t": "까닭 보기", "c": "tail -30 logs/devui.log"}],
            "notes": notes}


def app_exe_dir(app):
    return (ROOT / app["path"] / "build" / APP_BUILD_OS).resolve()


def app_next_exe(app):
    """다음에 띄울 실행 파일 — 스크립트와 같은 규칙(나중에 빌드된 것).

    Windows 는 <arch>/runner/<판>/<이름>.exe, Linux 는 <arch>/<판>/bundle/<이름>.
    """
    base = app_exe_dir(app)
    if not base.is_dir():
        return None
    if IS_WIN:
        found = [x for x in base.glob("*/runner/*/*.exe") if x.parent.parent.name == "runner"]
    else:
        found = [x for x in base.glob(f"*/*/bundle/{Path(app['path']).name}") if x.is_file()]
    if not found:
        return None
    exe = max(found, key=lambda x: x.stat().st_mtime)
    return {"kind": exe.parent.name if IS_WIN else exe.parent.parent.name,
            "built": time.strftime("%m-%d %H:%M", time.localtime(exe.stat().st_mtime))}


def running_exe_paths_proc():
    """/proc/<pid>/exe 가 가리키는 실행 파일 경로 집합.

    이름이 아니라 경로를 모으는 것은 설치본(/opt/funeralv2-player)과 가르기
    위해서다. 남의 프로세스는 링크를 읽지 못해 빠지지만, 제어판이 띄운
    플레이어는 같은 사용자라 보인다.
    """
    names = {Path(a["path"]).name for a in APPS}
    out = set()
    try:
        pids = os.listdir("/proc")
    except OSError:
        return out
    for pid in pids:
        if not pid.isdigit():
            continue
        try:
            exe = os.path.realpath(os.readlink(f"/proc/{pid}/exe"))
        except OSError:
            continue
        if os.path.basename(exe) in names:
            out.add(exe)
    return out


def running_exe_paths():
    """떠 있는 프로세스의 실행 파일 경로 집합(Windows 는 소문자). 폴링마다
    PowerShell 을 띄우면 느려서 Win32 API 를 바로 부른다. 권한 때문에 경로를
    못 읽는 프로세스는 빠진다."""
    if not IS_WIN:
        return running_exe_paths_proc()
    import ctypes
    from ctypes import wintypes

    class PROCESSENTRY32W(ctypes.Structure):
        _fields_ = [("dwSize", wintypes.DWORD), ("cntUsage", wintypes.DWORD),
                    ("th32ProcessID", wintypes.DWORD), ("th32DefaultHeapID", ctypes.c_size_t),
                    ("th32ModuleID", wintypes.DWORD), ("cntThreads", wintypes.DWORD),
                    ("th32ParentProcessID", wintypes.DWORD), ("pcPriClassBase", ctypes.c_long),
                    ("dwFlags", wintypes.DWORD), ("szExeFile", ctypes.c_wchar * 260)]

    k32 = ctypes.WinDLL("kernel32", use_last_error=True)
    k32.CreateToolhelp32Snapshot.restype = ctypes.c_void_p
    k32.Process32FirstW.argtypes = [ctypes.c_void_p, ctypes.POINTER(PROCESSENTRY32W)]
    k32.Process32NextW.argtypes = [ctypes.c_void_p, ctypes.POINTER(PROCESSENTRY32W)]
    k32.OpenProcess.restype = ctypes.c_void_p
    k32.QueryFullProcessImageNameW.argtypes = [ctypes.c_void_p, wintypes.DWORD,
                                               ctypes.c_wchar_p, ctypes.POINTER(wintypes.DWORD)]
    k32.CloseHandle.argtypes = [ctypes.c_void_p]

    names = {Path(a["path"]).name.lower() + ".exe" for a in APPS}
    out = set()
    snap = k32.CreateToolhelp32Snapshot(0x2, 0)          # TH32CS_SNAPPROCESS
    if not snap or snap == ctypes.c_void_p(-1).value:
        return out
    try:
        e = PROCESSENTRY32W()
        e.dwSize = ctypes.sizeof(e)
        ok = k32.Process32FirstW(snap, ctypes.byref(e))
        while ok:
            if e.szExeFile.lower() in names:
                h = k32.OpenProcess(0x1000, False, e.th32ProcessID)   # QUERY_LIMITED_INFORMATION
                if h:
                    buf = ctypes.create_unicode_buffer(1024)
                    size = wintypes.DWORD(len(buf))
                    if k32.QueryFullProcessImageNameW(h, 0, buf, ctypes.byref(size)):
                        out.add(buf.value.lower())
                    k32.CloseHandle(h)
            ok = k32.Process32NextW(snap, ctypes.byref(e))
    finally:
        k32.CloseHandle(snap)
    return out


def app_up(app, paths):
    # 이 저장소의 빌드 폴더에서 뜬 것만 — 설치본 플레이어는 셈하지 않는다.
    prefix = str(app_exe_dir(app)) + os.sep
    if IS_WIN:
        prefix = prefix.lower()
    return any(x.startswith(prefix) for x in paths)


def load_modules():
    """포털 셸의 appsettings.json 에 선언된 업무 MFE 목록.

    이 모듈들은 **별도 프로세스가 아니다.** 셸 csproj 의 ProjectReference 로
    빌드 시점에 합성되어 셸 출력 폴더에 DLL 로 실리고, 기동할 때
    PortalModuleRegistry 가 IPortalModule 을 훑어 한 라우터로 합친다.
    그래서 포트도 프로세스도 셸 것 하나뿐이고, 개별 기동·중지가 없다.

    읽는 곳을 csproj 가 아니라 appsettings 로 잡은 이유: csproj 의 ItemGroup 은
    런타임 파일럿으로 넘어가면 사라진다고 그 파일 주석이 예고하고 있지만,
    PortalApps 표는 진단 화면이 계속 쓰는 목록이라 그 뒤에도 남는다.
    """
    cfg = ROOT / "web/src/Shell/JSini.Web.Shell/appsettings.json"
    try:
        text = cfg.read_text(encoding="utf-8")
    except OSError:
        return []

    # 이 파일은 주석이 섞인 JSONC 라 json.load 로는 못 읽는다. 게다가 값 안에
    # "http://..." 가 있어 `//` 를 그냥 지우면 URL 이 잘린다. PortalApps 배열만
    # 괄호를 세어 잘라낸 뒤 필드를 직접 뽑는다.
    m = re.search(r'"PortalApps"\s*:\s*\[', text)
    if not m:
        return []
    depth, start = 0, m.end() - 1
    block = ""
    for j in range(start, len(text)):
        if text[j] == "[":
            depth += 1
        elif text[j] == "]":
            depth -= 1
            if depth == 0:
                block = text[start:j + 1]
                break

    mods = []
    for entry in re.findall(r"\{[^{}]*\}", block):
        def field(f):
            g = re.search(rf'"{f}"\s*:\s*"([^"]*)"', entry)
            return g.group(1) if g else ""
        key = field("Key")
        if key:
            mods.append({"key": key, "label": field("DisplayName"),
                         "route": field("RoutePrefix")})
    return mods


# ---------------------------------------------------------------- 상태 확인

def listening_ports():
    """LISTEN 중인 포트 집합. ss 를 매번 띄우지 않으려고 /proc 를 직접 읽는다."""
    if IS_WIN:
        return listening_ports_win()
    ports = set()
    for path in ("/proc/net/tcp", "/proc/net/tcp6"):
        try:
            with open(path) as f:
                next(f, None)
                for line in f:
                    parts = line.split()
                    if len(parts) > 3 and parts[3] == "0A":
                        ports.add(int(parts[1].split(":")[1], 16))
        except OSError:
            pass
    return ports


def listening_ports_win():
    """Windows 에는 /proc 이 없어 netstat 을 읽는다.

    상태 칸(LISTENING)은 OS 언어에 따라 번역될 수 있어 보지 않고, 상대 주소가
    `*:0` 인 TCP 줄을 대기 중으로 본다.
    """
    ports = set()
    try:
        out = subprocess.run(["netstat", "-an"], capture_output=True, text=True,
                             errors="replace", creationflags=subprocess.CREATE_NO_WINDOW,
                             timeout=10).stdout
    except (OSError, subprocess.SubprocessError):
        return ports
    for line in out.splitlines():
        parts = line.split()
        if len(parts) >= 3 and parts[0] == "TCP" and parts[2].endswith(":0"):
            local = parts[1].rsplit(":", 1)
            if len(local) == 2 and local[1].isdigit():
                ports.add(int(local[1]))
    return ports


# /proc 훑기 결과를 잠깐 들고 있는다. 화면이 0.8~2.5초마다 묻는데 그때마다
# 프로세스 수백 개의 링크를 읽을 일은 아니다.
_PROC_CACHE = {"at": 0.0, "keys": None}
_PROC_LOCK = threading.Lock()


def running_service_keys():
    """개발 서버 프로세스가 떠 있는 서비스 키 집합. /proc 가 없는 Windows 면 None.

    판정 규칙은 backend_run_ubuntu.sh 의 pids_in_dir 와 같아야 한다 — 셸이
    중지 대상을 고르는 규칙과 화면이 "떠 있다" 고 말하는 규칙이 갈리면 카드가
    거짓말을 한다. 서비스 표와 달리 이 규칙은 스크립트에서 읽어 올 수 없어
    어쩔 수 없이 같은 내용이 두 곳에 산다.

    서비스마다 훑지 않고 /proc 를 한 번만 돌면서 모든 디렉터리를 가른다.
    """
    if IS_WIN:
        return None
    now = time.monotonic()
    with _PROC_LOCK:
        if _PROC_CACHE["keys"] is not None and now - _PROC_CACHE["at"] < 1.0:
            return _PROC_CACHE["keys"]

    keys = set()
    try:
        pids = os.listdir("/proc")
    except OSError:
        pids = []
    for pid in pids:
        if not pid.isdigit():
            continue
        try:
            cwd = os.path.realpath(os.readlink(f"/proc/{pid}/cwd"))
        except OSError:
            continue                      # 남의 프로세스는 링크를 읽지 못한다
        key = SERVICE_DIRS.get(cwd)
        if not key or key in keys:
            continue
        try:
            with open(f"/proc/{pid}/cmdline", "rb") as f:
                cmd = f.read().replace(b"\0", b" ").decode("utf-8", "replace")
        except OSError:
            continue
        # 그 디렉터리에서 열어 둔 편집기나 셸까지 세면 안 된다.
        if "dotnet" in cmd or "bash -lc cd" in cmd:
            keys.add(key)

    with _PROC_LOCK:
        _PROC_CACHE.update(at=now, keys=keys)
    return keys


# 기동 쪽 작업. 중지한 뒤에 아무것도 없는 것은 넘어진 것이 아니라 꺼진 것이다.
START_ACTIONS = {"restart", "build", "all"}


def last_job_of(key, jobs):
    """그 서비스를 마지막으로 건드린 작업. 전체 작업(all·allstop)도 모든 서비스를 건드린다."""
    for j in reversed(jobs):
        if j["key"] == key or (j["key"] is None and j["action"] in ("all", "allstop")):
            return j
    return None


# 로그 끝에서 찾는 주차·실패 표시와 화면에 적을 까닭. 앞에 있는 것이 먼저 이긴다.
STALL_MARKS = (
    ("Waiting for a file to change before restarting", "앱이 죽고 watch 가 대기 중"),
    ("Unhandled exception", "처리되지 않은 예외로 끝남"),
    ("Exited with error code", "앱이 오류 코드로 끝남"),
    ("❌", "watch 가 실패를 알림"),
)

# 로그 꼬리 판정도 프로세스 훑기와 같은 수준으로만 다시 한다 — 화면이 0.8~2.5초마다 묻는다.
_STALL_CACHE = {}
_STALL_LOCK = threading.Lock()


def boot_stall_reason(key):
    """포트가 닫힌 채 프로세스만 있을 때, 그것이 주차인지 빌드 중인지. (까닭 또는 None)

    `dotnet watch` 는 앱이 죽어도 자신은 살아남아 파일 변경을 기다린다. 프로세스가
    있다는 것만으로는 기동 중과 갈리지 않아, 로그 끝에 남는 표시로 가른다.
    """
    now = time.monotonic()
    with _STALL_LOCK:
        hit = _STALL_CACHE.get(key)
        if hit and now - hit[0] < 1.0:
            return hit[1]

    reason = None
    try:
        path = LOG_DIR / f"{key}.log"
        size = path.stat().st_size
        with open(path, "rb") as f:
            f.seek(max(0, size - STALL_TAIL_BYTES))
            tail = f.read().decode("utf-8", errors="replace")
    except OSError:
        tail = ""                         # 로그가 없으면 가릴 재료도 없다
    for mark, why in STALL_MARKS:
        if mark in tail:
            reason = why
            break

    with _STALL_LOCK:
        _STALL_CACHE[key] = (now, reason)
    return reason


def service_state(svc, open_ports, procs, job):
    """카드 상태 — 포트 하나가 아니라 프로세스·포트·직전 작업으로 가른다. (상태, 기동 경과초, 까닭)

    재기동 작업은 `dotnet watch` 를 띄우기만 하고 끝나므로 작업이 "완료" 인 것과
    서버가 포트를 연 것은 다른 일이다. 그 사이(프로세스는 있고 포트는 닫힘)가
    기동 중이고, 기동 작업이 끝났는데 프로세스조차 없으면 넘어진 것이다.
    프로세스가 남아 있어도 로그가 주차를 말하면 그 역시 넘어진 것이다.
    """
    if svc["port"] in open_ports:
        return "up", None, None
    if procs is None:
        # Windows — /proc 가 없어 프로세스로는 가를 수 없고 포트만 보인다.
        # 재기동은 서비스를 띄우기만 하고 바로 끝나므로, 작업이 끝난 순간부터
        # 포트가 열리기까지 몇십 초가 빈다. 그 사이를 「꺼짐」이라 부르면
        # 재기동할 때마다 카드가 잠깐 꺼졌다 켜지는 것처럼 깜빡인다.
        # 기동 작업이 막 끝났다는 것만으로도 「기동 중」이라 말할 근거는 된다.
        sec = boot_seconds(job)
        if sec is not None and sec <= WIN_BOOT_GRACE_SEC:
            return "boot", sec, None
        failed = bool(job) and not job["running"] and (
            job["action"] in START_ACTIONS or job["exit"] not in (0, None))
        return ("fail" if failed else "down"), None, None
    if svc["key"] in procs:
        reason = boot_stall_reason(svc["key"])
        if reason:
            return "fail", None, reason
        return "boot", boot_seconds(job), None
    failed = bool(job) and not job["running"] and (
        job["action"] in START_ACTIONS or job["exit"] not in (0, None))
    return ("fail" if failed else "down"), None, None


def boot_seconds(job):
    """기동 작업이 끝난 뒤 흐른 초. 포트가 열리기까지 20~60초가 정상이라는 것을
    화면이 말해 줄 수 있게 센다. 제어판 밖에서 띄운 것은 셀 기준이 없어 None."""
    if not job or job["running"] or not job["finished"]:
        return None
    if job["action"] not in START_ACTIONS:
        return None
    return max(0, int(time.time() - job["finished"]))


def read_tail(path, pos):
    """서비스 로그 파일을 pos 바이트부터 읽는다. (내용, 다음 위치, 파일 있음)

    재기동하면 스크립트가 로그를 새로 쓰기 때문에(`>` 로 자른다) 파일이 줄어든다.
    그때는 pos 를 0 으로 되돌려야 한다 — 안 그러면 새 출력이 영영 안 보인다.
    """
    try:
        size = path.stat().st_size
    except OSError:
        return "", 0, False
    if pos > size:
        pos = 0
    if pos <= 0 and size > TAIL_BYTES:
        pos = size - TAIL_BYTES     # 처음 열 때 전체를 다 보내지 않는다
    if pos >= size:
        return "", size, True
    try:
        with open(path, "rb") as f:
            f.seek(pos)
            data = f.read(size - pos)
    except OSError:
        return "", pos, True
    return data.decode("utf-8", "replace"), size, True


# ---------------------------------------------------------------- 작업 실행

class Job:
    """명령 한 번 실행. 출력은 줄 단위로 모아 두고 프런트가 오프셋으로 받아 간다.

    보통은 backend_run_ubuntu.sh 를 부르지만(args 만 주면 된다), 소스 받기처럼
    스크립트 밖의 명령도 돈다 — 그때는 cmd 로 통째로 준다. 화면에 보여 줄 줄은
    shown 으로 따로 받는다. cmd 를 그대로 찍으면 bash -c 의 따옴표까지 나와
    읽기 어렵기 때문이다.
    """

    def __init__(self, jid, key, title, args, cmd=None, shown=None, action=None):
        self.id = jid
        self.key = key            # 대상 서비스. 전체 작업(all·allstop·pull)이면 None
        self.title = title
        # 기동이었는지 중지였는지. 카드가 "넘어짐" 과 "꺼짐" 을 가르는 데 쓴다.
        self.action = action
        self.args = args
        self.cmd = cmd or [str(SCRIPT), *args]
        self.shown = shown or f"{'' if IS_WIN else './'}{SCRIPT.name} {' '.join(args)}"
        self.lines = []
        self.running = True
        self.exit = None
        self.started = time.time()
        self.finished = None
        self._lock = threading.Lock()
        self._proc = None
        threading.Thread(target=self._run, daemon=True).start()

    def _add(self, text):
        with self._lock:
            self.lines.append(text)
            if len(self.lines) > MAX_LINES:
                del self.lines[: len(self.lines) - MAX_LINES]

    def _run(self):
        self._add(f"$ {self.shown}")
        env = os.environ.copy()
        # 서비스마다 터미널 창을 여는 대신 백그라운드로 띄우게 한다.
        # 제어판에서 열두 개를 만지는데 창이 열두 개 뜨면 화면을 덮는다.
        env["DEV_BACKGROUND"] = "1"
        if IS_WIN:
            # 작업마다 보이지 않는 콘솔을 따로 준다. dev.bat 이 띄운 서비스도
            # 그 콘솔을 물려받으므로 창이 하나도 뜨지 않는다.
            spawn = {"creationflags": subprocess.CREATE_NO_WINDOW
                                      | subprocess.CREATE_NEW_PROCESS_GROUP}
        else:
            # 작업도 제 세션에서 돌린다. 제어판을 손으로(setsid 없이) 띄운
            # 경우 터미널이 닫힐 때 날아가는 SIGHUP 이 빌드·기동 중인
            # 작업까지 덮치는 것을 막는다.
            spawn = {"start_new_session": True}
        try:
            self._proc = subprocess.Popen(
                self.cmd,
                cwd=str(ROOT),
                stdin=subprocess.DEVNULL,
                stdout=subprocess.PIPE,
                stderr=subprocess.STDOUT,
                text=True,
                encoding="utf-8",       # dev.bat 은 chcp 65001 로 돈다
                errors="replace",
                bufsize=1,
                env=env,
                **spawn,
            )
        except OSError as e:
            self._add(f"실행 실패: {e}")
            self.exit, self.finished, self.running = 127, time.time(), False
            return

        # 출력의 끝(EOF)이 아니라 프로세스가 끝나는 것을 기다린다. Windows 는
        # 상속 가능한 핸들을 손자에게 통째로 넘겨서, dev.bat 이 띄운 서비스와
        # MSBuild 노드가 이 파이프를 물고 있는 한 EOF 가 오지 않는다.
        pump = threading.Thread(target=self._pump, daemon=True)
        pump.start()
        self._proc.wait()
        pump.join(timeout=3)
        self.exit = self._proc.returncode
        self._add("")
        self._add("완료" if self.exit == 0 else f"실패 (종료 코드 {self.exit})")
        self.finished = time.time()
        self.running = False

    def _pump(self):
        for line in self._proc.stdout:
            self._add(line.rstrip("\n"))

    def snapshot(self, offset):
        with self._lock:
            return self.lines[offset:], len(self.lines)


class Runner:
    """작업을 서비스마다 따로 돌린다.

    예전에는 한 번에 하나만 돌렸다. 빌드가 겹치면 서로 느려지고 포트 경합이
    난다는 이유였는데, 그 대가로 auth 를 재기동하는 3 분 동안 화면 전체가
    잠겨 아무것도 못 눌렀다. 겹쳐서 곤란한 것은 사실 둘뿐이라 그것만 막는다.

      · 같은 서비스에 두 작업   — 한쪽이 방금 띄운 것을 다른 쪽이 죽인다
      · 전체 작업과 다른 작업   — all/allstop 은 모든 서비스를 건드린다

    포트는 서비스마다 다르므로 서로 다른 서비스끼리는 경합하지 않는다.
    빌드가 겹치는 문제는 backend_run_ubuntu.sh 의 flock 이 맡는다 — 함께 쓰는
    프로젝트(microservices/Common)를 두 빌드가 동시에 건드리지 못하게 한다.
    """

    def __init__(self):
        self.jobs = {}          # id -> Job (끝난 것도 로그를 보려고 남겨 둔다)
        self._seq = 0
        self._lock = threading.Lock()

    def _live(self):
        return [j for j in self.jobs.values() if j.running]

    def start(self, key, title, args, cmd=None, shown=None, action=None):
        with self._lock:
            live = self._live()
            glob = next((j for j in live if j.key is None), None)
            if glob:
                return None, f"'{glob.title}' 작업이 끝나야 합니다. 전체 작업 중에는 다른 작업을 받지 않습니다."
            if key is None:
                if live:
                    names = ", ".join(j.title for j in live)
                    return None, f"실행 중인 작업이 있습니다: {names}"
            else:
                same = next((j for j in live if j.key == key), None)
                if same:
                    return None, f"'{same.title}' 작업이 아직 실행 중입니다."

            self._seq += 1
            jid = str(self._seq)
            job = Job(jid, key, title, args, cmd, shown, action)
            self.jobs[jid] = job

            # 끝난 작업이 쌓이지 않게 오래된 것부터 버린다.
            done = sorted((j for j in self.jobs.values() if not j.running),
                          key=lambda j: int(j.id))
            for old in done[:max(0, len(self.jobs) - MAX_JOBS)]:
                self.jobs.pop(old.id, None)
            return job, None

    def state(self):
        with self._lock:
            jobs = sorted(self.jobs.values(), key=lambda j: int(j.id))
        return [{"id": j.id, "key": j.key, "title": j.title, "action": j.action,
                 "running": j.running, "exit": j.exit,
                 "started": j.started, "finished": j.finished} for j in jobs]

    def get(self, jid):
        return self.jobs.get(jid)


RUNNER = Runner()
SERVICES = load_services()
BY_KEY = {s["key"]: s for s in SERVICES}
# 서비스 디렉터리 → 키. /proc/<pid>/cwd 도 링크를 푼 값이라 이쪽도 realpath 로 맞춘다.
SERVICE_DIRS = {str((ROOT / s["path"]).resolve()): s["key"] for s in SERVICES}
APPS = load_apps()
APP_KEYS = {a["key"] for a in APPS}
APP_HELP = {a["key"]: app_help(a) for a in APPS}
# 앱과 서비스의 도움말을 한 표로 합친다 — 화면은 카드 종류를 가리지 않고 키로만 찾는다.
HELP = {**APP_HELP, **service_help()}
OFFLINE_HELP = offline_help()
MODULES = load_modules()
# MFE 를 품는 서비스. SERVER_NAME 으로 찾는다 — 경로나 순서보다 덜 흔들린다.
MODULE_HOST = next((s["key"] for s in SERVICES if s["name"] == "PORTAL_SHELL"), None)


# ---------------------------------------------------------------- HTTP

PAGE = """<!doctype html>
<html lang="ko"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>JSini 개발 서버 제어판</title>
<style>
:root{--bg:#f6f7f9;--card:#fff;--fg:#1a1d21;--muted:#6b7280;--line:#e3e6ea;--subtle:#fafbfc;
      --up:#17974e;--upline:#9cd9b6;--down:#c2c7cd;--work:#c98a17;--workline:#e8c98a;
      --fail:#d9534f;--failline:#ecb3b1;
      --btn:#fff;--btnline:#cfd4da;--accent:#1f6feb;--logbg:#0f1216;--logfg:#d7dde4;
      --sbtrack:#eef0f3;--sbthumb:#c3c9d0;}
/* 어두운 쪽 값. 아무것도 고르지 않았으면 시스템 설정을 따르고(앞),
   머리글의 ☀/☾ 로 고르면 그때부터 data-theme 이 이긴다(뒤). 값은 같다. */
@media (prefers-color-scheme:dark){:root:not([data-theme=light]){
      --bg:#14171a;--card:#1c2025;--fg:#e6e9ed;--muted:#9aa4b0;--line:#2b3138;--subtle:#181c21;
      --up:#4ec98a;--upline:#2f6446;--down:#4a525b;--work:#e0a83c;--workline:#6b5324;
      --fail:#f0736f;--failline:#6e2f2d;
      --btn:#252a31;--btnline:#3a424b;--accent:#589bff;--logbg:#0b0e11;--logfg:#cfd6dd;
      --sbtrack:#1a1e23;--sbthumb:#39424c;}}
:root[data-theme=dark]{
      --bg:#14171a;--card:#1c2025;--fg:#e6e9ed;--muted:#9aa4b0;--line:#2b3138;--subtle:#181c21;
      --up:#4ec98a;--upline:#2f6446;--down:#4a525b;--work:#e0a83c;--workline:#6b5324;
      --fail:#f0736f;--failline:#6e2f2d;
      --btn:#252a31;--btnline:#3a424b;--accent:#589bff;--logbg:#0b0e11;--logfg:#cfd6dd;
      --sbtrack:#1a1e23;--sbthumb:#39424c;}
*{box-sizing:border-box}

/* 스크롤 막대 — 3px 가는 띠. 바탕과 손잡이 색이 테마를 따라간다.
   크롬·사파리는 ::-webkit-* 로 폭을 px 로 줄 수 있고, 파이어폭스는 못 주므로
   scrollbar-width:thin 으로 만족한다. 둘을 같이 쓰면 안 된다 —
   크롬은 scrollbar-width 가 있으면 ::-webkit-* 를 통째로 버리고 제 기본 폭(10px)을
   쓴다. 그래서 표준 속성은 ::-webkit-scrollbar 를 모르는 쪽에만 준다. */
@supports not selector(::-webkit-scrollbar){
  *{scrollbar-width:thin;scrollbar-color:var(--sbthumb) var(--sbtrack)}}
::-webkit-scrollbar{width:3px;height:3px}
::-webkit-scrollbar-track{background:var(--sbtrack)}
::-webkit-scrollbar-thumb{background:var(--sbthumb);border-radius:3px}
::-webkit-scrollbar-thumb:hover{background:var(--muted)}
::-webkit-scrollbar-corner{background:var(--sbtrack)}
body{margin:0;padding:16px 18px 18px;background:var(--bg);color:var(--fg);
     font:14px/1.5 system-ui,-apple-system,"Noto Sans KR",sans-serif;
     height:100vh;overflow:hidden;display:flex;flex-direction:column}
/* 폭을 묶지 않는다 — 넓은 화면에서는 카드가 한 줄에 더 많이 들어가고
   로그 칸도 그만큼 넓어진다. */
.wrap{max-width:none;margin:0;flex:1;min-height:0;display:flex;flex-direction:column}

/* 두 칸 — 카드는 왼쪽, 로그는 오른쪽. 화면 높이를 나눠 쓰기 때문에 카드가
   많아져도 로그는 늘 같은 자리에 있고, 굴리는 것은 카드 칸 안쪽뿐이다.
   예전처럼 로그가 카드 아래에 있으면 서비스를 재기동할 때마다 맨 아래까지
   내려가야 출력이 보였다. */
.cols{flex:1;min-height:0;display:grid;gap:16px;
      grid-template-columns:minmax(0,1fr) minmax(380px,34%)}
.cols>.left{min-width:0;min-height:0;overflow:auto;padding-right:3px}
.cols>.right{min-width:0;min-height:0;display:flex;flex-direction:column}

/* 머리글 — 제목·요약·전체 버튼을 한 줄에 둬서 세로 공간을 아낀다. */
header{display:flex;align-items:baseline;gap:12px;flex-wrap:wrap;margin-bottom:4px}
h1{font-size:17px;margin:0}
header .sum{color:var(--muted);font-size:13px}
header .grow{flex:1}
.hint{color:var(--muted);font-size:12px;margin-bottom:14px}

h2{font-size:12px;margin:0 0 8px;color:var(--muted);font-weight:600;letter-spacing:.06em;
   text-transform:uppercase}
h2 .count{font-weight:400;text-transform:none;letter-spacing:0;margin-left:6px}
section{margin-bottom:16px}
/* 마지막 묶음의 아래 여백은 뺀다 — 왼쪽 칸이 그만큼만 넘쳐서 쓸데없는
   스크롤 막대가 생긴다. */
.cols>.left>section:last-child{margin-bottom:0}

/* 카드 격자 — 13개가 한 화면에 들어오도록 폭을 좁게 잡는다. 칸 수는 고정하지
   않고 들어가는 만큼 채운다. 최소 폭은 이름·포트 한 줄과 단추 셋이 들어갈
   만큼인 190px 으로, 1280px 화면에서도 왼쪽 칸에 넉 줄씩 들어간다. */
.grid{display:grid;gap:9px;grid-template-columns:repeat(auto-fill,minmax(190px,1fr))}
.svc{background:var(--card);border:1px solid var(--line);border-radius:9px;padding:10px 11px 9px}
.svc.on{border-color:var(--upline)}
.svc.work{border-color:var(--workline)}
.svc.fail{border-color:var(--failline)}
.svc .top{display:flex;align-items:center;gap:7px}
.dot{width:8px;height:8px;border-radius:99px;background:var(--down);flex:none}
.svc.on .dot{background:var(--up)}
.svc.work .dot{background:var(--work);animation:pulse 1.1s ease-in-out infinite}
.svc.fail .dot{background:var(--fail)}
@keyframes pulse{50%{opacity:.25}}
.svc .name{font-family:ui-monospace,monospace;font-weight:600;font-size:13px}
.svc .port{margin-left:auto;font-family:ui-monospace,monospace;font-size:12px;color:var(--muted)}
.svc .label{color:var(--muted);font-size:12px;margin:2px 0 4px;
            white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
/* 상태 글자. 점·테두리 색만으로는 꺼짐·기동 중·넘어짐이 가려지지 않는다.
   표시이름은 그 뒤에 흐리게 붙이고, 자리가 모자라면 그쪽부터 잘린다. */
.svc.work .label{color:var(--work)}
.svc .stat{font-weight:600;color:var(--muted)}
.svc .nm{color:var(--muted)}
.svc.on .stat{color:var(--up)}
.svc.work .stat{color:var(--work)}
.svc.fail .stat{color:var(--fail)}
/* 프론트 카드의 "브라우저로 열기". 모양은 .ico 를 그대로 쓰고, 이름·포트 줄
   끝에 붙으므로 조금 작게 둔다. 꺼져 있으면 누를 수 없다(.off) —
   안 뜬 주소를 열면 빈 오류 탭만 남는다. */
.svc .open{width:22px;height:22px;font-size:13px;margin-left:4px}
.svc .btns{display:flex;gap:2px;margin-left:-5px}

button{font:inherit;padding:5px 11px;border:1px solid var(--btnline);background:var(--btn);
       color:var(--fg);border-radius:6px;cursor:pointer}
button:hover:not(:disabled){border-color:var(--accent);color:var(--accent)}
button:disabled{opacity:.42;cursor:not-allowed}
.danger:hover:not(:disabled){border-color:#d9534f;color:#d9534f}

/* 아이콘 단추 — 글자 대신 기호 하나만 둔다. 무엇을 하는 단추인지는 title 이
   말해 주고, 되돌릴 수 없는 전체 작업은 누른 뒤 확인 창이 다시 한번 말해 준다.
   기호는 일부러 흔한 것만 골랐다(⟳ ■ ☰ ↗) — 이모지나 최신 기호는 글꼴에
   따라 네모(두부)로 나온다.

   평소에는 테두리도 바탕도 없이 기호만 두고, 마우스를 올렸을 때만 단추 모양이
   나온다. 카드 열셋에 단추 마흔 개가 늘 상자로 깔려 있으면 정작 봐야 할 것
   — 서비스 이름과 켜짐/꺼짐 점 — 이 묻힌다.

   크기는 머리글의 전체 단추와 카드 단추가 같다. 기호 하나가 들어갈 만큼만 잡아,
   글자 단추였을 때처럼 카드 폭을 삼등분해 늘어나지 않는다. */
.ico{display:inline-flex;align-items:center;justify-content:center;flex:none;
     width:28px;height:28px;padding:0;font-size:16px;line-height:1;
     border:1px solid transparent;background:none;color:var(--muted);
     border-radius:7px;cursor:pointer;text-decoration:none;
     font-family:"DejaVu Sans","Noto Sans Symbols2",system-ui,sans-serif;
     transition:background .12s,border-color .12s,color .12s}
.ico:hover:not(:disabled):not(.off){border-color:var(--btnline);background:var(--btn);
                                    color:var(--accent)}
.ico:disabled{opacity:.28;cursor:not-allowed}
.ico.danger:hover:not(:disabled){border-color:#d9534f;background:var(--btn);color:#d9534f}
.ico.off{opacity:.28;pointer-events:none}

/* MFE 는 셸 카드 옆이 아니라 아래 띠로 뺀다. 카드 안에 넣으면 그 카드만
   길어져서 격자가 어긋난다. */
.mfe{margin-top:9px;background:var(--subtle);border:1px solid var(--line);
     border-radius:9px;padding:9px 11px 6px}
.mfe-note{color:var(--muted);font-size:12px;margin-bottom:7px}
.chip{display:inline-block;border:1px solid var(--line);border-radius:6px;
      padding:2px 8px;margin:0 5px 5px 0;font-size:12px;background:var(--card)}
.chip code{color:var(--muted);font-family:ui-monospace,monospace;margin-left:5px}

/* 플레이어 카드의 ? 가 펼치는 명령 칸. 로그(☰)처럼 오른쪽 칸을 빼앗지 않고
   카드 바로 아래에 펼친다 — 명령을 보면서 같은 카드의 단추를 누르게 된다.
   폴링이 다시 그리는 자리 밖(#apphelp)에 두어, 글자를 끌어 고르는 동안
   선택이 풀리지 않는다. */
#apphelp{margin-top:9px}
#apphelp[hidden]{display:none}
.help-top{display:flex;align-items:baseline;gap:8px;margin-bottom:8px}
.help-top b{font-size:12px;font-weight:600}
.help-top .x{margin-left:auto;cursor:pointer;color:var(--muted);font-size:14px;line-height:1}
.cmd{display:flex;align-items:center;gap:8px;margin-bottom:5px}
.cmd .t{flex:none;width:92px;color:var(--muted);font-size:12px;text-align:right}
/* 한 번 눌러도 명령 한 줄이 통째로 잡히게 둔다 — 복사 단추를 안 쓰는 사람도 있다. */
.cmd code{flex:1;min-width:0;background:var(--card);border:1px solid var(--line);
          border-radius:6px;padding:4px 8px;font:12px/1.5 ui-monospace,monospace;
          user-select:all;overflow-x:auto;white-space:pre}
.cmd .copy{flex:none;padding:3px 9px;font-size:12px}
.help-notes{margin:9px 0 0;padding-left:17px;color:var(--muted);font-size:12px}
.help-notes li{margin-top:4px}

/* 제어판 서버가 꺼졌을 때 맨 위에 까는 띠. 머리글보다도 위에 둔다 —
   아래에 보이는 숫자가 전부 멈춘 것이라, 그것들보다 먼저 읽혀야 한다. */
#offline{border:1px solid var(--fail);border-left-width:4px;border-radius:9px;
         background:var(--card);padding:11px 13px 10px;margin-bottom:14px;flex:none}
#offline[hidden]{display:none}
.off-top{display:flex;align-items:baseline;gap:9px;flex-wrap:wrap}
.off-top b{color:var(--fail);font-size:15px}
.off-dot{width:9px;height:9px;border-radius:99px;background:var(--fail);flex:none;
         align-self:center;animation:pulse 1.1s ease-in-out infinite}
.off-why{color:var(--muted);font-size:12px}
.off-stale{color:var(--muted);font-size:12px;margin:4px 0 9px}

/* 꺼진 동안 보이는 카드와 로그는 "지금"이 아니라 마지막으로 받은 그림이다.
   흐리게 깔아 눈으로 가르고, 단추는 JS 가 따로 막는다 — 칸 전체에
   pointer-events 를 끊으면 로그를 굴려 읽지도 못한다. */
body.stale .grid,body.stale #pull,body.stale #allstop,body.stale #all{
  opacity:.4;filter:grayscale(.9)}
body.stale .cols>.right,body.stale .mfe{opacity:.55}

details{border:1px solid var(--line);border-radius:9px;background:var(--card);overflow:hidden}
/* 펼쳤을 때만 남은 높이를 다 가져간다. 접었으면 제목 줄만큼만 차지한다 —
   안 그러면 빈 상자가 오른쪽 칸을 통째로 덮는다. */
#logbox{display:flex;flex-direction:column;min-height:0;flex:1}
#logbox:not([open]){flex:0 0 auto}
/* 크롬은 details 안쪽을 ::details-content 라는 익명 상자로 한 번 더 감싼다.
   그래서 #log 에 준 flex:1 이 details 에 닿지 않고 로그 칸이 두 줄로 쪼그라든다.
   그 상자에도 똑같이 걸어 줘야 남은 높이를 물려받는다. 이 가짜 선택자가 없는
   브라우저(파이어폭스·사파리)는 감싸는 상자 자체가 없어 규칙 없이도 맞는다. */
#logbox::details-content{display:flex;flex-direction:column;min-height:0;flex:1}
summary{cursor:pointer;padding:8px 12px;font-size:13px;color:var(--muted);user-select:none}
summary::marker{color:var(--muted)}

/* 로그 탭 — 작업이 여럿 동시에 돌므로 어느 것을 보는지 고를 수 있어야 한다. */
.tabs{display:flex;gap:6px;flex-wrap:wrap;padding:0 10px 9px;border-bottom:1px solid var(--line)}
.tabs:empty{display:none}
.tab{border:1px solid var(--btnline);background:var(--btn);color:var(--fg);border-radius:6px;
     padding:3px 9px;font-size:12px;cursor:pointer;display:flex;align-items:center;gap:6px}
.tab.sel{border-color:var(--accent);color:var(--accent)}
.tab .st{width:7px;height:7px;border-radius:99px;background:var(--down);flex:none}
.tab.run .st{background:var(--work);animation:pulse 1.1s ease-in-out infinite}
.tab.fail .st{background:var(--fail)}
.tab.done .st{background:var(--up)}
.tab.off .st{background:var(--down)}
.tab .x{color:var(--muted);font-size:13px;line-height:1}
#log{background:var(--logbg);color:var(--logfg);padding:12px;
     font:12px/1.5 ui-monospace,monospace;white-space:pre-wrap;word-break:break-all;
     flex:1;min-height:0;overflow:auto}
@supports not selector(::-webkit-scrollbar){#log{scrollbar-color:#39424c #0b0e11}}
#log::-webkit-scrollbar-track{background:#0b0e11}
#log::-webkit-scrollbar-thumb{background:#39424c}
#log:empty::before{content:"작업을 실행하면 출력이 여기에 표시됩니다.";color:var(--muted)}

/* 좁은 화면에서는 두 칸을 나란히 둘 자리가 없다. 위아래로 포개고 높이 고정도
   푼다 — 칸 안쪽을 따로 굴리는 것은 넓은 화면에서나 쓸모가 있다. */
@media (max-width:1000px){
  body{height:auto;overflow:visible;display:block;padding:16px 14px 20px}
  .wrap{display:block}
  .cols{display:block}
  .cols>.left{overflow:visible;padding-right:0}
  .cols>.right{display:block;margin-top:16px}
  #logbox{display:block}
  #logbox::details-content{display:block;flex:none}
  #log{height:260px;flex:none}
}
</style>
<script>try{var t=localStorage.getItem("devui-theme");
  if(t==="dark"||t==="light")document.documentElement.dataset.theme=t}catch(e){}</script>
</head><body><div class="wrap">

<div id="offline" hidden>
  <div class="off-top"><span class="off-dot"></span>
    <b id="off-head">제어판 서버가 꺼져 있습니다</b>
    <span class="off-why" id="off-why"></span></div>
  <div class="off-stale" id="off-stale"></div>
  <div id="off-cmds"></div>
  <ul class="help-notes" id="off-notes"></ul>
</div>

<header>
  <h1>JSini 개발 서버 제어판</h1>
  <span class="sum" id="summary">…</span>
  <span class="grow"></span>
  <button id="theme" class="ico" title="밝기" aria-label="밝기 전환">◐</button>
  <button id="pull" class="ico" title="git pull — 소스 받기"
          aria-label="소스 받기">↓</button>
  <button id="allstop" class="ico danger" title="전체 중지" aria-label="전체 중지">■</button>
  <button id="all" class="ico" title="전체 재기동" aria-label="전체 재기동">⟳</button>
</header>
<div class="hint">__SCRIPT__ 를 그대로 호출합니다.
  <b>⟳</b> 재기동 · <b>■</b> 중지 · <b>☰</b> 로그 · <b>↗</b> 브라우저로 열기 ·
  <b>↓</b> 소스 받기(git pull) · <b>⚙</b> 빌드 후 실행(플레이어) ·
  <b>?</b> 손으로 빌드·실행하는 명령(플레이어) — 단추에 마우스를 올리면 무엇인지 나옵니다.
  서비스는 터미널 창 없이 백그라운드로 뜨고, 서비스마다 작업이 따로 돌기 때문에
  하나를 재기동하는 동안에도 다른 것을 만질 수 있습니다.</div>

<div class="cols">
  <div class="left">
    <section id="sec-back"></section>
    <section id="sec-front"></section>
    <section id="sec-app"></section>
    <div id="apphelp" class="mfe" hidden></div>
  </div>
  <div class="right">
    <details id="logbox" open><summary>로그</summary>
      <div class="tabs" id="tabs"></div>
      <div id="log"></div>
    </details>
  </div>
</div>

</div><script>
// view: 지금 보고 있는 로그. {kind:"job",id} 또는 {kind:"svc",key}
let view = null, pos = 0, jobs = [], services = [], apps = [], svcTabs = [], globalBusy = false;
const logEl = document.getElementById("log");
const logBox = document.getElementById("logbox");
const tabsEl = document.getElementById("tabs");
const esc = s => String(s).replace(/[&<>"]/g, c => ({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;"}[c]));
const sleep = ms => new Promise(r => setTimeout(r, ms));
const viewKey = v => v ? v.kind + ":" + (v.id || v.key) : "";

const BOOT_SLOW_SEC = __BOOT_SLOW__;

// 제어판 서버가 꺼진 것을 알리는 자리.
//
// 한 번 어긋났다고 떠들지 않는다 — 폴링 한 바퀴가 튄 것과 서버가 죽은 것은
// 다르다. 연속 두 번(≈5초) 어긋나면 그때 띄운다. 세 번까지 기다리면 "눌러도
// 아무 일이 없는" 시간이 7초를 넘어 늦다.
//
// 답이 없는 것도 실패로 센다. 꺼진 포트는 바로 거절당하지만, 프로세스가 살아
// 멈춘 경우에는 fetch 가 몇십 초를 매달린 채 실패로도 안 떨어진다.
const FAIL_LIMIT = 2;
const STATE_TIMEOUT = 4000;
const OFFLINE_HELP = __OFFLINE_HELP__;
const TITLE = document.title;
const offEl = document.getElementById("offline");
let failCount = 0, lastOk = null, offline = false;

// 서버가 죽은 것과 응답이 이상한 것을 가른다 — 고칠 자리가 다르다.
// 전자는 다시 띄우는 것이고, 후자는 떠 있는 제어판의 로그를 보는 것이다.
function failInfo(e) {
  if (e && e.name === "AbortError")
    return {head: "제어판 서버가 응답하지 않습니다",
            why: `${STATE_TIMEOUT / 1000}초 안에 답이 없습니다 — 꺼졌거나 멈춰 있습니다.`};
  if (e && e.status)
    return {head: "제어판 서버가 제대로 답하지 않습니다",
            why: `${e.path} 가 ${e.status} 를 돌려줍니다 — 서버는 떠 있고 그 안에서 깨졌습니다.`};
  return {head: "제어판 서버가 꺼져 있습니다",
          why: `${location.host} 에 연결하지 못했습니다.`};
}

function ago(ms) {
  const s = Math.round(ms / 1000);
  if (s < 60) return `${s}초 전`;
  if (s < 3600) return `${Math.floor(s / 60)}분 ${s % 60}초 전`;
  return `${Math.floor(s / 3600)}시간 ${Math.floor(s % 3600 / 60)}분 전`;
}

// 꺼진 동안에는 카드를 다시 그리지 못하므로, 거기 붙은 단추를 직접 잠근다.
// 돌아오면 폴링이 카드를 통째로 다시 그려 제자리로 간다.
function lockButtons(lock) {
  document.querySelectorAll(".wrap button[data-a]").forEach(b => { b.disabled = lock; });
  ["pull", "allstop", "all"].forEach(id => { document.getElementById(id).disabled = lock; });
}

function goDown(e, now) {
  if (!offline && ++failCount < FAIL_LIMIT && !now) return;
  const info = failInfo(e);
  document.getElementById("off-head").textContent = info.head;
  document.getElementById("off-why").textContent = info.why;
  document.getElementById("off-stale").textContent = lastOk
    ? `마지막으로 상태를 받은 때 ${new Date(lastOk).toLocaleTimeString()} `
      + `(${ago(Date.now() - lastOk)}) — 아래 카드와 로그는 그때 그림입니다.`
    : "아직 한 번도 상태를 받지 못했습니다.";
  if (offline) return;
  offline = true;
  offEl.hidden = false;
  document.body.classList.add("stale");
  document.title = "⚠ " + TITLE;
  lockButtons(true);
}

function goUp() {
  failCount = 0; lastOk = Date.now();
  if (!offline) return;
  offline = false;
  offEl.hidden = true;
  document.body.classList.remove("stale");
  document.title = TITLE;
  lockButtons(false);          // 카드는 이어지는 그리기가 제 상태대로 되잡는다
}

document.getElementById("off-cmds").innerHTML = OFFLINE_HELP.cmds.map(
  c => `<div class="cmd"><span class="t">${esc(c.t)}</span><code>${esc(c.c)}</code>
    <button class="copy" data-copy="${esc(c.c)}" title="클립보드에 복사">복사</button></div>`).join("");
document.getElementById("off-notes").innerHTML =
  OFFLINE_HELP.notes.map(n => `<li>${esc(n)}</li>`).join("");

// 카드에 적을 상태. 서버가 프로세스·포트·직전 작업으로 가른 state 를 그대로 쓰고,
// 작업이 돌고 있는 동안만 그 위에 "작업 중" 을 덮는다.
//
// 로그에 주차 표시가 없어도 기동 중이 영영 가면 안 되므로, 오래 끌면 상태는 boot 인
// 채로 색만 빨갛게 바꾼다 — 넘어졌다고 단정할 근거는 아직 없다.
function stateOf(s) {
  if (s.busy) return {cls: "work", text: s.jobTitle || "작업 중…",
                      why: "이 서비스에 작업이 돌고 있습니다"};
  if (s.state === "boot") {
    const slow = s.bootSec != null && s.bootSec >= BOOT_SLOW_SEC;
    return {cls: slow ? "fail" : "work",
            text: "기동 중…" + (s.bootSec != null ? ` ${s.bootSec}초` : "")
                  + (slow ? " · 너무 오래 걸립니다" : ""),
            why: `프로세스는 떴지만 아직 포트가 열리지 않았습니다 (${s.port}) — `
                 + (slow ? `${BOOT_SLOW_SEC}초가 넘었습니다. ☰ 로그에서 까닭을 보세요`
                         : "보통 20~60초 걸립니다")};
  }
  if (s.state === "fail")
    return {cls: "fail", text: "넘어짐", hint: s.failWhy || "☰ 로그를 보세요",
            why: (s.failWhy ? `${s.failWhy} (${s.port})`
                            : `기동했지만 프로세스도 포트도 없습니다 (${s.port})`)
                 + " — ☰ 로그에서 까닭을 보세요"};
  if (s.state === "up" || (s.state === undefined && s.up))
    return {cls: "on", text: "실행 중", why: s.port ? `포트가 열려 있습니다 (${s.port})` : ""};
  return {cls: "", text: "꺼짐", down: true, why: "프로세스도 포트도 없습니다"};
}

function card(s) {
  const busy = s.busy || globalBusy;
  const st = stateOf(s);
  // 화면이 있는 것(프론트)만 열기 아이콘을 준다. 백엔드는 열어 봐야 API 라
  // 볼 것이 없고, 아이콘이 있으면 눌러 보게 된다.
  const open = s.url
    ? `<a class="ico open ${s.up ? "" : "off"}" href="${esc(s.url)}" target="_blank" rel="noopener"
         aria-label="브라우저로 열기"
         title="${s.up ? esc(s.url) + " 를 새 탭에서 엽니다" : "기동한 뒤에 열 수 있습니다"}">↗</a>`
    : "";
  return `<div class="svc ${st.cls}">
    <div class="top"><span class="dot"></span>
      <span class="name">${esc(s.key)}</span><span class="port">${s.port}</span>${open}</div>
    <div class="label" title="${esc(s.label)} — ${esc(st.why)}"><span class="stat">${esc(st.text)}</span>
      <span class="nm">${esc(st.hint || s.label)}</span></div>
    <div class="btns">
      <button class="ico" data-a="restart" data-s="${esc(s.key)}" ${busy ? "disabled" : ""}
              title="${esc(s.key)} 재기동" aria-label="재기동">⟳</button>
      <button class="ico" data-a="stop" data-s="${esc(s.key)}"
              ${busy || st.down ? "disabled" : ""}
              title="${esc(s.key)} 중지" aria-label="중지">■</button>
      <button class="ico" data-a="log" data-s="${esc(s.key)}"
              title="${esc(s.key)} 로그 보기" aria-label="로그 보기">☰</button>
      ${HELP[s.key] ? `<button class="ico" data-a="help" data-s="${esc(s.key)}"
              title="${esc(s.key)} 여는 법 보기" aria-label="여는 법 보기">?</button>` : ""}
    </div></div>`;
}

// 앱 카드(플레이어). 포트 자리에 다음에 띄울 빌드를 적는다.
// ⟳ 는 이미 빌드된 것을 띄우고 ⚙ 는 소스를 다시 빌드한 뒤 띄운다.
function appCard(a) {
  const busy = a.busy || globalBusy;
  const cls = a.busy ? "work" : (a.up ? "on" : "");
  const label = a.busy ? (a.jobTitle || "작업 중…") : a.label;
  const exe = a.exe ? `${a.exe.kind} · ${a.exe.built}` : "빌드 없음";
  const k = esc(a.key);
  return `<div class="svc ${cls}">
    <div class="top"><span class="dot"></span>
      <span class="name">${k}</span><span class="port" style="white-space:nowrap;font-size:11px" title="다음에 띄울 빌드">${esc(exe)}</span></div>
    <div class="label" title="${esc(label)}">${esc(label)}</div>
    <div class="btns">
      <button class="ico" data-a="restart" data-s="${k}" ${busy ? "disabled" : ""}
              title="${k} 실행 — 빌드된 것을 띄웁니다 (떠 있으면 닫고 다시)" aria-label="실행">⟳</button>
      <button class="ico" data-a="build" data-s="${k}" ${busy ? "disabled" : ""}
              title="${k} 빌드 후 실행 — __APP_BUILD__ (몇 분 걸립니다)"
              aria-label="빌드 후 실행">⚙</button>
      <button class="ico" data-a="stop" data-s="${k}" ${busy || !a.up ? "disabled" : ""}
              title="${k} 종료" aria-label="종료">■</button>
      <button class="ico" data-a="log" data-s="${k}"
              title="${k} 콘솔 출력 보기" aria-label="로그 보기">☰</button>
      <button class="ico" data-a="help" data-s="${k}"
              title="${k} 를 손으로 빌드하고 띄우는 명령 보기" aria-label="명령 보기">?</button>
    </div></div>`;
}

function appSection(el, list) {
  if (!list.length) { el.innerHTML = ""; return; }
  const n = list.filter(a => a.up).length;
  el.innerHTML = `<h2>플레이어 · 데스크톱 앱<span class="count">${n}/${list.length} 실행 중</span></h2>
    <div class="grid">${list.map(appCard).join("")}</div>
    <div class="mfe"><div class="mfe-note" style="margin-bottom:3px">창이 화면에 뜨고 콘솔 출력만 로그(☰)로 받습니다.
      전체 재기동·전체 중지에는 들지 않습니다.</div></div>`;
}

// 앱 카드의 ? — 손으로 빌드하고 띄우는 명령. 서버가 제 플랫폼 것만 담아 보낸다.
const HELP = __HELP__;
const helpEl = document.getElementById("apphelp");
let helpKey = null;

function toggleHelp(key) {
  const h = HELP[key];
  if (!h) return;
  if (helpKey === key) { helpKey = null; helpEl.hidden = true; return; }
  helpKey = key;
  const rows = h.cmds.map(c => `<div class="cmd"><span class="t">${esc(c.t)}</span>
    <code>${esc(c.c)}</code>
    <button class="copy" data-copy="${esc(c.c)}" title="클립보드에 복사">복사</button></div>`).join("");
  const notes = h.notes.map(n => `<li>${esc(n)}</li>`).join("");
  helpEl.innerHTML = `<div class="help-top"><b>${esc(h.title)}</b>
      <span class="mfe-note" style="margin:0">${esc(h.sub || "제어판 단추도 아래 스크립트를 그대로 부릅니다.")}</span>
      <span class="x" data-helpclose="1" title="닫기">×</span></div>
    ${rows}<ul class="help-notes">${notes}</ul>`;
  helpEl.hidden = false;
}

async function copyCmd(btn) {
  const text = btn.dataset.copy;
  let ok = true;
  try {
    await navigator.clipboard.writeText(text);
  } catch (e) {
    // 클립보드를 막아 둔 브라우저 — 명령 줄을 통째로 골라 두어 손으로 복사하게 한다.
    const code = btn.parentElement.querySelector("code");
    const sel = getSelection();
    sel.removeAllRanges();
    const r = document.createRange();
    r.selectNodeContents(code);
    sel.addRange(r);
    ok = false;
  }
  btn.textContent = ok ? "복사됨" : "골랐습니다";
  setTimeout(() => { btn.textContent = "복사"; }, 1400);
}

// MFE 는 셸과 같은 프로세스에 실려 있다. 버튼을 주면 개별 기동이 되는 것처럼
// 보이므로 정보로만 보여 준다.
function mfeStrip(mods) {
  const chips = mods.map(m =>
    `<span class="chip">${esc(m.label || m.key)}<code>${esc(m.route)}</code></span>`).join("");
  return `<div class="mfe">
    <div class="mfe-note">이 프로세스 안에 함께 실린 업무 MFE ${mods.length}개 —
      빌드 시점 합성이라 별도 포트도 프로세스도 없고, 개별 기동·중지가 되지 않습니다.</div>
    <div>${chips}</div></div>`;
}

// 실행 중 셈 뒤에 기동 중·넘어짐을 덧붙인다. 포트가 안 열린 것들이 왜 안 열렸는지가
// 묶음 머리글에서부터 갈려야 아래 카드를 찾아볼 마음이 생긴다.
function countText(list) {
  const n = list.filter(s => s.up).length;
  const boot = list.filter(s => !s.busy && s.state === "boot").length;
  const fail = list.filter(s => !s.busy && s.state === "fail").length;
  return `${n}/${list.length} 실행 중` + (boot ? ` · 기동 중 ${boot}` : "")
                                       + (fail ? ` · 넘어짐 ${fail}` : "");
}

function section(el, title, list, strip) {
  el.innerHTML = `<h2>${title}<span class="count">${countText(list)}</span></h2>
    <div class="grid">${list.map(card).join("")}</div>${strip || ""}`;
}

// 탭의 점이 뜻하는 것.
//
// 재기동 작업은 `dotnet watch` 를 띄우기만 하고 끝나므로 "작업 완료" 와 "서비스가
// 떴다" 는 다른 말이다. 그래서 작업이 끝난 뒤의 점은 작업의 성패가 아니라
// **카드와 똑같은 상태**로 판정한다 — 같은 화면에서 둘이 다른 말을 하면 안 된다.
// 작업 자체의 성패는 실패했을 때(빨강)만 남긴다.
function tabState(key, job) {
  if (job && job.running) return {cls: "run", why: "작업 중"};
  if (job && job.exit !== 0) return {cls: "fail", why: `작업 실패 (종료 코드 ${job.exit})`};
  if (!key) return {cls: "done", why: "작업 완료"};       // all·allstop 은 한 서비스가 아니다
  const s = services.find(x => x.key === key) || apps.find(x => x.key === key);
  if (!s) return {cls: "", why: ""};
  const st = stateOf(s);
  const TAB = {on: "done", work: "run", fail: "fail", "": "off"};
  return {cls: TAB[st.cls], why: `${key} — ${st.text}`};
}

function renderTabs() {
  // 작업 탭은 최근 것이 앞에 오도록 뒤집어 놓는다. 끝난 작업도 로그를 볼 수 있게 남긴다.
  const jt = jobs.slice().reverse().slice(0, 8).map(j => {
    const st = tabState(j.key, j);
    const sel = view && view.kind === "job" && view.id === j.id ? "sel" : "";
    return `<button class="tab ${st.cls} ${sel}" data-t="job" data-v="${esc(j.id)}"
              title="${esc(j.title)} — ${esc(st.why)}">
      <span class="st"></span>${esc(j.title)}</button>`;
  }).join("");
  const sv = svcTabs.map(k => {
    const st = tabState(k, null);
    const sel = view && view.kind === "svc" && view.key === k ? "sel" : "";
    return `<button class="tab ${st.cls} ${sel}" data-t="svc" data-v="${esc(k)}"
              title="${esc(k)} 서비스 로그 — ${esc(st.why)}">
      <span class="st"></span>${esc(k)} 로그<span class="x" data-close="${esc(k)}"
        title="이 탭 닫기">×</span></button>`;
  }).join("");
  tabsEl.innerHTML = jt + sv;
}

function show(v) {
  if (viewKey(v) === viewKey(view)) return;
  view = v; pos = 0; logEl.textContent = "";
  logBox.open = true;
  renderTabs();
}

async function refresh() {
  let d;
  try {
    d = await getJson("/api/state");
  } catch (e) {
    goDown(e);
    return;
  }
  goUp();
  services = d.services; apps = d.apps || []; jobs = d.jobs; globalBusy = d.globalBusy;

  section(document.getElementById("sec-back"), "백엔드",
          services.filter(s => s.group === "back"), "");
  section(document.getElementById("sec-front"), "프론트",
          services.filter(s => s.group === "front"),
          d.modules.length ? mfeStrip(d.modules) : "");
  appSection(document.getElementById("sec-app"), apps);

  const run = jobs.filter(j => j.running).length;
  document.getElementById("summary").textContent =
    countText(services) + (run ? ` · 작업 ${run}개 진행 중` : "");

  const anyBusy = run > 0 || globalBusy;
  document.getElementById("all").disabled = anyBusy;
  document.getElementById("allstop").disabled = anyBusy;
  document.getElementById("pull").disabled = anyBusy;

  // 보고 있던 작업 탭이 밀려 사라졌으면 선택을 푼다.
  if (view && view.kind === "job" && !jobs.some(j => j.id === view.id)) {
    view = null; logEl.textContent = "";
  }
  renderTabs();
}

// 꺼진 서버를 기다리다 매달리지 않게 시간을 끊고, 200 이 아닌 답도 실패로 올린다.
async function getJson(url, init) {
  const ctl = new AbortController();
  const timer = setTimeout(() => ctl.abort(), STATE_TIMEOUT);
  let r;
  try {
    r = await fetch(url, {...(init || {}), signal: ctl.signal});
  } finally {
    clearTimeout(timer);
  }
  if (!r.ok) throw Object.assign(new Error(url + " " + r.status), {status: r.status, path: url});
  return r.json();
}

async function pullLog() {
  if (!view) return;
  if (view.kind === "job") {
    const r = await fetch("/api/log?job=" + encodeURIComponent(view.id) + "&offset=" + pos);
    const d = await r.json();
    if (d.lines && d.lines.length) { append(d.lines.join("\\n") + "\\n"); pos = d.offset; }
  } else {
    const r = await fetch("/api/svclog?svc=" + encodeURIComponent(view.key) + "&pos=" + pos);
    const d = await r.json();
    if (!d.exists && pos === 0 && !logEl.textContent) {
      logEl.textContent = "아직 로그가 없습니다 — 이 서비스를 제어판에서 한 번 기동하면 생깁니다.";
      return;
    }
    if (d.text) { append(d.text); }
    pos = d.pos;
  }
}

function append(text) {
  const stick = logEl.scrollTop + logEl.clientHeight >= logEl.scrollHeight - 30;
  logEl.textContent += text;
  if (stick) logEl.scrollTop = logEl.scrollHeight;
}

async function run(action, svc, confirmMsg) {
  if (confirmMsg && !confirm(confirmMsg)) return;
  let d;
  try {
    d = await getJson("/api/run", {
      method: "POST", headers: {"Content-Type": "application/json"},
      body: JSON.stringify({action, svc})
    });
  } catch (e) {
    goDown(e, true);           // 사람이 누른 것이라 한 번 실패해도 바로 알린다
    return;
  }
  if (d.error) { alert(d.error); return; }
  show({kind: "job", id: d.job});
  refresh();
}

document.querySelector(".wrap").addEventListener("click", e => {
  const copy = e.target.closest("[data-copy]");
  if (copy) { copyCmd(copy); return; }
  if (e.target.closest("[data-helpclose]")) { toggleHelp(helpKey); return; }
  const close = e.target.closest("[data-close]");
  if (close) {
    e.stopPropagation();
    const k = close.dataset.close;
    svcTabs = svcTabs.filter(x => x !== k);
    if (view && view.kind === "svc" && view.key === k) { view = null; logEl.textContent = ""; }
    renderTabs();
    return;
  }
  const tab = e.target.closest(".tab");
  if (tab) {
    show(tab.dataset.t === "job" ? {kind: "job", id: tab.dataset.v}
                                 : {kind: "svc", key: tab.dataset.v});
    pullLog();
    return;
  }
  const b = e.target.closest("button[data-a]");
  if (!b || b.disabled) return;
  if (b.dataset.a === "help") {
    toggleHelp(b.dataset.s);
  } else if (b.dataset.a === "log") {
    if (!svcTabs.includes(b.dataset.s)) svcTabs.push(b.dataset.s);
    show({kind: "svc", key: b.dataset.s});
    pullLog();
  } else {
    run(b.dataset.a, b.dataset.s);
  }
});
// 밝기 — 시스템 → 어두움 → 밝음 을 돌아가며 고른다. 시스템은 OS 설정을 그대로
// 따르고(설정을 바꾸면 화면도 따라 바뀐다), 나머지 둘은 거기에 상관없이 고정한다.
// 단추의 기호는 "지금 무엇인지"를 가리킨다. 고른 값은 localStorage 에 남는다.
const THEMES = [
  {id: "system", icon: "\u25d0", label: "시스템 설정"},
  {id: "dark",   icon: "\u263e", label: "어두움"},
  {id: "light",  icon: "\u2600", label: "밝음"},
];
const themeBtn = document.getElementById("theme");
const darkQuery = matchMedia("(prefers-color-scheme:dark)");
function themeMode() {
  let t = null;
  try { t = localStorage.getItem("devui-theme"); } catch (e) {}
  return THEMES.find(x => x.id === t) || THEMES[0];
}
function paintTheme() {
  const cur = themeMode();
  const next = THEMES[(THEMES.indexOf(cur) + 1) % THEMES.length];
  const dark = cur.id === "system" ? darkQuery.matches : cur.id === "dark";
  const applied = dark ? "dark" : "light";
  const title = `밝기: ${cur.label} — 눌러 ${next.label}(으)로`;
  // 같은 값이면 쓰지 않는다. 괜히 쓰면 브라우저가 화면을 다시 그린다.
  if (document.documentElement.dataset.theme !== applied)
    document.documentElement.dataset.theme = applied;
  if (themeBtn.textContent !== cur.icon) themeBtn.textContent = cur.icon;
  if (themeBtn.title !== title) themeBtn.title = title;
}
themeBtn.onclick = () => {
  const next = THEMES[(THEMES.indexOf(themeMode()) + 1) % THEMES.length];
  try { localStorage.setItem("devui-theme", next.id); } catch (e) {}
  paintTheme();
};
darkQuery.addEventListener("change", paintTheme);
// 탭이 가려져 있는 동안에는 아래 폴링 바퀴가 쉬므로, 돌아온 그 순간에 한 번 맞춘다.
document.addEventListener("visibilitychange", () => { if (!document.hidden) paintTheme(); });
paintTheme();

document.getElementById("pull").onclick =
  () => run("pull", null,
            "git pull --ff-only 로 소스를 받습니다.\\n\\n" +
            "갈라져 있거나 고치다 만 파일이 있으면 받지 않고 그대로 멈춥니다. " +
            "계속할까요?");
document.getElementById("allstop").onclick =
  () => run("allstop", null, "백엔드와 프론트를 전부 내립니다. 계속할까요?");
document.getElementById("all").onclick =
  () => run("all", null, "전체를 중지하고 다시 빌드합니다. 몇 분 걸립니다. 계속할까요?");

// 한 바퀴에 상태와 로그를 함께 받아 온다. 돌고 있는 작업이 있으면 더 자주 돈다.
// 탭이 보이지 않을 때는 쉰다 (노트북 배터리) — 다만 첫 바퀴는 무조건 돈다.
// 배경 탭으로 열어 두면 화면이 빈 채로 남기 때문이다.
(async function loop() {
  for (let first = true; ; first = false) {
    if (first || !document.hidden) {
      // 시스템 설정을 따르는 중이면 바뀐 것이 없는지 여기서도 본다.
      // matchMedia 의 change 만 믿지 않는 까닭 — 못 받는 브라우저가 있다.
      paintTheme();
      try { await refresh(); await pullLog(); } catch (e) { /* 서버가 잠깐 없을 수 있다 */ }
    }
    await sleep(jobs.some(j => j.running) ? 800 : 2500);
  }
})();
document.addEventListener("visibilitychange", () => { if (!document.hidden) refresh(); });
</script></body></html>
"""


class Handler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def log_message(self, *a):
        pass                                  # 요청 로그로 터미널을 채우지 않는다

    def _send(self, code, body, ctype):
        data = body.encode("utf-8")
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def _json(self, obj, code=200):
        self._send(code, json.dumps(obj), "application/json; charset=utf-8")

    def _query(self):
        return parse_qs(urlparse(self.path).query)

    def _apps(self, busy_of, global_busy):
        if not APPS:
            return []
        paths = running_exe_paths()
        return [{"key": a["key"], "label": a["label"], "group": "app", "port": None,
                 "up": app_up(a, paths),
                 "busy": a["key"] in busy_of or global_busy,
                 "jobTitle": busy_of.get(a["key"]),
                 "exe": app_next_exe(a)} for a in APPS]

    def do_GET(self):
        path = urlparse(self.path).path
        if path == "/":
            self._send(200,
                       PAGE.replace("__SCRIPT__", SCRIPT.name)
                           .replace("__APP_BUILD__", APP_BUILD_CMD)
                           .replace("__HELP__", json.dumps(HELP, ensure_ascii=False))
                           .replace("__OFFLINE_HELP__",
                                    json.dumps(OFFLINE_HELP, ensure_ascii=False))
                           .replace("__BOOT_SLOW__", str(BOOT_SLOW_SEC)),
                       "text/html; charset=utf-8")
        elif path == "/api/state":
            open_ports = listening_ports()
            procs = running_service_keys()
            jobs = RUNNER.state()
            # 서비스마다 "지금 이 서비스를 건드리는 작업" 을 붙여 준다.
            busy_of = {j["key"]: j["title"] for j in jobs if j["running"] and j["key"]}
            global_busy = any(j["running"] and j["key"] is None for j in jobs)

            services = []
            for s in SERVICES:
                state, boot_sec, fail_why = service_state(
                    s, open_ports, procs, last_job_of(s["key"], jobs))
                services.append({
                    **{k: s[k] for k in ("key", "label", "port", "group")},
                    "state": state,
                    "bootSec": boot_sec,
                    "failWhy": fail_why,
                    "up": state == "up",
                    "busy": s["key"] in busy_of or global_busy,
                    "jobTitle": busy_of.get(s["key"]),
                    # 화면이 있는 것만 주소를 준다 (프론트). 백엔드는 API 라 열 것이 없다.
                    "url": f"http://localhost:{s['port']}" if s["group"] == "front" else None,
                })

            self._json({
                "services": services,
                "apps": self._apps(busy_of, global_busy),
                "modules": MODULES,
                "moduleHost": MODULE_HOST,
                "jobs": jobs,
                "globalBusy": global_busy,
            })
        elif path == "/api/log":
            q = self._query()
            job = RUNNER.get(q.get("job", [""])[0])
            if not job:
                self._json({"lines": [], "offset": 0, "running": False})
                return
            try:
                offset = int(q.get("offset", ["0"])[0])
            except ValueError:
                offset = 0
            lines, total = job.snapshot(offset)
            self._json({"lines": lines, "offset": total,
                        "running": job.running, "exit": job.exit})
        elif path == "/api/svclog":
            q = self._query()
            key = q.get("svc", [""])[0]
            if key not in BY_KEY and key not in APP_KEYS:
                self._json({"error": f"알 수 없는 서비스: {key}"}, 400)
                return
            try:
                pos = int(q.get("pos", ["0"])[0])
            except ValueError:
                pos = 0
            text, nxt, exists = read_tail(LOG_DIR / f"{key}.log", pos)
            self._json({"text": text, "pos": nxt, "exists": exists})
        else:
            self._send(404, "not found", "text/plain; charset=utf-8")

    def do_POST(self):
        if urlparse(self.path).path != "/api/run":
            self._send(404, "not found", "text/plain; charset=utf-8")
            return
        try:
            n = int(self.headers.get("Content-Length", 0))
            req = json.loads(self.rfile.read(n) or b"{}")
        except (ValueError, json.JSONDecodeError):
            self._json({"error": "잘못된 요청입니다."}, 400)
            return

        action, svc = req.get("action"), req.get("svc")
        if action in ("restart", "stop") and svc not in BY_KEY and svc not in APP_KEYS:
            self._json({"error": f"알 수 없는 서비스: {svc}"}, 400)
            return
        if action == "build" and svc not in APP_KEYS:
            self._json({"error": f"빌드 후 실행은 앱에만 있습니다: {svc}"}, 400)
            return

        if action == "restart" and svc in APP_KEYS:
            key, title, args = svc, f"{svc} 실행", [svc]
        elif action == "build":
            key, title, args = svc, f"{svc} 빌드 후 실행", [svc, "build"]
        elif action == "restart":
            key, title, args = svc, f"{svc} 재기동", [svc]
        elif action == "stop":
            key, title, args = svc, f"{svc} 중지", ["stop", svc]
        elif action == "allstop":
            key, title, args = None, "전체 중지", ["allstop"]
        elif action == "all":
            key, title, args = None, "전체 재기동", ["all"]
        elif action == "pull":
            # 전체 작업으로 둔다(key=None). 소스를 갈아 끼우는 일이라 어느 서비스
            # 하나의 일이 아니고, 빌드가 도는 중에 파일이 바뀌면 그 빌드가 무엇을
            # 만든 것인지 알 수 없게 된다.
            #
            # --ff-only 인 까닭: 단추 한 번에 머지 커밋이 생기는 것보다, 갈라져
            # 있으면 그냥 거절당하고 터미널에서 손으로 푸는 편이 낫다.
            key, title, args = None, "소스 받기", []
            if IS_WIN:
                # 목록이 아니라 문자열로 넘긴다 — 목록이면 Python 이 따옴표를 \" 로
                # 바꾸는데 cmd 는 그것을 모른다. cmd 의 echo 는 한글을 cp949 로
                # 내보내므로 머리말은 ASCII 로 둔다.
                cmd = ('cmd /d /s /c "(for /f "delims=" %b in '
                       "('git rev-parse --abbrev-ref HEAD') do @echo branch: %b)"
                       ' & echo. & git pull --ff-only"')
            else:
                cmd = ["bash", "-c",
                       'echo "브랜치: $(git rev-parse --abbrev-ref HEAD)"; '
                       "echo; git pull --ff-only"]
            return self._start(action, key, title, args, cmd=cmd,
                               shown="git pull --ff-only")
        else:
            self._json({"error": f"알 수 없는 동작: {action}"}, 400)
            return

        self._start(action, key, title, args)

    def _start(self, action, key, title, args, cmd=None, shown=None):
        job, err = RUNNER.start(key, title, args, cmd, shown, action)
        if err:
            self._json({"error": err}, 409)
        else:
            self._json({"job": job.id, "title": job.title})


def detach():
    """창 없이 떼어 띄우고 바로 돌아온다 — Windows 의 setsid 자리(devui.cmd 가 부른다).

    부른 터미널의 콘솔을 물려받으면 그 창을 닫을 때 함께 죽으므로 보이지 않는
    새 콘솔을 주고, 터미널이 작업 개체(job)로 자식을 묶어 두는 경우를 위해
    거기서도 빠져나온다.
    """
    LOG_DIR.mkdir(exist_ok=True)
    env = {**os.environ, "PYTHONUTF8": "1", "PYTHONUNBUFFERED": "1"}
    base = subprocess.CREATE_NO_WINDOW | subprocess.CREATE_NEW_PROCESS_GROUP
    with open(LOG_DIR / "devui.log", "wb") as log:
        for flags in (base | subprocess.CREATE_BREAKAWAY_FROM_JOB, base):
            try:
                child = subprocess.Popen([sys.executable, str(Path(__file__).resolve())],
                                         cwd=str(ROOT), stdin=subprocess.DEVNULL,
                                         stdout=log, stderr=subprocess.STDOUT,
                                         env=env, creationflags=flags, close_fds=True)
                break
            except OSError:
                continue    # 작업 개체가 빠져나가기를 막아 둔 경우
        else:
            sys.exit("제어판을 띄우지 못했습니다.")
    print(child.pid)


def main():
    if IS_WIN and "--detach" in sys.argv[1:]:
        detach()
        return
    if not os.access(SCRIPT, os.X_OK):
        sys.exit(f"{SCRIPT} 를 실행할 수 없습니다.")

    # 터미널이 닫혀도 죽지 않는다.
    #
    # ./devui.sh 로 띄우면 setsid 가 이미 세션을 갈라 두어 SIGHUP 이 오지
    # 않지만, 손으로 `python3 scripts/devui/server.py &` 처럼 띄우는 길도
    # 열려 있다. 그때 터미널을 닫으면 SIGHUP 하나로 제어판이 사라졌다.
    # 끄는 길은 ./devui_stop.sh(SIGTERM)과 Ctrl+C 로 남겨 둔다.
    try:
        signal.signal(signal.SIGHUP, signal.SIG_IGN)
    except (AttributeError, ValueError):
        pass  # SIGHUP 이 없는 플랫폼(Windows) 또는 메인 스레드가 아닌 경우
    srv = ThreadingHTTPServer(("127.0.0.1", PORT), Handler)
    print(f"JSini 개발 서버 제어판  →  http://127.0.0.1:{PORT}", flush=True)
    print(f"  서비스 {len(SERVICES)}개를 {SCRIPT.name} 에서 읽었습니다.")
    print(f"  서비스는 창 없이 백그라운드로 띄웁니다 — 출력은 logs/<이름>.log.")
    print("  Ctrl+C 로 종료합니다.")
    try:
        srv.serve_forever()
    except KeyboardInterrupt:
        print("\n종료합니다.")


if __name__ == "__main__":
    main()
