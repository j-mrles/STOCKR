using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Stockr.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRecommendationOutcomes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RecommendationOutcomes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RecommendationId = table.Column<int>(type: "integer", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Action = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    CompositeScore = table.Column<double>(type: "double precision", nullable: true),
                    GeneratedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SentimentModel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    SentimentVader = table.Column<double>(type: "double precision", nullable: true),
                    SentimentFinbert = table.Column<double>(type: "double precision", nullable: true),
                    EntryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    EntryClose = table.Column<double>(type: "double precision", nullable: true),
                    BenchmarkEntryClose = table.Column<double>(type: "double precision", nullable: true),
                    Return1d = table.Column<double>(type: "double precision", nullable: true),
                    Return5d = table.Column<double>(type: "double precision", nullable: true),
                    Return20d = table.Column<double>(type: "double precision", nullable: true),
                    BenchmarkReturn1d = table.Column<double>(type: "double precision", nullable: true),
                    BenchmarkReturn5d = table.Column<double>(type: "double precision", nullable: true),
                    BenchmarkReturn20d = table.Column<double>(type: "double precision", nullable: true),
                    IsComplete = table.Column<bool>(type: "boolean", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecommendationOutcomes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecommendationOutcomes_TradeRecommendations_RecommendationId",
                        column: x => x.RecommendationId,
                        principalTable: "TradeRecommendations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationOutcomes_IsComplete_GeneratedAt",
                table: "RecommendationOutcomes",
                columns: new[] { "IsComplete", "GeneratedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RecommendationOutcomes_RecommendationId",
                table: "RecommendationOutcomes",
                column: "RecommendationId",
                unique: true);

            // Same policy as EnableRowLevelSecurity: block Supabase's REST API (anon/authenticated);
            // the API connects as the table owner, which bypasses RLS.
            migrationBuilder.Sql("ALTER TABLE \"RecommendationOutcomes\" ENABLE ROW LEVEL SECURITY;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RecommendationOutcomes");
        }
    }
}
