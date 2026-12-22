using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace funeralv2Api.Migrations
{
    /// <inheritdoc />
    public partial class AddDevicePlayerAgent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "player_agent",
                schema: "smfr",
                table: "devices",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true,
                comment: "플레이어가 허브에 붙을 때 보낸 User-Agent (실행 프로그램 판별 근거)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "player_agent",
                schema: "smfr",
                table: "devices");
        }
    }
}
