using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace funeralv2Api.Migrations
{
    /// <inheritdoc />
    public partial class AddDeviceAttributeFlip : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "background_flip_horizontal",
                schema: "smfr",
                table: "device_attributes",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "배경 이미지 좌우 반전 — 세로축을 기준으로 뒤집는 거울상");

            migrationBuilder.AddColumn<bool>(
                name: "background_flip_vertical",
                schema: "smfr",
                table: "device_attributes",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "배경 이미지 위아래 반전 — 가로축을 기준으로 뒤집는 거울상");

            migrationBuilder.AddColumn<bool>(
                name: "portrait_flip_horizontal",
                schema: "smfr",
                table: "device_attributes",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "영정사진 좌우 반전 — 세로축을 기준으로 뒤집는 거울상");

            migrationBuilder.AddColumn<bool>(
                name: "portrait_flip_vertical",
                schema: "smfr",
                table: "device_attributes",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "영정사진 위아래 반전 — 가로축을 기준으로 뒤집는 거울상");

            migrationBuilder.AddColumn<bool>(
                name: "video_flip_horizontal",
                schema: "smfr",
                table: "device_attributes",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "영상 좌우 반전 — 세로축을 기준으로 뒤집는 거울상");

            migrationBuilder.AddColumn<bool>(
                name: "video_flip_vertical",
                schema: "smfr",
                table: "device_attributes",
                type: "boolean",
                nullable: false,
                defaultValue: false,
                comment: "영상 위아래 반전 — 가로축을 기준으로 뒤집는 거울상");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "background_flip_horizontal",
                schema: "smfr",
                table: "device_attributes");

            migrationBuilder.DropColumn(
                name: "background_flip_vertical",
                schema: "smfr",
                table: "device_attributes");

            migrationBuilder.DropColumn(
                name: "portrait_flip_horizontal",
                schema: "smfr",
                table: "device_attributes");

            migrationBuilder.DropColumn(
                name: "portrait_flip_vertical",
                schema: "smfr",
                table: "device_attributes");

            migrationBuilder.DropColumn(
                name: "video_flip_horizontal",
                schema: "smfr",
                table: "device_attributes");

            migrationBuilder.DropColumn(
                name: "video_flip_vertical",
                schema: "smfr",
                table: "device_attributes");
        }
    }
}
