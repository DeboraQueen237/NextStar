using NextStar.Shared;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace NextStar.Infrastructure.Reports;

public sealed class ConstellationPdfGenerator
{
    static ConstellationPdfGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GeneratePlayerReport(PlayerDetailDto detail, string language = "fr")
    {
        var isEn = language.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        var p = detail.Player;
        var s = detail.Score;

        var navy = Color.FromHex("#0B1F3A");
        var teal = Color.FromHex("#1B7F9E");
        var gold = Color.FromHex("#E5B95C");
        var slate = Color.FromHex("#5C7285");
        var lightBg = Color.FromHex("#F4F8FB");

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(navy));

                page.Header().Background(navy).Padding(18).Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("NEXTSTAR · CONSTELLATION REPORT").FontSize(9).Bold().FontColor(gold).LetterSpacing(0.12f);
                        col.Item().PaddingTop(4).Text(p.Name).FontSize(22).Bold().FontColor(Colors.White);
                        col.Item().PaddingTop(2).Text($"{p.Position} · {p.Club} · {p.Nationality} · {p.Age} {(isEn ? "yrs" : "ans")} · #{p.Avatar.ShirtNumber}").FontSize(10).FontColor(Color.FromHex("#A7CBD8"));
                        col.Item().PaddingTop(4).Text($"{s.Archetype}  |  DNA {s.DnaCode}").FontSize(10).SemiBold().FontColor(gold);
                    });

                    row.ConstantItem(115).Background(Color.FromHex("#133256")).Padding(10).AlignCenter().AlignMiddle().Column(col =>
                    {
                        col.Item().AlignCenter().Text("STARSCORE™").FontSize(8).Bold().FontColor(Color.FromHex("#8EC5D6"));
                        col.Item().AlignCenter().Text($"{s.PotentialScore:0.0}").FontSize(28).Bold().FontColor(gold);
                        col.Item().AlignCenter().Text($"± {s.Uncertainty:0.0} ({s.Confidence})").FontSize(8).FontColor(Colors.White);
                    });
                });

                page.Content().PaddingVertical(14).Column(col =>
                {
                    col.Spacing(12);

                    // 5 Pillars summary
                    col.Item().Background(lightBg).Padding(12).Column(box =>
                    {
                        box.Item().Text(isEn ? "Five StarScore™ Pillars & Profile Snapshot" : "Les cinq piliers StarScore™ & Synthèse du profil").FontSize(12).Bold().FontColor(navy);
                        box.Item().PaddingTop(8).Row(r =>
                        {
                            void PillarCell(string title, double val)
                            {
                                r.RelativeItem().Column(c =>
                                {
                                    c.Item().Text(title).FontSize(8).FontColor(slate);
                                    c.Item().Text($"{val:0.0}/100").FontSize(13).Bold().FontColor(teal);
                                });
                            }

                            PillarCell(isEn ? "Technique" : "Technique", s.Pillars.Technique);
                            PillarCell(isEn ? "Physical" : "Physique", s.Pillars.Physical);
                            PillarCell(isEn ? "Mental" : "Mental", s.Pillars.Mental);
                            PillarCell(isEn ? "Tactical" : "Tactique", s.Pillars.Tactical);
                            PillarCell(isEn ? "Consistency" : "Régularité", s.Pillars.Consistency);
                        });

                        box.Item().PaddingTop(8).Text(isEn
                            ? $"Base score: {s.BaseScore:0.0} | Age factor: {(s.AgeFactor >= 0 ? "+" : "")}{s.AgeFactor:0.0} | Matches: {p.Matches} | Goals: {p.Goals} | Assists: {p.Assists} | Hidden Value: {p.HiddenValueTag}"
                            : $"Note de base : {s.BaseScore:0.0} | Facteur d'âge : {(s.AgeFactor >= 0 ? "+" : "")}{s.AgeFactor:0.0} | Matchs : {p.Matches} | Buts : {p.Goals} | Passes D. : {p.Assists} | Valeur cachée : {p.HiddenValueTag}")
                            .FontSize(9).FontColor(slate);
                    });

                    // Explainability table
                    col.Item().Column(sec =>
                    {
                        sec.Item().Text(isEn ? "Explainable Score Breakdown (Waterfall)" : "Décomposition explicable du score (Waterfall)").FontSize(12).Bold().FontColor(navy);
                        sec.Item().PaddingTop(6).Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.RelativeColumn(3);
                                c.RelativeColumn(1);
                                c.RelativeColumn(1);
                                c.RelativeColumn(1);
                            });

                            table.Header(h =>
                            {
                                h.Cell().Background(navy).Padding(6).Text(isEn ? "Criterion" : "Critère").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(navy).Padding(6).AlignRight().Text(isEn ? "Weight" : "Poids").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(navy).Padding(6).AlignRight().Text(isEn ? "Rating" : "Note").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(navy).Padding(6).AlignRight().Text(isEn ? "Contribution" : "Apport").FontColor(Colors.White).Bold().FontSize(9);
                            });

                            var alt = false;
                            foreach (var row in s.Breakdown)
                            {
                                var bg = alt ? lightBg : Colors.White;
                                alt = !alt;
                                table.Cell().Background(bg).Padding(5).Text(row.Criterion).FontSize(9);
                                table.Cell().Background(bg).Padding(5).AlignRight().Text($"{row.Weight:0}%").FontSize(9).FontColor(slate);
                                table.Cell().Background(bg).Padding(5).AlignRight().Text($"{row.Value:0.0}").FontSize(9).Bold();
                                table.Cell().Background(bg).Padding(5).AlignRight().Text($"+{row.Contribution:0.00}").FontSize(9).FontColor(teal).Bold();
                            }
                        });
                    });

                    // Strengths, Weaknesses & Training Plan
                    col.Item().Row(r =>
                    {
                        r.RelativeItem().Border(1).BorderColor(Color.FromHex("#DDE6EC")).Padding(10).Column(c =>
                        {
                            c.Item().Text(isEn ? "Key Strengths" : "Points forts majeurs").FontSize(10).Bold().FontColor(Color.FromHex("#168755"));
                            foreach (var st in s.Strengths)
                                c.Item().PaddingTop(3).Text($"• {st}").FontSize(9);
                        });
                        r.ConstantItem(10);
                        r.RelativeItem().Border(1).BorderColor(Color.FromHex("#DDE6EC")).Padding(10).Column(c =>
                        {
                            c.Item().Text(isEn ? "Priority Development Axes" : "Axes de développement prioritaires").FontSize(10).Bold().FontColor(Color.FromHex("#B86B1A"));
                            foreach (var w in s.Weaknesses)
                                c.Item().PaddingTop(3).Text($"• {w}").FontSize(9);
                        });
                    });

                    if (detail.TrainingPlan.Count > 0)
                    {
                        col.Item().Column(sec =>
                        {
                            sec.Item().Text(isEn ? "Recommended Training Plan" : "Plan d'entraînement recommandé").FontSize(12).Bold().FontColor(navy);
                            foreach (var drill in detail.TrainingPlan.Take(3))
                            {
                                sec.Item().PaddingTop(4).Background(lightBg).Padding(8).Column(d =>
                                {
                                    d.Item().Text($"{(isEn ? drill.TitleEn : drill.TitleFr)} ({drill.Criterion} · +{drill.PotentialGain:0.0} pts potentiel)").Bold().FontSize(9).FontColor(navy);
                                    d.Item().Text(isEn ? drill.DescriptionEn : drill.DescriptionFr).FontSize(8.5f).FontColor(slate);
                                });
                            }
                        });
                    }

                    // Disclaimer
                    col.Item().BorderLeft(3).BorderColor(gold).Background(Color.FromHex("#FFFBF0")).Padding(9).Text(isEn
                        ? "Decision-Aid Notice: NextStar ratings, StarScore™ projections, and archetypes are transparent decision-support estimates based on declared weights and recorded evaluations. They are never certainties or deterministic predictions of a player's career."
                        : "Avertissement d'aide à la décision : Les notes NextStar, projections StarScore™ et archétypes sont des estimations transparentes fondées sur les pondérations déclarées et les évaluations enregistrées. Ils ne constituent jamais une prédiction certaine.")
                        .FontSize(8.5f).Italic().FontColor(slate);
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("NextStar · Career & Talent Management · ");
                    x.Span(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'")).FontColor(slate);
                });
            });
        }).GeneratePdf();
    }
}
