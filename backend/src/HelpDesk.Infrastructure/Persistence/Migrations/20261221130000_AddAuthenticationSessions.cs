using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Infrastructure;
using HelpDesk.Infrastructure.Persistence;

#nullable disable

namespace HelpDesk.Infrastructure.Persistence.Migrations;

[DbContext(typeof(HelpDeskDbContext))]
[Migration("20261221130000_AddAuthenticationSessions")]
public partial class AddAuthenticationSessions : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AuthenticationSessions",
            columns: table => new
            {
                SessionKeyHash = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                ProtectedTicket = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                IdleExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                AbsoluteExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table => table.PrimaryKey("PK_AuthenticationSessions", x => x.SessionKeyHash));

        migrationBuilder.CreateIndex(name: "IX_AuthenticationSessions_AbsoluteExpiresAtUtc", table: "AuthenticationSessions", column: "AbsoluteExpiresAtUtc");
        migrationBuilder.CreateIndex(name: "IX_AuthenticationSessions_IdleExpiresAtUtc", table: "AuthenticationSessions", column: "IdleExpiresAtUtc");
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "AuthenticationSessions");
}
