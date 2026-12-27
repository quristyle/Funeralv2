package com.quristyle.funeralv2_player

import android.annotation.SuppressLint
import android.app.UiModeManager
import android.content.Intent
import android.content.pm.PackageManager
import android.content.res.Configuration
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.view.WindowManager
import androidx.core.content.FileProvider
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import io.flutter.embedding.android.FlutterActivity
import io.flutter.embedding.engine.FlutterEngine
import io.flutter.plugin.common.MethodChannel
import java.io.File
import java.net.NetworkInterface
import java.security.MessageDigest
import java.security.SecureRandom
import java.util.Collections
import java.util.Locale

class MainActivity : FlutterActivity() {
    companion object {
        private const val IDENTITY_PREFS = "funeralv2_device_identity"
        private const val FALLBACK_MAC_KEY = "virtual_mac"
        private const val BROKEN_ANDROID_ID = "9774d56d682e549c"
        private val MAC_REGEX = Regex("^([0-9A-F]{2}:){5}[0-9A-F]{2}$")
        private val INVALID_MACS = setOf(
            "00:00:00:00:00:00",
            "02:00:00:00:00:00",
            "FF:FF:FF:FF:FF:FF",
        )
    }

    private val CHANNEL = "com.quristyle.funeralv2_player/device_info"

    /// 새 버전 설치용 채널. lib/services/update/update_service.dart 가 부른다.
    private val UPDATE_CHANNEL = "com.quristyle.funeralv2_player/update"

    // 화면이 꺼지면 활동이 멈추고 OS 가 프로세스를 얼려 통신까지 끊는다 — 주기 조회와 허브가
    // 함께 멎어 서버에는 OFFLINE 으로 보인다. 사이니지라 앱이 떠 있는 동안 화면을 켜 둔다.
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        hideSystemBars()
    }

    // 휴대폰·태블릿에서 상태바·내비게이션 바가 사이니지 위에 얹히지 않게 몰입 모드로 숨긴다.
    // 키보드·알림 창·앱 전환이 바를 되살리므로 창이 초점을 되찾을 때마다 다시 숨긴다.
    // TV 는 원래 바가 없어 아무 변화가 없다.
    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) hideSystemBars()
    }

    private fun hideSystemBars() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
            // 노치·펀치홀 쪽까지 그린다 — 안 그러면 바를 숨긴 자리에 검은 띠가 남는다.
            window.attributes = window.attributes.apply {
                layoutInDisplayCutoutMode =
                    WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
            }
        }
        WindowCompat.setDecorFitsSystemWindows(window, false)
        WindowInsetsControllerCompat(window, window.decorView).apply {
            hide(WindowInsetsCompat.Type.systemBars())
            systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        }
    }

    /** 리모컨으로 쓰는 TV 인지. 휴대폰·태블릿이면 설정 화면을 손가락·작은 화면에 맞춘다. */
    private fun isTelevision(): Boolean {
        val uiMode = getSystemService(UI_MODE_SERVICE) as? UiModeManager
        if (uiMode?.currentModeType == Configuration.UI_MODE_TYPE_TELEVISION) return true
        return packageManager.hasSystemFeature(PackageManager.FEATURE_LEANBACK) ||
            !packageManager.hasSystemFeature(PackageManager.FEATURE_TOUCHSCREEN)
    }

    override fun configureFlutterEngine(flutterEngine: FlutterEngine) {
        super.configureFlutterEngine(flutterEngine)
        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, CHANNEL).setMethodCallHandler { call, result ->
            when (call.method) {
                "getDeviceIdentity" -> {
                    val (mac, source) = resolveDeviceIdentity()
                    result.success(mapOf("mac" to mac, "source" to source))
                }
                "getMacAddress" -> {
                    val (mac, _) = resolveDeviceIdentity()
                    result.success(mac)
                }
                "getCpuTemperature" -> {
                    result.success(readCpuTemperatureCelsius())
                }
                "isTelevision" -> result.success(isTelevision())
                else -> result.notImplemented()
            }
        }

        MethodChannel(flutterEngine.dartExecutor.binaryMessenger, UPDATE_CHANNEL).setMethodCallHandler { call, result ->
            when (call.method) {
                "installAllowed" -> result.success(installAllowed())
                "openInstallSettings" -> {
                    try {
                        openInstallSettings()
                        result.success(null)
                    } catch (e: Exception) {
                        result.error("SETTINGS_FAILED", e.message, null)
                    }
                }
                "installApk" -> {
                    val path = call.argument<String>("path")
                    if (path.isNullOrEmpty()) {
                        result.error("NO_PATH", "설치 파일 경로가 없습니다.", null)
                    } else {
                        try {
                            installApk(path)
                            result.success(null)
                        } catch (e: Exception) {
                            result.error("INSTALL_FAILED", e.message, null)
                        }
                    }
                }
                else -> result.notImplemented()
            }
        }
    }

    /**
     * 이 앱에 "알 수 없는 앱 설치" 가 허용되어 있는지.
     *
     * API 26 부터는 앱별 권한이라 물어볼 수 있다. 그 이전은 기기 전체 설정이어서
     * 앱이 알 방법이 없으므로 허용된 것으로 본다 — 막혀 있으면 설치 화면 대신
     * 시스템이 안내를 띄운다.
     */
    private fun installAllowed(): Boolean {
        return if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            packageManager.canRequestPackageInstalls()
        } else {
            true
        }
    }

    /** "알 수 없는 앱 설치" 허용 설정 화면을 연다. */
    private fun openInstallSettings() {
        val intent = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            Intent(
                Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                Uri.parse("package:$packageName")
            )
        } else {
            Intent(Settings.ACTION_SECURITY_SETTINGS)
        }
        intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        startActivity(intent)
    }

    /**
     * 받아 둔 APK 의 시스템 설치 화면을 띄운다.
     *
     * **조용히 설치되지 않는다.** 시스템 앱이 아닌 앱은 사용자 확인 없이 패키지를
     * 깔 수 없다. 화면에 뜨는 확인을 사람이 눌러야 한다(TV 박스는 리모컨).
     *
     * API 24 부터 `file://` URI 를 다른 앱에 넘기면 FileUriExposedException 이 난다.
     * 그래서 FileProvider 로 `content://` URI 를 만들어 넘기고, 읽기 권한을
     * 인텐트에 함께 실어 준다.
     */
    private fun installApk(path: String) {
        val file = File(path)
        if (!file.exists()) {
            throw IllegalStateException("설치 파일이 없습니다: $path")
        }
        val uri = FileProvider.getUriForFile(this, "$packageName.fileprovider", file)
        val intent = Intent(Intent.ACTION_VIEW).apply {
            setDataAndType(uri, "application/vnd.android.package-archive")
            addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
            addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
        }
        startActivity(intent)
    }

    /**
     * 기기 식별 MAC 값을 결정한다.
     * 1) 실제 하드웨어 MAC (Android 10 이하 또는 접근 허용 기기, 이더넷 우선)
     * 2) ANDROID_ID 기반 로컬 관리 유니캐스트 MAC (Android 11+ 권장 대체)
     * 3) 영구 저장 가상 MAC (ANDROID_ID 마저 없는 환경 안전망)
     */
    private fun resolveDeviceIdentity(): Pair<String, String> {
        getHardwareMacAddress()?.let { return it to "hardware" }
        deriveMacFromAndroidId()?.let { return it to "android_id" }
        return getOrCreateFallbackMac() to "generated"
    }

    private fun getHardwareMacAddress(): String? {
        try {
            val rawInterfaces = NetworkInterface.getNetworkInterfaces()
            if (rawInterfaces != null) {
                val ordered = Collections.list(rawInterfaces).sortedBy { intf ->
                    val name = intf.name.lowercase(Locale.ROOT)
                    when {
                        name.startsWith("eth") -> 0
                        name.contains("eth") -> 1
                        name.startsWith("wlan") -> 2
                        name.contains("wlan") -> 3
                        else -> 4
                    }
                }
                for (intf in ordered) {
                    val name = intf.name.lowercase(Locale.ROOT)
                    if (!name.contains("eth") && !name.contains("wlan")) continue
                    val macBytes = intf.hardwareAddress ?: continue
                    if (macBytes.size != 6) continue
                    val macStr = formatMacBytes(macBytes)
                    if (isValidMac(macStr)) {
                        return macStr
                    }
                }
            }
        } catch (_: Exception) {
        }

        // 일부 구버전·제조사 Android TV 박스는 sysfs 직접 읽기가 열려 있다.
        for (path in listOf("/sys/class/net/eth0/address", "/sys/class/net/wlan0/address")) {
            try {
                val file = File(path)
                if (file.canRead()) {
                    val macStr = file.readText().trim().uppercase(Locale.ROOT)
                    if (isValidMac(macStr)) {
                        return macStr
                    }
                }
            } catch (_: Exception) {
            }
        }
        return null
    }

    /**
     * Android 11(API 30) 이상에서는 일반 앱이 하드웨어 MAC 을 읽을 수 없다.
     * 기기·앱 서명 조합별로 유지되는 ANDROID_ID 를 SHA-256 해시해
     * 재부팅·재설치 후에도 고정되는 로컬 관리 MAC 형식 식별값을 만든다.
     */
    @SuppressLint("HardwareIds")
    private fun deriveMacFromAndroidId(): String? {
        return try {
            val rawId = Settings.Secure.getString(contentResolver, Settings.Secure.ANDROID_ID)
                ?.trim()
                ?.lowercase(Locale.ROOT)
            if (rawId.isNullOrEmpty() || rawId == BROKEN_ANDROID_ID || rawId.all { it == '0' }) {
                return null
            }
            val digest = MessageDigest.getInstance("SHA-256")
                .digest("funeralv2_player:$rawId".toByteArray(Charsets.UTF_8))
            toLocallyAdministeredMac(digest.copyOfRange(0, 6))
        } catch (_: Exception) {
            null
        }
    }

    /** ANDROID_ID 를 읽을 수 없는 기기에서 앱 실행 간 일관성을 유지하기 위한 영구 가상 MAC. */
    private fun getOrCreateFallbackMac(): String {
        val prefs = getSharedPreferences(IDENTITY_PREFS, MODE_PRIVATE)
        val saved = prefs.getString(FALLBACK_MAC_KEY, null)?.trim()?.uppercase(Locale.ROOT)
        if (saved != null && isValidMac(saved)) {
            return saved
        }
        val randomBytes = ByteArray(6)
        SecureRandom().nextBytes(randomBytes)
        val generated = toLocallyAdministeredMac(randomBytes)
        prefs.edit().putString(FALLBACK_MAC_KEY, generated).apply()
        return generated
    }

    /**
     * IEEE 802 로컬 관리 유니캐스트 MAC(bit 1 = 1, bit 0 = 0)으로 변환한다.
     * 제조사 OUI 와 충돌하지 않으며 서버의 12자리 HEX MAC 정규화를 그대로 통과한다.
     */
    private fun toLocallyAdministeredMac(sixBytes: ByteArray): String {
        val bytes = sixBytes.copyOf(6)
        bytes[0] = ((bytes[0].toInt() and 0xFE) or 0x02).toByte()
        var mac = formatMacBytes(bytes)
        if (!isValidMac(mac)) {
            bytes[5] = 0x01
            mac = formatMacBytes(bytes)
        }
        return mac
    }

    private fun formatMacBytes(bytes: ByteArray): String =
        bytes.joinToString(":") { b -> String.format(Locale.ROOT, "%02X", b.toInt() and 0xFF) }

    private fun isValidMac(mac: String): Boolean =
        MAC_REGEX.matches(mac) && mac !in INVALID_MACS

    /**
     * Android 기기의 CPU 온도(°C)를 thermal sysfs 에서 읽는다.
     * CPU 관련 thermal_zone 을 우선 선택하며, SELinux 제한이나 센서 부재 시 null 을 반환한다.
     */
    private fun readCpuTemperatureCelsius(): Double? {
        val candidates = mutableListOf<Pair<Int, Double>>()
        val thermalDir = File("/sys/class/thermal")
        val zones = try {
            thermalDir.listFiles { f -> f.name.startsWith("thermal_zone") }
        } catch (_: Exception) {
            null
        }

        if (zones != null) {
            for (zone in zones) {
                val type = readFileTrimmed(File(zone, "type"))?.lowercase(Locale.ROOT) ?: ""
                val priority = thermalTypePriority(type)
                if (priority >= 99) continue
                val temp = parseThermalRaw(readFileTrimmed(File(zone, "temp")))
                if (temp != null) {
                    candidates.add(priority to temp)
                }
            }
        }

        if (candidates.isNotEmpty()) {
            candidates.sortBy { it.first }
            return candidates.first().second
        }

        val fallbackPaths = listOf(
            "/sys/devices/virtual/thermal/thermal_zone0/temp",
            "/sys/class/hwmon/hwmon0/temp1_input",
        )
        for (path in fallbackPaths) {
            val temp = parseThermalRaw(readFileTrimmed(File(path)))
            if (temp != null) return temp
        }
        return null
    }

    private fun readFileTrimmed(file: File): String? {
        return try {
            if (!file.canRead()) null else file.readText().trim()
        } catch (_: Exception) {
            null
        }
    }

    private fun thermalTypePriority(type: String): Int {
        if (type.isEmpty()) return 3
        val ignored = listOf("battery", "charger", "wifi", "wlan", "usb", "backlight", "ambient", "skin")
        if (ignored.any { type.contains(it) }) return 99
        if (type.contains("cpu") || type.contains("x86_pkg") || type.contains("coretemp")) return 0
        if (type.contains("soc") || type.contains("tsens") || type.contains("mtkts") ||
            type.contains("exynos") || type.contains("aml_thermal") || type.contains("rockchip")) return 1
        return 2
    }

    private fun parseThermalRaw(raw: String?): Double? {
        if (raw.isNullOrEmpty()) return null
        val value = raw.toDoubleOrNull() ?: return null
        val celsius = when {
            kotlin.math.abs(value) >= 1000.0 -> value / 1000.0
            kotlin.math.abs(value) >= 200.0 -> value / 10.0
            else -> value
        }
        if (celsius <= 0.0 || celsius > 150.0) return null
        return kotlin.math.round(celsius * 10.0) / 10.0
    }
}
