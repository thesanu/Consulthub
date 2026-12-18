using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConsultHub.Identity.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddPhoneAndSocialLogin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AppleSubject",
                schema: "identity",
                table: "users",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FacebookSubject",
                schema: "identity",
                table: "users",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhoneNumber",
                schema: "identity",
                table: "users",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PhoneVerifiedAt",
                schema: "identity",
                table: "users",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "phone_challenges",
                schema: "identity",
                columns: table => new
                {
                    Phone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    LastSentAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    WindowStartedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SendsInWindow = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_phone_challenges", x => x.Phone);
                });

            migrationBuilder.CreateIndex(
                name: "IX_users_AppleSubject",
                schema: "identity",
                table: "users",
                column: "AppleSubject",
                unique: true,
                filter: "[AppleSubject] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_users_FacebookSubject",
                schema: "identity",
                table: "users",
                column: "FacebookSubject",
                unique: true,
                filter: "[FacebookSubject] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_users_PhoneNumber",
                schema: "identity",
                table: "users",
                column: "PhoneNumber",
                unique: true,
                filter: "[PhoneNumber] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "phone_challenges",
                schema: "identity");

            migrationBuilder.DropIndex(
                name: "IX_users_AppleSubject",
                schema: "identity",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_users_FacebookSubject",
                schema: "identity",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_users_PhoneNumber",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "AppleSubject",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "FacebookSubject",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "PhoneNumber",
                schema: "identity",
                table: "users");

            migrationBuilder.DropColumn(
                name: "PhoneVerifiedAt",
                schema: "identity",
                table: "users");
        }
    }
}
