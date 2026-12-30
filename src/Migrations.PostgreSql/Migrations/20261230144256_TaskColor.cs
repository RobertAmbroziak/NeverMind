using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NeverMind.Migrations.PostgreSql.Migrations
{
    /// <inheritdoc />
    public partial class TaskColor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Color",
                table: "BoardTask",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Color",
                table: "BoardTask");
        }
    }
}
