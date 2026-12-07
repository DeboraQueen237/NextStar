using System.Text.RegularExpressions;
using NextStar.Domain;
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
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;
    }

    private static string CleanPdf(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : Regex.Replace(value, @"[\uD800-\uDBFF][\uDC00-\uDFFF]|[\u2600-\u27BF]", "").Trim();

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

                page.Header().Background(navy).Padding(16).Row(row =>
                {
                    if (!string.IsNullOrWhiteSpace(p.PhotoPath) && File.Exists(p.PhotoPath))
                    {
                        row.ConstantItem(66).Height(66).PaddingRight(12).Image(p.PhotoPath).FitArea();
                    }

                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("NEXTSTAR DESKTOP · CONSTELLATION REPORT").FontSize(9).Bold().FontColor(gold).LetterSpacing(0.12f);
                        col.Item().PaddingTop(3).Text(p.Name).FontSize(21).Bold().FontColor(Colors.White);
                        col.Item().PaddingTop(2).Text($"{p.Position} · {p.Club} ({p.League}) · {p.Nationality} · {p.Age} {(isEn ? "yrs" : "ans")} · #{p.Avatar.ShirtNumber}").FontSize(9.5f).FontColor(Color.FromHex("#A7CBD8"));
                        col.Item().PaddingTop(3).Text($"{s.Archetype}  |  DNA {s.DnaCode}").FontSize(9.5f).SemiBold().FontColor(gold);
                    });

                    row.ConstantItem(110).Background(Color.FromHex("#133256")).Padding(9).AlignCenter().AlignMiddle().Column(col =>
                    {
                        col.Item().AlignCenter().Text("STARSCORE™").FontSize(8).Bold().FontColor(Color.FromHex("#8EC5D6"));
                        col.Item().AlignCenter().Text($"{s.PotentialScore:0.0}").FontSize(26).Bold().FontColor(gold);
                        col.Item().AlignCenter().Text($"± {s.Uncertainty:0.0} ({s.Confidence})").FontSize(8).FontColor(Colors.White);
                    });
                });

                page.Content().PaddingVertical(14).Column(col =>
                {
                    col.Spacing(11);

                    if (!string.IsNullOrWhiteSpace(p.RealHeadlineFr))
                    {
                        col.Item().Background(Color.FromHex("#EEF7FA")).BorderLeft(3).BorderColor(teal).Padding(8)
                            .Text(CleanPdf(isEn && !string.IsNullOrWhiteSpace(p.RealHeadlineEn) ? p.RealHeadlineEn : p.RealHeadlineFr))
                            .FontSize(9).FontColor(navy);
                    }

                    col.Item().Background(lightBg).Padding(11).Column(box =>
                    {
                        box.Item().Text(isEn ? "Five StarScore™ Pillars & Profile Snapshot" : "Les cinq piliers StarScore™ & Synthèse du profil").FontSize(11.5f).Bold().FontColor(navy);
                        box.Item().PaddingTop(7).Row(r =>
                        {
                            void PillarCell(string title, double val)
                            {
                                r.RelativeItem().Column(c =>
                                {
                                    c.Item().Text(title).FontSize(8).FontColor(slate);
                                    c.Item().Text($"{val:0.0}/100").FontSize(12.5f).Bold().FontColor(teal);
                                });
                            }
                            PillarCell("Technique", s.Pillars.Technique);
                            PillarCell(isEn ? "Physical" : "Physique", s.Pillars.Physical);
                            PillarCell("Mental", s.Pillars.Mental);
                            PillarCell(isEn ? "Tactical" : "Tactique", s.Pillars.Tactical);
                            PillarCell(isEn ? "Consistency" : "Régularité", s.Pillars.Consistency);
                        });
                        box.Item().PaddingTop(7).Text(isEn
                            ? $"Base score: {s.BaseScore:0.0} | Age factor: {(s.AgeFactor >= 0 ? "+" : "")}{s.AgeFactor:0.0} | Matches: {p.Matches} | Goals: {p.Goals} | Assists: {p.Assists} | Market Value: €{p.MarketValueEur:N0}"
                            : $"Note de base : {s.BaseScore:0.0} | Facteur d'âge : {(s.AgeFactor >= 0 ? "+" : "")}{s.AgeFactor:0.0} | Matchs : {p.Matches} | Buts : {p.Goals} | Passes D. : {p.Assists} | Valeur : {p.MarketValueEur:N0} €")
                            .FontSize(9).FontColor(slate);
                    });

                    col.Item().Column(sec =>
                    {
                        sec.Item().Text(isEn ? "Explainable Score Breakdown (Waterfall)" : "Décomposition explicable du score (Waterfall)").FontSize(11.5f).Bold().FontColor(navy);
                        sec.Item().PaddingTop(5).Table(table =>
                        {
                            table.ColumnsDefinition(c => { c.RelativeColumn(3); c.RelativeColumn(1); c.RelativeColumn(1); c.RelativeColumn(1); });
                            table.Header(h =>
                            {
                                h.Cell().Background(navy).Padding(5).Text(isEn ? "Criterion" : "Critère").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(navy).Padding(5).AlignRight().Text(isEn ? "Weight" : "Poids").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(navy).Padding(5).AlignRight().Text(isEn ? "Rating" : "Note").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(navy).Padding(5).AlignRight().Text(isEn ? "Contribution" : "Apport").FontColor(Colors.White).Bold().FontSize(9);
                            });
                            var alt = false;
                            foreach (var row in s.Breakdown)
                            {
                                var bg = alt ? lightBg : Colors.White; alt = !alt;
                                table.Cell().Background(bg).Padding(4.5f).Text(row.Criterion).FontSize(8.8f);
                                table.Cell().Background(bg).Padding(4.5f).AlignRight().Text($"{row.Weight:0}%").FontSize(8.8f).FontColor(slate);
                                table.Cell().Background(bg).Padding(4.5f).AlignRight().Text($"{row.Value:0.0}").FontSize(8.8f).Bold();
                                table.Cell().Background(bg).Padding(4.5f).AlignRight().Text($"+{row.Contribution:0.00}").FontSize(8.8f).FontColor(teal).Bold();
                            }
                        });
                    });

                    if (detail.TrainingPlan.Count > 0)
                    {
                        col.Item().Column(sec =>
                        {
                            sec.Item().Text(isEn ? "Recommended Training Plan" : "Plan d'entraînement recommandé").FontSize(11.5f).Bold().FontColor(navy);
                            foreach (var drill in detail.TrainingPlan.Take(3))
                            {
                                sec.Item().PaddingTop(4).Background(lightBg).Padding(7).Column(d =>
                                {
                                    d.Item().Text($"{(isEn ? drill.TitleEn : drill.TitleFr)} ({drill.Criterion} · +{drill.PotentialGain:0.0} pts)").Bold().FontSize(9).FontColor(navy);
                                    d.Item().Text(isEn ? drill.DescriptionEn : drill.DescriptionFr).FontSize(8.3f).FontColor(slate);
                                });
                            }
                        });
                    }

                    col.Item().BorderLeft(3).BorderColor(gold).Background(Color.FromHex("#FFFBF0")).Padding(8).Text(isEn
                        ? "Decision-Aid Notice: NextStar ratings, StarScore™ projections, and archetypes are transparent decision-support estimates based on declared weights and recorded evaluations."
                        : "Avertissement d'aide à la décision : Les notes NextStar, projections StarScore™ et archétypes sont des estimations transparentes fondées sur les pondérations déclarées et les évaluations enregistrées.")
                        .FontSize(8.2f).Italic().FontColor(slate);
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("NextStar Desktop · Career & Talent Management · ");
                    x.Span(DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'")).FontColor(slate);
                });
            });
        }).GeneratePdf();
    }

    public byte[] GenerateVideoTalentReport(VideoTalentAnalysisRecord rec, string language = "fr")
    {
        var isEn = language.StartsWith("en", StringComparison.OrdinalIgnoreCase);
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

                page.Header().Background(navy).Padding(16).Row(row =>
                {
                    if (!string.IsNullOrWhiteSpace(rec.SnapshotPath) && File.Exists(rec.SnapshotPath))
                    {
                        row.ConstantItem(72).Height(64).PaddingRight(12).Image(rec.SnapshotPath).FitArea();
                    }

                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("NEXTSTAR VISION AI™ · RAPPORT DE DÉTECTION TALENT").FontSize(9).Bold().FontColor(gold);
                        col.Item().PaddingTop(4).Text(CleanPdf(rec.CandidateName)).FontSize(21).Bold().FontColor(Colors.White);
                        col.Item().PaddingTop(2).Text(CleanPdf($"{rec.Position} · {rec.Club} · {rec.Nationality} · {rec.Age} {(isEn ? "yrs" : "ans")}")).FontSize(10).FontColor(Color.FromHex("#A7CBD8"));
                        col.Item().PaddingTop(4).Text(CleanPdf(isEn ? rec.VerdictBadgeEn : rec.VerdictBadgeFr)).FontSize(9.5f).Bold().FontColor(gold);
                    });

                    row.ConstantItem(124).Background(Color.FromHex("#133256")).Padding(10).AlignCenter().AlignMiddle().Column(col =>
                    {
                        col.Item().AlignCenter().Text(isEn ? "AI TALENT INDEX" : "POTENTIEL TALENT IA").FontSize(8).Bold().FontColor(Color.FromHex("#8EC5D6"));
                        col.Item().AlignCenter().Text($"{rec.TalentProbabilityPct:0.0}%").FontSize(26).Bold().FontColor(gold);
                        col.Item().AlignCenter().Text($"Prime {rec.PredictedPrimeScore:0.0} · Pro {rec.ProCareerProbabilityPct:0.0}%").FontSize(8f).FontColor(Colors.White);
                    });
                });

                page.Content().PaddingVertical(14).Column(col =>
                {
                    col.Spacing(12);
                    col.Item().Background(lightBg).Padding(12).Text(CleanPdf(isEn ? rec.ScoutingSummaryEn : rec.ScoutingSummaryFr)).FontSize(9.8f).LineHeight(1.4f);

                    col.Item().Row(r =>
                    {
                        void StatBox(string lbl, string val)
                        {
                            r.RelativeItem().Border(1).BorderColor(Color.FromHex("#DCE6EE")).Padding(8).Column(c =>
                            {
                                c.Item().Text(lbl).FontSize(8).FontColor(slate);
                                c.Item().PaddingTop(2).Text(val).FontSize(13).Bold().FontColor(teal);
                            });
                        }
                        StatBox(isEn ? "Now StarScore" : "StarScore Actuel", $"{rec.PredictedStarScoreNow:0.0}");
                        r.ConstantItem(8);
                        StatBox(isEn ? "+1 Yr / +3 Yrs" : "Prédiction +1 / +3 ans", $"{rec.PredictedScore1Yr:0.0} → {rec.PredictedScore3Yr:0.0}");
                        r.ConstantItem(8);
                        StatBox(isEn ? "Pro Career Outlook" : "Probabilité Carrière Pro", $"{rec.ProCareerProbabilityPct:0.0}%");
                        r.ConstantItem(8);
                        StatBox(isEn ? "Prime Value Est." : "Valeur Prime Estimée", rec.EstimatedFutureValueEur >= 1_000_000m ? $"{rec.EstimatedFutureValueEur / 1_000_000m:0.#} M€" : $"{rec.EstimatedFutureValueEur:N0} €");
                    });

                    col.Item().Text(isEn ? "Auto-Established AI Scouting Attributes (0–100)" : "Statistiques établies par suivi vidéo IA (0–100)").FontSize(12).Bold();
                    col.Item().Table(t =>
                    {
                        t.ColumnsDefinition(c => { c.RelativeColumn(2); c.RelativeColumn(1); c.RelativeColumn(2); c.RelativeColumn(1); });
                        var pairs = new (string K1, double V1, string K2, double V2)[]
                        {
                            ("Vitesse / Pace", rec.Speed, "Endurance / Stamina", rec.Endurance),
                            ("Technique", rec.Technique, "Dribble", rec.Dribbling),
                            ("Passe / Passing", rec.Passing, "Tir / Shooting", rec.Shooting),
                            ("Vision", rec.Vision, "Tactique / Tactics", rec.Tactics),
                            ("Discipline", rec.Discipline, "Régularité / Consistency", rec.Consistency)
                        };
                        foreach (var p in pairs)
                        {
                            t.Cell().BorderBottom(1).BorderColor(lightBg).Padding(5).Text(p.K1).FontSize(9);
                            t.Cell().BorderBottom(1).BorderColor(lightBg).Padding(5).AlignRight().Text($"{p.V1:0.0}").Bold().FontColor(teal);
                            t.Cell().BorderBottom(1).BorderColor(lightBg).Padding(5).PaddingLeft(14).Text(p.K2).FontSize(9);
                            t.Cell().BorderBottom(1).BorderColor(lightBg).Padding(5).AlignRight().Text($"{p.V2:0.0}").Bold().FontColor(teal);
                        }
                    });

                    col.Item().Background(lightBg).Padding(10).Column(c =>
                    {
                        c.Item().Text($"{(isEn ? "Closest Real Footballer DNA" : "Footballeur pro le plus proche")} : {rec.ClosestRealStarName} ({rec.ClosestRealStarSimilarityPct:0.0}%)").Bold().FontSize(9.5f);
                        c.Item().PaddingTop(3).Text($"{(isEn ? "Target Leagues" : "Championnats cibles recommandés")} : {rec.RecommendedLeagues}").FontSize(9).FontColor(navy);
                        c.Item().PaddingTop(3).Text(rec.EvidenceSummary).FontSize(9).FontColor(slate);
                        c.Item().PaddingTop(3).Text($"{(isEn ? "AI Engine" : "Moteur IA")} : {rec.AnalysisMethod} ({rec.AnalysisConfidencePct:0.0}%)").FontSize(9).FontColor(slate);
                    });

                    col.Item().BorderLeft(3).BorderColor(gold).Background(Color.FromHex("#FFFBF0")).Padding(8).Text(isEn
                        ? "Decision aid only: movement metrics describe the clip and do not track or identify a specific player. Scores and career projections are not validated probabilities; a scout must review the footage."
                        : "Aide à la décision uniquement : les métriques décrivent les mouvements du clip sans identifier ni suivre un joueur précis. Les scores et projections ne sont pas des probabilités validées; une revue scout est nécessaire.")
                        .FontSize(8.2f).Italic().FontColor(slate);
                });
            });
        }).GeneratePdf();
    }
}
