using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cosine.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ForceTrackCreditReprocess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Credit parsing and artist identity resolution both changed. The scanner only
            // re-reads files whose recorded mtime is null or differs from disk, so clear it once
            // to make the next normal scan reprocess every existing track and repair old credits.
            migrationBuilder.Sql("UPDATE \"Tracks\" SET \"FileModifiedAt\" = NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
