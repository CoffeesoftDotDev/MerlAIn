using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MerlAIn.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddImportLease : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LeaseExpiresAt",
                table: "Books",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LeaseOwner",
                table: "Books",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LeaseExpiresAt",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "LeaseOwner",
                table: "Books");
        }
    }
}
