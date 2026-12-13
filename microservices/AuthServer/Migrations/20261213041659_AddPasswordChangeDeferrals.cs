using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace AuthServer.Migrations
{
    /// <inheritdoc />
    public partial class AddPasswordChangeDeferrals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "password_change_deferrals",
                schema: "scom",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false, comment: "줄 번호")
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    account_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false, comment: "계정 식별자 (scom.accounts.id)"),
                    login_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true, comment: "로그인 아이디. 조회할 때 계정 표를 타지 않으려고 베껴 둔다"),
                    deferred_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, comment: "미룬 때 (UTC)"),
                    deferred_until = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, comment: "이때까지는 묻지 않는다 (UTC). 게이트웨이가 토큰의 PwdDeferUntil 로 본다"),
                    seq = table.Column<int>(type: "integer", nullable: false, comment: "이번 주기의 몇 번째인가. 1 부터 센다"),
                    cycle_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true, comment: "미룰 때의 accounts.password_changed_at. 주기를 가르는 열쇠다. 모르면 null"),
                    client_ip = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true, comment: "미룬 사람의 접속 주소")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_password_change_deferrals", x => x.id);
                },
                comment: "비밀번호 변경을 한 번 미룬 기록.");

            migrationBuilder.CreateIndex(
                name: "IX_password_change_deferrals_account_id_cycle_at",
                schema: "scom",
                table: "password_change_deferrals",
                columns: new[] { "account_id", "cycle_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "password_change_deferrals",
                schema: "scom");
        }
    }
}
