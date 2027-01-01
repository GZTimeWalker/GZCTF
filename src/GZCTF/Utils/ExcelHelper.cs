using GZCTF.Models.Request.Game;
using Microsoft.Extensions.Localization;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;

namespace GZCTF.Utils;

public class ExcelHelper(IStringLocalizer<Program> localizer)
{
    private const string Empty = "<empty>";
    private const string Split = " / ";
    private const string Ignore = "-";
    private const int MaxCellTextLength = 32767;
    private const string TruncatedMark = "…";

    private readonly string[] _commonScoreboardUserHeader =
    [
        localizer[nameof(Resources.Program.Header_Ranking)],
        localizer[nameof(Resources.Program.Header_Team)],
        localizer[nameof(Resources.Program.Header_Captain)],
        localizer[nameof(Resources.Program.Header_Member)],
        localizer[nameof(Resources.Program.Header_Email)],
        localizer[nameof(Resources.Program.Header_PhoneNumber)],
    ];

    readonly string[] _commonScoreboardHeader =
    [
        localizer[nameof(Resources.Program.Header_SolvedNumber)],
        localizer[nameof(Resources.Program.Header_ScoringTime)],
        localizer[nameof(Resources.Program.Header_TotalScore)]
    ];

    private readonly string[] _commonSubmissionHeader =
    [
        localizer[nameof(Resources.Program.Header_SubmitStatus)],
        localizer[nameof(Resources.Program.Header_SubmitTime)],
        localizer[nameof(Resources.Program.Header_Team)],
        localizer[nameof(Resources.Program.Header_User)],
        localizer[nameof(Resources.Program.Header_Challenge)],
        localizer[nameof(Resources.Program.Header_SubmitContent)],
        localizer[nameof(Resources.Program.Header_Email)]
    ];

    public MemoryStream GetScoreboardExcel(ScoreboardModel scoreboard, IEnumerable<UserMetadataField> metadataFields)
    {
        if (scoreboard.Items.Values.FirstOrDefault()?.TeamInfo is null)
            throw new ArgumentException(localizer[nameof(Resources.Program.Scoreboard_TeamNotLoaded)]);

        var workbook = new XSSFWorkbook();
        var boardSheet = workbook.CreateSheet(localizer[nameof(Resources.Program.Scoreboard_Title)]);
        var headerStyle = GetHeaderStyle(workbook);
        var challIds = WriteBoardHeader(boardSheet, headerStyle, scoreboard, metadataFields);
        WriteBoardContent(boardSheet, scoreboard, challIds, metadataFields);

        var stream = new MemoryStream();
        workbook.Write(stream, true);
        return stream;
    }

    public MemoryStream GetSubmissionExcel(IEnumerable<Submission> submissions)
    {
        var workbook = new XSSFWorkbook();
        var subSheet = workbook.CreateSheet(localizer[nameof(Resources.Program.Scoreboard_AllSubmissions)]);
        var headerStyle = GetHeaderStyle(workbook);
        WriteSubmissionHeader(subSheet, headerStyle);
        WriteSubmissionContent(subSheet, submissions);

        var stream = new MemoryStream();
        workbook.Write(stream, true);
        return stream;
    }

    private static ICellStyle GetHeaderStyle(XSSFWorkbook workbook)
    {
        var style = workbook.CreateCellStyle();
        var boldFontStyle = workbook.CreateFont();

        boldFontStyle.IsBold = true;
        style.SetFont(boldFontStyle);
        style.BorderBottom = BorderStyle.Medium;
        style.VerticalAlignment = VerticalAlignment.Center;
        style.Alignment = HorizontalAlignment.Center;

        return style;
    }

    private void WriteSubmissionHeader(ISheet sheet, ICellStyle style)
    {
        var row = sheet.CreateRow(0);
        var colIndex = 0;

        foreach (var col in _commonSubmissionHeader)
        {
            var cell = row.CreateCell(colIndex++);
            cell.SetCellValue(col);
            cell.CellStyle = style;
        }
    }

    private void WriteSubmissionContent(ISheet sheet, IEnumerable<Submission> submissions)
    {
        var rowIndex = 1;

        foreach (var item in submissions)
        {
            var colIndex = 0;
            var row = sheet.CreateRow(rowIndex);
            row.CreateCell(colIndex++).SetCellValue(item.Status.ToShortString(localizer));
            row.CreateCell(colIndex++).SetCellValue(item.SubmitTimeUtc.ToString("u"));
            row.CreateCell(colIndex++).SetCellValue(item.TeamName);
            row.CreateCell(colIndex++).SetCellValue(item.UserName);
            row.CreateCell(colIndex++).SetCellValue(item.ChallengeName);
            row.CreateCell(colIndex++).SetCellValue(item.Answer);
            row.CreateCell(colIndex).SetCellValue(item.User?.Email ?? string.Empty);

            rowIndex++;
        }
    }

    private int[] WriteBoardHeader(ISheet sheet, ICellStyle style, ScoreboardModel scoreboard,
        IEnumerable<UserMetadataField> metadataFields)
    {
        var row = sheet.CreateRow(0);
        var colIndex = 0;
        var challIds = new List<int>();
        var withDiv = scoreboard.Divisions.Count > 0;

        foreach (var col in _commonScoreboardUserHeader)
        {
            var cell = row.CreateCell(colIndex++);
            cell.SetCellValue(col);
            cell.CellStyle = style;

            if (!withDiv || colIndex != 2)
                continue;

            cell = row.CreateCell(colIndex++);
            cell.SetCellValue(localizer[nameof(Resources.Program.Scoreboard_BelongingDivision)]);
            cell.CellStyle = style;
        }

        foreach (var item in metadataFields)
        {
            var cell = row.CreateCell(colIndex++);
            cell.SetCellValue(item.DisplayName);
            cell.CellStyle = style;
        }

        foreach (var col in _commonScoreboardHeader)
        {
            var cell = row.CreateCell(colIndex++);
            cell.SetCellValue(col);
            cell.CellStyle = style;
        }

        foreach (var type in scoreboard.Challenges)
            foreach (var chall in type.Value)
            {
                var cell = row.CreateCell(colIndex++);
                cell.SetCellValue(chall.Title);
                cell.CellStyle = style;
                challIds.Add(chall.Id);
            }

        return challIds.ToArray();
    }

    private static void WriteBoardContent(ISheet sheet, ScoreboardModel scoreboard, int[] challIds,
        IEnumerable<UserMetadataField> metadataFields)
    {
        var rowIndex = 1;
        var withDiv = scoreboard.Divisions.Count > 0;

        foreach (var item in scoreboard.Items.Values)
        {
            var colIndex = 0;
            var row = sheet.CreateRow(rowIndex);

            // rank starts from 1, 0 means unranked
            if (item.Rank == 0)
                row.CreateCell(colIndex++).SetCellValue(Ignore);
            else
                row.CreateCell(colIndex++).SetCellValue(item.Rank);

            row.CreateCell(colIndex++).SetCellValue(item.Name);

            if (withDiv)
            {
                if (item.DivisionId is { } id && scoreboard.Divisions.TryGetValue(id, out var division))
                    row.CreateCell(colIndex++).SetCellValue(division.Name);
                else
                    row.CreateCell(colIndex++).SetCellValue(Ignore);
            }

            row.CreateCell(colIndex++).SetCellValue(TakeIfNotEmpty(item.TeamInfo?.Captain?.UserName));

            var members = item.Participants ?? [];

            row.CreateCell(colIndex++)
                .SetCellValue(JoinCellText(members.Select(m => TakeIfNotEmpty(m.UserName)), Split));
            row.CreateCell(colIndex++)
                .SetCellValue(JoinCellText(members.Select(m => TakeIfNotEmpty(m.Email)), Split));
            row.CreateCell(colIndex++)
                .SetCellValue(JoinCellText(members.Select(m => TakeIfNotEmpty(m.PhoneNumber)), Split));

            // User custom metadata fields
            foreach (var field in metadataFields)
            {
                var values = JoinCellText(members.Select(m => field.GetFieldValue(m.Metadata)), Split);
                row.CreateCell(colIndex++).SetCellValue(values);
            }

            row.CreateCell(colIndex++).SetCellValue(item.SolvedCount);
            row.CreateCell(colIndex++).SetCellValue(item.LastSubmissionTime.ToString("u"));
            row.CreateCell(colIndex++).SetCellValue(item.Score);

            foreach (var challId in challIds)
            {
                var chall = item.SolvedChallenges.SingleOrDefault(c => c.Id == challId);
                row.CreateCell(colIndex++).SetCellValue(chall?.Score ?? 0);
            }

            rowIndex++;
        }
    }

    private static string TakeIfNotEmpty(string? str) => string.IsNullOrWhiteSpace(str) ? Empty : str;

    /// <summary>
    /// Join cell values without exceeding the XLSX cell text limit. NPOI rejects
    /// cells longer than 32767 characters, which joined member values can reach.
    /// </summary>
    internal static string JoinCellText<T>(IEnumerable<T> values, string separator) =>
        TruncateCellText(string.Join(separator, values));

    internal static string TruncateCellText(string value)
    {
        if (value.Length <= MaxCellTextLength)
            return value;

        var length = MaxCellTextLength - TruncatedMark.Length;
        // Never leave a lone high surrogate at the truncation boundary.
        if (length > 0 && char.IsHighSurrogate(value[length - 1]))
            length--;

        return string.Concat(value.AsSpan(0, length), TruncatedMark);
    }
}
