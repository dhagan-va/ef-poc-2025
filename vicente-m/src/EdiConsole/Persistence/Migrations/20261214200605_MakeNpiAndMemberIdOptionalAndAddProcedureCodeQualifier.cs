using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EdiConsole.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MakeNpiAndMemberIdOptionalAndAddProcedureCodeQualifier : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Lines stored before this migration get an empty qualifier: the mapper didn't keep SV101-1 then.
            migrationBuilder.AddColumn<string>(
                name: "ProcedureCodeQualifier",
                table: "ServiceLines",
                type: "nvarchar(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "Subscriber_MemberId",
                table: "Claims",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80);

            migrationBuilder.AlterColumn<string>(
                name: "BillingProvider_Npi",
                table: "Claims",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ProcedureCodeQualifier",
                table: "ServiceLines");

            migrationBuilder.AlterColumn<string>(
                name: "Subscriber_MemberId",
                table: "Claims",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "BillingProvider_Npi",
                table: "Claims",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80,
                oldNullable: true);
        }
    }
}
