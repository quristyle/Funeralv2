using Microsoft.AspNetCore.Components;
using JSini.Web.Http;
using JSini.Web.Components.Data;
using JSini.Web.Admin.Api;

namespace JSini.Web.Admin.Components.Pages;

public partial class MailPhraseList
{
    [Inject] private MailClient Api { get; set; } = default!;

    private string ConditionSummary => SchSummary.Of(
        SchSummary.Or(_category),
        _keyword,
        SchSummary.On(_onlyActive, "사용하는 것만"));

    private IReadOnlyList<MailPhraseItem> _all = [];
    private IReadOnlyList<string> _categories = [];

    private string? _category;
    private string? _keyword;
    private bool _onlyActive;

    private IReadOnlyList<MailPhraseItem> Shown
    {
        get
        {
            IEnumerable<MailPhraseItem> rows = _all;

            if (!string.IsNullOrWhiteSpace(_category))
            {
                rows = rows.Where(p => string.Equals(p.Category, _category, StringComparison.OrdinalIgnoreCase));
            }

            if (_onlyActive)
            {
                rows = rows.Where(p => p.IsActive);
            }

            if (!string.IsNullOrWhiteSpace(_keyword))
            {
                var k = _keyword.Trim();
                rows = rows.Where(p =>
                    p.Title.Contains(k, StringComparison.OrdinalIgnoreCase)
                    || p.Body.Contains(k, StringComparison.OrdinalIgnoreCase)
                    || p.Category.Contains(k, StringComparison.OrdinalIgnoreCase));
            }

            return [.. rows];
        }
    }

    protected override Task OnInitializedAsync() => ReloadAsync();

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        _all = await Api.GetPhrasesAsync(all: true);

        _categories =
        [
            .. _all
                .Select(p => p.Category)
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.CurrentCulture)
        ];

        return _all.Count;
    }, "등록된 문구가 없습니다.", "추천 문구를 읽지 못했습니다");

    private Task ResetAsync()
    {
        _category = null;
        _keyword = null;
        _onlyActive = false;

        return ReloadAsync();
    }

    /// <summary>고르고 있던 갈래를 물려 주고, 차례는 그 갈래의 맨 뒤로 둔다. 이어서 여러 건 넣는 일이 흔하다.</summary>
    private void FillNew(MailPhraseItem row)
    {
        row.Category = _category ?? string.Empty;
        row.IsActive = true;
        row.SortOrder = _all
            .Where(p => string.Equals(p.Category, row.Category, StringComparison.OrdinalIgnoreCase))
            .Select(p => p.SortOrder)
            .DefaultIfEmpty(0)
            .Max() + 10;
    }

    private async Task SaveAsync((MailPhraseItem Item, bool IsNew) e)
    {
        if (string.IsNullOrWhiteSpace(e.Item.Category)
            || string.IsNullOrWhiteSpace(e.Item.Title)
            || string.IsNullOrWhiteSpace(e.Item.Body))
        {
            throw new ApiException("갈래 · 이름 · 문구를 모두 넣으십시오.");
        }

        if (e.IsNew || string.IsNullOrEmpty(e.Item.Id))
        {
            await Api.CreatePhraseAsync(e.Item);
        }
        else
        {
            await Api.UpdatePhraseAsync(e.Item.Id, e.Item);
        }
    }

    private static string DeleteMessage(MailPhraseItem row) =>
        $"「{row.Title}」 문구를 지웁니다.\n메일 보내기의 추천 문구에서도 사라집니다. 잠깐 내리려면 「사용」을 끄십시오.";

    private Task DeleteAsync(MailPhraseItem row) =>
        string.IsNullOrEmpty(row.Id) ? Task.CompletedTask : Api.DeletePhraseAsync(row.Id);
}
