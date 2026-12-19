using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cosine.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAlbumArtists : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AlbumArtists",
                columns: table => new
                {
                    AlbumId = table.Column<Guid>(type: "uuid", nullable: false),
                    ArtistId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ordinal = table.Column<int>(type: "integer", nullable: false),
                    CreditedAs = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    JoinPhrase = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Source = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "tag")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AlbumArtists", x => new { x.AlbumId, x.ArtistId });
                    table.ForeignKey(
                        name: "FK_AlbumArtists_Albums_AlbumId",
                        column: x => x.AlbumId,
                        principalTable: "Albums",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AlbumArtists_Artists_ArtistId",
                        column: x => x.ArtistId,
                        principalTable: "Artists",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AlbumArtists_AlbumId_Ordinal",
                table: "AlbumArtists",
                columns: new[] { "AlbumId", "Ordinal" });

            migrationBuilder.CreateIndex(
                name: "IX_AlbumArtists_ArtistId",
                table: "AlbumArtists",
                column: "ArtistId");

            // Existing albums have a primary Artist; seed its ordinal-0 album credit so every
            // album has at least one AlbumArtist row before the scanner writes additional ones.
            migrationBuilder.Sql("""
                INSERT INTO "AlbumArtists" ("AlbumId", "ArtistId", "Ordinal", "CreditedAs", "JoinPhrase", "Source")
                SELECT a."Id", a."ArtistId", 0, ar."Name", '', 'tag'
                FROM "Albums" a
                JOIN "Artists" ar ON ar."Id" = a."ArtistId"
                ON CONFLICT ("AlbumId", "ArtistId") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AlbumArtists");
        }
    }
}
