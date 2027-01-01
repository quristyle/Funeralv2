using Microsoft.EntityFrameworkCore;
using AuthServer.Entities;
using System.Security.Claims;
using System.Text.RegularExpressions;
using JSini.Shared.Domain;

namespace AuthServer.Data;

public class AppDbContext : DbContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AppDbContext(DbContextOptions<AppDbContext> options, IHttpContextAccessor httpContextAccessor) 
        : base(options)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public DbSet<Company> Companies { get; set; }
    public DbSet<Account> Accounts { get; set; }
    public DbSet<AccountProfileDetail> AccountProfileDetails { get; set; }
    public DbSet<Role> Roles { get; set; }
    public DbSet<Department> Departments { get; set; }
    public DbSet<SystemMenu> SystemMenus { get; set; }
    public DbSet<I18nResource> I18nResources { get; set; }
    public DbSet<CommonCodeGroup> CommonCodeGroups { get; set; }
    public DbSet<CommonCode> CommonCodes { get; set; }
    public DbSet<BizSelectConfig> BizSelectConfigs { get; set; }
    public DbSet<RoleAccount> RoleAccounts { get; set; }
    public DbSet<RoleMenu> RoleMenus { get; set; }
    public DbSet<Notice> Notices { get; set; }
    public DbSet<NoticeFile> NoticeFiles { get; set; }
    public DbSet<Faq> Faqs { get; set; }
    public DbSet<QnaPost> QnaPosts { get; set; }
    public DbSet<HelpArchive> HelpArchives { get; set; }
    public DbSet<HelpArchiveFile> HelpArchiveFiles { get; set; }
    public DbSet<AccountLoginLog> AccountLoginLogs { get; set; }
    public DbSet<AccountPreference> AccountPreferences { get; set; }
    public DbSet<MenuFavorite> MenuFavorites { get; set; }
    public DbSet<RoleCompany> RoleCompanies { get; set; }

    /// <summary>회사 사용처 (COMPANY_USAGE_LOCATION 공통코드 배정)</summary>
    public DbSet<CompanyUsageLocation> CompanyUsageLocations { get; set; }

    /// <summary>회사 사용처의 처리 담당자</summary>
    public DbSet<CompanyUsageManager> CompanyUsageManagers { get; set; }
    public DbSet<RoleDepartment> RoleDepartments { get; set; }
    public DbSet<BirthdayMessage> BirthdayMessages { get; set; }

    /// <summary>비밀번호 재설정 링크. 해시만 들어 있다 — 엔티티 주석 참고.</summary>
    public DbSet<PasswordResetToken> PasswordResetTokens { get; set; }

    /// <summary>로그인 세션. 토큰을 되돌리는 자리 — 엔티티 주석 참고.</summary>
    public DbSet<AuthSession> AuthSessions { get; set; }

    /// <summary>패스키(지문·얼굴). 공개 키만 들어 있다 — 엔티티 주석 참고.</summary>
    public DbSet<AccountWebAuthnCredential> AccountWebAuthnCredentials { get; set; }

    /// <summary>소셜 로그인 연결(구글·네이버·카카오). 공급자 쪽 토큰은 담지 않는다.</summary>
    public DbSet<AccountSocialLogin> AccountSocialLogins { get; set; }

    /// <summary>포털 프론트가 잡은 미처리 예외. 오류 화면의 추적 번호로 찾는다.</summary>
    public DbSet<PortalErrorLog> PortalErrorLogs { get; set; }

    /// <summary>메뉴 열람 기록. 누가 어떤 화면을 언제 보았나 — 쌓기만 하고 고치지 않는다.</summary>
    public DbSet<MenuUsageLog> MenuUsageLogs { get; set; }

    /// <summary>
    /// 차단 접근기록. 권한 밖의 화면을 누가 어떤 주소로 열려 했나 —
    /// <see cref="MenuUsageLogs"/> 와 짝이다(그쪽은 <b>열린</b> 화면을 적는다).
    /// </summary>
    public DbSet<BlockedAccessLog> BlockedAccessLogs { get; set; }

    /// <summary>보고서 메일 배치. 어떤 보고서를 · 어느 역할에게 · 얼마나 자주 보낼까.</summary>
    public DbSet<ReportMailSchedule> ReportMailSchedules { get; set; }

    /// <summary>배치가 고른 보고서들</summary>
    public DbSet<ReportMailScheduleReport> ReportMailScheduleReports { get; set; }

    /// <summary>배치를 받을 역할들</summary>
    public DbSet<ReportMailScheduleRole> ReportMailScheduleRoles { get; set; }

    /// <summary>레이아웃 상단 도구 아이콘 목록 및 기본 사용 여부</summary>
    public DbSet<LayoutHeaderIcon> LayoutHeaderIcons { get; set; }

    /// <summary>내부 서버 Ping 감시 대상 장비 목록</summary>
    public DbSet<ServerPingTarget> ServerPingTargets { get; set; }

    /// <summary>비밀번호 변경을 미룬 기록. 몇 번까지 미룰 수 있는지를 여기서 센다 — 엔티티 주석 참고.</summary>
    public DbSet<PasswordChangeDeferral> PasswordChangeDeferrals { get; set; }

    /// <summary>사용자별 만다라트(9x9 목표 계획표) 보드.</summary>
    public DbSet<MandalartBoard> MandalartBoards { get; set; }

    /// <summary>만다라트 보드 슬롯별 위시리스트.</summary>
    public DbSet<MandalartWishlist> MandalartWishlists { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<LayoutHeaderIcon>(entity =>
        {
            entity.ToTable("layout_header_icons", "scom");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.IconKey).IsUnique();
        });

        modelBuilder.Entity<MandalartBoard>(entity =>
        {
            entity.ToTable("mandalart_boards", "scom");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.AccountId, e.UpdatedAt });
        });

        modelBuilder.Entity<MandalartWishlist>(entity =>
        {
            entity.ToTable("mandalart_wishlists", "scom");
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.BoardId, e.SlotKey, e.SortOrder, e.CreatedAt });
            entity.HasIndex(e => new { e.AccountId, e.BoardId });
            entity.HasOne(e => e.Board)
                .WithMany()
                .HasForeignKey(e => e.BoardId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // 재설정은 토큰 해시로만 찾는다. 색인이 없으면 링크를 누를 때마다
        // 표를 통째로 훑는다 — 그리고 이 표는 지우지 않고 쌓인다.
        modelBuilder.Entity<PasswordResetToken>()
            .HasIndex(t => t.TokenHash)
            .IsUnique();

        // 비밀번호를 바꾸면 그 계정의 열린 세션을 한꺼번에 닫는다.
        modelBuilder.Entity<AuthSession>()
            .HasIndex(s => s.AccountId);

        modelBuilder.Entity<AuthSession>()
            .HasOne(s => s.Account)
            .WithMany()
            .HasForeignKey(s => s.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        // ── 패스키 ────────────────────────────────────────────
        // 로그인은 자격 증명 아이디로만 주인을 찾으므로 색인이 필요하고, 고유해야 같은 열쇠가 두 계정에 걸리지 않는다.
        modelBuilder.Entity<AccountWebAuthnCredential>()
            .HasIndex(c => c.CredentialId)
            .IsUnique();

        // 「내 기기 목록」이 계정으로 훑는다.
        modelBuilder.Entity<AccountWebAuthnCredential>()
            .HasIndex(c => c.AccountId);

        // 계정이 사라지면 패스키도 지운다. 남겨 두면 아무 데도 가리키지 않는 공개 키가 쌓인다.
        modelBuilder.Entity<AccountWebAuthnCredential>()
            .HasOne(c => c.Account)
            .WithMany()
            .HasForeignKey(c => c.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        // ── 소셜 로그인 ───────────────────────────────────────
        // 로그인은 (공급자, 사용자 번호) 짝으로만 주인을 찾으므로 고유해야 한다. 계정이 사라지면 연결도 지운다.
        modelBuilder.Entity<AccountSocialLogin>()
            .HasIndex(l => new { l.Provider, l.ProviderUserId })
            .IsUnique();

        // 「연결된 소셜 계정」 목록이 계정으로 훑는다.
        modelBuilder.Entity<AccountSocialLogin>()
            .HasIndex(l => l.AccountId);

        modelBuilder.Entity<AccountSocialLogin>()
            .HasOne(l => l.Account)
            .WithMany()
            .HasForeignKey(l => l.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RoleAccount>()
            .HasIndex(ra => new { ra.RoleId, ra.AccountId })
            .IsUnique();

        modelBuilder.Entity<RoleMenu>()
            .HasIndex(rm => new { rm.RoleId, rm.MenuId })
            .IsUnique();

        // 같은 회사·사용처에 같은 사람을 두 번 넣지 못하게 한다. 회사나 계정을 지우면 함께 지운다.
        modelBuilder.Entity<CompanyUsageManager>(entity =>
        {
            entity.HasIndex(m => new { m.CompanyId, m.CodeValue, m.AccountId }).IsUnique();
            entity.HasIndex(m => m.AccountId);
            entity.HasOne(m => m.Company).WithMany().HasForeignKey(m => m.CompanyId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(m => m.Account).WithMany().HasForeignKey(m => m.AccountId).OnDelete(DeleteBehavior.Cascade);
        });

        // 같은 회사·부서에 같은 역할을 두 번 걸지 못하게 한다.
        modelBuilder.Entity<RoleCompany>()
            .HasIndex(rc => new { rc.RoleId, rc.CompanyId })
            .IsUnique();

        modelBuilder.Entity<RoleDepartment>()
            .HasIndex(rd => new { rd.RoleId, rd.DepartmentId })
            .IsUnique();

        // 역할·회사가 사라지면 매핑도 함께 지운다.
        modelBuilder.Entity<RoleCompany>()
            .HasOne(rc => rc.Role).WithMany()
            .HasForeignKey(rc => rc.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RoleCompany>()
            .HasOne(rc => rc.Company).WithMany()
            .HasForeignKey(rc => rc.CompanyId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<RoleDepartment>()
            .HasOne(rd => rd.Role).WithMany()
            .HasForeignKey(rd => rd.RoleId)
            .OnDelete(DeleteBehavior.Cascade);

        // 부서는 (company_id, id) 복합 대체키를 갖고 있어 EF 가 기본키로 자동 연결하지 못한다.
        // 부서 식별자만으로 잇고, 부서를 지울 때 매핑은 서비스에서 함께 정리한다.
        modelBuilder.Entity<RoleDepartment>()
            .HasIndex(rd => rd.DepartmentId);

        // 같은 사람이 같은 메뉴를 두 번 담지 못하게 한다. 등록 API 는 이미 있으면 그대로 두지만,
        // 두 창에서 동시에 눌러도 중복이 생기지 않도록 DB 쪽에서도 막는다.
        modelBuilder.Entity<MenuFavorite>()
            .HasIndex(f => new { f.AccountId, f.MenuId })
            .IsUnique();

        // 계정이나 메뉴가 사라지면 즐겨찾기도 함께 지운다.
        // 남겨 두면 아무 곳도 가리키지 않는 행이 쌓이고, 사이드바 조회에서 매번 걸러야 한다.
        modelBuilder.Entity<MenuFavorite>()
            .HasOne(f => f.Account)
            .WithMany()
            .HasForeignKey(f => f.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<MenuFavorite>()
            .HasOne(f => f.Menu)
            .WithMany()
            .HasForeignKey(f => f.MenuId)
            .OnDelete(DeleteBehavior.Cascade);

        // 계정 하나에 환경설정 한 행. 두 창에서 동시에 저장해도 갈라지지 않게 한다.
        modelBuilder.Entity<AccountPreference>()
            .HasIndex(p => p.AccountId)
            .IsUnique();

        // 계정이 사라지면 설정도 함께 지운다.
        modelBuilder.Entity<AccountPreference>()
            .HasOne(p => p.Account)
            .WithMany()
            .HasForeignKey(p => p.AccountId)
            .OnDelete(DeleteBehavior.Cascade);

        // ── 포털 오류 기록 ─────────────────────────────────────
        // 조회는 추적 번호로 집어 오기와 최근 목록 둘뿐이라 색인이 필요하다. 고유 제약은 걸지 않는다 — 한 요청에서 예외가 두 번 날 수 있다.
        modelBuilder.Entity<PortalErrorLog>()
            .HasIndex(e => e.TraceId);

        modelBuilder.Entity<PortalErrorLog>()
            .HasIndex(e => e.OccurredAt);

        // ── 메뉴 사용기록 ─────────────────────────────────────
        // 조회는 사람별 시간순·기간 집계·화면별 집계다. 고유 제약은 걸지 않는다 — 같은 화면을 1초 안에 두 번 열 수도 있다.
        modelBuilder.Entity<MenuUsageLog>()
            .HasIndex(e => new { e.UserId, e.OccurredAt });

        modelBuilder.Entity<MenuUsageLog>()
            .HasIndex(e => e.OccurredAt);

        modelBuilder.Entity<MenuUsageLog>()
            .HasIndex(e => e.MenuPath);

        // ── 차단 접근기록 ────────────────────────────────────
        // 조회는 사람별·화면별·까닭별이다. 같은 주소를 여러 번 두드린 횟수가 뜻이 있어 고유 제약은 걸지 않는다.
        modelBuilder.Entity<BlockedAccessLog>()
            .HasIndex(e => new { e.UserId, e.OccurredAt });

        modelBuilder.Entity<BlockedAccessLog>()
            .HasIndex(e => e.OccurredAt);

        // 화면별 집계가 묶는 열쇠다(`route_key`, 없으면 주소).
        modelBuilder.Entity<BlockedAccessLog>()
            .HasIndex(e => e.RouteKey);

        // ── 비밀번호 변경 미루기 ─────────────────────────────
        // 묻는 것은 늘 「이 계정이 이번 주기에 몇 번 미뤘나」 하나다. 주기는 cycle_at 이 가른다.
        modelBuilder.Entity<PasswordChangeDeferral>()
            .HasIndex(e => new { e.AccountId, e.CycleAt });

        // ── 보고서 메일 배치 ─────────────────────────────────
        // 자식 둘은 배치를 지우면 함께 지운다(Cascade). 화면의 삭제는 깃발만 세우므로 실제로 끊기는 것은 DB 에서 줄을 지울 때다.
        modelBuilder.Entity<ReportMailScheduleReport>()
            .HasOne(e => e.Schedule)
            .WithMany(s => s.Reports)
            .HasForeignKey(e => e.ScheduleId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ReportMailScheduleRole>()
            .HasOne(e => e.Schedule)
            .WithMany(s => s.Roles)
            .HasForeignKey(e => e.ScheduleId)
            .OnDelete(DeleteBehavior.Cascade);

        // 같은 배치에 같은 보고서·역할을 두 번 담지 않는다. 저장이 통째로
        // 갈아 끼우는 방식이라 코드로는 안 생기지만, SQL 로 손대는 날을 막는다.
        modelBuilder.Entity<ReportMailScheduleReport>()
            .HasIndex(e => new { e.ScheduleId, e.ReportKey })
            .IsUnique();

        modelBuilder.Entity<ReportMailScheduleRole>()
            .HasIndex(e => new { e.ScheduleId, e.RoleId })
            .IsUnique();

        // 발송기가 5분마다 묻는 것은 「켜져 있는 배치」 하나다.
        modelBuilder.Entity<ReportMailSchedule>()
            .HasIndex(e => e.IsActive);

        // Department 엔티티에 (CompanyId, Id) 복합 고유 키(AlternateKey) 설정
        modelBuilder.Entity<Department>()
            .HasAlternateKey(d => new { d.CompanyId, d.Id });

        // Account 엔티티에 복합 외래키 설정 (회사-부서 데이터 무결성 보장)
        modelBuilder.Entity<Account>()
            .HasOne(a => a.Department)
            .WithMany(d => d.Accounts)
            .HasForeignKey(a => new { a.CompanyId, a.DepartmentId })
            .HasPrincipalKey(d => new { d.CompanyId, d.Id })
            .OnDelete(DeleteBehavior.Restrict);

        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            // 테이블명 snake_case 변환
            entity.SetTableName(ToSnakeCase(entity.GetTableName()));
            entity.SetSchema("scom");

            foreach (var property in entity.GetProperties())
            {
                // 컬럼명 snake_case 변환
                property.SetColumnName(ToSnakeCase(property.Name));
            }
        }

        modelBuilder.ApplyXmlComments();
    }

    // PascalCase -> snake_case 변환 헬퍼
    private string ToSnakeCase(string? input)
    {
        if (string.IsNullOrEmpty(input)) return "";
        return Regex.Replace(input, "([a-z0-9])([A-Z])", "$1_$2").ToLower();
    }

    public override int SaveChanges()
    {
        HandleAuditing();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        HandleAuditing();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void HandleAuditing()
    {
        var userId = _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value 
                     ?? _httpContextAccessor.HttpContext?.User?.Identity?.Name 
                     ?? "System";

        var entries = ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified);

        var now = DateTime.UtcNow;

        foreach (var entry in entries)
        {
            // 엔티티가 BaseEntity (int형) 이거나 BaseEntity<TKey>를 상속받았는지 확인
            var entityType = entry.Entity.GetType();
            bool isBaseEntity = false;
            
            var currentType = entityType;
            while (currentType != null && currentType != typeof(object))
            {
                if (currentType.IsGenericType && currentType.GetGenericTypeDefinition() == typeof(BaseEntity<>))
                {
                    isBaseEntity = true;
                    break;
                }
                if (currentType == typeof(BaseEntity))
                {
                    isBaseEntity = true;
                    break;
                }
                currentType = currentType.BaseType;
            }

            if (!isBaseEntity) continue;

            dynamic entity = entry.Entity;

            if (entry.State == EntityState.Added)
            {
                entity.CreatedAt = now;
                entity.CreatedBy = userId;
            }
            
            entity.UpdatedAt = now;
            entity.UpdatedBy = userId;
        }
    }
}
