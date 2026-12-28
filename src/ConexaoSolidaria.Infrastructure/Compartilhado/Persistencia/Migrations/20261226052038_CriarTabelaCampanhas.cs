using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class CriarTabelaCampanhas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "campanhas");

            migrationBuilder.CreateTable(
                name: "campanhas",
                schema: "campanhas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    titulo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    descricao = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    data_inicio = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    data_fim = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    meta_financeira = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_campanhas", x => x.id);
                    table.CheckConstraint("ck_campanhas_meta_financeira", "meta_financeira > 0");
                    table.CheckConstraint("ck_campanhas_periodo", "data_fim >= data_inicio");
                    table.CheckConstraint("ck_campanhas_status", "status IN ('Ativa', 'Concluida', 'Cancelada')");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "campanhas",
                schema: "campanhas");
        }
    }
}
