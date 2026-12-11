using System.Globalization;
using Business_Layer.Interfaces;
using Business_Layer.Models;
using DataAccess_Layer.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Business_Layer.Services;

public class clsPdfGenerationService : IPdfGenerationService
{
    static clsPdfGenerationService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GenerateAssignmentPdf(AssignmentPdfDataDTO data) =>
        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(style => style.FontSize(11));

                page.Header().Column(column =>
                {
                    column.Item().Text("Assignment report").FontSize(18).Bold();
                    column.Item().PaddingTop(8).Text("Subject: " + data.SubjectName);
                    column.Item().Text("Assignment: " + data.AssignmentName);
                    column.Item().Text("Max grade: " + FormatNumber(data.MaxGrade));
                    column.Item().PaddingBottom(4).Text("Generated: " + GeneratedAt());
                });

                page.Content().PaddingTop(16).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(40);
                        columns.RelativeColumn();
                        columns.ConstantColumn(80);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderCell).Text("#").SemiBold();
                        header.Cell().Element(HeaderCell).Text("Student name").SemiBold();
                        header.Cell().Element(HeaderCell).AlignRight().Text("Grade").SemiBold();
                    });

                    var index = 0;
                    foreach (var row in data.Rows)
                    {
                        index += 1;
                        table.Cell().Element(BodyCell).Text(Index(index));
                        table.Cell().Element(BodyCell).Text(row.StudentName);
                        table.Cell().Element(BodyCell).AlignRight()
                            .Text(row.IsGraded && row.Grade.HasValue
                                ? FormatNumber(row.Grade.Value) + " / " + FormatNumber(data.MaxGrade)
                                : "-");
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(9).FontColor(Colors.Grey.Darken1));
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();

    public byte[] GenerateSubjectPdf(SubjectPdfDataDTO data) =>
        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(style => style.FontSize(11));

                page.Header().Column(column =>
                {
                    column.Item().Text("Subject report").FontSize(18).Bold();
                    column.Item().PaddingTop(8).Text("Subject: " + data.SubjectName);
                    column.Item().PaddingBottom(4).Text("Generated: " + GeneratedAt());
                });

                page.Content().PaddingTop(16).Table(table =>
                {
                    table.ColumnsDefinition(columns =>
                    {
                        columns.ConstantColumn(40);
                        columns.RelativeColumn();
                        columns.ConstantColumn(110);
                    });

                    table.Header(header =>
                    {
                        header.Cell().Element(HeaderCell).Text("#").SemiBold();
                        header.Cell().Element(HeaderCell).Text("Student name").SemiBold();
                        header.Cell().Element(HeaderCell).AlignRight().Text("Overall grade").SemiBold();
                    });

                    var index = 0;
                    foreach (var row in data.Rows)
                    {
                        index += 1;
                        table.Cell().Element(BodyCell).Text(Index(index));
                        table.Cell().Element(BodyCell).Text(row.StudentName);
                        table.Cell().Element(BodyCell).AlignRight()
                            .Text(row.HasAnyGraded && row.TotalMax > 0
                                ? FormatNumber(row.TotalEarned) + " / " + FormatNumber(row.TotalMax)
                                : "-");
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(9).FontColor(Colors.Grey.Darken1));
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();

    public byte[] GenerateAiGradingReportPdf(
        string assignmentName,
        string doctorInstructions,
        IReadOnlyList<GradedSubmissionRecord> gradedSubmissions)
    {
        var total = gradedSubmissions.Count;
        var average = total > 0 ? gradedSubmissions.Average(r => r.Grade) : 0m;
        var min = total > 0 ? gradedSubmissions.Min(r => r.Grade) : 0m;
        var max = total > 0 ? gradedSubmissions.Max(r => r.Grade) : 0m;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(30);
                page.DefaultTextStyle(style => style.FontSize(11));

                page.Header().Column(column =>
                {
                    column.Item().Text("AI Grading Report").FontSize(18).Bold();
                    column.Item().PaddingTop(8).Text("Assignment: " + assignmentName);
                    column.Item().Text("Doctor Instructions: " + doctorInstructions);
                    column.Item().PaddingBottom(4).Text("Generated: " + GeneratedAt());
                });

                page.Content().PaddingTop(16).Column(column =>
                {
                    column.Item().Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.ConstantColumn(40);
                            columns.RelativeColumn();
                            columns.ConstantColumn(120);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(HeaderCell).Text("#").SemiBold();
                            header.Cell().Element(HeaderCell).Text("Student Name").SemiBold();
                            header.Cell().Element(HeaderCell).AlignRight().Text("Grade").SemiBold();
                        });

                        var index = 0;
                        foreach (var row in gradedSubmissions)
                        {
                            index += 1;
                            table.Cell().Element(BodyCell).Text(Index(index));
                            table.Cell().Element(BodyCell).Text(row.StudentName);
                            table.Cell().Element(BodyCell).AlignRight()
                                .Text(FormatNumber(row.Grade));
                        }
                    });

                    column.Item().PaddingTop(16).Column(summaryColumn =>
                    {
                        summaryColumn.Item().Text("Summary").FontSize(14).SemiBold();
                        summaryColumn.Item().PaddingTop(4).Text("Total Graded: " + total);
                        summaryColumn.Item().Text("Average: " + FormatNumber(average));
                        summaryColumn.Item().Text("Minimum: " + FormatNumber(min));
                        summaryColumn.Item().Text("Maximum: " + FormatNumber(max));
                    });
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.DefaultTextStyle(style => style.FontSize(9).FontColor(Colors.Grey.Darken1));
                    text.CurrentPageNumber();
                    text.Span(" / ");
                    text.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    private static IContainer HeaderCell(IContainer container) =>
        container
            .Background(Colors.Grey.Lighten3)
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten1)
            .PaddingVertical(6)
            .PaddingHorizontal(8);

    private static IContainer BodyCell(IContainer container) =>
        container
            .BorderBottom(1)
            .BorderColor(Colors.Grey.Lighten2)
            .PaddingVertical(5)
            .PaddingHorizontal(8);

    private static string FormatNumber(decimal value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Index(int value) =>
        value.ToString(CultureInfo.InvariantCulture);

    private static string GeneratedAt() =>
        DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
}
