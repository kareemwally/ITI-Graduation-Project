using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddDisputeEntity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Neutralized after the main merge: the Disputes table is created (in its final shape,
            // with MediatorId/Reason/ResolutionNotes/Title) by the later AddPurchaseOffers
            // migration. Creating it here too made a fresh database build fail with
            // "There is already an object named 'Disputes'".
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
