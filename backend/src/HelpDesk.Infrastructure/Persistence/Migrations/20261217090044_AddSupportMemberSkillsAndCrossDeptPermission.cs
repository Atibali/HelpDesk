using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HelpDesk.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSupportMemberSkillsAndCrossDeptPermission : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "CanHandleCrossDepartment",
                table: "SupportProfiles",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "SupportMemberSkills",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SupportProfileId = table.Column<int>(type: "int", nullable: false),
                    Category = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "GETUTCDATE()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportMemberSkills", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SupportMemberSkills_SupportProfiles_SupportProfileId",
                        column: x => x.SupportProfileId,
                        principalTable: "SupportProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SupportMemberSkills_SupportProfileId_Category",
                table: "SupportMemberSkills",
                columns: new[] { "SupportProfileId", "Category" },
                unique: true);

            // Backfill existing SupportProfiles: preserve SpecialtyCategory when set, or grant all 4 categories for legacy General profiles.
            migrationBuilder.Sql("""
                INSERT INTO SupportMemberSkills (SupportProfileId, Category, CreatedAtUtc)
                SELECT Id, SpecialtyCategory, GETUTCDATE()
                FROM SupportProfiles
                WHERE SpecialtyCategory IS NOT NULL
                  AND NOT EXISTS (
                      SELECT 1 FROM SupportMemberSkills s
                      WHERE s.SupportProfileId = SupportProfiles.Id AND s.Category = SupportProfiles.SpecialtyCategory
                  );

                INSERT INTO SupportMemberSkills (SupportProfileId, Category, CreatedAtUtc)
                SELECT sp.Id, c.Category, GETUTCDATE()
                FROM SupportProfiles sp
                CROSS JOIN (VALUES ('Hardware'), ('Software'), ('Network'), ('Access')) AS c(Category)
                WHERE sp.SpecialtyCategory IS NULL
                  AND NOT EXISTS (
                      SELECT 1 FROM SupportMemberSkills s
                      WHERE s.SupportProfileId = sp.Id AND s.Category = c.Category
                  );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupportMemberSkills");

            migrationBuilder.DropColumn(
                name: "CanHandleCrossDepartment",
                table: "SupportProfiles");
        }
    }
}
