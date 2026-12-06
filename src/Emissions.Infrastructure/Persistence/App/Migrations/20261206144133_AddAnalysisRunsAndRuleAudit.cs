using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Emissions.Infrastructure.Persistence.App.Migrations
{
    /// <inheritdoc />
    public partial class AddAnalysisRunsAndRuleAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnalysisRuns",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    FinishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ProcessedCount = table.Column<int>(type: "int", nullable: true),
                    InferenceRunId = table.Column<int>(type: "int", nullable: true),
                    Error = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalysisRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RuleAudit",
                schema: "app",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RuleId = table.Column<int>(type: "int", nullable: false),
                    RuleCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ChangedBy = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    ChangedByEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    OldValueJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NewValueJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RuleAudit", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnalysisRuns_CreatedAt",
                schema: "app",
                table: "AnalysisRuns",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "UX_AnalysisRuns_Year_Active",
                schema: "app",
                table: "AnalysisRuns",
                column: "Year",
                unique: true,
                filter: "[Status] IN (N'Queued', N'Running')");

            migrationBuilder.CreateIndex(
                name: "IX_RuleAudit_ChangedAt",
                schema: "app",
                table: "RuleAudit",
                column: "ChangedAt");

            migrationBuilder.CreateIndex(
                name: "IX_RuleAudit_RuleId_ChangedAt",
                schema: "app",
                table: "RuleAudit",
                columns: new[] { "RuleId", "ChangedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalysisRuns",
                schema: "app");

            migrationBuilder.DropTable(
                name: "RuleAudit",
                schema: "app");
        }
    }
}
