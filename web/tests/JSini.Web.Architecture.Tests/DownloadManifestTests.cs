using System.Text.RegularExpressions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 다운로드 화면의 조각(manifest) 배선을 지킨다.
///
/// deploy.yml 이 <c>dist/site/downloads/&lt;이름&gt;.manifest.json</c> 을 만들어 이미지에 실어도,
/// <c>Downloads.razor.cs</c> 의 <c>LoadBundled</c> 가 그 이름을 읽지 않으면 화면에는 아무것도
/// 뜨지 않는다 — 어디서도 틀렸다고 하지 않는 조용한 누락이다. 로컬 메신저(qurilandchat)가
/// 실제로 그렇게 빠져 있었다(워크플로·조각 스크립트·아이콘·정렬 순위까지 다 있는데 배열만).
/// 그래서 **만드는 쪽과 읽는 쪽을 맞대어** 본다.
/// </summary>
public sealed class DownloadManifestTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, ".github")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string DeployYml => Path.Combine(RepoRoot(), ".github", "workflows", "deploy.yml");

    private static string DownloadsCode => Path.Combine(
        RepoRoot(), "web", "src", "Site", "JSini.PublicSite", "Components", "Pages", "Downloads.razor.cs");

    /// <summary>플레이어는 <c>LoadBundled</c> 가 아니라 <c>LoadPlayer</c> 가 따로 읽는다(화면도 따로 그린다).</summary>
    private static readonly string[] HandledElsewhere = ["player.manifest.json"];

    [Fact]
    public void deploy_yml_이_만드는_조각은_모두_다운로드_화면이_읽는다()
    {
        var yml = File.ReadAllText(DeployYml);
        var code = File.ReadAllText(DownloadsCode);

        var produced = Regex.Matches(yml, @"dist/site/downloads/(?<name>[A-Za-z0-9._-]+\.manifest\.json)")
            .Select(m => m.Groups["name"].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        Assert.NotEmpty(produced);

        foreach (var name in produced.Except(HandledElsewhere, StringComparer.Ordinal))
        {
            Assert.True(
                code.Contains($"\"{name}\"", StringComparison.Ordinal),
                $"deploy.yml 이 {name} 을 만드는데 Downloads.razor.cs 가 읽지 않는다. " +
                "LoadBundled 의 배열에 더해야 화면에 뜬다.");
        }
    }

    [Fact]
    public void 조각을_만드는_스크립트와_받는_저장소_잡이_짝을_이룬다()
    {
        var yml = File.ReadAllText(DeployYml);

        // 바깥 저장소의 릴리스를 가리키는 셋 — 잡·조각 스크립트·repository_dispatch 가 한 벌이다.
        foreach (var (job, script, dispatch) in new[]
                 {
                     ("fetch-capture", "capture_manifest.py", "quricapture-released"),
                     ("fetch-record", "record_manifest.py", "qurirecord-released"),
                     ("fetch-landchat", "landchat_manifest.py", "qurilandchat-released"),
                 })
        {
            Assert.True(yml.Contains($"{job}:", StringComparison.Ordinal), $"deploy.yml 에 {job} 잡이 없다.");
            Assert.True(yml.Contains(script, StringComparison.Ordinal), $"deploy.yml 이 {script} 를 부르지 않는다.");
            Assert.True(yml.Contains(dispatch, StringComparison.Ordinal),
                $"deploy.yml 의 repository_dispatch 에 {dispatch} 가 없다 — 저쪽 저장소가 알려도 배포가 돌지 않는다.");
            Assert.True(File.Exists(Path.Combine(RepoRoot(), ".github", "scripts", script)),
                $".github/scripts/{script} 가 없다.");
        }
    }

    [Fact]
    public void deploy_잡이_읽는_출력은_모두_needs_에_적혀_있다()
    {
        // `needs.fetch-landchat.outputs.found` 를 읽으면서 deploy 의 needs 에는 그 잡이
        // 없었다 — 그러면 값이 빈 글자로 와 「없으니 건너뛴다」 로 조용히 넘어간다.
        var yml = File.ReadAllText(DeployYml);

        var deployNeeds = Regex.Match(yml, @"needs: \[build-backend[^\]]*\]").Value;
        Assert.False(string.IsNullOrEmpty(deployNeeds), "deploy 잡의 needs 줄을 찾지 못했다.");

        foreach (Match m in Regex.Matches(yml, @"needs\.(?<job>fetch-[a-z]+)\.outputs"))
        {
            var job = m.Groups["job"].Value;
            Assert.True(
                deployNeeds.Contains(job, StringComparison.Ordinal),
                $"deploy 가 {job} 의 출력을 읽는데 needs 에 없다 — 값이 빈 글자로 온다.");
        }
    }

    [Fact]
    public void 프로그램마다_아이콘이_하나씩_있다()
    {
        var code = File.ReadAllText(DownloadsCode);
        var iconDir = Path.Combine(
            RepoRoot(), "web", "src", "Site", "JSini.PublicSite", "wwwroot", "assets", "downloads");

        // IconFileFor 가 돌려주는 파일 이름이 실제로 wwwroot 에 있어야 한다 — 없으면
        // 조용히 기본 그림(file.svg)으로 떨어져 그 줄만 다르게 보인다.
        foreach (Match m in Regex.Matches(code, @"""(?<file>[A-Za-z0-9._-]+\.(?:png|svg))"""))
        {
            var file = m.Groups["file"].Value;
            Assert.True(File.Exists(Path.Combine(iconDir, file)),
                $"Downloads.razor.cs 가 {file} 을 쓰는데 wwwroot/assets/downloads 에 없다.");
        }
    }
}
