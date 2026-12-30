using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EDI837.Data.Sql.EfCore.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Edi837Transaction",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SenderId = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    ReceiverId = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    IsaControlNumber = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    GsControlNumber = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    StControlNumber = table.Column<string>(type: "nvarchar(9)", maxLength: 9, nullable: false),
                    BhtOriginatorId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    TransactionDate = table.Column<DateOnly>(type: "date", nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    RawX12Content = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ProcessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Edi837Transaction", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Edi837Claim",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TransactionId = table.Column<long>(type: "bigint", nullable: false),
                    BillingProviderNpi = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    PatientControlNumber = table.Column<string>(type: "nvarchar(38)", maxLength: 38, nullable: false),
                    StatementFromDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ClaimFrequencyCode = table.Column<string>(type: "nchar(1)", fixedLength: true, maxLength: 1, nullable: false),
                    PayerClaimControlNum = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    SubscriberMemberId = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    TotalClaimCharge = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    ClaimJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Edi837Claim", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Edi837Claim_Edi837Transaction_TransactionId",
                        column: x => x.TransactionId,
                        principalTable: "Edi837Transaction",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Edi837Claim_PayerClaimControlNum",
                table: "Edi837Claim",
                column: "PayerClaimControlNum",
                filter: "[PayerClaimControlNum] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Edi837Claim_TransactionId",
                table: "Edi837Claim",
                column: "TransactionId");

            migrationBuilder.CreateIndex(
                name: "UQ_Edi837Claims_Dedupe",
                table: "Edi837Claim",
                columns: new[] { "BillingProviderNpi", "PatientControlNumber", "StatementFromDate", "ClaimFrequencyCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Edi837Transaction_Dedupe",
                table: "Edi837Transaction",
                columns: new[] { "SenderId", "ReceiverId", "IsaControlNumber", "StControlNumber", "BhtOriginatorId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Edi837Claim");

            migrationBuilder.DropTable(
                name: "Edi837Transaction");
        }
    }
}
