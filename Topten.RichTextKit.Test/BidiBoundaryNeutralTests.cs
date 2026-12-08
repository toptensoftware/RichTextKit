using System;
using System.Linq;
using Topten.RichTextKit.Utils;
using Xunit;

namespace Topten.RichTextKit.Test
{
    // Boundary neutrals (Bidi_Class BN) are removed by UAX #9 rule X9 before the levels
    // are resolved, and then take the level of the character before them.  They must not
    // change the level of the text around them, or a word or emoji sequence with one in
    // it is split into runs that are shaped separately.
    //
    // Code points are written in hex, as most of them can't be seen in an editor:
    //
    //   Boundary neutrals (BN)
    //     U+200D zero width joiner          U+200C zero width non-joiner
    //     U+00AD soft hyphen                U+E0062 to U+E007F tag characters
    //   Emoji (ON)
    //     U+1F468, U+1F469, U+1F467, U+1F466  man, woman, girl, boy, which make a family
    //                                         when joined by U+200D
    //     U+1F3F4 black flag, which makes the flag of England with the tags after it
    //   Letters
    //     U+05D0 to U+05D3, U+05E9, U+05DC  Hebrew (R)
    //     U+0628, U+0645, U+06CC, U+062E, U+0648  Arabic (AL)
    //     U+0061, U+0062  a, b (L)
    //   Others
    //     U+0031, U+0032 digits (EN)        U+002C comma (CS)       U+0025 percent sign (ET)
    //     U+0028, U+0029 parentheses (ON)   U+0020 space (WS)       U+0009 tab (S)
    //     U+000A line feed (B)              U+202B, U+202C  RLE and PDF
    public class BidiBoundaryNeutralTests
    {
        const string Family = "1F468 200D 1F469 200D 1F467 200D 1F466";

        // In the expected levels, x is a level that isn't checked
        [Theory]
        // A ZWJ emoji sequence in a right-to-left paragraph
        [InlineData(Family, 1, "1 1 1 1 1 1 1")]
        // The same inside an embedding, which was already right
        [InlineData("202B " + Family + " 202C", 1, "3 3 3 3 3 3 3 3 3")]
        // An emoji tag sequence, then a letter: the tags are boundary neutrals too
        [InlineData("1F3F4 E0067 E0062 E0065 E006E E0067 E007F 05D0", 1, "1 1 1 1 1 1 1 1")]
        // Other boundary neutrals between neutrals
        [InlineData("1F468 00AD 1F469", 1, "1 1 1")]
        // Between right-to-left letters, in a paragraph of either direction
        [InlineData("05E9 200D 05DC", 1, "1 1 1")]
        [InlineData("05E9 200D 05DC", 0, "1 1 1")]
        [InlineData("0645 06CC 200C 062E 0648", 1, "1 1 1 1 1")]
        [InlineData("0645 06CC 200C 062E 0648", 0, "1 1 1 1 1")]
        // Several in a row
        [InlineData("05E9 200D 200C 00AD 05DC", 0, "1 1 1 1 1")]
        // After the last letter, where a joiner changes the letter's joining form
        [InlineData("0628 200D", 0, "1 1")]
        // Before the first letter there is no character for it to follow, so it is at
        // the paragraph level
        [InlineData("200D 0628", 1, "1 1")]
        [InlineData("200D 0628", 0, "0 1")]
        // Between left-to-right letters
        [InlineData("0061 00AD 0062", 0, "0 0 0")]
        [InlineData("0061 00AD 0062", 1, "2 2 2")]
        // The spaces on either side of one are a single sequence of neutrals between
        // the two letters (rule N1)
        [InlineData("05D0 0020 200D 0020 05D1", 0, "1 1 1 1 1")]
        // Before a tab, which rule L1 puts at the paragraph level.  The level of the
        // boundary neutral itself is up to the implementation here.
        [InlineData("05D0 200D 0009 05D1", 0, "1 x 0 1")]
        // Rule W5 sees the percent sign as next to the number, so it is part of it
        [InlineData("05D0 0031 00AD 0025", 1, "1 2 2 2")]
        // Rule W4 sees the comma as between the two digits, so it is part of the number
        [InlineData("0031 00AD 002C 0032", 1, "2 2 2 2")]
        // Rule N0: the parentheses take the direction of the text inside them
        [InlineData("05D0 0028 05D1 200D 05D2 0029 05D3", 0, "1 1 1 1 1 1 1")]
        // With no strong character, the paragraph is left-to-right (auto is 2)
        [InlineData(Family, 2, "0 0 0 0 0 0 0")]
        void BoundaryNeutralsDontChangeLevels(string codePoints, sbyte paragraphLevel, string expectedLevels)
        {
            // Arrange
            var data = new BidiData();
            data.Init(new Slice<int>(ParseCodePoints(codePoints)), paragraphLevel);
            var levels = new Slice<sbyte>(new sbyte[data.Types.Length]);

            // Act
            new Bidi().Process(data, levels);

            // Assert
            Assert.Equal(expectedLevels, DescribeLevels(levels, expectedLevels));
        }

        // TextBlock resolves each paragraph on its own, with ProcessParagraphs
        [Theory]
        [InlineData("05E9 200D 05DC 000A " + Family, 1, "1 1 1 1 1 1 1 1 1 1 1")]
        // One that starts a paragraph is at the paragraph level, whatever came before
        [InlineData("05D0 000A 200D 0061", 0, "1 0 0 0")]
        [InlineData("0061 000A 200D 05D0", 1, "2 1 1 1")]
        void BoundaryNeutralsDontChangeLevelsInSeveralParagraphs(string codePoints, sbyte paragraphLevel, string expectedLevels)
        {
            // Arrange
            var data = new BidiData();
            data.Init(new Slice<int>(ParseCodePoints(codePoints)), paragraphLevel);
            var levels = new Slice<sbyte>(new sbyte[data.Types.Length]);

            // Act
            new Bidi().ProcessParagraphs(data, levels);

            // Assert
            Assert.Equal(expectedLevels, DescribeLevels(levels, expectedLevels));
        }

        // One direction for the whole sequence, so that it is shaped as one run and the
        // font can draw it as a single emoji
        [Theory]
        [InlineData(Family, TextDirection.RTL, TextDirection.RTL)]
        [InlineData(Family, TextDirection.LTR, TextDirection.LTR)]
        [InlineData("05E9 200D 05DC", TextDirection.RTL, TextDirection.RTL)]
        [InlineData("05E9 200D 05DC", TextDirection.LTR, TextDirection.RTL)]
        [InlineData("0645 06CC 200C 062E 0648", TextDirection.LTR, TextDirection.RTL)]
        void TextBlockKeepsTextWithBoundaryNeutralInOneDirection(string codePoints, TextDirection baseDirection, TextDirection expected)
        {
            // Arrange
            var tb = new TextBlock() { BaseDirection = baseDirection };
            tb.AddText(new Slice<int>(ParseCodePoints(codePoints)), new Style() { FontSize = 20 });

            // Act
            var directions = tb.FontRuns.Select(r => r.Direction).Distinct().ToArray();

            // Assert
            Assert.Equal(new[] { expected }, directions);
        }

        // A text direction override is laid out as an isolate, which takes a different
        // path through BidiData.  The isolate ends with its paragraph, so the paragraph
        // after it has a boundary neutral and no isolate.
        [Fact]
        void TextBlockKeepsDirectionInParagraphAfterOverride()
        {
            // Arrange
            var tb = new TextBlock() { BaseDirection = TextDirection.RTL };
            tb.AddText("abc\n", new Style() { FontSize = 20, TextDirection = TextDirection.LTR });
            tb.AddText(new Slice<int>(ParseCodePoints(Family)), new Style() { FontSize = 20 });

            // Act
            var familyRuns = tb.FontRuns.Where(r => r.Start >= 4).ToList();

            // Assert
            Assert.Equal(new[] { TextDirection.RTL }, familyRuns.Select(r => r.Direction).Distinct().ToArray());
            Assert.Equal(7, familyRuns.Sum(r => r.Length));
        }

        // A ZWJ emoji sequence is shaped into the same glyphs whichever way the paragraph
        // runs.  Split into runs, the font can't join it: each person is drawn separately.
        // Which font draws it depends on the machine, so the two layouts are compared.
        [Theory]
        [InlineData(Family)]
        [InlineData("05E9 0020 " + Family + " 0020 05DC")]
        void ZwjSequenceIsShapedTheSameInRightToLeftParagraph(string codePoints)
        {
            // Arrange
            var ltr = CreateTextBlock(codePoints, TextDirection.LTR);
            var rtl = CreateTextBlock(codePoints, TextDirection.RTL);
            int familyStart = Array.IndexOf(ParseCodePoints(codePoints), 0x1F468);
            float widthOfPeopleApart = Family.Split(" 200D ").Sum(person => CreateTextBlock(person, TextDirection.LTR).MeasuredWidth);

            // Act
            var ltrRun = ltr.FontRuns.Single(r => r.Start <= familyStart && familyStart < r.End);
            var rtlRun = rtl.FontRuns.Single(r => r.Start <= familyStart && familyStart < r.End);

            // Assert
            Assert.Equal(7, ltrRun.Length);
            Assert.Equal(7, rtlRun.Length);
            Assert.Equal(TextDirection.RTL, rtlRun.Direction);
            Assert.Equal(ltrRun.Glyphs.ToArray().OrderBy(g => g), rtlRun.Glyphs.ToArray().OrderBy(g => g));

            // Equal glyphs only show the family was joined if the font joins it at all.
            // That needs an emoji font with the family in it, as Segoe UI Emoji has.
            Assert.True(rtlRun.Width < widthOfPeopleApart * 0.75f,
                $"The family is {rtlRun.Width} wide and the four people apart are {widthOfPeopleApart}, so the font didn't join them");
        }

        static TextBlock CreateTextBlock(string codePoints, TextDirection baseDirection)
        {
            var tb = new TextBlock() { BaseDirection = baseDirection };
            tb.AddText(new Slice<int>(ParseCodePoints(codePoints)), new Style() { FontSize = 20 });
            return tb;
        }

        static int[] ParseCodePoints(string codePoints)
        {
            return codePoints.Split(' ').Select(x => Convert.ToInt32(x, 16)).ToArray();
        }

        // The levels as text, with x wherever the expected levels have one
        static string DescribeLevels(Slice<sbyte> levels, string expectedLevels)
        {
            var expected = expectedLevels.Split(' ');
            return string.Join(" ", levels.ToArray().Select((level, i) => i < expected.Length && expected[i] == "x" ? "x" : level.ToString()));
        }
    }
}
