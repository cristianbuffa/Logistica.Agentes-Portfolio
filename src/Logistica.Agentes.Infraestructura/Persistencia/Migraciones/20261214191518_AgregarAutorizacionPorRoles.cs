using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Logistica.Agentes.Infraestructura.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class AgregarAutorizacionPorRoles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "funcionalidades",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    clave = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_funcionalidades", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "usuarios",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_usuario = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    hash_contrasena = table.Column<string>(type: "text", nullable: false),
                    habilitado = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuarios", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "permisos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    clave = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    nombre = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    funcionalidad_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_permisos", x => x.id);
                    table.ForeignKey(
                        name: "FK_permisos_funcionalidades_funcionalidad_id",
                        column: x => x.funcionalidad_id,
                        principalTable: "funcionalidades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "usuarios_roles",
                columns: table => new
                {
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rol_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuarios_roles", x => new { x.usuario_id, x.rol_id });
                    table.ForeignKey(
                        name: "FK_usuarios_roles_roles_rol_id",
                        column: x => x.rol_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_usuarios_roles_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "roles_permisos",
                columns: table => new
                {
                    rol_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permiso_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_roles_permisos", x => new { x.rol_id, x.permiso_id });
                    table.ForeignKey(
                        name: "FK_roles_permisos_permisos_permiso_id",
                        column: x => x.permiso_id,
                        principalTable: "permisos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_roles_permisos_roles_rol_id",
                        column: x => x.rol_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "funcionalidades",
                columns: new[] { "id", "clave", "nombre" },
                values: new object[,]
                {
                    { new Guid("41000000-0000-0000-0000-000000000001"), "pedidos", "Pedidos y entregas" },
                    { new Guid("41000000-0000-0000-0000-000000000002"), "agentes", "Agentes conversacionales" },
                    { new Guid("41000000-0000-0000-0000-000000000003"), "manufactura", "Manufactura" },
                    { new Guid("41000000-0000-0000-0000-000000000004"), "rag", "Documentos RAG" }
                });

            migrationBuilder.InsertData(
                table: "roles",
                columns: new[] { "id", "nombre" },
                values: new object[,]
                {
                    { new Guid("42000000-0000-0000-0000-000000000001"), "Administrador" },
                    { new Guid("42000000-0000-0000-0000-000000000002"), "OperadorLogistica" }
                });

            migrationBuilder.InsertData(
                table: "permisos",
                columns: new[] { "id", "clave", "funcionalidad_id", "nombre" },
                values: new object[,]
                {
                    { new Guid("43000000-0000-0000-0000-000000000001"), "pedidos.acceder", new Guid("41000000-0000-0000-0000-000000000001"), "Acceder a pedidos y entregas" },
                    { new Guid("43000000-0000-0000-0000-000000000002"), "agentes.acceder", new Guid("41000000-0000-0000-0000-000000000002"), "Acceder a agentes conversacionales" },
                    { new Guid("43000000-0000-0000-0000-000000000003"), "manufactura.acceder", new Guid("41000000-0000-0000-0000-000000000003"), "Acceder a manufactura" },
                    { new Guid("43000000-0000-0000-0000-000000000004"), "rag.acceder", new Guid("41000000-0000-0000-0000-000000000004"), "Acceder a documentos RAG" }
                });

            migrationBuilder.InsertData(
                table: "roles_permisos",
                columns: new[] { "permiso_id", "rol_id" },
                values: new object[,]
                {
                    { new Guid("43000000-0000-0000-0000-000000000001"), new Guid("42000000-0000-0000-0000-000000000001") },
                    { new Guid("43000000-0000-0000-0000-000000000002"), new Guid("42000000-0000-0000-0000-000000000001") },
                    { new Guid("43000000-0000-0000-0000-000000000003"), new Guid("42000000-0000-0000-0000-000000000001") },
                    { new Guid("43000000-0000-0000-0000-000000000004"), new Guid("42000000-0000-0000-0000-000000000001") },
                    { new Guid("43000000-0000-0000-0000-000000000001"), new Guid("42000000-0000-0000-0000-000000000002") }
                });

            migrationBuilder.CreateIndex(
                name: "IX_funcionalidades_clave",
                table: "funcionalidades",
                column: "clave",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_permisos_clave",
                table: "permisos",
                column: "clave",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_permisos_funcionalidad_id",
                table: "permisos",
                column: "funcionalidad_id");

            migrationBuilder.CreateIndex(
                name: "IX_roles_nombre",
                table: "roles",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_roles_permisos_permiso_id",
                table: "roles_permisos",
                column: "permiso_id");

            migrationBuilder.CreateIndex(
                name: "IX_usuarios_nombre_usuario",
                table: "usuarios",
                column: "nombre_usuario",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_usuarios_roles_rol_id",
                table: "usuarios_roles",
                column: "rol_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "roles_permisos");

            migrationBuilder.DropTable(
                name: "usuarios_roles");

            migrationBuilder.DropTable(
                name: "permisos");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropTable(
                name: "usuarios");

            migrationBuilder.DropTable(
                name: "funcionalidades");
        }
    }
}
