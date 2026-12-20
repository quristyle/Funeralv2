using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace funeralv2Api.Migrations
{
    /// <inheritdoc />
    public partial class AddBuildingLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "device_type",
                schema: "smfr",
                table: "devices",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                comment: "장비 유형 (예: FUNERAL_PORTRAIT, MULTIMEDIA, ROOM_GUIDE, ENTRANCE_GUIDE, KIOSK, 기본값: FUNERAL_PORTRAIT)",
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldComment: "장비 유형 (예: DID, KIOSK, SIGNBOARD 등, 기본값: DID)");

            migrationBuilder.AddColumn<string>(
                name: "link_title",
                schema: "smfr",
                table: "buildings",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                comment: "링크 제목 (빈소현황 카드에 표시할 건물 링크 문구)");

            migrationBuilder.AddColumn<string>(
                name: "link_url",
                schema: "smfr",
                table: "buildings",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true,
                comment: "링크 URL (빈소현황 카드에 연결할 건물 링크 주소)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "link_title",
                schema: "smfr",
                table: "buildings");

            migrationBuilder.DropColumn(
                name: "link_url",
                schema: "smfr",
                table: "buildings");

            migrationBuilder.AlterColumn<string>(
                name: "device_type",
                schema: "smfr",
                table: "devices",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                comment: "장비 유형 (예: DID, KIOSK, SIGNBOARD 등, 기본값: DID)",
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50,
                oldComment: "장비 유형 (예: FUNERAL_PORTRAIT, MULTIMEDIA, ROOM_GUIDE, ENTRANCE_GUIDE, KIOSK, 기본값: FUNERAL_PORTRAIT)");
        }
    }
}
