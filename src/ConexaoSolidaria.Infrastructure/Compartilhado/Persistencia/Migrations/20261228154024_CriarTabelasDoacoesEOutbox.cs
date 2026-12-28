using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ConexaoSolidaria.Infrastructure.Compartilhado.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class CriarTabelasDoacoesEOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "doacoes",
                schema: "campanhas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    campanha_id = table.Column<Guid>(type: "uuid", nullable: false),
                    doador_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    recebida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_doacoes", x => x.id);
                    table.CheckConstraint("ck_doacoes_valor", "valor > 0");
                    table.ForeignKey(
                        name: "fk_doacoes_campanhas",
                        column: x => x.campanha_id,
                        principalSchema: "campanhas",
                        principalTable: "campanhas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "outbox",
                schema: "campanhas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    conteudo = table.Column<string>(type: "text", nullable: false),
                    correlation_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    publicado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbox", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_doacoes_campanha_id",
                schema: "campanhas",
                table: "doacoes",
                column: "campanha_id");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_pendentes",
                schema: "campanhas",
                table: "outbox",
                column: "criado_em",
                filter: "publicado_em IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "doacoes",
                schema: "campanhas");

            migrationBuilder.DropTable(
                name: "outbox",
                schema: "campanhas");
        }
    }
}
