using System.Reflection;
using System.Text.RegularExpressions;
using JSini.Web.Funeral.Components.Shared;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 기기 상세(이름 · 저장 머리줄과 탭 다섯)는 <see cref="DeviceDetailPanel"/> 한 벌이고,
/// 목록 화면(<c>/funeral/building/device</c>)과 상세 화면(<c>/funeral/building/device/{id}</c>)이
/// 그것을 함께 쓴다. 한쪽에 다시 적히면 고칠 자리가 둘로 갈려 한쪽만 고쳐진다 — 그것을 막는다.
/// </summary>
public sealed class DeviceDetailPanelTests
{
    private static string SolutionRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string FuneralPath(params string[] parts) => Path.Combine(
        [SolutionRoot(), "src", "Apps", "JSini.Web.Funeral", .. parts]);

    private static string PanelRazor => FuneralPath("Components", "Shared", "DeviceDetailPanel.razor");
    private static string PanelCode => FuneralPath("Components", "Shared", "DeviceDetailPanel.razor.cs");
    private static string ListRazor => FuneralPath("Components", "Pages", "DeviceList.razor");
    private static string DetailPageRazor => FuneralPath("Components", "Pages", "DeviceDetailPage.razor");
    private static string FuneralCss => FuneralPath("wwwroot", "funeral.css");
    private static string InfoFormRazor => FuneralPath("Components", "Shared", "DeviceInfoForm.razor");
    private static string InfoFormCode => FuneralPath("Components", "Shared", "DeviceInfoForm.razor.cs");
    private static string LedRazor => FuneralPath("Components", "Shared", "DeviceLed.razor");
    private static string LedCode => FuneralPath("Components", "Shared", "DeviceLed.razor.cs");
    private static string DeceasedRazor => FuneralPath("Components", "Shared", "DeviceDeceasedPanel.razor");
    private static string DeceasedCode => FuneralPath("Components", "Shared", "DeviceDeceasedPanel.razor.cs");
    private static string ScreenEditorRazor => FuneralPath("Components", "Shared", "DeviceScreenEditor.razor");
    private static string ScreenEditorCode => FuneralPath("Components", "Shared", "DeviceScreenEditor.razor.cs");

    /// <summary>상세 판과 그 판이 그리는 부품들. 상세 화면 위에 함께 선다.</summary>
    private static string[] PanelAndParts =>
    [
        PanelRazor,
        FuneralPath("Components", "Shared", "DeviceConfigEditor.razor"),
        FuneralPath("Components", "Shared", "DeviceRibbonEditor.razor"),
        FuneralPath("Components", "Shared", "DeviceOverlayEditor.razor"),
        ScreenEditorRazor,
    ];

    /// <summary>상세 판과 그 하위 부품의 코드 파일들. 상세 화면 주소는 권한표에 없어 <c>Can(MenuAction.*)</c> 를 바로 쓰면 편집·저장이 막힌다.</summary>
    private static string[] PanelAndPartCodes =>
    [
        PanelCode,
        InfoFormCode,
        FuneralPath("Components", "Shared", "DeviceConfigEditor.razor.cs"),
        FuneralPath("Components", "Shared", "DeviceRibbonEditor.razor.cs"),
        FuneralPath("Components", "Shared", "DeviceOverlayEditor.razor.cs"),
        ScreenEditorCode,
        DeceasedCode,
    ];

    [Fact]
    public void 목록과_상세화면이_같은_상세판을_쓴다()
    {
        Assert.True(File.Exists(PanelRazor), "DeviceDetailPanel.razor 가 없습니다.");
        Assert.True(File.Exists(PanelCode), "DeviceDetailPanel.razor.cs 가 없습니다.");

        Assert.Contains("<DeviceDetailPanel", File.ReadAllText(ListRazor));
        Assert.Contains("<DeviceDetailPanel", File.ReadAllText(DetailPageRazor));

        // 탭 묶음은 상세 판에만 있다. 목록에 다시 적히면 고칠 자리가 둘이 된다.
        Assert.DoesNotContain("<DxTabs", File.ReadAllText(ListRazor));
    }

    [Fact]
    public void 머리줄은_이름과_코드와_종류를_보이고_종류는_기기정보_탭에서_바꾼다()
    {
        // 머리줄에는 종류 이름만 선다 — 고르개는 「기기 정보」 탭(DeviceInfoForm)에 있고 고르는 순간 저장된다.
        var razor = File.ReadAllText(PanelRazor);
        Assert.Contains("<h2 class=\"commcont__title\">@device.Name</h2>", razor);
        Assert.Contains("fn-devhead__code\">@device.Code", razor);
        Assert.Contains("TypeName(device.DeviceType)", razor);
        var title = razor[razor.IndexOf("<TitleTemplate>", StringComparison.Ordinal)..razor.IndexOf("</TitleTemplate>", StringComparison.Ordinal)];
        Assert.DoesNotContain("<DxComboBox", title);

        var form = File.ReadAllText(InfoFormRazor);
        var typeField = form[form.IndexOf("<DeviceField Label=\"종류\">", StringComparison.Ordinal)..];
        typeField = typeField[..typeField.IndexOf("</DeviceField>", StringComparison.Ordinal)];
        Assert.Contains("ValueChanged=\"@((string? v) => SetAsync(t => Form.DeviceType", typeField);

        Assert.DoesNotContain("HeaderHint", razor);
    }

    [Fact]
    public void 머리줄의_저장은_아이콘_단추다()
    {
        var razor = File.ReadAllText(PanelRazor);
        Assert.DoesNotContain("Text=\"저장\"", razor);
        Assert.Equal(3, Regex.Matches(razor, "IconCssClass=\"jsini-icon-save\" Title=\"저장\"").Count);
    }

    [Fact]
    public void 유형_목록은_한_벌이다()
    {
        // 이름표와 고르개가 갈리면 같은 코드가 화면마다 다른 이름으로 선다.
        var code = File.ReadAllText(PanelCode);
        Assert.Contains("internal static readonly TypeOption[] TypeOptions", code);
        Assert.Contains("TypeOptions.ToDictionary(", code);

        var form = File.ReadAllText(InfoFormRazor);
        Assert.Contains("DeviceDetailPanel.TypeOptions", form);
    }

    [Fact]
    public void 기기정보_칸은_고치는_즉시_저장한다()
    {
        var form = File.ReadAllText(InfoFormRazor);
        var code = File.ReadAllText(InfoFormCode);

        // 글칸은 한 자마다 보내지 않는다 — 포커스가 빠질 때 한 번이다.
        foreach (var box in Regex.Matches(form, @"<DxTextBox\b[^>]*>").Select(m => m.Value))
        {
            Assert.Contains("BindValueMode.OnLostFocus", box);
        }

        // 확정을 알리는 길은 하나다. 등록 창처럼 안 매는 쪽은 저장 단추가 보낸다.
        Assert.Contains("[Parameter] public EventCallback OnCommit", code);
        Assert.DoesNotContain("@bind-Text=", form);

        // 판은 그 알림을 받아 그 자리에서 보낸다.
        Assert.Contains("OnCommit=\"@CommitInfoAsync\"", File.ReadAllText(PanelRazor));
    }

    [Fact]
    public void 즉시_저장이_막히거나_실패해도_고친_값을_되돌리지_않는다()
    {
        // 되돌리면 방금 친 것이 말없이 사라진다. 탭 이름의 * 가 아직 안 들어갔음을 말한다.
        var code = File.ReadAllText(PanelCode);
        var commit = code[code.IndexOf("private async Task CommitInfoAsync()", StringComparison.Ordinal)..];
        commit = commit[..commit.IndexOf("\n    /// <summary>저장한 뒤", StringComparison.Ordinal)];

        Assert.Contains("SaveState.Failed", commit);
        Assert.Contains("catch (ApiException", commit);
        Assert.DoesNotContain("SetInfo(", commit);

        // 성공해도 고치고 있는 복사본은 갈아 끼우지 않는다 — 다음 칸에 치고 있던 글자가 덮인다.
        Assert.Contains("keepForm: true", commit);
    }

    [Fact]
    public void 화면표시_칸은_고치는_즉시_저장한다()
    {
        var razor = File.ReadAllText(PanelRazor);
        var sectionBlock = razor[razor.IndexOf("private RenderFragment SectionBlock", StringComparison.Ordinal)..];

        // @bind- 로만 묶여 있으면 저장 단추를 누르기 전까지 반영되지 않는다.
        Assert.DoesNotContain("@bind-Value=", sectionBlock);
        Assert.DoesNotContain("@bind-Checked=", sectionBlock);
        Assert.DoesNotContain("@bind-Text=", sectionBlock);

        // 글칸은 포커스가 빠질 때 한 번 저장한다.
        foreach (var box in Regex.Matches(sectionBlock, @"<DxTextBox\b[^>]*>").Select(m => m.Value))
        {
            Assert.Contains("BindValueMode.OnLostFocus", box);
        }

        Assert.Contains("SetAttributeAsync(", sectionBlock);
        Assert.Contains("PickVideoAsync(", sectionBlock);
        Assert.Contains("PickMusicAsync(", sectionBlock);
        Assert.Contains("PickBackgroundAsync(", sectionBlock);

        var code = File.ReadAllText(PanelCode);
        var commit = code[code.IndexOf("private async Task CommitAttributeAsync()", StringComparison.Ordinal)..];
        commit = commit[..commit.IndexOf("// ── 화면 편집", StringComparison.Ordinal)];

        Assert.Contains("UpsertDeviceAttributeAsync", commit);
        Assert.Contains("SaveState.Failed", commit);
        Assert.Contains("catch (ApiException", commit);
        Assert.DoesNotContain("SetAttribute(", commit);
    }

    [Fact]
    public void 동작장식과_편집_탭도_변경_즉시_저장하고_상태를_머리줄에_알린다()
    {
        var panelRazor = File.ReadAllText(PanelRazor);
        Assert.Equal(4, Regex.Matches(panelRazor, @"OnSaveStateChanged=""@OnChildSaveStateChanged""").Count);

        var configRazor = File.ReadAllText(FuneralPath("Components", "Shared", "DeviceConfigEditor.razor"));
        Assert.DoesNotContain("@bind-Value=", configRazor);
        Assert.DoesNotContain("@bind-Checked=", configRazor);
        Assert.DoesNotContain("@bind-Text=", configRazor);
        foreach (var box in Regex.Matches(configRazor, @"<DxTextBox\b[^>]*>").Select(m => m.Value))
        {
            Assert.Contains("BindValueMode.OnLostFocus", box);
        }
        Assert.Contains("CommitAsync()", File.ReadAllText(FuneralPath("Components", "Shared", "DeviceConfigEditor.razor.cs")));

        var ribbonRazor = File.ReadAllText(FuneralPath("Components", "Shared", "DeviceRibbonEditor.razor"));
        Assert.Contains("Click=\"@AddAsync\"", ribbonRazor);
        Assert.Contains("RemoveAsync(r)", ribbonRazor);
        Assert.Contains("SetAsync(", ribbonRazor);
        Assert.Contains("CommitAsync()", File.ReadAllText(FuneralPath("Components", "Shared", "DeviceRibbonEditor.razor.cs")));

        var overlayRazor = File.ReadAllText(FuneralPath("Components", "Shared", "DeviceOverlayEditor.razor"));
        Assert.Contains("RemoveAsync(overlay)", overlayRazor);
        Assert.Contains("SetAsync(", overlayRazor);
        foreach (var box in Regex.Matches(overlayRazor, @"<DxTextBox\b[^>]*>").Select(m => m.Value))
        {
            Assert.Contains("BindValueMode.OnLostFocus", box);
        }
        Assert.Contains("CommitAsync()", File.ReadAllText(FuneralPath("Components", "Shared", "DeviceOverlayEditor.razor.cs")));

        var screenCode = File.ReadAllText(ScreenEditorCode);
        Assert.Contains("CommitChangeAsync(", screenCode);
        var autoSave = screenCode[screenCode.IndexOf("private async Task CommitAutoSaveAsync()", StringComparison.Ordinal)..];
        autoSave = autoSave[..autoSave.IndexOf("// ── JS 상호작용 콜백", StringComparison.Ordinal)];
        Assert.Contains("BulkSaveDeviceRibbonsAsync", autoSave);
        Assert.Contains("BulkSaveDeviceTextOverlaysAsync", autoSave);
        Assert.DoesNotContain("ReloadAllAsync(", autoSave);
    }

    [Fact]
    public void 쓰지_않는_묶음은_접히되_있다는_것은_드러난다()
    {
        // 없애면 유형을 잘못 넣은 장비를 고칠 길이 사라진다. 묶음마다 바깥 탭 하나이고, 안 쓰는 묶음은 맨 끝 탭 하나에 모인다.
        var razor = File.ReadAllText(PanelRazor);

        Assert.Contains("foreach (var devSec in DisplayTabs)", razor);
        Assert.Contains("<DxTabPage @key=\"devSec.Key\" Text=\"@DisplayTabText(devSec)\">", razor);
        Assert.Contains("foreach (var devSec in OtherSections)", razor);
        Assert.Contains("쓰지 않는 항목 ({OtherSections.Count})", razor);

        // 그 탭을 옅게 두는 규칙이 없으면 쓰는 묶음 탭과 안 갈린다.
        var css = File.ReadAllText(FuneralCss);
        Assert.Contains(".fn-devtabs__other", css);
        Assert.Contains(".fn-devsec:not(.is-on)", css);
    }

    [Fact]
    public void 탭은_한_단이다()
    {
        // 탭 안에 탭을 두지 않는다 — 화면 표시 묶음도 장식(리본·문구)도 바깥 탭 줄에 선다.
        var razor = File.ReadAllText(PanelRazor);

        Assert.Single(Regex.Matches(razor, @"<DxTabs\b"));
        Assert.DoesNotContain("fn-devsubtabs", razor);
        Assert.DoesNotContain("fn-devsubtabs", File.ReadAllText(FuneralCss));

        // 묶음 탭 수가 종류마다 달라 뒤 탭의 차례가 움직인다 — 저장 단추는 차례가 아니라 열쇠로 가른다.
        var code = File.ReadAllText(Path.ChangeExtension(PanelRazor, ".razor.cs"));
        Assert.Contains("private string _tabKey = TabInfo;", code);
        Assert.DoesNotContain("private const int Tab", code);
    }

    [Fact]
    public void 음량은_트랙바로_고친다()
    {
        // 음량은 칸에 숫자를 적는 것이 아니라 끌어서 맞춘다. 끄는 동안 저장이 수십 번 가지 않게 손을 뗄 때(change)만 확정한다.
        var razor = File.ReadAllText(PanelRazor);
        var config = File.ReadAllText(Path.Combine(Path.GetDirectoryName(PanelRazor)!, "DeviceConfigEditor.razor"));
        var bar = File.ReadAllText(Path.Combine(Path.GetDirectoryName(PanelRazor)!, "NumberTrackBar.razor"));

        Assert.Matches(@"<DeviceField Label=""음량"">\s*<NumberTrackBar\b", razor);
        Assert.Matches(@"<DeviceField Label=""음량"">\s*<NumberTrackBar\b", config);
        Assert.Contains("type=\"range\"", bar);
        Assert.Contains("@onchange=\"OnChangeAsync\"", bar);
        Assert.DoesNotContain("@onchange=\"OnInput", bar);
        Assert.Contains(".fn-trackbar__range", File.ReadAllText(FuneralCss));
    }

    [Fact]
    public void 밝기도_트랙바로_고친다()
    {
        // 밝기도 음량처럼 끌어서 맞춘다(0~100). 숫자 칸은 남기지 않는다.
        var config = File.ReadAllText(Path.Combine(Path.GetDirectoryName(PanelRazor)!, "DeviceConfigEditor.razor"));

        Assert.Matches(@"<DeviceField Label=""밝기"">\s*<NumberTrackBar Value=""@_form\.Brightness""", config);
        Assert.DoesNotMatch(@"<DxSpinEdit Value=""@_form\.Brightness""", config);
    }

    [Fact]
    public void 음량_앞_스피커를_누르면_음소거가_켜지고_꺼진다()
    {
        // 소거는 막대 앞 스피커 단추 하나로 한다 — 따로 선 「음소거」 체크 칸은 같은 값을 두 자리에서 고치게 한다.
        var dir = Path.GetDirectoryName(PanelRazor)!;
        var razor = File.ReadAllText(PanelRazor);
        var config = File.ReadAllText(Path.Combine(dir, "DeviceConfigEditor.razor"));
        var bar = File.ReadAllText(Path.Combine(dir, "NumberTrackBar.razor"));

        Assert.Contains("class=\"fn-trackbar__mute\"", bar);
        Assert.Contains("@onclick=\"ToggleMuteAsync\"", bar);
        Assert.Contains("jsini-icon-volume-mute", bar);
        Assert.Contains("aria-pressed=", bar);

        Assert.Contains("Muted=\"@attr.IsMuted\"", razor);
        Assert.Contains("MutedChanged=\"@((bool v) => SetAttributeAsync(a => a.IsMuted = v))\"", razor);
        Assert.DoesNotContain(">음소거</DxCheckBox>", razor);

        Assert.Contains("MutedChanged=\"@SetMutedAsync\"", config);
        Assert.Contains(".fn-trackbar__mute", File.ReadAllText(FuneralCss));
    }

    [Fact]
    public void 여백은_시각적_여백_상자_편집기로_고친다()
    {
        // 화면·사진 여백은 트랙바 대신 방향별(상·하·좌·우) 미리보기 틀·테두리 끌기·스텝퍼·연동·프리셋을 갖춘 PaddingBoxEditor 로 맞춘다.
        var razor = File.ReadAllText(PanelRazor);
        var editorRazor = File.ReadAllText(FuneralPath("Components", "Shared", "PaddingBoxEditor.razor"));
        var editorCode = File.ReadAllText(FuneralPath("Components", "Shared", "PaddingBoxEditor.razor.cs"));
        var editorJsPath = FuneralPath("wwwroot", "js", "padding-box-editor.js");

        Assert.True(File.Exists(editorJsPath), "padding-box-editor.js 가 없습니다.");
        Assert.DoesNotContain("type=\"range\"", editorRazor);
        Assert.Contains("data-pad-edge=\"top\"", editorRazor);
        Assert.Contains("data-pad-edge=\"bottom\"", editorRazor);
        Assert.Contains("data-pad-edge=\"left\"", editorRazor);
        Assert.Contains("data-pad-edge=\"right\"", editorRazor);
        Assert.Contains("CommitDrag", editorCode);
        Assert.Contains("padding-box-editor.js", editorCode);

        foreach (var prefix in new[] { "Display", "Memorial" })
        {
            Assert.Matches(
                $@"<PaddingBoxEditor\s+Top=""@attr\.{prefix}PaddingTop""\s+Bottom=""@attr\.{prefix}PaddingBottom""\s+Left=""@attr\.{prefix}PaddingLeft""\s+Right=""@attr\.{prefix}PaddingRight""\s+Max=""@PaddingMax""\s+Orientation=""@attr\.DisplayOrientation""",
                razor);

            foreach (var side in new[] { "Top", "Bottom", "Left", "Right" })
            {
                Assert.DoesNotMatch($@"<NumberTrackBar Value=""@attr\.{prefix}Padding{side}""", razor);
                Assert.DoesNotMatch($@"<DxSpinEdit Value=""@attr\.{prefix}Padding{side}""", razor);
            }
        }

        var css = File.ReadAllText(FuneralCss);
        Assert.Contains(".fn-padbox", css);
        Assert.Contains(".fn-padbox__frame", css);
        Assert.Contains(".fn-padbox__edge", css);
        Assert.DoesNotContain(".fn-padbars", css);
    }

    [Fact]
    public void 여백_편집기_연동_계산이_개별_대칭_전체와_상한을_지킨다()
    {
        var start = new PaddingValues(2, 4, 6, 8);

        Assert.Equal(
            new PaddingValues(10, 4, 6, 8),
            PaddingBoxEditor.Apply(start, "top", 10, PaddingLinkMode.Individual, 50));

        Assert.Equal(
            new PaddingValues(12, 12, 6, 8),
            PaddingBoxEditor.Apply(start, "top", 12, PaddingLinkMode.Symmetric, 50));

        Assert.Equal(
            new PaddingValues(2, 4, 15, 15),
            PaddingBoxEditor.Apply(start, "right", 15, PaddingLinkMode.Symmetric, 50));

        Assert.Equal(
            new PaddingValues(5, 5, 5, 5),
            PaddingBoxEditor.Apply(start, "left", 5, PaddingLinkMode.All, 50));

        // 0 미만과 상한(50) 초과는 범위 안으로 잘린다.
        Assert.Equal(
            new PaddingValues(0, 4, 6, 8),
            PaddingBoxEditor.Apply(start, "top", -7, PaddingLinkMode.Individual, 50));

        Assert.Equal(
            new PaddingValues(50, 50, 50, 50),
            PaddingBoxEditor.Apply(start, "bottom", 99, PaddingLinkMode.All, 50));
    }

    [Fact]
    public void 목록에_없는_기기종류에서도_공통_묶음은_뜬다()
    {
        // 유형 칸은 제약 없는 varchar 다 — 모르는 값이 와도 「화면 표시」 탭이 통째로 비면 안 된다.
        foreach (var type in new string?[] { null, "", "FOO_BAR" })
        {
            var shown = SectionLabels(type, relevant: true);

            Assert.Contains("화면 배치", shown);
            Assert.Contains("비고", shown);
        }
    }

    [Fact]
    public void 묶음이_가리키는_기기종류는_모두_목록에_있다()
    {
        // 오타 하나면 그 묶음이 누구에게도 안 뜨고, 접혀 있으므로 눈에도 안 띈다.
        var known = Reflect("TypeOptions").Select(o => Read<string>(o, "Code")).ToHashSet(StringComparer.Ordinal);

        foreach (var def in Reflect("SectionDefs"))
        {
            foreach (var type in Read<string[]>(def, "Types"))
            {
                Assert.Contains(type, known);
            }
        }
    }

    [Fact]
    public void 머리줄은_제목_앞에_상태_표시등을_세운다()
    {
        // 목록 안의 판과 상세 화면이 같은 머리줄이라, 여기 한 줄이 양쪽을 함께 정한다.
        var razor = File.ReadAllText(PanelRazor);
        var led = razor.IndexOf("<DeviceLed Status=\"@device.Status\"", StringComparison.Ordinal);
        var title = razor.IndexOf("<h2 class=\"commcont__title\">", StringComparison.Ordinal);

        Assert.True(led >= 0, "머리줄에 DeviceLed 가 없다.");
        Assert.True(led < title, "표시등은 제목 앞에 선다.");
        Assert.Contains("fn-devhead__led", razor);
        Assert.Contains(".fn-devhead__led", File.ReadAllText(FuneralCss));
    }

    [Fact]
    public void 표시등은_DeviceLed_한_벌이다()
    {
        // 화면마다 손으로 그리면 한 화면 안에서도 표의 등과 머리줄의 등이 어긋난다.
        var offenders = Directory
            .EnumerateFiles(FuneralPath(), "*.razor", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => !string.Equals(f, LedRazor, StringComparison.Ordinal))
            .Where(f => File.ReadAllText(f).Contains("fn-dev-led", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();

        Assert.True(offenders.Count == 0,
            "표시등은 <DeviceLed /> 로 그린다:\n  " + string.Join("\n  ", offenders));
    }

    [Fact]
    public void 표시등은_세_상태를_가르고_색_말고도_이름을_준다()
    {
        // 등록만 하고 한 번도 안 붙은 기기는 UNKNOWN 이다 — 꺼진 등으로 그리면 설치 전 장비가 고장 난 장비로 읽힌다.
        var code = File.ReadAllText(LedCode);
        Assert.Contains("\"ONLINE\"", code);
        Assert.Contains("\"OFFLINE\"", code);
        Assert.Contains("상태 모름", code);

        var razor = File.ReadAllText(LedRazor);
        Assert.Contains("title=\"@Label\"", razor);
        Assert.Contains("aria-label=\"@Label\"", razor);

        // 꺼짐과 모름이 둘 다 옅은 회색이라, 모름은 속 빈 테두리로 따로 그린다.
        var css = File.ReadAllText(FuneralCss);
        Assert.Contains(".fn-dev-led--on", css);
        Assert.Contains(".fn-dev-led--off", css);
        Assert.Contains(".fn-dev-led--unknown", css);
    }

    [Fact]
    public void 상세_판은_상태_방송을_듣고_놓는다()
    {
        // 안 들으면 목록의 표는 따라가는데 머리줄만 조회한 때 그대로 남는다. 안 놓으면 죽은 회로가 구독 목록에 쌓인다.
        var code = File.ReadAllText(PanelCode);
        Assert.Contains("DeviceDetailPanel : IDisposable", code);
        Assert.Contains("StatusRelay.Subscribe(OnStatusChanged)", code);
        Assert.Contains("_statusWatch?.Dispose()", code);

        // 들은 자리에서 다시 읽지 않는다 — 바뀐 것은 상태 한 칸이라 들고 있는 줄의 그 칸만 고친다.
        var handler = code[code.IndexOf("private void OnStatusChanged", StringComparison.Ordinal)..];
        handler = handler[..handler.IndexOf("\n    }", StringComparison.Ordinal)];
        Assert.DoesNotContain("Api.", handler);
    }

    [Fact]
    public void 고인_탭_이름에_연결된_고인의_성함이_붙는다()
    {
        var razor = File.ReadAllText(PanelRazor);
        var code = File.ReadAllText(PanelCode);

        // 탭 이름을 글자로 박아 두면 성함이 영영 안 붙는다.
        Assert.DoesNotContain("<DxTabPage Text=\"고인\">", razor);
        Assert.Contains("<DxTabPage Text=\"@DeceasedTabText\">", razor);

        // 연결된 고인이 없으면 「고인」 하나다.
        Assert.Contains("string.IsNullOrWhiteSpace(_deceasedName) ? \"고인\"", code);
        Assert.Contains("고인 - ", code);

        // 긴 이름은 줄인다 — 탭 다섯이 이미 한 줄을 거의 채운다.
        Assert.Contains("Shorten(_deceasedName", code);
        Assert.Contains("\"…\"", code);
    }

    [Fact]
    public void 성함은_고인_탭이_읽어_올린다()
    {
        // 이름은 호실 현황과 고인 상세를 함께 봐야 정해진다. 그 판정을 머리줄에 한 벌 더 두면 둘이 어긋난다.
        var deceased = File.ReadAllText(DeceasedCode);
        Assert.Contains("EventCallback<string?> OnDeceasedChanged", deceased);
        Assert.Contains("OnDeceasedChanged.InvokeAsync(name)", deceased);

        // 다시 읽을 때마다 알린다 — 기기를 바꾸거나 호실 배정 방송이 오면 그 길로 탭 이름이 따라간다.
        Assert.Contains("await NotifyDeceasedAsync();", deceased);
        Assert.Contains("SubscribeAssignments(OnRoomAssignmentChanged)", deceased);

        // 같은 값이면 올리지 않는다 — 읽을 때마다 올리면 탭이 다시 그려진다.
        Assert.Contains("string.Equals(_reportedName, name, StringComparison.Ordinal)", deceased);

        Assert.Contains("OnDeceasedChanged=\"@OnDeceasedChanged\"", File.ReadAllText(PanelRazor));
    }

    private static List<object> Reflect(string field) =>
    [
        .. ((System.Collections.IEnumerable)typeof(DeviceDetailPanel)
            .GetField(field, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetValue(null)!).Cast<object>(),
    ];

    private static T Read<T>(object row, string member) =>
        (T)(row.GetType().GetProperty(member)?.GetValue(row)
            ?? row.GetType().GetField(member)!.GetValue(row))!;

    private static List<string> SectionLabels(string? deviceType, bool relevant)
    {
        var rows = (System.Collections.IEnumerable)typeof(DeviceDetailPanel)
            .GetMethod("Sections", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, [deviceType, relevant])!;

        return [.. rows.Cast<object>().Select(r => Read<string>(r, "Label"))];
    }

    [Fact]
    public void 코드가_관리_항목의_맨_앞에_선다()
    {
        var form = File.ReadAllText(InfoFormRazor);
        Assert.True(
            form.IndexOf("Label=\"코드\"", StringComparison.Ordinal)
            < form.IndexOf("Label=\"기기명\"", StringComparison.Ordinal),
            "코드 칸이 기기명보다 뒤에 있습니다.");
    }

    [Fact]
    public void 상세_판에는_되돌리기_단추를_두지_않는다()
    {
        // 저장하지 않은 것은 탭 이름의 * 와 옮길 때 뜨는 확인 창이 말해 준다.
        foreach (var file in PanelAndParts)
        {
            Assert.DoesNotContain("되돌리기", File.ReadAllText(file));
        }
    }

    [Fact]
    public void 상세판은_장비_id_를_받아_스스로_읽는다()
    {
        var code = File.ReadAllText(PanelCode);

        Assert.Contains("[Parameter, EditorRequired] public string DeviceId", code);
        Assert.Contains("GetDeviceAsync", code);
        Assert.Contains("GetDeviceAttributeAsync", code);
    }

    [Fact]
    public void 상세화면은_제_주소와_부모_메뉴_권한을_갖는다()
    {
        var razor = File.ReadAllText(DetailPageRazor);

        Assert.Contains("@page \"/funeral/building/device/{DeviceId}\"", razor);
        Assert.Contains("[RouteKey(\"funeral.building.device.detail\")]", razor);

        // 메뉴에 올릴 수 없는 상세 화면이라 부모 메뉴를 가리킨다(docs/screen-access.md).
        Assert.Contains("[ScreenAccess(\"funeral.building.device\")]", razor);
    }

    [Fact]
    public void 상세판의_권한은_목록_화면_경로로_따진다()
    {
        var code = File.ReadAllText(PanelCode);
        Assert.Contains("MenuPath = \"/funeral/building/device\"", code);

        // 상세 화면 주소는 권한표에 없다. 경로를 안 주면 「지금 화면」으로 따져 저장 단추가 사라진다.
        // 판이 그리는 부품들도 그 화면 위에 함께 서므로 같은 경로를 들어야 한다.
        foreach (var file in PanelAndParts)
        {
            var text = File.ReadAllText(file);
            var views = Regex.Matches(text, @"<PermissionView\b[^>]*>");

            Assert.All(views, m => Assert.True(
                m.Value.Contains("Path=\"@MenuPath\"", StringComparison.Ordinal)
                || m.Value.Contains("Path=\"@DeviceDetailPanel.MenuPath\"", StringComparison.Ordinal),
                $"{Path.GetFileName(file)}: PermissionView 에 경로가 없습니다 — {m.Value}"));

            Assert.False(
                Regex.IsMatch(text, @"(?<!\.)Can\s*\(\s*MenuAction\."),
                $"{Path.GetFileName(file)}: 지금 주소로 따지는 Can(MenuAction.*) 대신 DeviceDetailPanel.MenuPath 로 따져야 합니다.");
        }

        // 코드 파일에서도 BasePage.Can(MenuAction.*) 는 현재 주소(/funeral/building/device/{id})로 따져 상세 화면의 편집·이동이 통째로 막힌다.
        foreach (var file in PanelAndPartCodes)
        {
            var text = File.ReadAllText(file);
            Assert.False(
                Regex.IsMatch(text, @"(?<!\.)Can\s*\(\s*MenuAction\."),
                $"{Path.GetFileName(file)}: 지금 주소로 따지는 Can(MenuAction.*) 대신 Permissions.Can(DeviceDetailPanel.MenuPath, ...) 를 써야 합니다.");
        }

        // 편집 탭(DeviceScreenEditor)은 목록 경로로 수정 권한을 확인해야 상세 화면에서도 장식 이동·크기 조절·저장이 동작한다.
        var screenEditor = File.ReadAllText(ScreenEditorCode);
        Assert.Contains("Permissions.Can(DeviceDetailPanel.MenuPath, MenuAction.Update)", screenEditor);
    }

    [Fact]
    public void 목록_머리줄에서_상세화면을_포털_탭으로_연다()
    {
        var razor = File.ReadAllText(ListRazor);

        Assert.Contains("<HeaderActions>", razor);
        Assert.Contains("/funeral/building/device/{selected.Id}", razor);
        Assert.Contains("title=\"새 탭으로 보기\"", razor);
        Assert.Contains("jsini-icon-open-in-new", razor);

        // 브라우저 탭이 아니라 포털 탭이다. target 을 주면 셸 밖으로 나가 탭 줄에 서지 않는다.
        Assert.DoesNotContain("target=\"_blank\"", razor);
    }

    [Fact]
    public void 상세화면은_메뉴에_없으므로_포털_탭을_스스로_연다()
    {
        var code = File.ReadAllText(FuneralPath("Components", "Pages", "DeviceDetailPage.razor.cs"));

        // 셸(MainLayout.Track)은 메뉴에 있는 화면만 탭으로 만든다.
        Assert.Contains("PortalTabs", code);
        Assert.Contains("Tabs.Open(Href, TabTitle, standalone: true)", code);
    }

    [Fact]
    public void 상세화면은_분할판이_주던_높이를_스스로_세운다()
    {
        Assert.Contains("fn-devsolo", File.ReadAllText(DetailPageRazor));

        var css = File.ReadAllText(FuneralCss);
        Assert.Contains(".fn-devsolo", css);
        Assert.Contains(".fn-devsolo > .fn-devattr", css);
    }

    [Fact]
    public void 장비_유형_목록에_불필요한_DID는_포함하지_않는다()
    {
        var codes = Reflect("TypeOptions").Select(o => Read<string>(o, "Code")).ToList();
        Assert.DoesNotContain("DID", codes);

        foreach (var def in Reflect("SectionDefs"))
        {
            Assert.DoesNotContain("DID", Read<string[]>(def, "Types"));
        }

        // 미리보기·호실·층·고인 화면의 장비 유형 표에도 DID 항목이 남지 않아야 한다.
        foreach (var page in new[] { "DevicePreviewList.razor.cs", "DeceasedList.razor.cs", "FloorList.razor.cs", "RoomList.razor.cs" })
        {
            var source = File.ReadAllText(FuneralPath("Components", "Pages", page));
            Assert.DoesNotContain("\"DID\"", source);
        }
    }
}
