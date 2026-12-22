using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace funeralv2Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOverlaySourceKindAndFlip : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "flip_horizontal",
                schema: "smfr",
                table: "device_text_overlays",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "문구 좌우 반전 — 세로축을 기준으로 뒤집는 거울상");

            migrationBuilder.AddColumn<bool>(
                name: "flip_vertical",
                schema: "smfr",
                table: "device_text_overlays",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "문구 위아래 반전 — 가로축을 기준으로 뒤집는 거울상");

            migrationBuilder.AddColumn<string>(
                name: "source_kind",
                schema: "smfr",
                table: "device_text_overlays",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "TEXT",
                comment: "글자 출처 — TEXT(적은 글자 그대로) | DECEASED_NAME(고인 성함) | CHIEF_MOURNER(상주)");

            migrationBuilder.AddColumn<bool>(
                name: "flip_horizontal",
                schema: "smfr",
                table: "device_ribbons",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "리본 좌우 반전 — 세로축을 기준으로 뒤집는 거울상");

            migrationBuilder.AddColumn<bool>(
                name: "flip_vertical",
                schema: "smfr",
                table: "device_ribbons",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "리본 위아래 반전 — 가로축을 기준으로 뒤집는 거울상");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "flip_horizontal",
                schema: "smfr",
                table: "device_text_overlays");

            migrationBuilder.DropColumn(
                name: "flip_vertical",
                schema: "smfr",
                table: "device_text_overlays");

            migrationBuilder.DropColumn(
                name: "source_kind",
                schema: "smfr",
                table: "device_text_overlays");

            migrationBuilder.DropColumn(
                name: "flip_horizontal",
                schema: "smfr",
                table: "device_ribbons");

            migrationBuilder.DropColumn(
                name: "flip_vertical",
                schema: "smfr",
                table: "device_ribbons");
        }
    }
}
