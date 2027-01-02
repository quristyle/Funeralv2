namespace JSini.Web.Components.Layout;

/// <summary>오른쪽에서 밀려 들어오는 판들을 한 번에 하나만 펴 두는 자리. 알림함 · 화면 설정 · 빠른 지시 · 개인일정 · AI 대화가 똑같이 right: 0 에 서서 펴 둔 판이 있는데 앞에 적힌 판을 열면 뒤에 가려 단추는 눌렸는데 화면이 그대로인 것으로 읽힌다.
/// 여는 자리가 여럿이라 자리마다 「다른 판을 먼저 접어라」를 적으면 빠뜨리므로, 손잡이들이 펴질 때 스스로 CloseOthers 를 부른다 — 여는 길이 몇이든 여기를 지난다.
/// 다른 판에 가려 접힌 판은 <b>닫힌 것이 아니라 숨은 것</b>이다 — 오른쪽 세로 탭(RightDrawerTabs)에 남아 무엇이 열려 있는지 보이고 눌러 바로 다시 편다. ✕ · 단추 · 바깥 누름으로 접은 것만 탭에서도 빠진다.
/// scoped — 한 사람이 열었다고 모두의 판이 접히면 안 된다.</summary>
public sealed class RightDrawerGroup
{
    private sealed class Member(object owner, string key, string title, string icon, Action open, Action close)
    {
        public object Owner { get; } = owner;
        public string Key { get; } = key;
        public string Title { get; } = title;
        public string Icon { get; } = icon;
        public Action Open { get; } = open;
        public Action Close { get; } = close;
    }

    /// <summary>탭 하나. Key 는 판(RightSideDrawer)의 Id 와 같다.</summary>
    public sealed record Tab(string Key, string Title, string Icon, bool IsActive, bool IsPinned);

    /// <summary>새로고침 뒤에 되살릴 모습. localStorage 에 JSON 으로 담긴다.</summary>
    public sealed record Snapshot(List<string> Tabs, string? Active, List<string> Pinned);

    private readonly Dictionary<object, Action> _closers = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, Member> _members = new(ReferenceEqualityComparer.Instance);
    private readonly List<string> _tabs = [];
    private readonly HashSet<string> _pinned = [];
    private readonly HashSet<string> _present = [];

    /// <summary>탭마다 마지막으로 편 차례. 위에 얹힌 판을 닫을 때 그 밑에 못 박혀 있던 판을 되펴는 데 쓴다.</summary>
    private readonly Dictionary<string, long> _lastShown = [];
    private long _clock;

    /// <summary>접는 중인가. 참인 동안 닫히는 판은 탭에 남는다(숨김). 되돌아 들어오는 것도 막는다 — 접히는 판이 제 손잡이를 다시 울려 여기로 돌아오면 서로를 접으며 돈다.</summary>
    private bool _closing;

    /// <summary>지금 보이는 판의 Key. 없으면 null.</summary>
    public string? Active { get; private set; }

    /// <summary>탭 · 보이는 판 · 고정핀 중 무엇이든 갈렸다. 탭 띠가 듣고 그리며 저장한다.</summary>
    public event Action? Changed;

    /// <summary>판 하나를 이 무리에 건다(탭에는 안 오른다). 같은 주인을 두 번 걸면 뒤의 것으로 갈린다.</summary>
    /// <param name="owner">판의 손잡이. CloseOthers 가 이것으로 자기를 가린다.</param>
    /// <param name="close">그 판을 접는 길. 이미 접혀 있으면 아무 일도 하지 않아야 한다.</param>
    public void Register(object owner, Action close)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(close);

        _closers[owner] = close;
    }

    /// <summary>판 하나를 무리에 걸고 탭에도 올릴 수 있게 한다. key 는 판(RightSideDrawer)의 Id 다 — 판이 그려져 있을 때만 탭이 보인다(<see cref="Attach"/>).</summary>
    public void Register(object owner, string key, string title, string icon, Action open, Action close)
    {
        Register(owner, close);
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(open);

        _members[owner] = new Member(owner, key, title, icon, open, close);
    }

    /// <summary>owner 말고 펴져 있는 판을 모두 접는다. 펴는 쪽이 펴기 직전에 부른다. 접힌 판은 탭에 남는다.</summary>
    public void CloseOthers(object owner)
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        try
        {
            // 접는 사이에 누가 더 걸릴 수 있으므로 떠낸 것을 돈다.
            foreach (var (member, close) in _closers.ToArray())
            {
                if (!ReferenceEquals(member, owner))
                {
                    close();
                }
            }
        }
        finally
        {
            _closing = false;
        }
    }

    /// <summary>판이 펴졌다. 손잡이가 편 뒤에 부른다.</summary>
    public void NotifyOpened(object owner)
    {
        if (!_members.TryGetValue(owner, out var m)) return;

        if (!_tabs.Contains(m.Key)) _tabs.Add(m.Key);
        Active = m.Key;
        _lastShown[m.Key] = ++_clock;
        Changed?.Invoke();
    }

    /// <summary>판이 접혔다. 손잡이가 접은 뒤에 부른다. 다른 판에 가려 접힌 것이면 탭에 남기고, 사람이 접은 것이면 탭에서도 뺀다 —
    /// 그것이 보이던 판이었고 밑에 못 박아 둔 판이 숨어 있으면 그것을 되편다(고정핀의 뜻은 「늘 펴 두라」다).</summary>
    public void NotifyClosed(object owner)
    {
        if (!_members.TryGetValue(owner, out var m)) return;

        var wasActive = Active == m.Key;
        if (wasActive) Active = null;

        if (_closing)
        {
            if (wasActive) Changed?.Invoke();
            return;
        }

        var removed = _tabs.Remove(m.Key);
        if (!removed && !wasActive) return;

        Changed?.Invoke();

        if (wasActive && Active is null)
        {
            var back = _tabs
                .Where(k => _pinned.Contains(k) && _present.Contains(k))
                .OrderByDescending(k => _lastShown.GetValueOrDefault(k))
                .FirstOrDefault();
            if (back is not null) Activate(back);
        }
    }

    /// <summary>탭을 눌렀다 — 그 판을 편다(지금 보이는 판은 숨어 탭에 남는다).</summary>
    public void Activate(string key)
    {
        if (Find(key) is { } m) m.Open();
    }

    /// <summary>보이는 판을 숨긴다. 탭에는 남는다.</summary>
    public void Hide(string key)
    {
        if (Find(key) is not { } m) return;

        if (_closing)
        {
            m.Close();
            return;
        }

        _closing = true;
        try { m.Close(); }
        finally { _closing = false; }
    }

    /// <summary>탭의 ✕ — 판을 닫고 탭에서 뺀다.</summary>
    public void Remove(string key)
    {
        if (Find(key) is { } m && Active == key)
        {
            m.Close();
        }

        if (_tabs.Remove(key)) Changed?.Invoke();
    }

    public bool IsPinned(string key) => _pinned.Contains(key);

    /// <summary>고정핀을 꽂거나 뽑는다. 판이 아니라 여기가 들고 있어야 새로고침 뒤에도 되살린다.</summary>
    public void SetPinned(string key, bool pinned)
    {
        var changed = pinned ? _pinned.Add(key) : _pinned.Remove(key);
        if (changed) Changed?.Invoke();
    }

    /// <summary>판이 그려졌다. 권한이 없거나 알맹이가 없어 판이 안 그려지는 사람에게는 탭도 안 보여야 한다.</summary>
    public void Attach(string key)
    {
        if (_present.Add(key)) Changed?.Invoke();
    }

    public void Detach(string key)
    {
        if (_present.Remove(key)) Changed?.Invoke();
    }

    /// <summary>지금 보여 줄 탭들. 연 차례대로다.</summary>
    public IReadOnlyList<Tab> Tabs =>
        [.. _tabs
            .Where(_present.Contains)
            .Select(k => Find(k) is { } m ? new Tab(k, m.Title, m.Icon, Active == k, _pinned.Contains(k)) : null)
            .OfType<Tab>()];

    public Snapshot Capture() => new([.. _tabs], Active, [.. _pinned]);

    /// <summary>되살리기를 이미 했나. 무리는 회로 하나에 한 벌이라 레이아웃이 다시 서도 두 번 되살리지 않는다.</summary>
    public bool Restored { get; private set; }

    /// <summary>새로고침 전의 모습을 되살린다. 탭과 고정핀을 먼저 놓고 보이던 판을 편다 — 펴는 판이 못 박혀 있었으면 본문도 그만큼 밀린다.
    /// openActive 는 보이던 판까지 펼지다 — 휴대폰에서는 판이 화면을 다 덮어 거짓을 준다.</summary>
    public void Restore(Snapshot? snapshot, bool openActive)
    {
        if (Restored) return;
        Restored = true;
        if (snapshot is null) return;

        var known = _members.Values.Select(m => m.Key).ToHashSet();

        foreach (var k in snapshot.Pinned ?? [])
        {
            if (known.Contains(k)) _pinned.Add(k);
        }

        foreach (var k in snapshot.Tabs ?? [])
        {
            if (known.Contains(k) && !_tabs.Contains(k)) _tabs.Add(k);
        }

        Changed?.Invoke();

        if (openActive && snapshot.Active is { } active && _tabs.Contains(active))
        {
            Activate(active);
        }
    }

    private Member? Find(string key) => _members.Values.FirstOrDefault(m => m.Key == key);
}
