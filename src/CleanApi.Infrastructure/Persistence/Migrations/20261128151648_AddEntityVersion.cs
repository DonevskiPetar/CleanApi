using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CleanApi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddEntityVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Version",
                table: "Products",
                type: "int",
                nullable: false,
                defaultValue: 1); // existing rows start at version 1, like new ones
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Version",
                table: "Products");
        }
    }
}
