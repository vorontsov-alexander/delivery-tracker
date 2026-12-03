using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Shipments.Api.Migrations
{
    public partial class AddShipmentStatusHistory : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "shipment_status_history",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TrackingNumber = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "text", nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_shipment_status_history", x => x.Id);
                    table.ForeignKey(
                        name: "FK_shipment_status_history_shipments_TrackingNumber",
                        column: x => x.TrackingNumber,
                        principalTable: "shipments",
                        principalColumn: "TrackingNumber",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql("""
                INSERT INTO shipment_status_history ("TrackingNumber", "Status", "ChangedAt")
                SELECT "TrackingNumber", "Status", "CreatedAt"
                FROM shipments;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_shipment_status_history_TrackingNumber",
                table: "shipment_status_history",
                column: "TrackingNumber");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "shipment_status_history");
        }
    }
}
