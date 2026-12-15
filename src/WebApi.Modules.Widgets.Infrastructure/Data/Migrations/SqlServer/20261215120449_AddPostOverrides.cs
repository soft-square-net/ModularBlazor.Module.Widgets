using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Widgets.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddPostOverrides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "post_overrides",
                schema: "widgets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PostPublicId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Document = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_post_overrides", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_post_overrides_TenantId",
                schema: "widgets",
                table: "post_overrides",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_post_overrides_TenantId_PostPublicId",
                schema: "widgets",
                table: "post_overrides",
                columns: new[] { "TenantId", "PostPublicId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "post_overrides",
                schema: "widgets");
        }
    }
}
