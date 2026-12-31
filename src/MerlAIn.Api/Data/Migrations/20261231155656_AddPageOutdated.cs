using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MerlAIn.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPageOutdated : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Outdated",
                table: "BookPages",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Outdated",
                table: "BookPages");
        }
    }
}
