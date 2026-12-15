using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace soft.square.net.WebApi.Modules.Widgets.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class InitialWidgets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "widgets_integration_inbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Source = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_widgets_integration_inbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "widgets_integration_outbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Envelope = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Attempts = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LastError = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_widgets_integration_outbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "widgets_policies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Document = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    UpdatedBy = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_widgets_policies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "widgets_policy_versions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    PolicyId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Number = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Document = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    SavedBy = table.Column<string>(type: "NVARCHAR2(128)", maxLength: 128, nullable: false),
                    SavedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    Comment = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_widgets_policy_versions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_widgets_policy_versions_widgets_policies_PolicyId",
                        column: x => x.PolicyId,
                        principalTable: "widgets_policies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_widgets_integration_inbox_ProcessedAt",
                table: "widgets_integration_inbox",
                column: "ProcessedAt");

            migrationBuilder.CreateIndex(
                name: "IX_widgets_integration_outbox_SentAt_OccurredAt",
                table: "widgets_integration_outbox",
                columns: new[] { "SentAt", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_widgets_policies_TenantId",
                table: "widgets_policies",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_widgets_policy_versions_PolicyId",
                table: "widgets_policy_versions",
                column: "PolicyId");

            migrationBuilder.CreateIndex(
                name: "IX_widgets_policy_versions_TenantId",
                table: "widgets_policy_versions",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_widgets_policy_versions_TenantId_Number",
                table: "widgets_policy_versions",
                columns: new[] { "TenantId", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "widgets_integration_inbox");

            migrationBuilder.DropTable(
                name: "widgets_integration_outbox");

            migrationBuilder.DropTable(
                name: "widgets_policy_versions");

            migrationBuilder.DropTable(
                name: "widgets_policies");
        }
    }
}
