using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace funeralv2Api.Migrations
{
    /// <inheritdoc />
    public partial class AddDevicePlayerRuntime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "player_platform",
                schema: "smfr",
                table: "devices",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true,
                comment: "플레이어 실행 환경 (windows · android · linux · macos · web)");

            migrationBuilder.AddColumn<DateTime>(
                name: "player_reported_at",
                schema: "smfr",
                table: "devices",
                type: "timestamp with time zone",
                nullable: true,
                comment: "플레이어가 실행 환경을 마지막으로 보고한 시각");

            migrationBuilder.AddColumn<string>(
                name: "player_runtime",
                schema: "smfr",
                table: "devices",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                comment: "플레이어 실행 환경 상세 (브라우저 이름 · OS 판)");

            migrationBuilder.AddColumn<string>(
                name: "player_version",
                schema: "smfr",
                table: "devices",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                comment: "플레이어 앱 버전");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "player_platform",
                schema: "smfr",
                table: "devices");

            migrationBuilder.DropColumn(
                name: "player_reported_at",
                schema: "smfr",
                table: "devices");

            migrationBuilder.DropColumn(
                name: "player_runtime",
                schema: "smfr",
                table: "devices");

            migrationBuilder.DropColumn(
                name: "player_version",
                schema: "smfr",
                table: "devices");
        }
    }
}
