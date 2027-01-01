using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using GZCTF.Models.Data;
using GZCTF.Models.Request.Game;
using GZCTF.Utils;
using NPOI.XSSF.UserModel;
using Xunit;

namespace GZCTF.Test.UnitTests.Utils;

public class ExcelHelperTests
{
    private const int MaxCellTextLength = 32767;
    private const string Split = " / ";

    [Fact]
    public void JoinCellText_UnderLimit_ReturnsJoinedValues()
    {
        var result = ExcelHelper.JoinCellText(["alpha", "beta"], Split);

        Assert.Equal("alpha / beta", result);
    }

    [Fact]
    public void JoinCellText_EmptyValues_ReturnsEmptyText()
    {
        var result = ExcelHelper.JoinCellText(Array.Empty<string>(), Split);

        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void JoinCellText_ExactlyAtLimit_IsNotTruncated()
    {
        // 17000 + 3 + 15764 = 32767
        var first = new string('a', 17000);
        var second = new string('b', 15764);

        var result = ExcelHelper.JoinCellText([first, second], Split);

        Assert.Equal(MaxCellTextLength, result.Length);
        Assert.Equal(first + Split + second, result);
    }

    [Fact]
    public void JoinCellText_IncludesSeparatorInLengthCheck()
    {
        // 16382 + 3 + 16382 = 32767, still within limit.
        var within = ExcelHelper.JoinCellText([new string('a', 16382), new string('b', 16382)], Split);
        Assert.Equal(MaxCellTextLength, within.Length);
        Assert.EndsWith("b", within);

        // One more character over the limit must be truncated.
        var over = ExcelHelper.JoinCellText([new string('a', 16382), new string('b', 16383)], Split);
        Assert.Equal(MaxCellTextLength, over.Length);
        Assert.EndsWith("…", over);
    }

    [Fact]
    public void JoinCellText_OverLimit_TruncatesAndMarks()
    {
        var result = ExcelHelper.JoinCellText([new string('a', 17000), new string('b', 17000)], Split);

        Assert.Equal(MaxCellTextLength, result.Length);
        Assert.EndsWith("…", result);
        Assert.StartsWith(new string('a', 17000) + Split, result);
    }

    [Fact]
    public void TruncateCellText_DoesNotSplitSurrogatePair()
    {
        // Truncation would land between the high and low surrogate of the emoji.
        var value = new string('a', MaxCellTextLength - 2) + "😀x";

        var result = ExcelHelper.TruncateCellText(value);

        Assert.True(result.Length <= MaxCellTextLength);
        Assert.EndsWith("…", result);
        Assert.False(char.IsHighSurrogate(result[^2]));
    }

    [Fact]
    public void GetScoreboardExcel_WithLongMetadataValue_TruncatesCellInsteadOfThrowing()
    {
        var helper = new ExcelHelper(Server.StaticLocalizer);
        var longValue = new string('x', 17000);
        var field = new UserMetadataField
        {
            Key = "longText",
            DisplayName = "Long Text",
            Type = UserMetadataFieldType.Text
        };

        var first = new UserInfo
        {
            UserName = "first",
            Email = "first@example.com",
            Metadata = new SortedDictionary<string, JsonDocument?>
            {
                [field.Key] = JsonSerializer.SerializeToDocument(longValue)
            }
        };
        var second = new UserInfo
        {
            UserName = "second",
            Email = "second@example.com",
            Metadata = new SortedDictionary<string, JsonDocument?>
            {
                [field.Key] = JsonSerializer.SerializeToDocument(longValue)
            }
        };
        var scoreboard = new ScoreboardModel
        {
            Items = new Dictionary<int, ScoreboardItem>
            {
                [1] = new ScoreboardItem
                {
                    Id = 1,
                    Name = "Team 1",
                    Rank = 1,
                    Score = 100,
                    TeamInfo = new Team
                    {
                        Id = 1,
                        Name = "Team 1",
                        Captain = new UserInfo { UserName = "captain", Email = "captain@example.com" }
                    },
                    Participants = new HashSet<UserInfo> { first, second }
                }
            },
            Divisions = [],
            Challenges = new Dictionary<ChallengeCategory, IEnumerable<ChallengeInfo>>()
        };

        using var stream = helper.GetScoreboardExcel(scoreboard, [field]);
        stream.Seek(0, SeekOrigin.Begin);

        using var workbook = new XSSFWorkbook(stream);
        var sheet = workbook.GetSheetAt(0);
        var headerRow = sheet.GetRow(0);
        var metadataColumn = -1;

        for (var column = 0; column < headerRow.LastCellNum; column++)
        {
            if (headerRow.GetCell(column)?.StringCellValue != field.DisplayName)
                continue;

            metadataColumn = column;
            break;
        }

        Assert.True(metadataColumn >= 0);

        var cellText = sheet.GetRow(1).GetCell(metadataColumn).StringCellValue;
        Assert.Equal(MaxCellTextLength, cellText.Length);
        Assert.StartsWith(longValue, cellText);
        Assert.EndsWith("…", cellText);
    }
}
