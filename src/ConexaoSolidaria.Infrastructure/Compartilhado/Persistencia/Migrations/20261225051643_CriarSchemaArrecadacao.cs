using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class CriarSchemaArrecadacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "arrecadacao");

            migrationBuilder.CreateTable(
                name: "doacoes_processadas",
                schema: "arrecadacao",
                columns: table => new
                {
                    doacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    campanha_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    processado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_doacoes_processadas", x => x.doacao_id);
                    table.CheckConstraint("ck_doacoes_processadas_valor", "valor > 0");
                });

            migrationBuilder.CreateTable(
                name: "totais_campanha",
                schema: "arrecadacao",
                columns: table => new
                {
                    campanha_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valor_total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false, defaultValue: 0m),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_totais_campanha", x => x.campanha_id);
                    table.CheckConstraint("ck_totais_campanha_valor_total", "valor_total >= 0");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "doacoes_processadas",
                schema: "arrecadacao");

            migrationBuilder.DropTable(
                name: "totais_campanha",
                schema: "arrecadacao");
        }
    }
}
