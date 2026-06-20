using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using QuyTrinhAI.Core.DTOs;

namespace QuyTrinhAI.Api;

public static class KpiPdfExporter
{
    public static byte[] Export(KpiEvaluationResult result)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10));

                page.Header().Column(col =>
                {
                    col.Item().Text("QuyTrinhAI").FontSize(20).Bold();
                    col.Item().Text("KPI Evaluation Report").FontSize(11).FontColor(Colors.Grey.Medium);
                    col.Item().PaddingTop(8).Height(1).Background(Colors.Grey.Lighten2);
                });

                page.Content().PaddingTop(16).Column(col =>
                {
                    col.Spacing(16);

                    // Employee name + period (left) and overall score + rating (right)
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text(result.EmployeeName).FontSize(16).Bold();
                            c.Item().Text(result.Period).FontColor(Colors.Grey.Medium);
                        });
                        row.ConstantItem(130).Column(c =>
                        {
                            c.Item().AlignRight().Text($"{result.OverallScore}/100").FontSize(26).Bold();
                            c.Item().AlignRight().Text(result.Rating).FontSize(11).Bold()
                                .FontColor(RatingColor(result.Rating));
                        });
                    });

                    // Summary
                    col.Item().Text(result.Summary).FontColor(Colors.Grey.Darken2);

                    // KPI breakdown table
                    col.Item().Text("KPI Breakdown").FontSize(12).Bold();
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(2);    // KPI name
                            cols.RelativeColumn(1);    // Target
                            cols.RelativeColumn(1);    // Actual
                            cols.RelativeColumn(1);    // Achievement
                            cols.RelativeColumn(1.5f); // Status
                            cols.RelativeColumn(3);    // Comment
                        });

                        table.Header(h =>
                        {
                            foreach (var label in new[] { "KPI", "Target", "Actual", "Achievement", "Status", "Comment" })
                                h.Cell().Background(Colors.Blue.Darken2).Padding(6)
                                    .Text(label).FontColor(Colors.White).Bold().FontSize(9);
                        });

                        foreach (var kpi in result.KpiResults)
                        {
                            var sc = StatusColor(kpi.Status);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(6)
                                .Text(kpi.Name).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(6).AlignRight()
                                .Text(kpi.Target.ToString("N0")).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(6).AlignRight()
                                .Text(kpi.Actual.ToString("N0")).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(6).AlignRight()
                                .Text($"{kpi.AchievementPercent}%").Bold().FontColor(sc).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(6)
                                .Text(kpi.Status).FontColor(sc).FontSize(9);
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(6)
                                .Text(kpi.Comment).FontColor(Colors.Grey.Darken1).FontSize(9);
                        }
                    });

                    // Recommendations
                    col.Item().Text("Recommendations").FontSize(12).Bold();
                    col.Item().Column(recCol =>
                    {
                        recCol.Spacing(4);
                        foreach (var rec in result.Recommendations)
                        {
                            recCol.Item().Row(row =>
                            {
                                row.ConstantItem(14).Text("•").FontColor(Colors.Blue.Medium).Bold();
                                row.RelativeItem().Text(rec).FontColor(Colors.Grey.Darken2);
                            });
                        }
                    });
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("QuyTrinhAI  ·  Generated ");
                    x.Span(DateTime.UtcNow.ToString("yyyy-MM-dd")).SemiBold();
                });
            });
        }).GeneratePdf();
    }

    static string RatingColor(string rating) => rating switch
    {
        "Excellent" => Colors.Green.Medium,
        "Good" => Colors.Blue.Medium,
        "Needs Improvement" => Colors.Yellow.Darken2,
        _ => Colors.Red.Medium
    };

    static string StatusColor(string status) => status switch
    {
        "Exceeded Target" => Colors.Green.Medium,
        "Met Target" => Colors.Yellow.Darken2,
        _ => Colors.Red.Medium
    };
}
