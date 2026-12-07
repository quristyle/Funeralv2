using System.Net;
using System.Security.Claims;
using JSini.Web.Components.Security;
using JSini.Web.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace JSini.Web.Architecture.Tests;

/// <summary>
/// 「로그인 유지」 셸 쿠키는 미끄럼이라 AuthServer 세션(로그인 30일 · 비밀번호 변경 때 닫힘)보다 오래 산다.
/// 갱신이 거절되면 그 사람만 거절로 읽혀야 레이아웃이 로그인으로 보내고 쿠키 검사가 쿠키를 지운다 —
/// 안 그러면 이름만 뜨고 메뉴가 빈 반쯤 로그인한 화면이 남는다.
/// </summary>
public sealed class RejectedSessionTests
{
    private static readonly Uri Gateway = new("http://gateway.test/api/");

    [Fact]
    public async Task 갱신이_거절되면_그_사람만_거절로_읽힌다()
    {
        var refreshed = new RefreshedTokens();
        var store = new TokenStore(new HttpContextAccessor(), refreshed);
        using var invoker = new HttpMessageInvoker(
            new AuthTokenHandler(store, NullLogger<AuthTokenHandler>.Instance, Gateway)
            {
                InnerHandler = new AlwaysUnauthorized(),
            });

        var dead = User("dead-token");
        var alive = User("alive-token");

        store.Initialize(dead);
        using var response = await invoker.SendAsync(
            new HttpRequestMessage(HttpMethod.Get, new Uri(Gateway, "auth/portal/bootstrap")),
            CancellationToken.None);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.True(refreshed.IsRejected(dead));
        Assert.False(refreshed.IsRejected(alive));
        Assert.False(refreshed.IsRejected(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    [Fact]
    public void 갱신에_성공한_사람은_거절로_읽히지_않는다()
    {
        var refreshed = new RefreshedTokens();
        refreshed.SetRefreshed("old", "new");

        Assert.False(refreshed.IsRejected(User("old")));
    }

    private static ClaimsPrincipal User(string accessToken) =>
        new(new ClaimsIdentity(
            [
                new Claim(TokenStore.AccessTokenClaim, accessToken),
                new Claim(TokenStore.RefreshCookieClaim, "refresh=x"),
            ],
            "test"));

    /// <summary>게이트웨이도 갱신도 401 — 세션이 닫힌 사람.</summary>
    private sealed class AlwaysUnauthorized : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
    }
}
