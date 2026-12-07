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
    //   U+200D zero width joiner (BN)       U+1F468, U+1F469, U+1F467, U+1F466
    //   U+200C zero width non-joiner (BN)     man, woman, girl, boy (ON), which make
    //   U+00AD soft hyphen (BN)               a family when joined by U+200D
    //   U+202B, U+202C  RLE and PDF         U+05D0, U+05E9, U+05DC  Hebrew letters (R)
    //   U+0031 digit one (EN)               U+0645, U+06CC, U+062E, U+0648  Arabic letters (AL)
    //   U+0025 percent sign (ET)            U+0061, U+0062  a, b (L)
    public class BidiBoundaryNeutralTests
    {
        const string Family = "1F468 200D 1F469 200D 1F467 200D 1F466";

        [Theory]
        // A ZWJ emoji sequence in a right-to-left paragraph
        [InlineData(Family, 1, "1 1 1 1 1 1 1")]
        // The same inside an embedding, which was already right
        [InlineData("202B " + Family + " 202C", 1, "3 3 3 3 3 3 3 3 3")]
        // Other boundary neutrals between neutrals
        [InlineData("1F468 00AD 1F469", 1, "1 1 1")]
        // Between right-to-left letters, in a paragraph of either direction
        [InlineData("05E9 200D 05DC", 1, "1 1 1")]
        [InlineData("05E9 200D 05DC", 0, "1 1 1")]
        [InlineData("0645 06CC 200C 062E 0648", 1, "1 1 1 1 1")]
        [InlineData("0645 06CC 200C 062E 0648", 0, "1 1 1 1 1")]
        // After the last letter, where it changes the letter's joining form
        [InlineData("05D0 200D", 0, "1 1")]
        // Between left-to-right letters
        [InlineData("0061 00AD 0062", 0, "0 0 0")]
        [InlineData("0061 00AD 0062", 1, "2 2 2")]
        // Rule W5 sees the percent sign as next to the number, so it is part of it
        [InlineData("05D0 0031 00AD 0025", 1, "1 2 2 2")]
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
            Assert.Equal(expectedLevels, string.Join(" ", levels.ToArray()));
        }

        // TextBlock resolves each paragraph on its own, with ProcessParagraphs
        [Fact]
        void BoundaryNeutralsDontChangeLevelsInSeveralParagraphs()
        {
            // Arrange
            var data = new BidiData();
            data.Init(new Slice<int>(ParseCodePoints("05E9 200D 05DC 000A " + Family)), 1);
            var levels = new Slice<sbyte>(new sbyte[data.Types.Length]);

            // Act
            new Bidi().ProcessParagraphs(data, levels);

            // Assert
            Assert.Equal("1 1 1 1 1 1 1 1 1 1 1", string.Join(" ", levels.ToArray()));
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

        // A ZWJ emoji sequence is shaped into the same glyphs whichever way the paragraph
        // runs.  Split into runs, the font can't join it: each person is drawn separately.
        // Which font draws it depends on the machine, so the two layouts are compared.
        [Theory]
        [InlineData(Family)]
        [InlineData("05E9 0020 " + Family + " 0020 05DC")]
        void ZwjSequenceIsShapedTheSameInRightToLeftParagraph(string codePoints)
        {
            // Arrange
            var text = new Slice<int>(ParseCodePoints(codePoints));
            var style = new Style() { FontSize = 20 };
            var ltr = new TextBlock() { BaseDirection = TextDirection.LTR };
            ltr.AddText(text, style);
            var rtl = new TextBlock() { BaseDirection = TextDirection.RTL };
            rtl.AddText(text, style);
            int familyStart = Array.IndexOf(ParseCodePoints(codePoints), 0x1F468);

            // Act
            var ltrRun = ltr.FontRuns.Single(r => r.Start <= familyStart && familyStart < r.End);
            var rtlRun = rtl.FontRuns.Single(r => r.Start <= familyStart && familyStart < r.End);

            // Assert
            Assert.Equal(7, ltrRun.Length);
            Assert.Equal(7, rtlRun.Length);
            Assert.Equal(TextDirection.RTL, rtlRun.Direction);
            Assert.Equal(ltrRun.Glyphs.ToArray().OrderBy(g => g), rtlRun.Glyphs.ToArray().OrderBy(g => g));
        }

        static int[] ParseCodePoints(string codePoints)
        {
            return codePoints.Split(' ').Select(x => Convert.ToInt32(x, 16)).ToArray();
        }
    }
}
