using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using JSini.Web.Components.Data;
using JSini.Web.Components.Layout;
using JSini.Web.Funeral.Api;

namespace JSini.Web.Funeral.Components.Pages;

public partial class FaqListPage
{
    private const string DefaultCategoryName = "기타";

    private enum StatusFilter
    {
        All,
        Active,
        Inactive,
    }

    private readonly record struct CategoryTab(string Name, int Count);

    private static readonly Regex BlockHtmlTag = new(
        @"<(p|div|br|ul|ol|li|table|thead|tbody|tr|td|th|h[1-6]|blockquote|pre|hr)\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex HtmlTags = new(
        @"<[^>]+>",
        RegexOptions.Compiled);

    [Inject] private HelpApi Api { get; set; } = default!;

    [Inject] private CurrentUser CurrentUser { get; set; } = default!;

    private ConfirmDialog? _confirm;

    private string? _keyword;
    private string? _selectedCategory;
    private StatusFilter _statusFilter = StatusFilter.All;

    private IReadOnlyList<Faq> _items = [];
    private IReadOnlyList<string> _categories = [];
    private readonly HashSet<string> _expandedIds = new(StringComparer.Ordinal);

    /// <summary>서버가 내려준 시스템 관리자 관리 가능 여부.</summary>
    private bool _serverCanManage;

    /// <summary>시스템 관리자(SYSTEM_ADMINISTRATOR)만 등록·수정·삭제 UI 와 동작을 사용할 수 있다.</summary>
    private bool CanManage => _serverCanManage && CurrentUser.IsSystemAdmin;

    private bool _editing;
    private bool _saving;
    private bool _isNew;
    private Faq _edit = new();

    /// <summary>상태 필터와 검색어를 반영한 항목 목록(분류 탭 건수 계산 기준).</summary>
    private IReadOnlyList<Faq> CategoryBaseItems => FilterByStatusAndKeyword(_items, CanManage ? _statusFilter : StatusFilter.Active, _keyword);

    /// <summary>현재 화면에 표시할 항목 목록.</summary>
    private IReadOnlyList<Faq> FilteredItems => string.IsNullOrWhiteSpace(_selectedCategory)
        ? CategoryBaseItems
        : CategoryBaseItems
            .Where(f => string.Equals(NormalizeCategory(f.Category), _selectedCategory, StringComparison.Ordinal))
            .ToList();

    private IEnumerable<IGrouping<string, Faq>> GroupedItems =>
        FilteredItems.GroupBy(f => NormalizeCategory(f.Category), StringComparer.Ordinal);

    private IReadOnlyList<CategoryTab> CategoryTabs
    {
        get
        {
            var counts = CategoryBaseItems
                .GroupBy(f => NormalizeCategory(f.Category), StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

            // 전체 항목에 존재하는 분류를 빠짐없이 노출해 검색 중에도 분류를 오갈 수 있게 한다.
            var allNames = _items
                .Select(f => NormalizeCategory(f.Category))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(c => string.Equals(c, DefaultCategoryName, StringComparison.Ordinal) ? 1 : 0)
                .ThenBy(c => c, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            return allNames
                .Select(name => new CategoryTab(name, counts.GetValueOrDefault(name, 0)))
                .ToList();
        }
    }

    private int InactiveCount => _items.Count(f => f.Status != 1);

    private bool HasActiveFilter =>
        !string.IsNullOrWhiteSpace(_keyword)
        || !string.IsNullOrWhiteSpace(_selectedCategory)
        || (CanManage && _statusFilter != StatusFilter.All);

    private bool AllExpanded =>
        FilteredItems.Count > 0 && FilteredItems.All(f => _expandedIds.Contains(f.Id));

    private string FilterSummaryText
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(_selectedCategory))
            {
                parts.Add($"분류: {_selectedCategory}");
            }

            if (CanManage && _statusFilter != StatusFilter.All)
            {
                parts.Add(_statusFilter == StatusFilter.Active ? "상태: 사용 중" : "상태: 중지");
            }

            if (!string.IsNullOrWhiteSpace(_keyword))
            {
                parts.Add($"검색어: ‘{_keyword.Trim()}’");
            }

            return $"{string.Join(" · ", parts)} — {FilteredItems.Count}건";
        }
    }

    protected override Task OnInitializedAsync() => ReloadAsync();

    private Task ReloadAsync() => LoadAsync(async () =>
    {
        if (!CurrentUser.IsLoaded)
        {
            await CurrentUser.ReloadAsync();
        }

        var list = await Api.GetFaqListAsync();

        _items = list.Items;
        _categories = list.Categories;
        _serverCanManage = list.CanManage;

        // 삭제된 항목의 펼침 상태는 정리한다.
        var existingIds = _items.Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        _expandedIds.RemoveWhere(id => !existingIds.Contains(id));

        if (!string.IsNullOrWhiteSpace(_selectedCategory)
            && !_items.Any(f => string.Equals(NormalizeCategory(f.Category), _selectedCategory, StringComparison.Ordinal)))
        {
            _selectedCategory = null;
        }

        if (!CanManage)
        {
            _statusFilter = StatusFilter.All;
            _editing = false;
        }

        return _items.Count;
    }, "등록된 질문이 없습니다.", "F.A.Q 를 읽지 못했습니다");

    private void SelectCategory(string? category) => _selectedCategory = category;

    private void SetStatusFilter(StatusFilter filter)
    {
        if (!CanManage) return;
        _statusFilter = filter;
    }

    private void ResetFilters()
    {
        _keyword = null;
        _selectedCategory = null;
        _statusFilter = StatusFilter.All;
    }

    private bool IsExpanded(string id) => _expandedIds.Contains(id);

    private void ToggleItem(string id)
    {
        if (!_expandedIds.Add(id))
        {
            _expandedIds.Remove(id);
        }
    }

    private void ToggleExpandAll()
    {
        if (AllExpanded)
        {
            foreach (var item in FilteredItems)
            {
                _expandedIds.Remove(item.Id);
            }
        }
        else
        {
            foreach (var item in FilteredItems)
            {
                _expandedIds.Add(item.Id);
            }
        }
    }

    private void StartNew()
    {
        if (!CanManage) return;

        var defaultCategory = string.Equals(_selectedCategory, DefaultCategoryName, StringComparison.Ordinal)
            ? null
            : _selectedCategory;

        _isNew = true;
        _edit = new Faq
        {
            Category = defaultCategory,
            Status = 1,
            // 마지막 뒤에 붙인다. 0 으로 두면 새 질문이 맨 앞에 끼어든다.
            OrderNo = _items.Count == 0 ? 1 : _items.Max(f => f.OrderNo) + 1,
        };
        _editing = true;
    }

    /// <summary>편집 창에 복사본을 띄운다. 원본을 묶으면 취소해도 화면에 이미 바뀐 값이 남는다.</summary>
    private void StartEdit(Faq faq)
    {
        if (!CanManage) return;

        _isNew = false;
        _edit = new Faq
        {
            Id = faq.Id,
            Question = faq.Question,
            Answer = faq.Answer,
            Category = faq.Category,
            OrderNo = faq.OrderNo,
            Status = faq.Status,
        };
        _editing = true;
    }

    private async Task SaveAsync()
    {
        if (!CanManage || _saving) return;

        if (string.IsNullOrWhiteSpace(_edit.Question))
        {
            Say("질문을 입력하세요.", NoticeTone.Warning);
            return;
        }

        _saving = true;
        try
        {
            var body = new
            {
                question = _edit.Question.Trim(),
                answer = _edit.Answer,
                category = string.IsNullOrWhiteSpace(_edit.Category) ? null : _edit.Category.Trim(),
                orderNo = _edit.OrderNo,
                status = _edit.Status,
            };

            var saved = await RunAsync(
                () => _isNew ? Api.CreateFaqAsync(body) : Api.UpdateFaqAsync(_edit.Id, body),
                _isNew ? "질문을 등록했습니다." : "질문을 수정했습니다.",
                _isNew ? "등록하지 못했습니다" : "저장하지 못했습니다");

            if (!saved)
            {
                // 창을 닫지 않는다. 닫으면 쓴 내용이 사라진다.
                return;
            }

            _editing = false;
            await ReloadAsync();
        }
        finally
        {
            _saving = false;
        }
    }

    private async Task DeleteAsync(Faq faq)
    {
        if (!CanManage) return;

        var label = Truncate(faq.Question, 60);
        if (_confirm is not null)
        {
            var ok = await _confirm.AskAsync(
                $"「{label}」 항목을 삭제하시겠습니까?",
                title: "F.A.Q 삭제",
                confirmText: "삭제");

            if (!ok) return;
        }

        if (await RunAsync(() => Api.DeleteFaqAsync(faq.Id), "질문을 삭제했습니다.", "삭제하지 못했습니다"))
        {
            _expandedIds.Remove(faq.Id);
            await ReloadAsync();
        }
    }

    internal static string NormalizeCategory(string? category) =>
        string.IsNullOrWhiteSpace(category) ? DefaultCategoryName : category.Trim();

    /// <summary>답변 HTML 을 정제한다. 태그가 없는 일반 텍스트 답변은 줄바꿈만 살린다.</summary>
    internal static string FormatAnswerHtml(string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer))
        {
            return string.Empty;
        }

        var trimmed = answer.Trim();
        if (!BlockHtmlTag.IsMatch(trimmed))
        {
            var encoded = WebUtility.HtmlEncode(trimmed)
                .Replace("\r\n", "<br />", StringComparison.Ordinal)
                .Replace("\n", "<br />", StringComparison.Ordinal);
            return NoticeHtml.Sanitize(encoded);
        }

        return NoticeHtml.Sanitize(trimmed);
    }

    internal static string StripHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var plain = HtmlTags.Replace(html, " ");
        return WebUtility.HtmlDecode(plain);
    }

    private static IReadOnlyList<Faq> FilterByStatusAndKeyword(
        IReadOnlyList<Faq> source,
        StatusFilter statusFilter,
        string? keyword)
    {
        IEnumerable<Faq> query = source;

        query = statusFilter switch
        {
            StatusFilter.Active => query.Where(f => f.Status == 1),
            StatusFilter.Inactive => query.Where(f => f.Status != 1),
            _ => query,
        };

        var kw = keyword?.Trim();
        if (!string.IsNullOrWhiteSpace(kw))
        {
            query = query.Where(f =>
                f.Question.Contains(kw, StringComparison.OrdinalIgnoreCase)
                || NormalizeCategory(f.Category).Contains(kw, StringComparison.OrdinalIgnoreCase)
                || StripHtml(f.Answer).Contains(kw, StringComparison.OrdinalIgnoreCase));
        }

        return query.ToList();
    }

    private static string? FormatDate(Faq faq)
    {
        if (faq.UpdatedAt is { } updated)
        {
            return $"최근 수정 {AppTime.ToKorea(updated).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        }

        if (faq.CreatedAt is { } created)
        {
            return $"등록일 {AppTime.ToKorea(created).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";
        }

        return null;
    }

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength] + "…";
    }
}
