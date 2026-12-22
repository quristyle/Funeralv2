@echo off
chcp 65001 > nul
setlocal enabledelayedexpansion
:: ============================================================
:: JSini portal - dev server launcher (Windows)
:: ============================================================
::
:: KEEP THIS FILE PURE ASCII. Do not write Korean here.
::
:: cmd.exe advances through a batch file by BYTE offset but measures line
:: length in CHARACTERS. With UTF-8 Korean (3 bytes per glyph) the two drift
:: apart and cmd starts executing the TAIL of comment lines:
::
::     C:\Funeralv2^>h file       ...        (from ':: dev.bat auth file ...')
::     'h' is not recognized as an internal or external command
::
:: The drift grows with every multi-byte glyph earlier in the file, so it
:: only shows up once the file passes some size. Neither `chcp 65001` nor a
:: BOM fixes it - a BOM actually breaks `@echo off`. Staying ASCII removes
:: the cause. Korean prose belongs in CLAUDE.md, not in this file.
::
:: ------------------------------------------------------------
:: Usage (mirrors backend_run_ubuntu.sh / backend_run_mac.sh)
::   dev.bat                 restart everything (stop -^> build -^> start)
::   dev.bat auth            restart AuthServer only
::   dev.bat auth file       several names are allowed
::   dev.bat site web        public site only (backend :5480 + front :5556)
::   dev.bat blazor          work portal only (:5557)
::   dev.bat stop auth       stop AuthServer only
::   dev.bat allstop         stop everything
::   dev.bat status          show what is up
::   dev.bat help            this help
::   dev.bat player          funeral player, Windows build (see APP_KEYS)
::   dev.bat player build    flutter build windows first, then run it
::   dev.bat stop player     close that player
::
:: Restarting one service builds only that service.
::
:: ------------------------------------------------------------
:: How this differs from the Linux/macOS scripts
::   - Stopping is delegated to scripts\dev-stop.ps1. Windows has no /proc,
::     so processes cannot be picked by working directory, and batch cannot
::     walk up the parent chain. That script uses port + image path + parent
::     chain to do the same job.
::   - Services start with `dotnet watch run`. EVERY service runs in watch
::     mode, so edits apply without a restart (Hot Reload).
::
:: ------------------------------------------------------------
:: Two things to know about watch mode
::   - A watched service holds its own DLLs, so `dotnet build` from another
::     window fails with MSB3027. Stop that service first
::     (dev.bat stop ^<service^>).
::   - Rude edits (adding a type, changing a signature) restart the service
::     instead of prompting (DOTNET_WATCH_RESTART_ON_RUDE_EDIT).
::
:: ------------------------------------------------------------
:: Background mode (DEV_BACKGROUND=1)
::   Services start without a window and log into logs\^<name^>.log.
::   The dev control panel (devui.cmd -^> scripts\devui\server.py) calls
::   this script that way, one job per service, so builds can overlap -
::   builds queue on a lock directory (see :build_lock).
:: ============================================================

set "EXITCODE=0"

set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"

set "SECRETS_FILE=%ROOT_DIR%\scripts\secrets.env"
set "LOG_DIR=%ROOT_DIR%\logs"
set "BUILD_LOCK=%LOG_DIR%\.build.lock"

:: Start command for every service.
::
:: NO `--no-build` here. Watch compiles and swaps the assembly itself; if the
:: initial build is skipped it has no baseline to diff against.
::
:: Change this to `dotnet run --no-build` only to reproduce the production
:: launch path (no watching).
set "START_CMD=dotnet watch run"

:: funeralv2_player browser build (Flutter web dev server, hot reload).
:: Port 5555 is not a free choice - the debug web build calls the gateway at
:: :5265 directly, and the gateway CORS policy allows that one origin only.
:: Change the port and every API call is blocked.
set "PLAYER_WEB_CMD=flutter run -d web-server --web-port 5555 --web-hostname 127.0.0.1"

:: ------------------------------------------------------------
:: Load scripts\secrets.env into this script's environment when present.
:: The windows opened by `start` inherit it, so no service reads it itself.
:: (ASP.NET Core maps Jwt__Key to the Jwt:Key setting, and environment
::  variables win over appsettings.)
::
:: Note: delayed expansion is on, so a `!` inside a value disappears.
::       Escape it as `^^!` in secrets.env if a password contains one.
::       (The Linux/macOS scripts have no such restriction.)
:: ------------------------------------------------------------
if exist "%SECRETS_FILE%" (
    for /f "usebackq eol=# tokens=1,* delims==" %%a in ("%SECRETS_FILE%") do (
        if not "%%a"=="" set "%%a=%%b"
    )
    echo [INFO] loaded scripts\secrets.env into the environment.
)

:: ============================================================
:: Service table
:: ============================================================
::
:: Format: label(window title)^|relative path^|port^|SERVER_NAME^|start command
::
:: To add a service, put its name in SVC_KEYS and add one SVC_^<name^> line.
:: Build, start, stop and status all read this table.
:: Start order follows the order of SVC_KEYS.
::
:: Every service starts with %START_CMD%. The front end is .NET now too -
:: the Vue/pnpm portal is gone and the Blazor shell (:5557) took its place.
::
::   blazor  work portal shell (:5557). Eight work MFEs live in this one process.
::   web     public site (:5556). Separate site, unrelated to the portal.
set "SVC_KEYS=gateway auth funeral ai file helpdesk projmng site notify life cargo mcp console blazor web playerweb"

:: What `dev.bat all` starts = everything.
::
:: Blazor was missing from this list for a while, back when each work app was
:: its own process and starting all of them opened nineteen windows. There is
:: one shell now, and since the Vue portal is gone, leaving it out means the
:: portal does not come up at all.
set "SVC_KEYS_DEFAULT=gateway auth funeral ai file helpdesk projmng site notify life cargo mcp console blazor web"

:: Group alias. `mfe` is muscle memory, kept alive - it now means the shell.
set "GROUP_mfe=blazor"

set "SVC_gateway=API Gateway|ApiGateway|5265|GATEWAY|%START_CMD%"
set "SVC_auth=Auth Server|microservices\AuthServer|5264|AUTH|%START_CMD%"
set "SVC_funeral=funeralv2 API|microservices\funeralv2Api|5320|FUNERALV2|%START_CMD%"
set "SVC_ai=AI Agent Server|microservices\AIAgentServer|5029|AI_AGENT|%START_CMD%"
set "SVC_file=File Server|microservices\FileServer|5350|FILE_API|%START_CMD%"
set "SVC_helpdesk=HelpDesk Server|microservices\HelpDeskServer|5400|HELPDESK|%START_CMD%"
set "SVC_projmng=ProjMng Server|microservices\ProjMngServer|5450|PROJMNG|%START_CMD%"
set "SVC_site=Site Server|microservices\SiteServer|5480|SITE_API|%START_CMD%"
:: Notifications (push / email). Portal, funeral and helpdesk share it (D8-A).
set "SVC_notify=Notification Server|microservices\NotificationServer|5460|NOTIFY|%START_CMD%"
:: LifeEnv (weather / birthdays). Ported from GHUB.
set "SVC_life=LifeEnv Server|microservices\LifeEnvServer|5490|LIFEENV|%START_CMD%"
:: CargoTrust (JSini transport - freight client trust info).
set "SVC_cargo=CargoTrust Server|microservices\CargoTrustServer|5500|CARGOTRUST|%START_CMD%"
:: MCP tool server (web search, page fetch). AIAgentServer connects as a client.
set "SVC_mcp=MCP Tool Server|microservices\McpServer|5510|MCP_TOOLS|%START_CMD%"

:: Ops console :5558 - starts and stops the MSA (admin.jsini.co.kr). References
:: nothing else in this repo. Needs a Docker socket; on Windows dev boxes there
:: usually is none, so the list comes up empty with a note. That is not a fault.
set "SVC_console=Ops Console|admin\JSini.AdminConsole|5558|ADMIN_CONSOLE|%START_CMD%"

:: ------------------------------------------------------------
:: Front end (web\)
::
:: Work portal shell :5557 - six work MFEs (funeral, helpdesk, admin, site,
:: lifeenv, projmng) live in this one process. Modules are composed at build
:: time (ProjectReference in the shell csproj) and the shell scans the
:: assemblies to register them.
set "SVC_blazor=Blazor Work Portal|web\src\Shell\JSini.Web.Shell|5557|PORTAL_SHELL|%START_CMD%"

:: Public site :5556 - static SSR only, no auth, unrelated to the portal.
:: Replaces the old Vue build (fronts/apps/jsini-site).
set "SVC_web=Public Site|web\src\Site\JSini.PublicSite|5556|PUBLIC_SITE|%START_CMD%"

:: Browser build of the memorial player. Not a .NET service - flutter serves it.
:: Deliberately left out of SVC_KEYS_DEFAULT: the first flutter web build takes
:: minutes and backend work never needs it. Start it from the panel or
:: `dev.bat playerweb` when you want to look at the player in Chrome.
::   http://localhost:5555/?device=<device code>
set "SVC_playerweb=Player (browser)|funeralv2_player|5555|PLAYER_WEB|%PLAYER_WEB_CMD%"

:: ------------------------------------------------------------
:: Desktop apps (Windows only) - not services, so not in SVC_KEYS.
::
:: Format: label^|relative path. No port: up/down is decided by the process,
:: by scripts\dev-player.ps1 (only the exe under this repo's build\windows).
:: Restart-all and allstop leave it alone on purpose - a full restart
:: should not pop a player window over the screen.
::
:: The player is a window you look at, so it is never hidden. It runs the
:: newest exe already built (Release or Debug); `player build` rebuilds the
:: Release one first. Not `flutter run`: that keeps an interactive session
:: attached, so the panel job would never end and could not be stopped.
set "APP_KEYS=player"
set "APP_player=Funeral Player (Windows)|funeralv2_player"

:: ============================================================
:: Argument parsing
:: ============================================================
set "CMD=%~1"
if "%CMD%"=="" set "CMD=all"

if /i "%CMD%"=="help"    goto cmd_help
if /i "%CMD%"=="-h"      goto cmd_help
if /i "%CMD%"=="--help"  goto cmd_help
if /i "%CMD%"=="/?"      goto cmd_help
if /i "%CMD%"=="list"    goto cmd_list
if /i "%CMD%"=="status"  goto cmd_status
if /i "%CMD%"=="allstop" goto cmd_allstop
if /i "%CMD%"=="stop"    goto cmd_stop
if /i "%CMD%"=="watch"   goto cmd_watch
if /i "%CMD%"=="all"     goto cmd_all
goto cmd_restart

:: ------------------------------------------------------------
:cmd_help
call :print_usage
goto end

:: ------------------------------------------------------------
:cmd_list
for %%k in (%SVC_KEYS% %APP_KEYS%) do echo %%k
goto end

:: ------------------------------------------------------------
:cmd_status
call :print_status
goto end

:: ------------------------------------------------------------
:cmd_allstop
echo ====================================================
echo    Stop all
echo ====================================================
set "STOP_FAILED="
for %%k in (%SVC_KEYS%) do (
    call :stop_service %%k
    if errorlevel 1 set "STOP_FAILED=1"
)
echo.
if defined STOP_FAILED (
    echo [ERROR] some services are still up. Check with: dev.bat status
    set "EXITCODE=1"
) else (
    echo [SUCCESS] all stopped.
)
goto end

:: ------------------------------------------------------------
:cmd_stop
shift
if "%~1"=="" (
    echo [ERROR] name the service to stop. Use allstop to stop everything.
    echo.
    call :print_usage
    set "EXITCODE=1"
    goto end
)

:: Validate every name first. If one is wrong, touch nothing.
set "TARGETS="
set "STOP_PLAYER="
:stop_collect
if "%~1"=="" goto stop_collected
if /i "%~1"=="player" (
    set "STOP_PLAYER=1"
    shift
    goto stop_collect
)
call :svc_exists %~1
if errorlevel 1 (
    echo [ERROR] unknown service: %~1
    echo         available: %SVC_KEYS% %APP_KEYS%   ^(front is the old name of portal^)
    set "EXITCODE=1"
    goto end
)
set "TARGETS=!TARGETS! !ALIAS_OUT!"
shift
goto stop_collect

:stop_collected
set "STOP_TITLE=!TARGETS!"
if defined STOP_PLAYER set "STOP_TITLE=!STOP_TITLE! player"
echo ====================================================
echo    Stop:!STOP_TITLE!
echo ====================================================
set "STOP_FAILED="
for %%k in (!TARGETS!) do (
    call :stop_service %%k
    if errorlevel 1 set "STOP_FAILED=1"
)
if defined STOP_PLAYER (
    call :player_stop
    if errorlevel 1 set "STOP_FAILED=1"
)
echo.
if defined STOP_FAILED (
    echo [ERROR] some services are still up. Check with: dev.bat status
    set "EXITCODE=1"
) else (
    echo [SUCCESS] stopped.
)
goto end

:: ------------------------------------------------------------
:cmd_all
if not "%~2"=="" (
    echo [ERROR] all cannot be combined with service names.
    set "EXITCODE=1"
    goto end
)
echo ====================================================
echo    JSini portal - build and start everything
echo ====================================================
set "TARGETS=%SVC_KEYS_DEFAULT%"
call :restart_services
goto end

:: ------------------------------------------------------------
:: watch - the same thing as a normal start now.
::
:: There used to be a separate watch mode. Every start is a watch start
:: today, so there is nothing to distinguish. The keyword stays because it
:: is muscle memory (`dev.bat watch blazor` = `dev.bat blazor`).
:: ------------------------------------------------------------
:cmd_watch
shift
if "%~1"=="" goto cmd_all
goto cmd_restart

:: ------------------------------------------------------------
:cmd_restart
set "TARGETS="
set "RUN_PLAYER="
set "PLAYER_BUILD="
:restart_collect
if "%~1"=="" goto restart_collected
if /i "%~1"=="player" (
    set "RUN_PLAYER=1"
    if /i "%~2"=="build" (
        set "PLAYER_BUILD=1"
        shift
    )
    shift
    goto restart_collect
)
call :svc_exists %~1
if errorlevel 1 (
    echo [ERROR] unknown service: %~1
    echo.
    call :print_usage
    set "EXITCODE=1"
    goto end
)
set "TARGETS=!TARGETS! !ALIAS_OUT!"
shift
goto restart_collect

:restart_collected
if defined TARGETS (
    echo ====================================================
    echo    Restart:!TARGETS!
    echo ====================================================
    call :restart_services
    if errorlevel 1 goto end
)
if defined RUN_PLAYER call :player_restart
goto end

:: ============================================================
:: Service table lookup
:: ============================================================

:: Fills SVC_LABEL / SVC_DIR / SVC_PORT / SVC_NAME / SVC_CMD.
:svc_get
set "SVC_LABEL="
set "SVC_DIR="
set "SVC_PORT="
set "SVC_NAME="
set "SVC_CMD="
for /f "tokens=1-5 delims=|" %%a in ("!SVC_%~1!") do (
    set "SVC_LABEL=%%a"
    set "SVC_DIR=%ROOT_DIR%\%%b"
    set "SVC_PORT=%%c"
    set "SVC_NAME=%%d"
    set "SVC_CMD=%%e"
)
exit /b 0

:: Check the name against the table. errorlevel 1 when unknown.
::
:: Old names are accepted so nobody with muscle memory sees an error.
::   front, portal -^> blazor  (the Blazor shell took over the Vue portal)
::   mfe           -^> blazor  (group name from when each app was a process)
:: The real name comes back in ALIAS_OUT; the caller appends it to TARGETS,
:: so returning several names at once works too.
:svc_exists
set "ALIAS_OUT=%~1"
if /i "%~1"=="front" set "ALIAS_OUT=blazor"
if /i "%~1"=="portal" set "ALIAS_OUT=blazor"
if /i "%~1"=="mfe" (
    set "ALIAS_OUT=%GROUP_mfe%"
    exit /b 0
)
if not defined SVC_!ALIAS_OUT! exit /b 1
exit /b 0

:: ============================================================
:: Finding and stopping processes
:: ============================================================
::
:: scripts\dev-stop.ps1 does the finding and killing, because batch cannot.
::   - A service is a stack of shell -^> launcher -^> process, and the port is
::     held by the bottom child. Batch cannot walk up to the parents, so the
::     upper shells would survive.
::   - taskkill exit codes cannot be trusted. A window-title filter returns 0
::     even when nothing matched, and /T intermittently returns access denied.
:: The details are in that file's header.
::
:: The helper prints one line: NOT_RUNNING ^| STOPPED ^| FAILED pid=...
:: The result lands in STOP_RESULT (restart_services reads it).
:stop_service
call :svc_get %~1
set "STOP_RESULT="
set "STOP_DETAIL="

:: Extra arguments for the stop helper.
set "STOP_ARGS="

for /f "usebackq tokens=1,*" %%a in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%ROOT_DIR%\scripts\dev-stop.ps1" -Port !SVC_PORT! -Dir "!SVC_DIR!" !STOP_ARGS!`) do (
    set "STOP_RESULT=%%a"
    set "STOP_DETAIL=%%b"
)

if "!STOP_RESULT!"=="STOPPED" (
    echo    [OK] !SVC_LABEL! stopped
    exit /b 0
)
if "!STOP_RESULT!"=="NOT_RUNNING" (
    echo    [--] !SVC_LABEL! - was not running
    exit /b 0
)
:: Marked [XX] on purpose: delayed expansion is on, so a literal `!` here
:: would eat the following !variable!.
if "!STOP_RESULT!"=="FAILED" (
    echo    [XX] !SVC_LABEL! - could not stop ^(!STOP_DETAIL!^)
    exit /b 1
)

:: The helper itself failed. Better to say so than to report "not running".
echo    [XX] !SVC_LABEL! - state unknown ^(scripts\dev-stop.ps1 failed^)
exit /b 1

:: ============================================================
:: Build / start
:: ============================================================
:build_service
call :svc_get %~1

:: The browser player is a Flutter app, so `dotnet build` has nothing to do
:: here. Resolving packages is the equivalent step, and it also puts flutter
:: on PATH for the start that follows.
if /i "%~1"=="playerweb" (
    call :find_flutter
    if errorlevel 1 (
        echo [ERROR] flutter was not found. Put it on PATH or set FLUTTER_ROOT.
        exit /b 1
    )
    echo    - resolving packages for !SVC_LABEL! ^(flutter pub get^) ...
    pushd "!SVC_DIR!"
    call flutter pub get
    set "BUILD_RC=!errorlevel!"
    popd
    if not "!BUILD_RC!"=="0" exit /b 1
    exit /b 0
)

echo    - building !SVC_LABEL! ...
if defined DEV_BACKGROUND call :build_lock
pushd "!SVC_DIR!"
dotnet build
set "BUILD_RC=!errorlevel!"
popd
if defined DEV_BACKGROUND rmdir "%BUILD_LOCK%" 2>nul
if not "!BUILD_RC!"=="0" exit /b 1
exit /b 0

:: Queue builds when several jobs run at once (background mode only).
:: Two builds touching a shared project (microservices\Common) at the same
:: moment corrupt its obj\ folder. mkdir is atomic, so the directory is the
:: lock. A lock left by a killed job is ignored after 10 minutes.
:build_lock
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%" 2>nul
set "LOCK_WAIT=0"
:build_lock_try
mkdir "%BUILD_LOCK%" 2>nul && exit /b 0
if "!LOCK_WAIT!"=="0" echo      ^(waiting for another build to finish...^)
set /a LOCK_WAIT+=1
if !LOCK_WAIT! geq 600 (
    echo      [WARN] waited 10 minutes. Building without the lock.
    exit /b 0
)
ping -n 2 127.0.0.1 > nul
goto build_lock_try

:start_service
call :svc_get %~1

:: `dev.bat playerweb` goes through build first, but a plain start (panel
:: "start", or a retry after a failed build) can land here with flutter
:: still off PATH.
if /i "%~1"=="playerweb" (
    call :find_flutter
    if errorlevel 1 (
        echo [ERROR] flutter was not found. Put it on PATH or set FLUTTER_ROOT.
        exit /b 1
    )
)

set "SERVER_NAME=!SVC_NAME!"

:: Start in watch mode. Edits apply without a restart.
::
:: DO NOT turn this off. It used to be pinned to 0 here, so switching the
:: start command to `dotnet watch` did not actually enable hot reload -
:: it showed up as "started with watch, why does nothing change".
set "DOTNET_WATCH_HOT_RELOAD=1"

:: Rude edits (new type, changed signature) restart instead of prompting.
:: A prompt would freeze the service until someone looks at the window.
set "DOTNET_WATCH_RESTART_ON_RUDE_EDIT=1"

if defined DEV_BACKGROUND goto start_service_bg

start "!SVC_LABEL!" /D "!SVC_DIR!" cmd /k !SVC_CMD!
echo    [OK] !SVC_LABEL! started ^(port !SVC_PORT! - watching, edits apply^)
timeout /t 2 /nobreak > nul
exit /b 0

:: No window: shares the caller's (hidden) console, output goes to the log.
:: The command line stays `cmd /c dotnet watch run ...` - dev-stop.ps1
:: recognises that shape as the top of the service chain.
:: ping instead of timeout: timeout refuses to run with redirected input.
:start_service_bg
if not exist "%LOG_DIR%" mkdir "%LOG_DIR%"
start "" /B /D "!SVC_DIR!" cmd /d /c "!SVC_CMD! > "%LOG_DIR%\%~1.log" 2>&1" < nul
echo    [OK] !SVC_LABEL! started ^(port !SVC_PORT! - watching, background, log logs\%~1.log^)
ping -n 3 127.0.0.1 > nul
exit /b 0

:: ============================================================
:: Restart (the services collected in TARGETS)
:: ============================================================
:restart_services
echo.
echo ^>^>^> [1/3] stop
:: Stop here if anything failed to go down. Starting while the old process
:: still holds the port makes the new one die quietly, so "started" would
:: not match reality.
set "STOP_FAILED="
for %%k in (!TARGETS!) do (
    call :stop_service %%k
    if errorlevel 1 set "STOP_FAILED=1"
)
if defined STOP_FAILED (
    echo.
    echo [ERROR] some services would not stop, so nothing was started.
    echo         Clean up the leftover processes and run again.
    set "EXITCODE=1"
    exit /b 1
)

echo.
echo ^>^>^> [2/3] build
for %%k in (!TARGETS!) do (
    call :build_service %%k
    if errorlevel 1 (
        echo [ERROR] %%k failed to build. Nothing was started.
        set "EXITCODE=1"
        exit /b 1
    )
)

echo.
echo ^>^>^> [3/3] start
for %%k in (!TARGETS!) do call :start_service %%k

echo.
echo ====================================================
echo Done:!TARGETS!
if defined DEV_BACKGROUND (
    echo Each service logs into logs\^<name^>.log.
) else (
    echo Each service logs into its own new window.
)
echo ====================================================
exit /b 0

:: ============================================================
:: Player (Windows build of funeralv2_player)
:: ============================================================
:: Stop -^> (build) -^> start. A running player locks its exe, so a build
:: has to wait for the stop. With no exe built yet, it builds once.
:player_restart
echo.
echo ^>^>^> player ^(Windows^)
call :player_stop
if errorlevel 1 (
    echo [ERROR] the old player would not close, so nothing was started.
    set "EXITCODE=1"
    exit /b 1
)
if not defined PLAYER_BUILD (
    set "PLAYER_EXE="
    for /f "usebackq delims=" %%e in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%ROOT_DIR%\scripts\dev-player.ps1" -Action exe -Root "%ROOT_DIR%"`) do set "PLAYER_EXE=%%e"
    if not defined PLAYER_EXE (
        echo    [--] no Windows build yet - building it first
        set "PLAYER_BUILD=1"
    )
)
if defined PLAYER_BUILD (
    call :player_build
    if errorlevel 1 (
        echo [ERROR] the player failed to build. Nothing was started.
        set "EXITCODE=1"
        exit /b 1
    )
)
call :player_start
if errorlevel 1 (
    set "EXITCODE=1"
    exit /b 1
)
exit /b 0

:: flutter is not always on PATH (run_player.bat assumes C:\dev\flutter).
:player_build
call :find_flutter
if errorlevel 1 (
    echo [ERROR] flutter was not found. Put it on PATH or set FLUTTER_ROOT.
    exit /b 1
)
echo    - building the player ^(flutter build windows --release^) ...
pushd "%ROOT_DIR%\funeralv2_player"
call flutter build windows --release
set "BUILD_RC=!errorlevel!"
popd
if not "!BUILD_RC!"=="0" exit /b 1
exit /b 0

:find_flutter
where flutter > nul 2>&1 && exit /b 0
if defined FLUTTER_ROOT if exist "%FLUTTER_ROOT%\bin\flutter.bat" (
    set "PATH=%FLUTTER_ROOT%\bin;!PATH!"
    exit /b 0
)
if exist "C:\dev\flutter\bin\flutter.bat" (
    set "PATH=C:\dev\flutter\bin;!PATH!"
    exit /b 0
)
exit /b 1

:player_start
set "P_RESULT="
set "P_DETAIL="
for /f "usebackq tokens=1,*" %%a in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%ROOT_DIR%\scripts\dev-player.ps1" -Action start -Root "%ROOT_DIR%"`) do (
    set "P_RESULT=%%a"
    set "P_DETAIL=%%b"
)
if "!P_RESULT!"=="STARTED" (
    echo    [OK] player started ^(!P_DETAIL!^)
    echo         console output: logs\player.log
    exit /b 0
)
if "!P_RESULT!"=="NO_EXE" (
    echo    [XX] player - no exe under funeralv2_player\build\windows
    exit /b 1
)
echo    [XX] player - did not come up ^(!P_DETAIL!^). See logs\player.log
exit /b 1

:player_stop
set "P_RESULT="
set "P_DETAIL="
for /f "usebackq tokens=1,*" %%a in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%ROOT_DIR%\scripts\dev-player.ps1" -Action stop -Root "%ROOT_DIR%"`) do (
    set "P_RESULT=%%a"
    set "P_DETAIL=%%b"
)
if "!P_RESULT!"=="STOPPED" (
    echo    [OK] player closed
    exit /b 0
)
if "!P_RESULT!"=="NOT_RUNNING" (
    echo    [--] player - was not running
    exit /b 0
)
if "!P_RESULT!"=="FAILED" (
    echo    [XX] player - could not close ^(!P_DETAIL!^)
    exit /b 1
)
echo    [XX] player - state unknown ^(scripts\dev-player.ps1 failed^)
exit /b 1

:: ============================================================
:: Output
:: ============================================================
:print_usage
echo Usage: dev.bat [command ^| service...]
echo.
echo   ^(none^)              restart everything - stop, build, start
echo   all                 same as above
echo   ^<service^> [^<svc^>]   restart those services - builds only those
echo   watch ^<service^>...  same as above - every start is a watch start
echo   stop ^<service^>...   stop those services
echo   allstop             stop everything
echo   status              show what is up
echo   list                list service names
echo   help                this help
echo.
echo Services
for %%k in (%SVC_KEYS%) do (
    call :svc_get %%k
    call :pad10 %%k
    echo   !PADDED! !SVC_LABEL! - port !SVC_PORT!
)
echo.
echo Windows apps ^(not part of restart-all / allstop^)
echo   player     Funeral Player ^(Windows^) - newest built exe, window shown
echo              player build = flutter build windows --release, then run
echo.
echo Examples
echo   dev.bat auth              restart AuthServer only
echo   dev.bat site web          restart the site backend ^(:5480^) and front ^(:5556^)
echo   dev.bat projmng blazor    restart the ProjMng backend and the work portal
echo   dev.bat blazor            restart the work portal only ^(:5557^)
echo   dev.bat stop helpdesk     stop helpdesk only
echo   dev.bat allstop           stop everything
echo   dev.bat player            run the player ^(Windows build^)
echo   dev.bat stop player       close it
exit /b 0

:print_status
echo ====================================================
echo    Service status
echo ====================================================
echo   name       port   state  service
echo   ---------- ----   -----  -------
for %%k in (%SVC_KEYS%) do (
    call :svc_get %%k
    set "STATE=DOWN  "
    netstat -ano | findstr /r /c:"LISTENING" | findstr ":!SVC_PORT! " > nul 2>&1
    if not errorlevel 1 set "STATE=UP    "
    call :pad10 %%k
    call :pad6 "!SVC_PORT!"
    echo   !PADDED! !PADDED6! !STATE! !SVC_LABEL!
)
set "STATE=DOWN  "
for /f "usebackq tokens=1" %%a in (`powershell -NoProfile -ExecutionPolicy Bypass -File "%ROOT_DIR%\scripts\dev-player.ps1" -Action status -Root "%ROOT_DIR%"`) do (
    if "%%a"=="UP" set "STATE=UP    "
)
call :pad10 player
echo   !PADDED! -      !STATE! Funeral Player ^(Windows^)
echo.
exit /b 0

:: Column padding. ASCII only in these columns so the widths line up.
:pad10
set "PADDED=%~1          "
set "PADDED=!PADDED:~0,10!"
exit /b 0

:pad6
set "PADDED6=%~1      "
set "PADDED6=!PADDED6:~0,6!"
exit /b 0

:: ============================================================
:end
endlocal & exit /b %EXITCODE%
