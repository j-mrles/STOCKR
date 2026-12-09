using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Stockr.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPipelineRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PipelineRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TotalUsers = table.Column<int>(type: "integer", nullable: false),
                    SucceededUsers = table.Column<int>(type: "integer", nullable: false),
                    FailedUsers = table.Column<int>(type: "integer", nullable: false),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PipelineRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PipelineRunUserResults",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    PipelineRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    Succeeded = table.Column<bool>(type: "boolean", nullable: false),
                    Error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PipelineRunUserResults", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PipelineRunUserResults_PipelineRuns_PipelineRunId",
                        column: x => x.PipelineRunId,
                        principalTable: "PipelineRuns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PipelineRuns_Status_CreatedAt",
                table: "PipelineRuns",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_PipelineRunUserResults_PipelineRunId_UserId",
                table: "PipelineRunUserResults",
                columns: new[] { "PipelineRunId", "UserId" },
                unique: true);

            // At most one Queued/Running run at a time, enforced by the database so overlapping
            // cron triggers cannot start two runs even across processes.
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX \"IX_PipelineRuns_SingleActive\" ON \"PipelineRuns\" ((true)) " +
                "WHERE \"Status\" IN ('Queued', 'Running');");

            // Same policy as EnableRowLevelSecurity: block Supabase's REST API (anon/authenticated);
            // the API connects as the table owner, which bypasses RLS.
            foreach (var table in RlsTables)
                migrationBuilder.Sql($"ALTER TABLE \"{table}\" ENABLE ROW LEVEL SECURITY;");
        }

        private static readonly string[] RlsTables = { "PipelineRuns", "PipelineRunUserResults" };

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_PipelineRuns_SingleActive\";");

            migrationBuilder.DropTable(
                name: "PipelineRunUserResults");

            migrationBuilder.DropTable(
                name: "PipelineRuns");
        }
    }
}
