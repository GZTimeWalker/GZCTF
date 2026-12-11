using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GZCTF.Migrations;

/// <inheritdoc />
public partial class _20261211184722_AddSubmissionQueryIndexes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Submissions_GameId",
            table: "Submissions");

        migrationBuilder.DropIndex(
            name: "IX_Submissions_ParticipationId",
            table: "Submissions");

        migrationBuilder.CreateIndex(
            name: "IX_Submissions_GameId_SubmitTimeUtc",
            table: "Submissions",
            columns: new[] { "GameId", "SubmitTimeUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Submissions_ParticipationId_ChallengeId",
            table: "Submissions",
            columns: new[] { "ParticipationId", "ChallengeId" });

        migrationBuilder.DropIndex(
            name: "IX_GameEvents_GameId",
            table: "GameEvents");

        migrationBuilder.CreateIndex(
            name: "IX_GameEvents_GameId_PublishTimeUtc",
            table: "GameEvents",
            columns: new[] { "GameId", "PublishTimeUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_Logs_TimeUtc",
            table: "Logs",
            column: "TimeUtc");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_Submissions_GameId_SubmitTimeUtc",
            table: "Submissions");

        migrationBuilder.DropIndex(
            name: "IX_Submissions_ParticipationId_ChallengeId",
            table: "Submissions");

        migrationBuilder.CreateIndex(
            name: "IX_Submissions_GameId",
            table: "Submissions",
            column: "GameId");

        migrationBuilder.CreateIndex(
            name: "IX_Submissions_ParticipationId",
            table: "Submissions",
            column: "ParticipationId");

        migrationBuilder.CreateIndex(
            name: "IX_GameEvents_GameId",
            table: "GameEvents",
            column: "GameId");

        migrationBuilder.DropIndex(
            name: "IX_GameEvents_GameId_PublishTimeUtc",
            table: "GameEvents");

        migrationBuilder.DropIndex(
            name: "IX_Logs_TimeUtc",
            table: "Logs");
    }
}
