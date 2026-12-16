using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace funeralv2Api.Migrations
{
    /// <inheritdoc />
    public partial class AddFacilities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // smfr.building_users 는 이 마이그레이션 전에 SQL 로 이미 만들어져 있어 스냅숏에만 싣는다.
            migrationBuilder.AlterColumn<string>(
                name: "facility_type",
                schema: "smfr",
                table: "deceased_facilities",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                comment: "시설 이름(정산 항목 이름으로 쓰인다). 목록에서 고르면 그 시설의 이름이 적힌다",
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldComment: "시설 유형 (예: MORGUE, WASH_ROOM, HALL, ETC 등)");

            migrationBuilder.AddColumn<string>(
                name: "facility_id",
                schema: "smfr",
                table: "deceased_facilities",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                comment: "공통 시설 목록(smfr.facilities)에서 고른 시설. 그 목록이 생기기 전의 줄은 비어 있다.");

            migrationBuilder.CreateTable(
                name: "facilities",
                schema: "smfr",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, comment: "시설 코드 (예: MORGUE). 삭제되지 않은 것 사이에서 유일하다."),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, comment: "시설명. 고인 시설 사용의 facility_type 과 정산 항목 이름으로 그대로 옮겨 적힌다."),
                    category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, comment: "분류 (안치 · 염습 · 의식 · 접객 · 편의 · 기타)"),
                    charge_unit = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false, comment: "과금 단위 — HOUR(시간) · DAY(일) · ONCE(1회)"),
                    unit_price = table.Column<decimal>(type: "numeric", nullable: false, comment: "기본 단가. 건물 지정에서 따로 적으면 그 값이 앞선다."),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, comment: "사용 여부. 끄면 건물 지정·고인 등록의 고르개에서 빠진다(옛 사용 내역은 남는다)."),
                    remark = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facilities", x => x.id);
                },
                comment: "장례 시설 공통 목록(안치실·염습실·영결식장 …). 건물과 무관한 한 벌이고, 건물마다 쓸 시설은 smfr.building_facilities 로 고른다.");

            migrationBuilder.CreateTable(
                name: "building_facilities",
                schema: "smfr",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    building_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    facility_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    unit_price = table.Column<decimal>(type: "numeric", nullable: true, comment: "이 건물의 단가. 비우면 시설의 기본 단가를 쓴다."),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    remark = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_building_facilities", x => x.id);
                    table.ForeignKey(
                        name: "FK_building_facilities_buildings_building_id",
                        column: x => x.building_id,
                        principalSchema: "smfr",
                        principalTable: "buildings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_building_facilities_facilities_facility_id",
                        column: x => x.facility_id,
                        principalSchema: "smfr",
                        principalTable: "facilities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "건물에 지정된 시설. 고인은 자기 호실이 속한 건물에 지정된 시설만 고른다. 지정을 풀면 줄을 지운다.");

            migrationBuilder.CreateIndex(
                name: "IX_building_facilities_building_id_facility_id",
                schema: "smfr",
                table: "building_facilities",
                columns: new[] { "building_id", "facility_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_building_facilities_facility_id",
                schema: "smfr",
                table: "building_facilities",
                column: "facility_id");

            migrationBuilder.CreateIndex(
                name: "IX_facilities_code",
                schema: "smfr",
                table: "facilities",
                column: "code",
                unique: true,
                filter: "is_deleted = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "building_facilities",
                schema: "smfr");

            migrationBuilder.DropTable(
                name: "facilities",
                schema: "smfr");

            migrationBuilder.DropColumn(
                name: "facility_id",
                schema: "smfr",
                table: "deceased_facilities");

            migrationBuilder.AlterColumn<string>(
                name: "facility_type",
                schema: "smfr",
                table: "deceased_facilities",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                comment: "시설 유형 (예: MORGUE, WASH_ROOM, HALL, ETC 등)",
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldComment: "시설 이름(정산 항목 이름으로 쓰인다). 목록에서 고르면 그 시설의 이름이 적힌다");
        }
    }
}
