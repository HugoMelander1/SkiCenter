using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DataLager.Migrations
{
    /// <inheritdoc />
    public partial class AddBekraftelseTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
           

            migrationBuilder.CreateTable(
                name: "Bekraftelse",
                columns: table => new
                {
                    BekraftelseID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Bokningsnummer = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    KundEpost = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Amne = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Meddelande = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SkickatDatum = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Typ = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bekraftelse", x => x.BekraftelseID);
                });

          
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Bekraftelse");

        }
    }
}
