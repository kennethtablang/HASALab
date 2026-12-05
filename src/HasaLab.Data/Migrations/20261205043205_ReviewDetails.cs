using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HasaLab.Data.Migrations
{
    /// <inheritdoc />
    public partial class ReviewDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "AiEvaluationId",
                table: "SubmissionReview",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CorrectnessWeight",
                table: "SubmissionReview",
                type: "decimal(4,2)",
                precision: 4,
                scale: 2,
                nullable: false,
                defaultValue: 0.70m);

            migrationBuilder.AddColumn<string>(
                name: "FinalCriteriaJson",
                table: "SubmissionReview",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FinalImprovementsJson",
                table: "SubmissionReview",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FinalLineCommentsJson",
                table: "SubmissionReview",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FinalStrengthsJson",
                table: "SubmissionReview",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FinalSummary",
                table: "SubmissionReview",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MaxScore",
                table: "SubmissionReview",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "QualityMax",
                table: "SubmissionReview",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RubricId",
                table: "SubmissionReview",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "SubmissionReview",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "ReplyViewedAt",
                table: "ClarificationRequest",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionReview_AiEvaluationId",
                table: "SubmissionReview",
                column: "AiEvaluationId");

            migrationBuilder.CreateIndex(
                name: "IX_SubmissionReview_RubricId",
                table: "SubmissionReview",
                column: "RubricId");

            migrationBuilder.AddForeignKey(
                name: "FK_SubmissionReview_AiEvaluation_AiEvaluationId",
                table: "SubmissionReview",
                column: "AiEvaluationId",
                principalTable: "AiEvaluation",
                principalColumn: "AiEvaluationId");

            migrationBuilder.AddForeignKey(
                name: "FK_SubmissionReview_Rubric_RubricId",
                table: "SubmissionReview",
                column: "RubricId",
                principalTable: "Rubric",
                principalColumn: "RubricId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SubmissionReview_AiEvaluation_AiEvaluationId",
                table: "SubmissionReview");

            migrationBuilder.DropForeignKey(
                name: "FK_SubmissionReview_Rubric_RubricId",
                table: "SubmissionReview");

            migrationBuilder.DropIndex(
                name: "IX_SubmissionReview_AiEvaluationId",
                table: "SubmissionReview");

            migrationBuilder.DropIndex(
                name: "IX_SubmissionReview_RubricId",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "AiEvaluationId",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "CorrectnessWeight",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "FinalCriteriaJson",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "FinalImprovementsJson",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "FinalLineCommentsJson",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "FinalStrengthsJson",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "FinalSummary",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "MaxScore",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "QualityMax",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "RubricId",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "SubmissionReview");

            migrationBuilder.DropColumn(
                name: "ReplyViewedAt",
                table: "ClarificationRequest");
        }
    }
}
