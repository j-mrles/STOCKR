using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Stockr.Infrastructure.Migrations
{
    /// <summary>
    /// Supabase exposes the public schema through its REST API (anon/authenticated roles).
    /// Enabling RLS with no policies blocks that path entirely; the API connects as the
    /// table owner (postgres), which bypasses RLS, so EF Core access is unaffected.
    /// </summary>
    public partial class EnableRowLevelSecurity : Migration
    {
        private static readonly string[] Tables =
        {
            "Users", "RobinhoodTokens", "RobinhoodAuthStates", "RobinhoodClientRegistrations",
            "TradingDailyLogs", "WatchlistItems", "TradeRecommendations", "OrderAttempts",
            "__EFMigrationsHistory",
        };

        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var table in Tables)
                migrationBuilder.Sql($"ALTER TABLE \"{table}\" ENABLE ROW LEVEL SECURITY;");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var table in Tables)
                migrationBuilder.Sql($"ALTER TABLE \"{table}\" DISABLE ROW LEVEL SECURITY;");
        }
    }
}
