#!/bin/bash
# ============================================================
# JSini 관리 포털 — 개발 서버 기동 스크립트 (Ubuntu / Linux)
# ============================================================
#
# 사용법
#   ./backend_run_ubuntu.sh                 전체 재기동 (중지 → 빌드 → 기동)
#   ./backend_run_ubuntu.sh auth            AuthServer 만 재기동
#   ./backend_run_ubuntu.sh auth file       여러 개 지정도 된다
#   ./backend_run_ubuntu.sh stop auth       AuthServer 만 중지
#   ./backend_run_ubuntu.sh allstop         전체 중지
#   ./backend_run_ubuntu.sh status          지금 무엇이 떠 있는지 확인
#   ./backend_run_ubuntu.sh help            사용법
#   ./backend_run_ubuntu.sh player          플레이어 Linux 판을 띄운다 (player build 면 빌드부터)
#   ./backend_run_ubuntu.sh stop player     플레이어를 닫는다
#
# 서비스 이름은 아래 SERVICES 표의 첫 칸이다. `list` 로도 볼 수 있다.
# 플레이어는 서비스가 아니라 APPS 표에 있다 — 전체 재기동·allstop 에 들지 않는다.
# `front`·`portal`·`mfe` 는 blazor 의 옛 이름이라 그대로 받는다.
# `watch <서비스>` 는 일반 기동과 같다 — 모든 기동이 watch 기동이다.
#
# 한 서비스만 재기동할 때는 그 서비스만 빌드한다. 전체 빌드를 기다리지 않으므로
# 코드 한 곳을 고치고 확인하는 흐름이 빨라진다.
#
# DEV_BACKGROUND=1 을 주면 서비스마다 터미널 창을 여는 대신 백그라운드로 띄우고
# 출력을 logs/<이름>.log 에 쌓는다. 개발 서버 제어판(./devui.sh)이 그 모드로 부른다.
# ============================================================

#############################################
# 프로젝트 루트 경로 (스크립트 위치 기준)
#############################################
ROOT_DIR="$(cd "$(dirname "$0")" && pwd)"

SECRETS_FILE="$ROOT_DIR/scripts/secrets.env"   # 있으면 서비스에 환경변수로 실어 준다 (git 제외)

# 터미널 창 없이 띄우는 모드. DEV_BACKGROUND=1 이면 서비스마다 창을 여는 대신
# setsid 로 떼어 내고 출력을 logs/<이름>.log 에 쌓는다. 개발 서버 제어판
# (scripts/devui/server.py)이 이 모드로 부른다 — 창 열두 개가 화면을 덮지 않도록.
DEV_BACKGROUND="${DEV_BACKGROUND:-}"
LOG_DIR="$ROOT_DIR/logs"

# 빌드 줄 세우기용 잠금 파일. 아래 build_service 주석 참고.
BUILD_LOCK="$ROOT_DIR/.dev-build.lock"

#############################################
# 서비스 목록
#############################################
#
# 형식: 이름|표시이름|상대경로|포트|SERVER_NAME
#
# 서비스를 추가하려면 이 표에 한 줄만 더하면 된다.
# 빌드·기동·중지·상태 확인이 모두 이 표를 읽는다.
#
# 기동 순서는 이 표의 순서를 따른다. 게이트웨이를 먼저 띄우는 것은
# 뒤에 붙는 서비스들이 준비될 때까지 헬스체크가 알아서 기다려 주기 때문이다.
SERVICES=(
  "gateway|API Gateway|ApiGateway|5265|GATEWAY"
  "auth|Auth Server|microservices/AuthServer|5264|AUTH"
  "funeral|funeralv2 API|microservices/funeralv2Api|5320|FUNERALV2"
  "ai|AI Agent Server|microservices/AIAgentServer|5029|AI_AGENT"
  "file|File Server|microservices/FileServer|5350|FILE_API"
  "helpdesk|HelpDesk Server|microservices/HelpDeskServer|5400|HELPDESK"
  "projmng|ProjMng Server|microservices/ProjMngServer|5450|PROJMNG"
  "site|Site Server|microservices/SiteServer|5480|SITE_API"
  # 알림(푸시·이메일). 포털·장례식장·헬프데스크가 함께 쓴다 (결정 D8-A).
  "notify|Notification Server|microservices/NotificationServer|5460|NOTIFY"
  # 생활과환경(기상·생일). GHUB(SK가스 지허브)에서 이식했다.
  "life|LifeEnv Server|microservices/LifeEnvServer|5490|LIFEENV"
  # JSini 운송관리(화물 거래처 신뢰정보).
  "cargo|CargoTrust Server|microservices/CargoTrustServer|5500|CARGOTRUST"
  # MCP 도구 서버. 모델이 부를 수 있는 바깥 도구(웹 검색·본문 가져오기)를
  # MCP 규격으로 연다. AIAgentServer 가 클라이언트로 붙는다.
  "mcp|MCP Tool Server|microservices/McpServer|5510|MCP_TOOLS"
  # 운영 제어판 :5558 — MSA 를 켜고 끄는 화면(admin.jsini.co.kr). 이 저장소의
  # 다른 무엇도 참조하지 않는다. **개발 장비에는 대개 도커 소켓이 없어서**
  # 목록이 빈 채로 「제어할 수 없습니다」가 뜬다 — 고장이 아니라 그 환경의 사실이다.
  "console|운영 제어판|admin/JSini.AdminConsole|5558|ADMIN_CONSOLE"
  # ── 프론트 ────────────────────────────────────────────────
  # 이제 프론트도 .NET 이다. Vue/pnpm 포털을 걷어내면서 pnpm 전용 처리(FRONTS 표 ·
  # 의존성 설치 · vite 기동)가 통째로 사라졌고, 두 프론트가 나머지 서비스와
  # 똑같이 이 표에서 다뤄진다.
  #
  # 업무 포털 셸 :5557 — 업무 MFE 모듈들이 이 한 프로세스 안에 실린다.
  "blazor|Blazor 업무 포털|web/src/Shell/JSini.Web.Shell|5557|PORTAL_SHELL"
  # 회사 소개 사이트 :5556 — 정적 SSR 전용. 포털과 무관하고 인증도 없다.
  "web|회사 소개 사이트|web/src/Site/JSini.PublicSite|5556|PUBLIC_SITE"
  # 빈소 플레이어의 브라우저판(Flutter web 개발 서버). .NET 서비스가 아니다.
  # 포트 5555 는 고를 수 있는 값이 아니다 — 디버그 웹 빌드는 게이트웨이(:5265)를
  # 직접 부르고, 게이트웨이 CORS 가 그 출처 하나만 허용한다. 바꾸면 API 가 다 막힌다.
  #   http://localhost:5555/?device=<장비코드>
  "playerweb|빈소 플레이어 (브라우저판)|funeralv2_player|5555|PLAYER_WEB"
)

#############################################
# 데스크톱 앱 목록 (서비스가 아니다)
#############################################
#
# 형식: 이름|표시이름|상대경로
#
# 포트가 없어 켜짐/꺼짐을 프로세스로 가른다. 전체 재기동·allstop·list 에는
# 일부러 넣지 않는다 — 전체 재기동이 화면 위로 플레이어 창을 띄워 올리면
# 곤란하고, 플레이어가 안 떠 있다고 해서 모자란 것도 아니다.
#
# 이미 빌드된 것 중 **가장 새것**을 띄운다(release·debug 가리지 않는다).
# `player build` 는 release 를 먼저 다시 만든다. `flutter run` 이 아닌 까닭은
# 그것이 대화형 세션을 붙들고 있어 제어판의 작업이 영영 안 끝나기 때문이다.
APPS=(
  "player|플레이어 (Linux)|funeralv2_player"
)


#############################################
# 서비스 표 조회 도우미
#############################################
svc_field() {   # svc_field <이름> <필드번호>
    local key="$1" idx="$2" row
    for row in "${SERVICES[@]}"; do
        [ "${row%%|*}" = "$key" ] && { echo "$row" | cut -d'|' -f"$idx"; return 0; }
    done
    return 1
}

svc_label() { svc_field "$1" 2; }
svc_dir()   { echo "$ROOT_DIR/$(svc_field "$1" 3)"; }
svc_port()  { svc_field "$1" 4; }
svc_name()  { svc_field "$1" 5; }

svc_keys() {
    local row
    for row in "${SERVICES[@]}"; do echo "${row%%|*}"; done
}

# 「전체 기동」에서 빼는 것. dev.bat 의 SVC_KEYS_DEFAULT 와 같은 뜻이다 —
# 목록에도 있고 이름을 적으면 뜨지만, 인자 없이 전부 띄울 때는 끼지 않는다.
# 브라우저판은 flutter 첫 빌드가 몇 분이라 백엔드 작업마다 돌 이유가 없다.
# 중지(allstop)는 그대로 전부를 훑는다 — 떠 있는 것을 남기면 포트가 물린다.
SERVICES_OPTIONAL="playerweb"

svc_default_keys() {
    local key
    for key in $(svc_keys); do
        case " $SERVICES_OPTIONAL " in *" $key "*) continue ;; esac
        echo "$key"
    done
}

# 옛 이름을 지금 이름으로 바꾼다. dev.bat 의 :svc_exists 가 가진 표와 같은 것이다.
#   front, portal → blazor   Blazor 셸이 Vue 포털을 대체했다
#   mfe           → blazor   업무 앱이 저마다 프로세스였을 때의 묶음 이름
# 루트 CLAUDE.md 가 "그대로 받아 준다" 고 적어 둔 이름들이다. 받지 않으면
# 이 스크립트 자신의 도움말에 실린 `projmng portal` 예시부터 실패한다.
svc_alias() {   # svc_alias <입력이름>  → 실제 이름
    case "$1" in
        front|portal|mfe) echo "blazor" ;;
        *)                echo "$1" ;;
    esac
}

svc_exists() {
    svc_field "$(svc_alias "$1")" 1 >/dev/null 2>&1
}

#############################################
# 앱 표 조회 도우미
#############################################
app_field() {   # app_field <이름> <필드번호>
    local key="$1" idx="$2" row
    for row in "${APPS[@]}"; do
        [ "${row%%|*}" = "$key" ] && { echo "$row" | cut -d'|' -f"$idx"; return 0; }
    done
    return 1
}

app_label() { app_field "$1" 2; }
app_dir()   { echo "$ROOT_DIR/$(app_field "$1" 3)"; }

app_keys() {
    local row
    for row in "${APPS[@]}"; do echo "${row%%|*}"; done
}

app_exists() {
    app_field "$1" 1 >/dev/null 2>&1
}

#############################################
# 시스템에서 사용 가능한 터미널 자동 선택
#############################################
#
# 후보를 한 곳에 적어 두고 have_terminal 과 run_terminal 이 같은 표를 본다.
# 표가 갈라지면 "터미널 있다" 고 판단해 놓고 정작 띄우지 못하는 상태가 된다.
TERMINALS="xdg-terminal-exec gnome-terminal ptyxis kgx konsole xfce4-terminal mate-terminal qterminal lxterminal xterm"

# 쓸 수 있는 터미널이 하나라도 있는지 본다.
#
# 이 검사는 기동 **전에** 해야 한다. run_terminal 은 start_service 에서 `&` 로
# 백그라운드에 떨어지므로, 그 안에서 실패해도 부모는 0 을 받아 "✓ 기동" 을 찍는다.
# SSH 처럼 터미널이 없는 환경에서 아무것도 안 떴는데 전부 성공으로 보이던 원인이다.
have_terminal() {
    local t
    for t in $TERMINALS; do
        command -v "$t" >/dev/null 2>&1 && return 0
    done
    return 1
}

run_terminal() {
    local cmd="$1" t

    # 명령을 넘기는 방식이 터미널마다 달라서(-- 는 인자 배열, -e 는 문자열 하나)
    # 순서는 TERMINALS 가, 넘기는 방식은 아래 case 가 정한다.
    for t in $TERMINALS; do
        command -v "$t" >/dev/null 2>&1 || continue
        case "$t" in
            xdg-terminal-exec|kgx)                "$t" bash -lc "$cmd" ;;
            gnome-terminal|ptyxis|mate-terminal)  "$t" -- bash -lc "$cmd" ;;
            konsole)                              konsole -e bash -lc "$cmd" ;;
            xfce4-terminal)                       xfce4-terminal --command="bash -lc '$cmd'" ;;
            qterminal|lxterminal|xterm)           "$t" -e "bash -lc '$cmd'" ;;
        esac
        return
    done

    # 여기까지 오는 것은 have_terminal 을 건너뛰고 불렀을 때뿐이다.
    # exit 하지 않는다 — `&` 안에서 exit 하면 그 서브셸만 죽고 부모는 모른다.
    echo "❌ 실행 가능한 터미널을 찾을 수 없습니다." >&2
    return 1
}

#############################################
# 프로세스 찾기 / 중지
#############################################
#
# 서비스 하나만 골라 죽여야 하므로 `pkill -f "dotnet watch run"` 은 쓸 수 없다.
# 그 명령줄은 모든 서비스가 똑같이 갖고 있어 구분이 안 된다.
#
# 대신 **작업 디렉터리(cwd)** 로 찾는다. 한 서비스를 띄우면
#   터미널 → bash -lc (cd 서비스디렉터리) → dotnet watch → dotnet run → 서비스
# 이렇게 겹쳐 뜨는데 이 넷이 모두 같은 cwd 를 갖는다. 그래서 cwd 한 가지로
# 그 서비스에 속한 프로세스만 정확히 걸러낼 수 있다.

# 이 스크립트 자신과 조상 프로세스는 절대 죽이지 않는다.
self_chain() {
    local pid=$$
    while [ -n "$pid" ] && [ "$pid" != "0" ] && [ "$pid" != "1" ]; do
        echo "$pid"
        pid="$(awk '{print $4}' "/proc/$pid/stat" 2>/dev/null)"
    done
}

pids_in_dir() {   # pids_in_dir <절대경로>
    local target="$1" pid cwd cmd protected
    protected=" $(self_chain | tr '\n' ' ') "

    for pid in $(ls /proc 2>/dev/null | grep -E '^[0-9]+$'); do
        case "$protected" in *" $pid "*) continue ;; esac

        cwd="$(readlink -f "/proc/$pid/cwd" 2>/dev/null)" || continue
        [ "$cwd" = "$target" ] || continue

        # 개발 서버로 볼 수 있는 것만 고른다. 그 디렉터리에서 열어 둔
        # 편집기나 셸까지 죽이면 안 된다.
        cmd="$(tr '\0' ' ' < "/proc/$pid/cmdline" 2>/dev/null)"
        case "$cmd" in
            *dotnet*|*"bash -lc cd"*) echo "$pid" ;;
        esac
    done
}

pid_on_port() {   # pid_on_port <포트>
    ss -ltnp 2>/dev/null | grep ":$1 " | grep -oP 'pid=\K[0-9]+' | head -1
}

port_is_open() {
    ss -ltn 2>/dev/null | grep -q ":$1 "
}

# 디렉터리로 찾은 프로세스를 정리한다.
# 부모(dotnet watch)를 먼저 보내지 않으면 자식을 죽여도 watch 가 다시 띄운다.
# 그래서 PID 가 큰 것(자식)부터가 아니라 **작은 것(부모)부터** 보낸다.
stop_dir() {   # stop_dir <절대경로> <표시이름>
    local dir="$1" label="$2" pids

    pids="$(pids_in_dir "$dir" | sort -n)"
    if [ -z "$pids" ]; then
        echo "   · $label — 실행 중이 아님"
        return 0
    fi

    # shellcheck disable=SC2086
    kill $pids 2>/dev/null
    sleep 2

    # 아직 남은 것은 강제 종료한다.
    local left
    left="$(pids_in_dir "$dir" | sort -n)"
    if [ -n "$left" ]; then
        # shellcheck disable=SC2086
        kill -9 $left 2>/dev/null
        sleep 1
    fi

    echo "   ✓ $label 종료"
}

stop_service() {   # stop_service <이름>
    local key="$1"


    stop_dir "$(svc_dir "$key")" "$(svc_label "$key")"

    # 디렉터리로 못 찾은 경우를 위한 보루. 포트를 잡고 있으면 그것도 정리한다.
    local port pid
    port="$(svc_port "$key")"
    pid="$(pid_on_port "$port")"
    if [ -n "$pid" ]; then
        echo "     (포트 $port 를 잡고 있던 $pid 도 정리)"
        kill "$pid" 2>/dev/null
        sleep 1
        if [ -n "$(pid_on_port "$port")" ]; then
            kill -9 "$pid" 2>/dev/null
            sleep 1
        fi
    fi

    # 최종 판정은 **포트가 풀렸는지**로 한다. 프로세스를 못 찾았더라도 포트가
    # 물려 있으면 내려간 것이 아니다.
    #
    # 예전에는 이 함수가 늘 0 을 돌려줬다. 그래서 옛 프로세스가 포트를 쥔 채로
    # 남아 있어도 그 위에 새로 띄웠고, 새 쪽이 조용히 죽는 동안 화면에는
    # "✓ 기동" 이 찍혔다. dev.bat 이 STOP_FAILED 를 보는 이유가 이것이다.
    if port_is_open "$port"; then
        echo "   ✗ $(svc_label "$key") — 포트 $port 가 아직 열려 있다"
        return 1
    fi
    return 0
}

#############################################
# 빌드 / 기동
#############################################
build_service() {   # build_service <이름>
    local key="$1"

    # 브라우저판은 Flutter 앱이라 dotnet build 가 할 일이 없다.
    # 꾸러미 받기가 그 자리를 대신한다.
    if [ "$key" = "playerweb" ]; then
        if ! command -v flutter >/dev/null 2>&1; then
            echo "   ❌ flutter 를 찾지 못했습니다. PATH 에 넣어 주세요."
            return 1
        fi
        echo "   · $(svc_label "$key") 꾸러미 받기 (flutter pub get)..."
        (cd "$(svc_dir "$key")" && flutter pub get) || return 1
        return 0
    fi

    echo "   · $(svc_label "$key") 빌드..."

    # 이 스크립트를 서비스마다 따로(동시에) 부를 수 있게 되면서, 두 빌드가
    # microservices/Common 처럼 **함께 쓰는 프로젝트**를 같은 순간에 건드리면
    # obj/ 의 중간 산출물이 깨진다. 기동·중지는 서로 겹쳐도 되지만 빌드만은
    # 줄을 세운다. 기다리는 동안에도 제어판은 멈추지 않는다.
    if ! command -v flock >/dev/null 2>&1; then
        (cd "$(svc_dir "$key")" && dotnet build) || return 1
        return 0
    fi

    # 잠금은 이 서브셸이 fd 9 로 쥐고, dotnet build 에는 `9>&-` 로 그 fd 를 닫아
    # 넘긴다. 닫지 않으면 빌드가 끝나도 잠금이 풀리지 않는다 — `dotnet build` 가
    # 남기는 **MSBuild 노드 프로세스**(다음 빌드에서 재사용하려고 15 분쯤 살아
    # 있다)가 물려받은 fd 를 그대로 물고 있기 때문이다. `flock <파일> dotnet build`
    # 로 짧게 썼을 때 첫 빌드 뒤로 모든 빌드가 영영 멈춰 있던 까닭이다.
    (
        exec 9>"$BUILD_LOCK" || exit 1
        # -w 로 시간을 끊는다. 잠금을 물고 있는 유령 프로세스가 남으면 무한정
        # 기다리게 되는데, 그때는 빌드가 겹치는 위험을 안더라도 진행하는 편이 낫다.
        if ! flock -n 9; then
            echo "     (다른 빌드가 끝나기를 기다립니다...)"
            flock -w 600 9 || echo "     ⚠ 10분을 기다렸습니다. 잠금 없이 그대로 빌드합니다."
        fi
        cd "$(svc_dir "$key")" || exit 1
        dotnet build 9>&-
    ) || return 1
}

start_service() {   # start_service <이름>
    local key="$1"


    # scripts/secrets.env 가 있으면 환경변수로 실어 준다.
    # 없으면 아무 일도 하지 않고 appsettings.json 값이 그대로 쓰인다.
    # (ASP.NET Core 는 Jwt__Key 같은 환경변수를 Jwt:Key 설정으로 읽고,
    #  환경변수가 appsettings 보다 우선한다.)
    # 기동 명령에 대해 알아 둘 것 넷.
    #
    #  · `cd` 가 실패하면 그 자리에서 멈춘다. 예전에는 `cd ... && { ... }; dotnet ...`
    #    이라 `;` 뒤가 무조건 실행돼, 경로가 틀리면 엉뚱한 디렉터리에서 dotnet 이 돌았다.
    #  · `set +a` 는 `;` 로 떼어 둔다. `&& set +a` 였을 때는 secrets.env 의 마지막 줄이
    #    0 이 아닌 값을 남기면 export 가 켜진 채로 남았다.
    #  · hot reload 를 켠다. dev.bat 이 "절대 끄지 말라" 고 적어 둔 그 설정이다 —
    #    0 으로 박아 두면 watch 로 띄워도 고친 것이 반영되지 않는다.
    #  · rude edit(형식 추가·서명 변경)은 물어보지 않고 재기동한다. 물어보면
    #    누군가 그 창을 볼 때까지 서비스가 멈춰 있다.
    local cmd
    cmd="cd \"$(svc_dir "$key")\" || { echo '❌ 서비스 디렉터리를 찾을 수 없습니다.'; exit 1; }; { [ -f \"$SECRETS_FILE\" ] && set -a && . \"$SECRETS_FILE\"; set +a; }; SERVER_NAME=$(svc_name "$key") DOTNET_WATCH_HOT_RELOAD=1 DOTNET_WATCH_RESTART_ON_RUDE_EDIT=1 dotnet watch run"

    # 브라우저판만 .NET 이 아니다. 핫 리로드는 flutter 쪽이 들고 있다.
    if [ "$key" = "playerweb" ]; then
        cmd="cd \"$(svc_dir "$key")\" || { echo '❌ 서비스 디렉터리를 찾을 수 없습니다.'; exit 1; }; flutter run -d web-server --web-port 5555 --web-hostname 127.0.0.1"
    fi

    if [ -n "$DEV_BACKGROUND" ]; then
        # 창을 열지 않고 띄운다. 출력은 logs/<이름>.log 로 간다.
        #
        # setsid 로 세션을 떼어 내는 것이 핵심이다. 이렇게 해야 부른 쪽(제어판의
        # 작업 프로세스)이 끝나거나 그 프로세스 그룹이 정리될 때 서비스가 함께
        # 딸려 죽지 않는다.
        #
        # 명령줄이 `bash -lc cd ...` 로 남는 것도 그대로다 — pids_in_dir 가
        # 그 꼴을 보고 중지 대상을 고르므로 바꾸면 중지가 깨진다.
        mkdir -p "$LOG_DIR"
        setsid bash -lc "$cmd" >"$LOG_DIR/$key.log" 2>&1 </dev/null &
        echo "   ✓ $(svc_label "$key") 기동 (포트 $(svc_port "$key") — watch, 백그라운드 · 로그 logs/$key.log)"
    else
        # `exec bash` 는 dotnet watch 가 끝나도 창을 남겨 두려는 것이다.
        run_terminal "$cmd; exec bash" &
        echo "   ✓ $(svc_label "$key") 기동 (포트 $(svc_port "$key") — watch, 고친 것이 바로 반영된다)"
    fi

    # dev.bat 과 같이 2초씩 벌린다. 열두 개를 한꺼번에 던지면 dotnet watch 들이
    # 동시에 복원·빌드에 들어가 서로 느려진다.
    sleep 2
}

#############################################
# 데스크톱 앱 (플레이어의 Linux 빌드)
#############################################
#
# 포트가 없어서 서비스처럼 포트로 판정할 수 없다. 대신 **이 저장소의
# build/linux 아래에서 실행된 것**만 플레이어로 본다 — 이름만 보고 고르면
# 설치본(/opt/funeralv2-player)까지 함께 죽는다.

app_build_dir() {   # app_build_dir <이름>
    echo "$(app_dir "$1")/build/linux"
}

# 띄울 실행 파일. 경로는 build/linux/<arch>/<release|debug>/bundle/<이름> 이고
# 그중 **가장 나중에 빌드된 것**을 고른다 — 방금 고친 소스를 보려는 것이라
# 판의 종류보다 새것이 낫다.
app_exe() {   # app_exe <이름>
    local base exe
    base="$(app_build_dir "$1")"
    [ -d "$base" ] || return 1
    exe="$(ls -1dt "$base"/*/*/bundle/"$(basename "$(app_dir "$1")")" 2>/dev/null | head -1)"
    [ -n "$exe" ] || return 1
    echo "$exe"
}

app_pids() {   # app_pids <이름>
    local base pid exe protected
    base="$(app_build_dir "$1")/"
    protected=" $(self_chain | tr '\n' ' ') "

    for pid in $(ls /proc 2>/dev/null | grep -E '^[0-9]+$'); do
        case "$protected" in *" $pid "*) continue ;; esac
        exe="$(readlink -f "/proc/$pid/exe" 2>/dev/null)" || continue
        case "$exe" in "$base"*) echo "$pid" ;; esac
    done
}

app_stop() {   # app_stop <이름>
    local key="$1" pids left
    pids="$(app_pids "$key" | sort -n)"
    if [ -z "$pids" ]; then
        echo "   · $(app_label "$key") — 실행 중이 아님"
        return 0
    fi

    # shellcheck disable=SC2086
    kill $pids 2>/dev/null
    sleep 2
    left="$(app_pids "$key" | sort -n)"
    if [ -n "$left" ]; then
        # shellcheck disable=SC2086
        kill -9 $left 2>/dev/null
        sleep 1
    fi

    if [ -n "$(app_pids "$key")" ]; then
        echo "   ✗ $(app_label "$key") — 아직 떠 있다"
        return 1
    fi
    echo "   ✓ $(app_label "$key") 종료"
    return 0
}

# flutter 가 PATH 에 없을 수 있다. FLUTTER_ROOT 를 주면 그것도 본다.
find_flutter() {
    command -v flutter >/dev/null 2>&1 && return 0
    if [ -n "$FLUTTER_ROOT" ] && [ -x "$FLUTTER_ROOT/bin/flutter" ]; then
        PATH="$FLUTTER_ROOT/bin:$PATH"
        export PATH
        return 0
    fi
    return 1
}

app_build() {   # app_build <이름>
    if ! find_flutter; then
        echo "❌ flutter 를 찾을 수 없습니다. PATH 에 넣거나 FLUTTER_ROOT 를 주세요."
        return 1
    fi
    echo "   · $(app_label "$1") 빌드 (flutter build linux --release) ..."
    (cd "$(app_dir "$1")" && flutter build linux --release) || return 1
}

app_start() {   # app_start <이름>
    local key="$1" exe
    if ! exe="$(app_exe "$key")"; then
        echo "   ✗ $(app_label "$key") — 빌드 산출물이 없습니다."
        echo "     먼저 $(basename "$0") $key build 로 한 번 빌드하세요."
        return 1
    fi

    # 콘솔 출력만 로그로 받는다. 창은 화면에 그대로 뜬다.
    # setsid 로 세션을 떼어 내는 것이 핵심이다 — 부른 쪽(제어판의 작업
    # 프로세스, 터미널)이 끝날 때 창이 함께 닫히지 않게 한다.
    # exec 로 bash 를 갈아치워야 /proc/<pid>/exe 가 이 실행 파일을 가리켜
    # app_pids 가 찾아낸다.
    mkdir -p "$LOG_DIR"
    setsid bash -c "cd \"$(dirname "$exe")\" && exec \"$exe\"" \
        >"$LOG_DIR/$key.log" 2>&1 </dev/null &

    local i
    for i in 1 2 3 4 5 6 7 8 9 10; do
        sleep 1
        if [ -n "$(app_pids "$key")" ]; then
            echo "   ✓ $(app_label "$key") 기동 ($exe — 로그 logs/$key.log)"
            return 0
        fi
    done
    echo "   ✗ $(app_label "$key") — 뜨지 않았습니다. logs/$key.log 를 보세요."
    return 1
}

# 중지 → (빌드) → 기동. dev.bat 의 :player_restart 와 같은 순서다.
app_restart() {   # app_restart <이름> [build]
    local key="$1" want_build="${2:-}"

    echo
    echo ">>> $key"

    # 플레이어는 보는 창이라 화면이 없는 자리(SSH 등)에서는 의미가 없다.
    if [ -z "$DISPLAY" ] && [ -z "$WAYLAND_DISPLAY" ]; then
        echo "❌ 화면이 없어 띄우지 않았습니다 (DISPLAY·WAYLAND_DISPLAY 가 둘 다 비어 있습니다)."
        return 1
    fi

    app_stop "$key" || { echo "❌ 옛 $key 가 안 닫혀서 아무것도 띄우지 않았습니다."; return 1; }

    if [ -n "$want_build" ]; then
        app_build "$key" || { echo "❌ $key 빌드 실패. 띄우지 않습니다."; return 1; }
    fi

    app_start "$key"
}

#############################################
# 명령
#############################################
print_usage() {
    cat <<EOF
사용법: $(basename "$0") [명령 | 서비스이름...]

  (없음)              전체 재기동 — 중지 → 빌드 → 기동
  all                 위와 같음
  <서비스> [<서비스>] 지정한 서비스만 재기동 (그 서비스만 빌드한다)
  watch <서비스>...   위와 같음 — 모든 기동이 watch 기동이다
  stop <서비스>...    지정한 서비스만 중지
  allstop             전체 중지
  status              지금 무엇이 떠 있는지 확인
  list                서비스 이름 목록
  help                이 도움말

서비스 이름
EOF
    local key
    for key in $(svc_keys); do
        printf "  %-10s %s (포트 %s)\n" "$key" "$(svc_label "$key")" "$(svc_port "$key")"
    done
    cat <<EOF
  front·portal·mfe 는 blazor 의 옛 이름이라 그대로 받는다.

앱 (전체 재기동·allstop 에는 들지 않는다)
EOF
    for key in $(app_keys); do
        printf "  %-10s %s — 이미 빌드된 것 중 새것을 띄운다 (창이 보인다)\n" "$key" "$(app_label "$key")"
        printf "  %-10s %s\n" "" "$key build = flutter build linux --release 뒤에 띄운다"
    done
    cat <<EOF

예시
  $(basename "$0") auth              AuthServer 만 다시 띄운다
  $(basename "$0") site web          소개 사이트 백엔드와 프론트를 다시 띄운다
  $(basename "$0") projmng portal    ProjMng 와 업무 포털을 다시 띄운다
  $(basename "$0") stop helpdesk     헬프데스크만 내린다
  $(basename "$0") allstop           전부 내린다
  $(basename "$0") player            플레이어(Linux 빌드)를 띄운다
  $(basename "$0") stop player       플레이어를 닫는다
EOF
}

# 색 코드는 자릿수에 잡히므로 상태 칸의 폭은 색을 뺀 글자수로 맞춘다.
if [ -t 1 ]; then
    C_UP=$'\033[32m'; C_DOWN=$'\033[90m'; C_OFF=$'\033[0m'
else
    C_UP=""; C_DOWN=""; C_OFF=""
fi

print_status_row() {   # print_status_row <이름> <포트> <상태(색포함)> <설명>
    local plain pad
    plain="$(printf '%s' "$3" | sed 's/\x1b\[[0-9;]*m//g')"
    pad=$((6 - ${#plain}))
    [ "$pad" -lt 0 ] && pad=0
    printf "  %-10s %-6s %s%*s %s\n" "$1" "$2" "$3" "$pad" "" "$4"
}

print_status() {
    # 한글은 한 글자가 2칸을 차지하는데 printf 는 바이트로 세므로,
    # 자릿수를 맞춰야 하는 칸에는 ASCII 만 쓴다.
    echo "===================================================="
    echo "   서비스 상태"
    echo "===================================================="
    printf "  %-10s %-6s %-6s %s\n" "name" "port" "state" "service"
    printf "  %-10s %-6s %-6s %s\n" "----------" "----" "-----" "-------"

    local key port state
    for key in $(svc_keys); do
            port="$(svc_port "$key")"

        # 상태 표시도 ASCII 로 둔다. 색은 터미널이 지원할 때만 입힌다.
        if port_is_open "$port"; then
            state="$(printf '%s' "${C_UP}UP${C_OFF}")"
        else
            state="$(printf '%s' "${C_DOWN}DOWN${C_OFF}")"
        fi

            print_status_row "$key" "$port" "$state" "$(svc_label "$key")"
    done

    # 앱은 포트가 없어 프로세스로 가른다.
    for key in $(app_keys); do
        if [ -n "$(app_pids "$key")" ]; then
            state="$(printf '%s' "${C_UP}UP${C_OFF}")"
        else
            state="$(printf '%s' "${C_DOWN}DOWN${C_OFF}")"
        fi
        print_status_row "$key" "-" "$state" "$(app_label "$key")"
    done
    echo
}

# 지정한 서비스들을 재기동한다.
restart_services() {   # restart_services <이름>...
    local targets=("$@") key failed=""

    echo ">>> [1/3] 중지"
    # 하나라도 못 내렸으면 여기서 멈춘다. 포트를 쥔 프로세스 위에 새로 띄우면
    # 새 쪽이 조용히 죽어서 "기동 완료" 가 사실과 달라진다.
    for key in "${targets[@]}"; do
        stop_service "$key" || failed=1
    done
    if [ -n "$failed" ]; then
        echo
        echo "❌ 내려가지 않은 서비스가 있어 아무것도 기동하지 않았습니다."
        echo "   남은 프로세스를 정리한 뒤 다시 실행하세요 ($(basename "$0") status)."
        exit 1
    fi

    echo
    echo ">>> [2/3] 빌드"
    for key in "${targets[@]}"; do
        if ! build_service "$key"; then
            echo "❌ $(svc_label "$key" 2>/dev/null || echo "$key") 빌드 실패. 기동하지 않습니다."
            exit 1
        fi
    done

    echo
    echo ">>> [3/3] 기동"
    # 기동 직전에 터미널을 한 번 확인한다. start_service 안에서는 늦다 —
    # 거기서 run_terminal 은 백그라운드로 떨어져 실패가 전달되지 않는다.
    # 백그라운드 모드는 창을 쓰지 않으므로 이 검사가 필요 없다.
    if [ -z "$DEV_BACKGROUND" ] && ! have_terminal; then
        echo "❌ 실행 가능한 터미널을 찾을 수 없어 기동하지 못했습니다."
        echo "   빌드는 끝났습니다. 터미널을 쓸 수 있는 환경에서 다시 실행하세요."
        echo "   창 없이 띄우려면 DEV_BACKGROUND=1 을 주면 됩니다."
        exit 1
    fi
    for key in "${targets[@]}"; do
        start_service "$key"
    done

    echo
    echo "===================================================="
    echo "완료: ${targets[*]}"
    echo "===================================================="
}

#############################################
# 인자 해석
#############################################
# `watch` 는 지금은 일반 기동과 같다. 예전에는 watch 모드가 따로 있었지만 이제
# 모든 기동이 watch 기동이라 구분할 것이 없다. 손이 기억하는 이름이라 그대로
# 받아 준다 (`watch blazor` = `blazor`, `watch` 혼자 = 전체).
# dev.bat 의 :cmd_watch 와 같은 처리다.
[ "${1:-}" = "watch" ] && shift

COMMAND="${1:-all}"

case "$COMMAND" in
    help|-h|--help)
        print_usage
        exit 0
        ;;

    list)
        svc_keys
        exit 0
        ;;

    status)
        print_status
        exit 0
        ;;

    allstop)
        echo "===================================================="
        echo "   전체 중지"
        echo "===================================================="
        # 게이트웨이를 먼저 내려 외부 요청을 끊고 나머지를 정리한다.
        stop_failed=""
        for key in $(svc_keys); do
            stop_service "$key" || stop_failed=1
        done
        echo
        if [ -n "$stop_failed" ]; then
            echo "❌ 아직 떠 있는 서비스가 있습니다. $(basename "$0") status 로 확인하세요."
            exit 1
        fi
        echo "✅ 전체 중지 완료."
        exit 0
        ;;

    stop)
        shift
        if [ $# -eq 0 ]; then
            echo "❌ 중지할 서비스를 지정하세요. 전체를 내리려면 allstop 입니다."
            echo
            print_usage
            exit 1
        fi
        # 이름을 먼저 전부 검사한다. 하나라도 틀리면 아무것도 건드리지 않는다.
        targets=()
        app_targets=()
        for key in "$@"; do
            if app_exists "$key"; then
                app_targets+=("$key")
                continue
            fi
            if ! svc_exists "$key"; then
                echo "❌ 알 수 없는 서비스: $key   (사용 가능: $(svc_keys | tr '\n' ' ')$(app_keys | tr '\n' ' '))"
                exit 1
            fi
            targets+=("$(svc_alias "$key")")
        done
        shown=("${targets[@]}" "${app_targets[@]}")
        echo "===================================================="
        echo "   중지: ${shown[*]}"
        echo "===================================================="
        stop_failed=""
        for key in "${targets[@]}"; do
            stop_service "$key" || stop_failed=1
        done
        for key in "${app_targets[@]}"; do
            app_stop "$key" || stop_failed=1
        done
        echo
        if [ -n "$stop_failed" ]; then
            echo "❌ 아직 떠 있는 서비스가 있습니다. $(basename "$0") status 로 확인하세요."
            exit 1
        fi
        echo "✅ 중지 완료."
        exit 0
        ;;

    all)
        # 인자가 없거나 all 이면 기존 동작 그대로 — 전체 중지 후 전체 빌드·기동.
        if [ $# -gt 1 ]; then
            echo "❌ all 은 다른 이름과 함께 쓸 수 없습니다."
            exit 1
        fi
        echo "===================================================="
        echo "   JSini 관리 포털 — 전체 빌드 및 시작"
        echo "===================================================="
        # shellcheck disable=SC2046
        restart_services $(svc_default_keys)
        exit 0
        ;;

    *)
        # 서비스 이름들로 본다. 옛 이름은 svc_alias 가 지금 이름으로 바꿔 준다.
        # 앱(플레이어)은 서비스 표에 없으므로 따로 모아 뒤에 처리한다.
        # `<앱> build` 의 build 는 앞선 앱에 붙는 말이다.
        targets=()
        app_targets=()
        app_build=""
        for key in "$@"; do
            if [ "$key" = "build" ] && [ ${#app_targets[@]} -gt 0 ]; then
                app_build=1
                continue
            fi
            if app_exists "$key"; then
                app_targets+=("$key")
                continue
            fi
            if ! svc_exists "$key"; then
                echo "❌ 알 수 없는 서비스: $key"
                echo
                print_usage
                exit 1
            fi
            targets+=("$(svc_alias "$key")")
        done
        if [ ${#targets[@]} -gt 0 ]; then
            echo "===================================================="
            echo "   재기동: ${targets[*]}"
            echo "===================================================="
            restart_services "${targets[@]}"
        fi
        app_failed=""
        for key in "${app_targets[@]}"; do
            app_restart "$key" "$app_build" || app_failed=1
        done
        [ -n "$app_failed" ] && exit 1
        exit 0
        ;;
esac
