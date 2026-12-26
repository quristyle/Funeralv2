namespace JSini.PublicSite.Site;

/// <summary>화면에 붙박인 문구. 이 사이트 문구는 대부분 DB(site.sections)에서 오고, 여기 남는 것은 메뉴 이름처럼 코드에 붙은 몇 개뿐이라 번역 라이브러리를 얹지 않는다. 언어를 늘리면 Locales 와 All 에 한 줄씩 더한다.</summary>
public static class SiteMessages
{
    /// <summary>지원하는 언어. 주소의 첫 조각이 이 값이다.</summary>
    public static readonly string[] Locales = ["ko", "en"];

    /// <summary>언어를 못 알아볼 때 쓰는 값.</summary>
    public const string DefaultLocale = "ko";

    /// <summary>바깥에서 들어온 문자열을 아는 값으로만 좁힌다. 주소의 언어 조각은 아무렇게나 칠 수 있어, 좁히지 않으면 사전 조회가 KeyNotFoundException 으로 죽는다.</summary>
    public static string Normalize(string? value) =>
        value is not null && Locales.Contains(value, StringComparer.OrdinalIgnoreCase)
            ? value.ToLowerInvariant()
            : DefaultLocale;

    /// <summary>이 언어의 문구.</summary>
    public static Messages For(string? locale) => All[Normalize(locale)];

    /// <summary>다른 언어 코드. 언어 전환 링크가 쓴다.</summary>
    public static string Other(string? locale) => Normalize(locale) == "ko" ? "en" : "ko";

    private static readonly Dictionary<string, Messages> All = new(StringComparer.Ordinal)
    {
        ["ko"] = new Messages
        {
            Nav = new NavMessages
            {
                Home = "홈",
                About = "회사소개",
                Work = "구축 사례",
                News = "뉴스",
                Downloads = "자료실",
                Contact = "문의",
                Portal = "업무 포털",
            },
            Hero = new HeroMessages
            {
                Eyebrow = "납품에서 끝나지 않습니다",
                Headline = "만들고,\n계속 함께 갑니다",
                Lead = "업무 시스템을 만들어 납품하고, 그 뒤로도 유지보수 · 업그레이드 · 보수 관리를 이어 갑니다. 헬프데스크를 직접 운영해 언제든 닿을 수 있게 두었습니다.",
                Cta = "구축 사례 보기",
            },
            Work = new WorkMessages
            {
                Title = "구축 사례",
                Lead = "만들어 납품하고 지금도 함께 운영하는 시스템들입니다. 고객사와의 약속에 따라 이름 대신 분야로 적습니다.",
                CtaLead = "쓰고 계신 시스템도\n같은 방식으로 이어받습니다",
                MockupNote = "실제 화면을 본뜬 재현 이미지입니다. 표시된 자료는 모두 가상입니다.",
            },
            Common = new CommonMessages
            {
                ReadMore = "자세히",
                Download = "내려받기",
                Empty = "등록된 내용이 없습니다.",
                BackToList = "목록으로",
                LangLabel = "언어",
            },
            Player = new PlayerMessages
            {
                Category = "빈소 디스플레이",
                Title = "빈소 디스플레이 플레이어",
                Desc = "빈소·안내 화면에 띄우는 플레이어입니다. 설치한 뒤 설정에서 서버 주소 https://portal.jsini.co.kr 과 포털에 등록한 장비 코드를 넣습니다.",
                Preparing = "설치 파일을 준비하고 있습니다. 잠시 뒤 다시 확인해 주십시오.",
                AllFiles = "전체 파일",
                Windows = "Windows",
                WindowsDesc = "Windows 10/11 64비트(x64). 압축을 풀고 funeralv2_player.exe 를 실행합니다.",
                RaspberryPi = "라즈베리파이",
                RaspberryPiDesc = "Raspberry Pi OS 64비트(Debian 13, Pi 4 이상). sudo apt install ./내려받은파일.deb 후 재부팅합니다.",
                UbuntuX64 = "Ubuntu x64",
                UbuntuX64Desc = "Ubuntu 24.04 LTS 64비트(미니PC). sudo apt install ./내려받은파일.deb 후 재부팅합니다.",
                UbuntuArm64 = "Ubuntu arm64",
                UbuntuArm64Desc = "Ubuntu 24.04 LTS arm64(Jetson 등). sudo apt install ./내려받은파일.deb 후 재부팅합니다.",
                LowEndArm64Video = "저사양 보드 (영상 있음)",
                LowEndArm64VideoDesc = "Armbian / Debian 12 arm64 보드. 배경 영상과 추모곡을 재생합니다. RAM 1GB 급 보드(X96 Mini 등)에서는 영상이 끊길 수 있습니다 — 그때는 아래 「영상 없음」을 받습니다. sudo apt install ./내려받은파일.deb 후 재부팅합니다.",
                LowEndArm64 = "저사양 보드 (영상 없음)",
                LowEndArm64Desc = "Armbian / Debian 12 arm64, RAM 1GB 급 TV 박스(X96 Mini · Amlogic S905W 등). 배경 영상과 추모곡을 재생하지 않는 경량 빌드입니다 — 영정 · 호실안내처럼 이미지와 글자만 쓰는 자리에 씁니다. sudo apt install ./내려받은파일.deb 후 재부팅합니다.",
                Android = "Android TV",
                AndroidDesc = "Android 5.0 이상(TV 박스 · 태블릿). 알 수 없는 출처 설치를 허용한 뒤 APK 로 설치합니다.",
            },
            Dl = new DownloadsMessages
            {
                Lead = "쓰는 장비에 맞는 설치 파일을 고르십시오. 장비 앞에서 그대로 칠 수 있는 한 줄짜리 설치 명령도 함께 둡니다.",
                ThisComputer = "이 컴퓨터",
                OtherFiles = "다른 파일",
                AllDownloads = "모든 내려받기",
                AllDownloadsLead = "OS 별 전체 파일 — 이름 · 크기 · 올린 날짜",
                QuickInstall = "설치 명령",
                QuickUninstall = "삭제 명령",
                Copy = "복사",
                Copied = "복사됨",
                Terminal = "터미널",
                Windows = "Windows",
                MacOs = "macOS",
                Ubuntu = "Ubuntu",
                Linux = "Linux",
                RaspberryPi = "라즈베리파이",
                Debian = "Debian · Armbian",
                Android = "Android",
                Other = "기타",
            },
            Contact = new ContactMessages
            {
                Title = "문의",
                Lead = "제안 · 도입 문의를 남겨 주시면 담당자가 연락드립니다.",
                Email = "quristyle@gmail.com",
                Form = new ContactFormMessages
                {
                    Name = "이름",
                    Company = "회사명",
                    EmailField = "이메일",
                    Phone = "연락처",
                    Subject = "제목",
                    Message = "내용",
                    Optional = "선택",
                    Consent = "개인정보 수집·이용에 동의합니다.",
                    ConsentTitle = "개인정보 수집·이용 동의",
                    ConsentFallback = "문의 답변을 위해 이름 · 이메일 · 문의 내용을 수집하며, 접수일로부터 3년간 보관합니다.",
                    Submit = "보내기",
                    Done = "문의가 접수되었습니다. 담당자가 확인한 뒤 연락드립니다.",
                    Failed = "접수하지 못했습니다. 잠시 후 다시 시도해 주십시오.",
                    RateLimited = "요청이 너무 잦습니다. 잠시 후 다시 시도해 주십시오.",
                    Required = "필수 항목을 채워 주십시오.",
                    Captcha = "보안 문자",
                    CaptchaHint = "그림 속 글자 다섯 개를 입력해 주십시오. 대소문자는 가리지 않습니다.",
                    CaptchaRefresh = "새 그림",
                    CaptchaImageAlt = "보안 문자 그림",
                    CaptchaWrong = "보안 문자가 맞지 않습니다. 새 그림의 글자를 입력해 주십시오.",
                    CaptchaUnavailable = "보안 문자를 불러오지 못했습니다. 「새 그림」을 눌러 주십시오.",
                },
            },
            Footer = new FooterMessages
            {
                Rights = "JSINI. All rights reserved.",
                Portal = "관리 포털",
                Privacy = "개인정보처리방침",
                Terms = "이용약관",
            },
        },

        ["en"] = new Messages
        {
            Nav = new NavMessages
            {
                Home = "Home",
                About = "Company",
                Work = "Work",
                News = "News",
                Downloads = "Resources",
                Contact = "Contact",
                Portal = "Portal",
            },
            Hero = new HeroMessages
            {
                Eyebrow = "Delivery is not the end",
                Headline = "We build it,\nthen we stay",
                Lead = "We build and deliver business systems — then keep them running, maintained and up to date. We run our own help desk so there is always somewhere to reach us.",
                Cta = "See our work",
            },
            Work = new WorkMessages
            {
                Title = "Work",
                Lead = "Systems we built, delivered, and still run alongside our clients. Described by field rather than by name, as agreed with them.",
                CtaLead = "The system you already run\ncan be taken over the same way",
                MockupNote = "An illustration modelled on the real screen. Every value shown is fictitious.",
            },
            Common = new CommonMessages
            {
                ReadMore = "Read more",
                Download = "Download",
                Empty = "Nothing here yet.",
                BackToList = "Back to list",
                LangLabel = "Language",
            },
            Player = new PlayerMessages
            {
                Category = "Memorial display",
                Title = "Memorial Display Player",
                Desc = "The player for memorial room and guide screens. After installing, open Settings and enter the server address https://portal.jsini.co.kr and the device code registered in the portal.",
                Preparing = "The installers are being prepared. Please check back shortly.",
                AllFiles = "All files",
                Windows = "Windows",
                WindowsDesc = "Windows 10/11 64-bit (x64). Unzip and run funeralv2_player.exe.",
                RaspberryPi = "Raspberry Pi",
                RaspberryPiDesc = "Raspberry Pi OS 64-bit (Debian 13, Pi 4+). Run sudo apt install ./the-downloaded.deb and reboot.",
                UbuntuX64 = "Ubuntu x64",
                UbuntuX64Desc = "Ubuntu 24.04 LTS 64-bit (mini PC). Run sudo apt install ./the-downloaded.deb and reboot.",
                UbuntuArm64 = "Ubuntu arm64",
                UbuntuArm64Desc = "Ubuntu 24.04 LTS arm64 (Jetson, etc.). Run sudo apt install ./the-downloaded.deb and reboot.",
                LowEndArm64Video = "Low-end board (with video)",
                LowEndArm64VideoDesc = "Armbian / Debian 12 arm64 boards. Plays background video and memorial music. On 1GB-class boards (X96 Mini, etc.) the video may stutter — use the no-video build below instead. Run sudo apt install ./the-downloaded.deb and reboot.",
                LowEndArm64 = "Low-end board (no video)",
                LowEndArm64Desc = "Armbian / Debian 12 arm64, 1GB-class TV boxes (X96 Mini, Amlogic S905W, etc.). A lightweight build that plays no background video or memorial music — use it only for image-and-text screens such as portraits and room guides. Run sudo apt install ./the-downloaded.deb and reboot.",
                Android = "Android TV",
                AndroidDesc = "Android 5.0+ (TV box / tablet). Allow installs from unknown sources and install the APK.",
            },
            Dl = new DownloadsMessages
            {
                Lead = "Pick the build that fits your machine. Each card also carries a one-line install command you can paste at the device.",
                ThisComputer = "this computer",
                OtherFiles = "Other builds",
                AllDownloads = "All downloads",
                AllDownloadsLead = "Every build by platform — file name, size and date",
                QuickInstall = "Install command",
                QuickUninstall = "Uninstall command",
                Copy = "Copy",
                Copied = "Copied",
                Terminal = "Terminal",
                Windows = "Windows",
                MacOs = "macOS",
                Ubuntu = "Ubuntu",
                Linux = "Linux",
                RaspberryPi = "Raspberry Pi",
                Debian = "Debian · Armbian",
                Android = "Android",
                Other = "Other",
            },
            Contact = new ContactMessages
            {
                Title = "Contact",
                Lead = "Leave a note and we will get back to you.",
                Email = "quristyle@gmail.com",
                Form = new ContactFormMessages
                {
                    Name = "Name",
                    Company = "Company",
                    EmailField = "Email",
                    Phone = "Phone",
                    Subject = "Subject",
                    Message = "Message",
                    Optional = "optional",
                    Consent = "I consent to the collection and use of my personal data.",
                    ConsentTitle = "Consent to collection and use of personal data",
                    ConsentFallback = "We collect your name, email, and message to answer your enquiry, and keep them for three years.",
                    Submit = "Send",
                    Done = "Your enquiry has been received. We will be in touch.",
                    Failed = "We could not accept it. Please try again in a moment.",
                    RateLimited = "Too many requests. Please try again in a moment.",
                    Required = "Please fill in the required fields.",
                    Captcha = "Security check",
                    CaptchaHint = "Type the five characters in the image. Case does not matter.",
                    CaptchaRefresh = "New image",
                    CaptchaImageAlt = "Security check image",
                    CaptchaWrong = "The characters did not match. Please type the ones in the new image.",
                    CaptchaUnavailable = "We could not load the security check. Please press \"New image\".",
                },
            },
            Footer = new FooterMessages
            {
                Rights = "JSINI. All rights reserved.",
                Portal = "Admin portal",
                Privacy = "Privacy Policy",
                Terms = "Terms of Service",
            },
        },
    };
}

/// <summary>한 언어의 문구 묶음.</summary>
public sealed class Messages
{
    public required NavMessages Nav { get; init; }
    public required HeroMessages Hero { get; init; }
    public required WorkMessages Work { get; init; }
    public required CommonMessages Common { get; init; }
    public required PlayerMessages Player { get; init; }
    public required DownloadsMessages Dl { get; init; }
    public required ContactMessages Contact { get; init; }
    public required FooterMessages Footer { get; init; }
}

/// <summary>차림표 이름.</summary>
public sealed class NavMessages
{
    public required string Home { get; init; }
    public required string About { get; init; }
    public required string Work { get; init; }
    public required string News { get; init; }
    public required string Downloads { get; init; }
    public required string Contact { get; init; }

    /// <summary>머리글의 업무 포털 단추. 사이트 안 차림표가 아니라 바깥으로 나가는 단추다.</summary>
    public required string Portal { get; init; }
}

/// <summary>첫 화면 머리말.</summary>
public sealed class HeroMessages
{
    public required string Eyebrow { get; init; }

    /// <summary>줄바꿈이 들어 있다. 화면에서 <c>white-space: pre-line</c> 으로 살린다.</summary>
    public required string Headline { get; init; }

    public required string Lead { get; init; }
    public required string Cta { get; init; }
}

/// <summary>구축 사례 화면. 사례 목록 자체는 DB(<c>work.*</c>)에서 온다.</summary>
public sealed class WorkMessages
{
    public required string Title { get; init; }
    public required string Lead { get; init; }
    public required string CtaLead { get; init; }

    /// <summary>그림 아래에 늘 붙는 한 줄. 그림은 실제 캡처가 아니라 재현 이미지다(고객사 화면에는 고인·상주 등이 있어 올릴 수 없다). 그래서 그림마다 이 문장을 붙이고 빼지 않는다.</summary>
    public required string MockupNote { get; init; }
}

/// <summary>여러 화면이 함께 쓰는 낱말.</summary>
public sealed class CommonMessages
{
    public required string ReadMore { get; init; }
    public required string Download { get; init; }
    public required string Empty { get; init; }
    public required string BackToList { get; init; }
    public required string LangLabel { get; init; }
}

/// <summary>자료실의 빈소 디스플레이 플레이어 항목. 판 번호와 파일은 릴리스 조각(player.manifest.json)에서 온다.</summary>
public sealed class PlayerMessages
{
    public required string Category { get; init; }
    public required string Title { get; init; }
    public required string Desc { get; init; }

    /// <summary>조각이 없을 때(릴리스 전 · 배포가 못 찾음). 항목을 숨기지 않고 이 한 줄을 둔다.</summary>
    public required string Preparing { get; init; }

    /// <summary>GitHub 릴리스 화면으로 가는 단추. tar.gz · 체크섬처럼 단추로 안 올린 파일이 거기 있다.</summary>
    public required string AllFiles { get; init; }

    public required string Windows { get; init; }
    public required string WindowsDesc { get; init; }
    public required string RaspberryPi { get; init; }
    public required string RaspberryPiDesc { get; init; }
    public required string UbuntuX64 { get; init; }
    public required string UbuntuX64Desc { get; init; }
    public required string UbuntuArm64 { get; init; }
    public required string UbuntuArm64Desc { get; init; }

    /// <summary>bookworm arm64 정식 빌드. 위의 debian13(라즈베리파이)과 glibc 가 달라 따로 있다.</summary>
    public required string LowEndArm64Video { get; init; }
    public required string LowEndArm64VideoDesc { get; init; }

    /// <summary>영상 없는 경량 빌드(X96 Mini 등 1GB arm64). 추모곡도 안 난다는 것을 설명에 적는다.</summary>
    public required string LowEndArm64 { get; init; }
    public required string LowEndArm64Desc { get; init; }
    public required string Android { get; init; }
    public required string AndroidDesc { get; init; }
}

/// <summary>자료실의 OS 카드 이름과 설치 명령 칸.</summary>
public sealed class DownloadsMessages
{
    /// <summary>제목 아래 한 줄. 무엇을 고르면 되는지를 먼저 말한다.</summary>
    public required string Lead { get; init; }

    /// <summary>User-Agent 로 가린 OS 카드에 붙는 이름표.</summary>
    public required string ThisComputer { get; init; }

    /// <summary>카드가 대표로 세운 것 말고 그 OS 에 더 있는 파일.</summary>
    public required string OtherFiles { get; init; }

    /// <summary>카드 아래 접어 둔 전체 목록의 머리와 그 곁에 적는 한 줄.</summary>
    public required string AllDownloads { get; init; }
    public required string AllDownloadsLead { get; init; }
    public required string QuickInstall { get; init; }
    public required string QuickUninstall { get; init; }
    public required string Copy { get; init; }
    public required string Copied { get; init; }

    /// <summary>설치 명령을 어디에 붙여넣는지. Windows 는 PowerShell 이라 이름을 그대로 적는다.</summary>
    public required string Terminal { get; init; }
    public required string Windows { get; init; }
    public required string MacOs { get; init; }
    public required string Ubuntu { get; init; }
    public required string Linux { get; init; }
    public required string RaspberryPi { get; init; }
    public required string Debian { get; init; }
    public required string Android { get; init; }
    public required string Other { get; init; }
}

/// <summary>문의 화면.</summary>
public sealed class ContactMessages
{
    public required string Title { get; init; }
    public required string Lead { get; init; }
    public required string Email { get; init; }
    public required ContactFormMessages Form { get; init; }
}

/// <summary>문의 폼의 칸 이름과 결과 문구.</summary>
public sealed class ContactFormMessages
{
    public required string Name { get; init; }
    public required string Company { get; init; }
    public required string EmailField { get; init; }
    public required string Phone { get; init; }
    public required string Subject { get; init; }
    public required string Message { get; init; }
    public required string Optional { get; init; }
    public required string Consent { get; init; }
    public required string ConsentTitle { get; init; }

    /// <summary>DB(contact.consent)에 동의 문구 블록이 없을 때 쓰는 문장. 법률 문구라 DB 가 정본이지만, 블록이 없다고 동의 문구가 아예 안 보이는 것이 더 나쁘다.</summary>
    public required string ConsentFallback { get; init; }

    public required string Submit { get; init; }
    public required string Done { get; init; }
    public required string Failed { get; init; }
    public required string RateLimited { get; init; }
    public required string Required { get; init; }
    public required string Captcha { get; init; }
    public required string CaptchaHint { get; init; }
    public required string CaptchaRefresh { get; init; }
    public required string CaptchaImageAlt { get; init; }
    public required string CaptchaWrong { get; init; }
    public required string CaptchaUnavailable { get; init; }
}

/// <summary>바닥글.</summary>
public sealed class FooterMessages
{
    public required string Rights { get; init; }
    public required string Portal { get; init; }

    /// <summary>개인정보처리방침 링크 글자. 소셜 로그인 공급자(구글 브랜딩 인증)가 첫 화면에서 이 링크를 찾는다.</summary>
    public required string Privacy { get; init; }

    public required string Terms { get; init; }
}
