using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MafOrchestrator.Server.Adapters.Outbound.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddChannelsAndExternalSessions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExternalSessionId",
                table: "conversation_sessions",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalMessageId",
                table: "conversation_messages",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "channel_connections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Slug = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ChannelType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    WorkflowId = table.Column<Guid>(type: "uuid", nullable: false),
                    UseWorkingDraft = table.Column<bool>(type: "boolean", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    AsyncProcessing = table.Column<bool>(type: "boolean", nullable: false),
                    EncryptedInboundSecret = table.Column<string>(type: "text", nullable: true),
                    InboundSecretMask = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    AuthType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    EncryptedAuthConfig = table.Column<string>(type: "text", nullable: true),
                    AuthMask = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ChatwootConfig = table.Column<string>(type: "jsonb", nullable: false),
                    GenericConfig = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_channel_connections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_channel_connections_workflows_WorkflowId",
                        column: x => x.WorkflowId,
                        principalTable: "workflows",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_conversation_sessions_WorkflowId_ExternalSessionId",
                table: "conversation_sessions",
                columns: new[] { "WorkflowId", "ExternalSessionId" });

            migrationBuilder.CreateIndex(
                name: "IX_conversation_messages_SessionId_ExternalMessageId",
                table: "conversation_messages",
                columns: new[] { "SessionId", "ExternalMessageId" });

            migrationBuilder.CreateIndex(
                name: "IX_channel_connections_Slug",
                table: "channel_connections",
                column: "Slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_channel_connections_WorkflowId",
                table: "channel_connections",
                column: "WorkflowId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "channel_connections");

            migrationBuilder.DropIndex(
                name: "IX_conversation_sessions_WorkflowId_ExternalSessionId",
                table: "conversation_sessions");

            migrationBuilder.DropIndex(
                name: "IX_conversation_messages_SessionId_ExternalMessageId",
                table: "conversation_messages");

            migrationBuilder.DropColumn(
                name: "ExternalSessionId",
                table: "conversation_sessions");

            migrationBuilder.DropColumn(
                name: "ExternalMessageId",
                table: "conversation_messages");
        }
    }
}
