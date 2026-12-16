using Microsoft.EntityFrameworkCore;
using funeralv2Api.Entities;

namespace funeralv2Api.Data;

/// <summary>
/// 애플리케이션 데이터베이스 컨텍스트 클래스
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    /// <summary>
    /// 건물 DbSet
    /// </summary>
    public DbSet<Building> Buildings { get; set; } = null!;

    /// <summary>
    /// 층 DbSet
    /// </summary>
    public DbSet<Floor> Floors { get; set; } = null!;

    /// <summary>
    /// 호실 DbSet
    /// </summary>
    public DbSet<Room> Rooms { get; set; } = null!;

    /// <summary>
    /// 장비 DbSet
    /// </summary>
    public DbSet<Device> Devices { get; set; } = null!;

    /// <summary>
    /// 장비 속성 DbSet
    /// </summary>
    public DbSet<DeviceAttribute> DeviceAttributes { get; set; } = null!;

    /// <summary>
    /// 장비 기본 설정 DbSet
    /// </summary>
    public DbSet<DeviceConfig> DeviceConfigs { get; set; } = null!;

    /// <summary>
    /// 미디어 소스 DbSet
    /// </summary>
    public DbSet<MediaSource> MediaSources { get; set; } = null!;

    /// <summary>
    /// 고인 DbSet
    /// </summary>
    public DbSet<Deceased> Deceaseds { get; set; } = null!;

    /// <summary>
    /// 고인 상주 DbSet
    /// </summary>
    public DbSet<DeceasedMourner> DeceasedMourners { get; set; } = null!;

    /// <summary>
    /// 고인 계약자 DbSet
    /// </summary>
    public DbSet<DeceasedContractor> DeceasedContractors { get; set; } = null!;

    /// <summary>
    /// 고인 장례 담당자 DbSet
    /// </summary>
    public DbSet<DeceasedManager> DeceasedManagers { get; set; } = null!;

    /// <summary>
    /// 고인 시설 이용 내역 DbSet
    /// </summary>
    public DbSet<DeceasedFacility> DeceasedFacilities { get; set; } = null!;

    /// <summary>
    /// 장례 시설 공통 목록 DbSet
    /// </summary>
    public DbSet<Facility> Facilities { get; set; } = null!;

    /// <summary>
    /// 건물별 지정 시설 DbSet
    /// </summary>
    public DbSet<BuildingFacility> BuildingFacilities { get; set; } = null!;

    /// <summary>
    /// 고인 호실 배정 이력 DbSet
    /// </summary>
    public DbSet<DeceasedRoom> DeceasedRooms { get; set; } = null!;

    /// <summary>
    /// 장비 리본 설정 DbSet
    /// </summary>
    public DbSet<DeviceRibbon> DeviceRibbons { get; set; } = null!;

    /// <summary>
    /// 장비 텍스트 오버레이 DbSet
    /// </summary>
    public DbSet<DeviceTextOverlay> DeviceTextOverlays { get; set; } = null!;


    /// <summary>
    /// 계정별 업무 설정 DbSet (옛 <c>t_account_conf</c>)
    /// </summary>
    public DbSet<AccountSetting> AccountSettings { get; set; } = null!;

    /// <summary>
    /// 건물별 음원 배정 DbSet (옛 <c>t_music_build</c>)
    /// </summary>
    public DbSet<BuildingMusic> BuildingMusics { get; set; } = null!;

    /// <summary>
    /// 건물-사용자 다대다 배정 DbSet
    /// </summary>
    public DbSet<BuildingUser> BuildingUsers { get; set; } = null!;

    /// <summary>
    /// 미디어 소스(장식 등) 태그 DbSet
    /// </summary>
    public DbSet<MediaSourceTag> MediaSourceTags { get; set; } = null!;

    /// <summary>
    /// 미디어 소스-태그 다대다 연결 DbSet
    /// </summary>
    public DbSet<MediaSourceTagMap> MediaSourceTagMaps { get; set; } = null!;



    /// <summary>모델 생성 시 규칙 정의 (Fluent API)</summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 모든 엔티티에 대해 공통 규칙 적용
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            // 테이블 이름을 소문자로 강제 설정
            var tableName = entity.GetTableName()?.ToLower();
            entity.SetTableName(tableName);
            
            // 모든 테이블을 'smfr' 스키마에 배치
            entity.SetSchema("smfr");

            // 모든 컬럼 이름을 소문자로 강제 설정
            foreach (var property in entity.GetProperties())
            {
                property.SetColumnName(property.GetColumnName().ToLower());
            }
        }

        modelBuilder.Entity<DeviceConfig>()
            .HasIndex(c => c.DeviceId)
            .IsUnique();

        // 한 사람당 설정 한 줄을 DB 에서 막는다. 서비스는 옛 데이터 중복에 대비해 가장 최근 것을 고른다.
        modelBuilder.Entity<AccountSetting>()
            .HasIndex(s => new { s.UserId, s.SettingCode })
            .IsUnique();

        // 같은 건물에 같은 음원을 두 번 배정하지 않는다.
        modelBuilder.Entity<BuildingMusic>()
            .HasIndex(m => new { m.BuildingId, m.MediaSourceId })
            .IsUnique();

        // 같은 건물에 같은 사용자를 두 번 배정하지 않는다.
        modelBuilder.Entity<BuildingUser>()
            .HasIndex(u => new { u.BuildingId, u.UserId })
            .IsUnique();

        modelBuilder.Entity<BuildingUser>()
            .HasIndex(u => u.UserId);

        modelBuilder.Entity<BuildingUser>()
            .HasOne(u => u.Building)
            .WithMany()
            .HasForeignKey(u => u.BuildingId)
            .OnDelete(DeleteBehavior.Cascade);

        // 같은 유형 안에서 활성 태그 이름은 유일하다.
        modelBuilder.Entity<MediaSourceTag>()
            .HasIndex(t => new { t.SourceType, t.Name })
            .IsUnique()
            .HasFilter("is_deleted = false");

        // 같은 장식에 같은 태그를 중복 연결하지 않는다.
        modelBuilder.Entity<MediaSourceTagMap>()
            .HasIndex(m => new { m.MediaSourceId, m.TagId })
            .IsUnique();

        modelBuilder.Entity<MediaSourceTagMap>()
            .HasIndex(m => m.TagId);

        // 시설 코드는 살아 있는 것끼리 유일하다(지운 코드는 다시 쓸 수 있다).
        modelBuilder.Entity<Facility>()
            .HasIndex(f => f.Code)
            .IsUnique()
            .HasFilter("is_deleted = false");

        // 같은 건물에 같은 시설을 두 번 지정하지 않는다.
        modelBuilder.Entity<BuildingFacility>()
            .HasIndex(m => new { m.BuildingId, m.FacilityId })
            .IsUnique();

        modelBuilder.Entity<BuildingFacility>()
            .HasIndex(m => m.FacilityId);

        modelBuilder.Entity<BuildingFacility>()
            .HasOne(m => m.Building)
            .WithMany()
            .HasForeignKey(m => m.BuildingId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<BuildingFacility>()
            .HasOne(m => m.Facility)
            .WithMany()
            .HasForeignKey(m => m.FacilityId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.ApplyXmlComments();
    }
}
