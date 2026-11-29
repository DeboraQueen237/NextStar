using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using NextStar.Domain;
using NextStar.Shared;

namespace NextStar.Infrastructure.Export;

public sealed class ExcelCsvService
{
    public byte[] ExportPlayersExcel(IReadOnlyList<PlayerCardDto> players)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("NextStar Players");

        string[] headers = ["Nom", "Poste", "Club", "Nationalité", "Âge", "StarScore", "Note Base", "Pulse", "Catégorie", "Archétype", "ADN", "Matchs", "Buts", "Passes D.", "Statut", "Valeur Cachée"];
        for (var i = 0; i < headers.Length; i++)
        {
            var cell = ws.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B1F3A");
        }

        for (var r = 0; r < players.Count; r++)
        {
            var p = players[r];
            var row = r + 2;
            ws.Cell(row, 1).Value = p.Name;
            ws.Cell(row, 2).Value = p.Position;
            ws.Cell(row, 3).Value = p.Club;
            ws.Cell(row, 4).Value = p.Nationality;
            ws.Cell(row, 5).Value = p.Age;
            ws.Cell(row, 6).Value = p.Score;
            ws.Cell(row, 7).Value = p.BaseScore;
            ws.Cell(row, 8).Value = p.Trend;
            ws.Cell(row, 9).Value = p.Category;
            ws.Cell(row, 10).Value = p.Archetype;
            ws.Cell(row, 11).Value = p.DnaCode;
            ws.Cell(row, 12).Value = p.Matches;
            ws.Cell(row, 13).Value = p.Goals;
            ws.Cell(row, 14).Value = p.Assists;
            ws.Cell(row, 15).Value = p.Status;
            ws.Cell(row, 16).Value = p.HiddenValueTag;
        }

        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public byte[] ExportPlayersCsv(IReadOnlyList<PlayerCardDto> players)
    {
        var sb = new StringBuilder();
        sb.AppendLine("FirstName,LastName,BirthDate,Nationality,HeightCm,WeightKg,Position,Club,StarScore,DnaCode,Archetype,Status");
        foreach (var p in players)
        {
            var parts = p.Name.Split(' ', 2);
            var first = Escape(parts.ElementAtOrDefault(0) ?? p.Name);
            var last = Escape(parts.ElementAtOrDefault(1) ?? "");
            sb.AppendLine(string.Join(',',
                first, last, p.BirthDate.ToString("yyyy-MM-dd"), Escape(p.Nationality),
                p.HeightCm, p.WeightKg.ToString(CultureInfo.InvariantCulture), p.PositionEnum,
                Escape(p.Club), p.Score.ToString(CultureInfo.InvariantCulture), Escape(p.DnaCode),
                Escape(p.Archetype), p.Status));
        }

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    public (List<CreatePlayerRequest> ValidRows, List<CsvImportRowError> Errors) ParsePlayersCsv(string csvContent)
    {
        var valid = new List<CreatePlayerRequest>();
        var errors = new List<CsvImportRowError>();
        var lines = csvContent.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length <= 1)
        {
            errors.Add(new(1, "", "Le fichier CSV est vide ou ne contient que l'en-tête."));
            return (valid, errors);
        }

        for (var i = 1; i < lines.Length; i++)
        {
            var cols = lines[i].Split([',', ';']).Select(c => c.Trim().Trim('"')).ToArray();
            if (cols.Length < 8)
            {
                errors.Add(new(i + 1, lines[i], "Colonnes insuffisantes (attendu: FirstName,LastName,BirthDate,Nationality,HeightCm,WeightKg,Position,Club)."));
                continue;
            }

            var first = cols[0];
            var last = cols[1];
            if (string.IsNullOrWhiteSpace(first) || string.IsNullOrWhiteSpace(last))
            {
                errors.Add(new(i + 1, $"{first} {last}", "Prénom et nom requis."));
                continue;
            }

            if (!DateOnly.TryParse(cols[2], CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob))
            {
                errors.Add(new(i + 1, $"{first} {last}", $"Date invalide: {cols[2]} (format attendu AAAA-MM-JJ)."));
                continue;
            }

            if (!int.TryParse(cols[4], out var height) || height is < 140 or > 230)
            {
                errors.Add(new(i + 1, $"{first} {last}", $"Taille non plausible: {cols[4]}."));
                continue;
            }

            if (!decimal.TryParse(cols[5], CultureInfo.InvariantCulture, out var weight) || weight is < 35 or > 150)
            {
                errors.Add(new(i + 1, $"{first} {last}", $"Poids non plausible: {cols[5]}."));
                continue;
            }

            if (!Enum.TryParse<PlayerPosition>(cols[6], true, out var pos))
            {
                pos = cols[6].ToLowerInvariant() switch
                {
                    "gardien" or "gardienne" or "gk" => PlayerPosition.Goalkeeper,
                    "défenseur central" or "cb" => PlayerPosition.CentreBack,
                    "latéral" or "latérale" or "fb" => PlayerPosition.FullBack,
                    "milieu défensif" or "dm" => PlayerPosition.DefensiveMidfielder,
                    "relayeur" or "cm" => PlayerPosition.CentralMidfielder,
                    "ailier" or "wg" => PlayerPosition.Winger,
                    _ => PlayerPosition.Striker
                };
            }

            valid.Add(new CreatePlayerRequest(first, last, dob, cols[3], height, weight, pos, null, cols[7]));
        }

        return (valid, errors);
    }

    private static string Escape(string value) =>
        value.Contains(',') || value.Contains('"') ? $"\"{value.Replace("\"", "\"\"")}\"" : value;
}
