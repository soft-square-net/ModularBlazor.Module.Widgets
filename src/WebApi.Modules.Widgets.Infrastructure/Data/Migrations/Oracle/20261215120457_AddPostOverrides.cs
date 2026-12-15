using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Widgets.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPostOverrides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "widgets_post_overrides",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    PostPublicId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Document = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    UpdatedBy = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_widgets_post_overrides", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_widgets_post_overrides_TenantId",
                table: "widgets_post_overrides",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_widgets_post_overrides_TenantId_PostPublicId",
                table: "widgets_post_overrides",
                columns: new[] { "TenantId", "PostPublicId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "widgets_post_overrides");
        }
    }
}
