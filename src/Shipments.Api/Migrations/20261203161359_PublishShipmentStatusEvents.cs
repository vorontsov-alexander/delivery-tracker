using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shipments.Api.Migrations
{
    public partial class PublishShipmentStatusEvents : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PublishedAt",
                table: "shipment_status_history",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_shipment_status_history_Id",
                table: "shipment_status_history",
                column: "Id",
                filter: "\"PublishedAt\" IS NULL");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_shipment_status_history_Id",
                table: "shipment_status_history");

            migrationBuilder.DropColumn(
                name: "PublishedAt",
                table: "shipment_status_history");
        }
    }
}
