using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace funeralv2Api.Migrations
{
    /// <inheritdoc />
    public partial class AddMemorialPhotoGroup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "memorial_photo_group_id",
                schema: "smfr",
                table: "deceaseds",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true,
                comment: "영정사진 보관함 파일 그룹 식별자 (ID). 원본과 자른 사진이 함께 담기고, 그중 대표가 MemorialPhotoFileId 다");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "memorial_photo_group_id",
                schema: "smfr",
                table: "deceaseds");
        }
    }
}
