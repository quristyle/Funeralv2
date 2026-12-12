using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace funeralv2Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMediaSourceTags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterTable(
                name: "building_music",
                schema: "smfr",
                comment: "건물에 배정한 음원. 음원 목록은 건물끼리 공유하고, 실제로 트는 건물별 연결을 담는다.",
                oldComment: "건물에 배정한 음원.");

            migrationBuilder.AlterTable(
                name: "account_settings",
                schema: "smfr",
                comment: "계정별 장례식장 업무 설정 한 줄. 옛 t_account_conf 에 해당하며 코드 이름·기본값은 SettingCatalog 가 든다.\n            옛 코드 중 vben 개인 환경설정과 겹치는 넷은 옮기지 않았다.",
                oldComment: "계정별 장례식장 업무 설정 한 줄.");

            migrationBuilder.CreateTable(
                name: "media_source_tags",
                schema: "smfr",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, comment: "태그 표시 이름"),
                    source_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, comment: "적용 대상 미디어 유형 (IMAGE 등)"),
                    color = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true, comment: "태그 배지 색상 (Hex, 비어 있으면 기본 강조색)"),
                    sort_order = table.Column<int>(type: "integer", nullable: false, comment: "정렬 순서"),
                    remark = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true, comment: "비고 및 설명"),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    updated_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_media_source_tags", x => x.id);
                },
                comment: "미디어 소스(장식 등)를 분류하는 태그 마스터.");

            migrationBuilder.CreateTable(
                name: "media_source_tag_maps",
                schema: "smfr",
                columns: table => new
                {
                    id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    media_source_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, comment: "대상 미디어 소스 식별자"),
                    tag_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, comment: "연결된 태그 식별자"),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_media_source_tag_maps", x => x.id);
                    table.ForeignKey(
                        name: "FK_media_source_tag_maps_media_source_tags_tag_id",
                        column: x => x.tag_id,
                        principalSchema: "smfr",
                        principalTable: "media_source_tags",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_media_source_tag_maps_media_sources_media_source_id",
                        column: x => x.media_source_id,
                        principalSchema: "smfr",
                        principalTable: "media_sources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                },
                comment: "미디어 소스(장식)와 태그의 다대다 연결 테이블.");

            migrationBuilder.CreateIndex(
                name: "IX_media_source_tag_maps_media_source_id_tag_id",
                schema: "smfr",
                table: "media_source_tag_maps",
                columns: new[] { "media_source_id", "tag_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_media_source_tag_maps_tag_id",
                schema: "smfr",
                table: "media_source_tag_maps",
                column: "tag_id");

            migrationBuilder.CreateIndex(
                name: "IX_media_source_tags_source_type_name",
                schema: "smfr",
                table: "media_source_tags",
                columns: new[] { "source_type", "name" },
                unique: true,
                filter: "is_deleted = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "media_source_tag_maps",
                schema: "smfr");

            migrationBuilder.DropTable(
                name: "media_source_tags",
                schema: "smfr");

            migrationBuilder.AlterTable(
                name: "building_music",
                schema: "smfr",
                comment: "건물에 배정한 음원.",
                oldComment: "건물에 배정한 음원. 음원 목록은 건물끼리 공유하고, 실제로 트는 건물별 연결을 담는다.");

            migrationBuilder.AlterTable(
                name: "account_settings",
                schema: "smfr",
                comment: "계정별 장례식장 업무 설정 한 줄.",
                oldComment: "계정별 장례식장 업무 설정 한 줄. 옛 t_account_conf 에 해당하며 코드 이름·기본값은 SettingCatalog 가 든다.\n            옛 코드 중 vben 개인 환경설정과 겹치는 넷은 옮기지 않았다.");
        }
    }
}
