using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DayWell.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Devices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_events_users_user_id",
                table: "events");

            migrationBuilder.DropForeignKey(
                name: "fk_plan_proposals_users_user_id",
                table: "plan_proposals");

            migrationBuilder.DropForeignKey(
                name: "fk_tasks_users_user_id",
                table: "tasks");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "changed_at",
                table: "user_calendars",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "version",
                table: "user_calendars",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "devices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    last_used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_operation = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_devices", x => x.id);
                    table.ForeignKey(
                        name: "fk_devices_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_devices_token_hash",
                table: "devices",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_devices_user_id",
                table: "devices",
                column: "user_id");

            migrationBuilder.AddForeignKey(
                name: "fk_events_user_calendars_user_id",
                table: "events",
                column: "user_id",
                principalTable: "user_calendars",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_plan_proposals_user_calendars_user_id",
                table: "plan_proposals",
                column: "user_id",
                principalTable: "user_calendars",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_tasks_user_calendars_user_id",
                table: "tasks",
                column: "user_id",
                principalTable: "user_calendars",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_events_user_calendars_user_id",
                table: "events");

            migrationBuilder.DropForeignKey(
                name: "fk_plan_proposals_user_calendars_user_id",
                table: "plan_proposals");

            migrationBuilder.DropForeignKey(
                name: "fk_tasks_user_calendars_user_id",
                table: "tasks");

            migrationBuilder.DropTable(
                name: "devices");

            migrationBuilder.DropColumn(
                name: "changed_at",
                table: "user_calendars");

            migrationBuilder.DropColumn(
                name: "version",
                table: "user_calendars");

            migrationBuilder.AddForeignKey(
                name: "fk_events_users_user_id",
                table: "events",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_plan_proposals_users_user_id",
                table: "plan_proposals",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_tasks_users_user_id",
                table: "tasks",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
