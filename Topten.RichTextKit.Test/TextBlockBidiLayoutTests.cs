using System.Linq;
using Xunit;

namespace Topten.RichTextKit.Test
{
    public class TextBlockBidiLayoutTests
    {
        const float Tolerance = 0.01f;

        // UAX #9 rule L2: runs are reversed by level, from the highest down to the lowest odd one.
        // "123" is level 2 inside the level 1 Hebrew, so it ends up left of it, as in a browser.
        [Fact]
        void NumberAfterRightToLeftTextInLeftToRightParagraph()
        {
            AssertWordsLeftToRight(TextDirection.LTR, "abc שלום 123 def", "abc", "123", "שלום", "def");
        }

        // A left-to-right isolate (LRI ... PDI) in a right-to-left paragraph, holding Hebrew and a
        // number: levels 1 to 4, so every pass of rule L2 is needed.
        [Fact]
        void NestedLevelsInRightToLeftParagraph()
        {
            AssertWordsLeftToRight(TextDirection.RTL, "שלום \u2066abc דוד 12\u2069", "abc", "12", "דוד", "שלום");
        }

        // The space after "שלום" is level 1, but at the wrap it is trailing whitespace, which rule L1
        // puts at the paragraph level: it stays at the end of the line and isn't part of its width.
        [Fact]
        void WrappedLeftToRightParagraph()
        {
            // Arrange
            var text = "abc שלום עולם";
            var tb = CreateTextBlock(TextDirection.LTR, text);
            tb.MaxWidth = MeasureWidth(TextDirection.LTR, "abc שלום") + 1;

            // Act
            tb.Layout();

            // Assert
            Assert.Equal(2, tb.Lines.Count);
            AssertWordsInOrder(tb, text, "abc", "שלום");
            var hebrew = RunAt(tb, text.IndexOf("שלום"));
            var trailingSpace = RunAt(tb, text.IndexOf(" עולם"));
            Assert.True(trailingSpace.XCoord >= Right(hebrew) - Tolerance);
            Assert.Equal(Right(hebrew) - RunAt(tb, 0).XCoord, tb.Lines[0].Width, 2);
        }

        // In a right-to-left paragraph the trailing whitespace at the wrap is at the paragraph level
        // too: it hangs off the left end of the line and isn't part of its width.
        [Fact]
        void WrappedRightToLeftParagraph()
        {
            // Arrange
            var text = "שלום abc def";
            var tb = CreateTextBlock(TextDirection.RTL, text);
            tb.MaxWidth = MeasureWidth(TextDirection.RTL, "שלום abc") + 1;

            // Act
            tb.Layout();

            // Assert
            Assert.Equal(2, tb.Lines.Count);
            AssertWordsInOrder(tb, text, "abc", "שלום");
            var latin = RunAt(tb, text.IndexOf("abc"));
            var trailingSpace = RunAt(tb, text.IndexOf(" def"));
            Assert.True(Right(trailingSpace) <= latin.XCoord + Tolerance);
            Assert.Equal(Right(RunAt(tb, 0)) - latin.XCoord, tb.Lines[0].Width, 2);
        }

        // A left-to-right override in a right-to-left paragraph is embedded above the paragraph
        // level, so the Hebrew on either side of it is reversed as one sequence.
        [Fact]
        void LeftToRightOverrideInRightToLeftParagraph()
        {
            // Arrange
            var tb = new TextBlock() { BaseDirection = TextDirection.RTL };
            tb.AddText("אבג ", PlainStyle);
            tb.AddText("abc", OverrideStyle(TextDirection.LTR));
            tb.AddText(" דהו", PlainStyle);
            var text = "אבג abc דהו";

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "דהו", "abc", "אבג");
        }

        // A right-to-left override is resolved with right-to-left as its base direction: the
        // Latin and number in it are reversed with the Hebrew, as a browser does with
        // <span dir="rtl">. The override's levels used to start from whatever the reused level
        // buffer held (zeros at first), so it was resolved as if it were left-to-right.
        [Fact]
        void RightToLeftOverrideInLeftToRightParagraph()
        {
            // Arrange
            var tb = new TextBlock() { BaseDirection = TextDirection.LTR };
            tb.AddText("x ", PlainStyle);
            tb.AddText("אבג - abc 12", OverrideStyle(TextDirection.RTL));
            tb.AddText(" y", PlainStyle);
            var text = "x אבג - abc 12 y";

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "x", "abc", "אבג", "y");
        }

        // Laying out the same text again gives the same result. The override's levels used to
        // start from the previous layout's values in a reused buffer, so a raised override rose
        // further on every layout until the level wrapped around and the order flipped.
        [Fact]
        void RepeatedLayoutOfOverride()
        {
            var tb = new TextBlock() { BaseDirection = TextDirection.RTL };
            var text = "אבג abc דהו";
            for (int i = 0; i < 300; i++)
            {
                // Arrange
                tb.Clear();
                tb.AddText("אבג ", PlainStyle);
                tb.AddText("abc", OverrideStyle(TextDirection.LTR));
                tb.AddText(" דהו", PlainStyle);

                // Act
                tb.Layout();

                // Assert
                AssertWordsInOrder(tb, text, "דהו", "abc", "אבג");
            }
        }

        // A direction override in the paragraph's own direction is still embedded one level pair
        // higher: UAX #9 rules X2 to X5b give a new embedding the least level of its direction
        // *greater than* the current one, so a left-to-right override in a left-to-right
        // paragraph is level 2, not 0. From outside the override is one neutral, which takes
        // level 1 between the Hebrew words, so all three are reversed as one sequence, as in a
        // browser with <span dir="ltr">.
        [Fact]
        void LeftToRightOverrideInLeftToRightParagraph()
        {
            // Arrange
            var tb = new TextBlock() { BaseDirection = TextDirection.LTR };
            tb.AddText("אבג ", PlainStyle);
            tb.AddText("abc", OverrideStyle(TextDirection.LTR));
            tb.AddText(" דהו", PlainStyle);
            var text = "אבג abc דהו";

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "דהו", "abc", "אבג");
        }

        // The mirror case: a right-to-left override in a right-to-left paragraph is level 3, not
        // 1. From outside it is one neutral, which takes level 2 between the Latin words, so the
        // line reads "abc", the Hebrew, "def" from left to right, as in a browser with
        // <span dir="rtl">.
        [Fact]
        void RightToLeftOverrideInRightToLeftParagraph()
        {
            // Arrange
            var tb = new TextBlock() { BaseDirection = TextDirection.RTL };
            tb.AddText("abc ", PlainStyle);
            tb.AddText("אבג", OverrideStyle(TextDirection.RTL));
            tb.AddText(" def", PlainStyle);
            var text = "abc אבג def";

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "abc", "אבג", "def");
        }

        // An override is embedded relative to the level it has from outside, as one neutral: an
        // isolate's LRI and PDI would be at that level. Where it touches opposite-direction text
        // with same-direction text (or the paragraph's edge) on its other side, that is the
        // paragraph level, so the two are not reversed together.

        // Hebrew prefix attached to a Latin word.
        [Fact]
        void LeftToRightOverrideDirectlyAfterHebrewInLeftToRightParagraph()
        {
            AssertPartsLeftToRight(TextDirection.LTR,
                new[] { Plain("ב"), Override("Windows", TextDirection.LTR), Plain(" xyz") },
                "ב", "Windows", "xyz");
        }

        [Fact]
        void LeftToRightOverrideDirectlyBeforeHebrewInLeftToRightParagraph()
        {
            AssertPartsLeftToRight(TextDirection.LTR,
                new[] { Override("abc", TextDirection.LTR), Plain("אבג xyz") },
                "abc", "אבג", "xyz");
        }

        [Fact]
        void LatinDirectlyBeforeRightToLeftOverrideInRightToLeftParagraph()
        {
            AssertPartsLeftToRight(TextDirection.RTL,
                new[] { Plain("abc"), Override("אבג", TextDirection.RTL), Plain(" דהו") },
                "דהו", "אבג", "abc");
        }

        [Fact]
        void NumberDirectlyBeforeRightToLeftOverrideInRightToLeftParagraph()
        {
            AssertPartsLeftToRight(TextDirection.RTL,
                new[] { Plain("12"), Override("אבג", TextDirection.RTL), Plain(" דהו") },
                "דהו", "אבג", "12");
        }

        [Fact]
        void RightToLeftOverrideDirectlyBeforeLeftToRightOverrideInLeftToRightParagraph()
        {
            AssertPartsLeftToRight(TextDirection.LTR,
                new[] { Override("אבג", TextDirection.RTL), Override("abc", TextDirection.LTR), Plain(" xyz") },
                "אבג", "abc", "xyz");
        }

        [Fact]
        void LeftToRightOverrideDirectlyBeforeRightToLeftOverrideInRightToLeftParagraph()
        {
            AssertPartsLeftToRight(TextDirection.RTL,
                new[] { Override("abc", TextDirection.LTR), Override("אבג", TextDirection.RTL), Plain(" דהו") },
                "דהו", "אבג", "abc");
        }

        // Consecutive runs with the same direction are one isolate, as when part of a
        // <span dir="ltr"> is bold: the two halves aren't swapped.
        [Fact]
        void StyleChangeInsideOverride()
        {
            AssertPartsLeftToRight(TextDirection.RTL,
                new[] { Override("abc ", TextDirection.LTR), (Text: "def", Style: BoldOverrideStyle(TextDirection.LTR)), Plain(" אבג") },
                "אבג", "abc", "def");
        }

        // An override that wraps is ordered on each line with what is on that line: the isolate
        // is between the Hebrew words, so each line is reversed as one sequence.
        [Fact]
        void WrappedOverride()
        {
            // Arrange
            var text = "אבג abc def ghi דהו";
            var tb = CreateTextBlock(TextDirection.LTR, Plain("אבג "), Override("abc def ghi", TextDirection.LTR), Plain(" דהו"));
            tb.MaxWidth = MeasureWidth(TextDirection.LTR, "אבג abc def") + 1;

            // Act
            tb.Layout();

            // Assert
            Assert.Equal(2, tb.Lines.Count);
            AssertWordsInOrder(tb, text, "abc", "def", "אבג");
            AssertWordsInOrder(tb, text, "דהו", "ghi");
        }

        // An isolate control in an override that isn't closed in it is closed at its end, as by
        // a browser at the end of a <span dir>: the text after the override isn't in the isolate.
        [Fact]
        void UnclosedIsolateInsideOverride()
        {
            AssertPartsLeftToRight(TextDirection.LTR,
                new[] { Override("\u2066abc", TextDirection.RTL), Plain(" אבג def") },
                "abc", "אבג", "def");
        }

        // A PDI in an override with no isolate control to close in it doesn't end the override.
        [Fact]
        void UnmatchedPopDirectionalIsolateInsideOverride()
        {
            AssertPartsLeftToRight(TextDirection.LTR,
                new[] { Override("abc\u2069 def", TextDirection.RTL), Plain(" אבג") },
                "def", "abc", "אבג");
        }

        // An override is shaped on its own, like an isolate in a browser: Arabic in it doesn't
        // join to Arabic after it, which is elsewhere on the line.
        [Fact]
        void OverrideIsShapedSeparatelyFromTextAfterIt()
        {
            // Arrange
            var tb = CreateTextBlock(TextDirection.LTR, Override("ابج", TextDirection.LTR), Plain("دهو"));
            var alone = CreateTextBlock(TextDirection.LTR, Plain("ابج"));

            // Act
            tb.Layout();
            alone.Layout();

            // Assert
            Assert.Equal(alone.FontRuns[0].Glyphs.ToArray(), RunAt(tb, 0).Glyphs.ToArray());
        }

        // Each line is ordered on its own: an override that reaches a line break is at the
        // paragraph level there, whatever is on the far side of the break. Without the break
        // these overrides would be level 2, between the Hebrew words.
        [Fact]
        void LineBreakInsideOverride()
        {
            // Arrange
            var text = "אבג abc\ndef דהו";
            var tb = CreateTextBlock(TextDirection.LTR, Plain("אבג "), Override("abc\ndef", TextDirection.LTR), Plain(" דהו"));

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "אבג", "abc");
            AssertWordsInOrder(tb, text, "def", "דהו");
        }

        [Fact]
        void LineBreakDirectlyAfterOverride()
        {
            // Arrange
            var text = "אבג abc\nדהו";
            var tb = CreateTextBlock(TextDirection.LTR, Plain("אבג "), Override("abc", TextDirection.LTR), Plain("\nדהו"));

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "אבג", "abc");
        }

        [Fact]
        void LineBreakDirectlyBeforeOverride()
        {
            // Arrange
            var text = "אבג\nabc דהו";
            var tb = CreateTextBlock(TextDirection.LTR, Plain("אבג\n"), Override("abc", TextDirection.LTR), Plain(" דהו"));

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "abc", "דהו");
        }

        // Neutrals between an override and a line break don't keep it from the break.
        // That includes punctuation that is only neutral away from a number (separators and
        // terminators: ". , : / + - % $ #") and combining marks after a neutral.
        [Theory]
        [InlineData(" !")]
        [InlineData(".")]
        [InlineData(",")]
        [InlineData(":")]
        [InlineData("/")]
        [InlineData("-")]
        [InlineData("+")]
        [InlineData("%")]
        [InlineData(" $ ")]
        [InlineData("!́")]
        void NeutralsBetweenOverrideAndLineBreak(string neutrals)
        {
            // Arrange
            var text = "אבג abc" + neutrals + "\nדהו";
            var tb = CreateTextBlock(TextDirection.LTR, Plain("אבג "), Override("abc", TextDirection.LTR), Plain(neutrals + "\nדהו"));

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "אבג", "abc");
        }

        [Theory]
        [InlineData("! ")]
        [InlineData("- ")]
        [InlineData(". ")]
        [InlineData("+")]
        [InlineData("% ")]
        [InlineData("!́ ")]
        void NeutralsBetweenLineBreakAndOverride(string neutrals)
        {
            // Arrange
            var text = "אבג\n" + neutrals + "abc דהו";
            var tb = CreateTextBlock(TextDirection.LTR, Plain("אבג\n" + neutrals), Override("abc", TextDirection.LTR), Plain(" דהו"));

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "abc", "דהו");
        }

        // A number between an override and a line break does keep it from the break, like
        // strong text: the override is between the Hebrew and the number on its own line, so
        // it is level 2 and is reversed with them.
        [Theory]
        [InlineData(" 5")]
        [InlineData(" 5%")]
        [InlineData(" $5")]
        [InlineData("-5")]
        void NumberBetweenOverrideAndLineBreak(string number)
        {
            // Arrange
            var text = "אבג abc" + number + "\nדהו";
            var tb = CreateTextBlock(TextDirection.LTR, Plain("אבג "), Override("abc", TextDirection.LTR), Plain(number + "\nדהו"));

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "abc", "אבג");
        }

        // A number at the start of a line doesn't: the Hebrew before the line break is in
        // another paragraph (UAX #9 rule P1), so the number takes the direction of the start of
        // its own paragraph, left to right (rules W2 and W7), and the override stays at the
        // paragraph level.
        [Theory]
        [InlineData("5 ")]
        [InlineData("5% ")]
        [InlineData("5- ")]
        void NumberBetweenLineBreakAndOverride(string number)
        {
            // Arrange
            var text = "אבג\n" + number + "abc דהו";
            var tb = CreateTextBlock(TextDirection.LTR, Plain("אבג\n" + number), Override("abc", TextDirection.LTR), Plain(" דהו"));

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "abc", "דהו");
        }

        // Strong text between an override and a line break does: the override is still between
        // two Hebrew words on its own line, so it is level 2 and all three are reversed as one
        // sequence.
        [Fact]
        void StrongTextBetweenOverrideAndLineBreak()
        {
            // Arrange
            var text = "אבג abc דהו\nזחט";
            var tb = CreateTextBlock(TextDirection.LTR, Plain("אבג "), Override("abc", TextDirection.LTR), Plain(" דהו\nזחט"));

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "דהו", "abc", "אבג");
        }

        // The mirror of LineBreakInsideOverride: without the break the override would be level 3,
        // between the Latin words.
        [Fact]
        void LineBreakInsideRightToLeftOverrideInRightToLeftParagraph()
        {
            // Arrange
            var text = "abc אבג\nדהו def";
            var tb = CreateTextBlock(TextDirection.RTL, Plain("abc "), Override("אבג\nדהו", TextDirection.RTL), Plain(" def"));

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "אבג", "abc");
            AssertWordsInOrder(tb, text, "def", "דהו");
        }

        // Rule L1 puts whitespace at the end of the paragraph at the paragraph level, even inside
        // an override: the spaces after "abc" hang off the left end of the right-to-left line.
        [Fact]
        void WhitespaceAtEndOfOverrideAtEndOfParagraph()
        {
            // Arrange
            var tb = new TextBlock() { BaseDirection = TextDirection.RTL };
            tb.AddText("אבג ", PlainStyle);
            tb.AddText("abc  ", OverrideStyle(TextDirection.LTR));
            var text = "אבג abc  ";

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "abc", "אבג");
            var latin = RunAt(tb, text.IndexOf("abc"));
            var trailingSpace = RunAt(tb, text.IndexOf("  "));
            Assert.True(Right(trailingSpace) <= latin.XCoord + Tolerance);
        }

        // Rule L1 puts whitespace before a paragraph separator at the paragraph level: the space
        // after "שלום" stays to its right, at the end of the line.
        [Fact]
        void WhitespaceBeforeLineBreak()
        {
            // Arrange
            var text = "abc שלום \ndef";
            var tb = CreateTextBlock(TextDirection.LTR, text);

            // Act
            tb.Layout();

            // Assert
            var hebrew = RunAt(tb, text.IndexOf("שלום"));
            var space = RunAt(tb, text.IndexOf(" \n"));
            Assert.True(space.XCoord >= Right(hebrew) - Tolerance);
        }

        // The ellipsis is at the paragraph level, so it ends the line on the paragraph's side.
        [Theory]
        [InlineData(TextDirection.LTR, "abc שלום עולם def", "abc שלום")]
        [InlineData(TextDirection.RTL, "שלום abc def", "שלום abc")]
        void EllipsisWithMixedDirectionText(TextDirection baseDirection, string text, string fits)
        {
            // Arrange
            var tb = CreateTextBlock(baseDirection, text);
            tb.MaxWidth = MeasureWidth(baseDirection, fits) + 1;
            tb.MaxLines = 1;

            // Act
            tb.Layout();

            // Assert
            AssertEllipsisEndsLine(tb, baseDirection);
        }

        // An ellipsis that cuts an override short isn't part of the override's isolate: it ends
        // the line on the paragraph's side.
        [Theory]
        [InlineData(TextDirection.LTR, "abc ", "אבג דהו זחט", TextDirection.RTL, "abc אבג דהו")]
        [InlineData(TextDirection.RTL, "אבג ", "abc def ghi", TextDirection.LTR, "אבג abc def")]
        void EllipsisInsideOverride(TextDirection baseDirection, string plain, string overridden, TextDirection overrideDirection, string fits)
        {
            // Arrange
            var tb = CreateTextBlock(baseDirection, Plain(plain), Override(overridden, overrideDirection));
            tb.MaxWidth = MeasureWidth(baseDirection, fits) + 1;
            tb.MaxLines = 1;

            // Act
            tb.Layout();

            // Assert
            AssertEllipsisEndsLine(tb, baseDirection);
        }

        // With Auto the direction comes from the first strong character outside isolates, so an
        // override at the start doesn't decide it (UAX #9 rules P2 and P3).
        [Fact]
        void AutoDirectionSkipsOverrides()
        {
            AssertPartsLeftToRight(TextDirection.Auto,
                new[] { Override("אבג", TextDirection.RTL), Plain(" abc def") },
                "אבג", "abc", "def");
        }

        // With no strong character outside isolates, Auto is left to right (rule P3).
        [Fact]
        void AutoDirectionWithOnlyOverridesIsLeftToRight()
        {
            AssertPartsLeftToRight(TextDirection.Auto,
                new[] { Override("אבג", TextDirection.RTL), Plain(" - "), Override("דהו", TextDirection.RTL) },
                "אבג", "דהו");
        }

        // Auto takes one direction for the whole text block, from the first strong character in
        // it, and uses it for the later paragraphs too (UAX #9 HL1).
        [Theory]
        [InlineData("abc\nאבג def", "אבג", "def")]
        [InlineData("אבג\nabc דהו", "דהו", "abc")]
        void AutoDirectionComesFromTheFirstParagraph(string text, string left, string right)
        {
            AssertWordsLeftToRight(TextDirection.Auto, text, left, right);
        }

        // Taking the direction off a run between layouts lays the text out as plain text again:
        // nothing is left over from the isolates of the layout before.
        [Fact]
        void OverrideRemovedBetweenLayouts()
        {
            // Arrange
            var text = "אבג abc דהו";
            var tb = CreateTextBlock(TextDirection.LTR, Plain("אבג "), Override("abc", TextDirection.LTR), Plain(" דהו"));
            tb.Layout();
            AssertWordsInOrder(tb, text, "דהו", "abc", "אבג");
            var plain = CreateTextBlock(TextDirection.LTR, text);
            plain.Layout();

            // Act
            tb.ApplyStyle(text.IndexOf("abc"), 3, PlainStyle);
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, "אבג", "abc", "דהו");
            for (int i = 0; i < text.Length; i++)
                Assert.Equal(XCoordOf(plain, i), XCoordOf(tb, i), 2);
        }

        // Hit testing the middle of each code point's caret cluster finds that code point again,
        // next to and inside overrides too: the isolates around them take no room on the line.
        [Theory]
        [InlineData(TextDirection.LTR)]
        [InlineData(TextDirection.RTL)]
        void HitTestFindsEveryCodePointAroundOverrides(TextDirection baseDirection)
        {
            // Arrange
            var parts = new[]
            {
                Plain("אבג "), Override("abc 12", TextDirection.LTR), Override("דהו ", TextDirection.RTL),
                Plain("def\nזחט "), Override("ghi", TextDirection.LTR), Plain(" jkl"),
            };
            var text = string.Concat(parts.Select(p => p.Text));
            var tb = CreateTextBlock(baseDirection, parts);

            // Act
            tb.Layout();

            // Assert
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                    continue;
                Assert.Equal(i, tb.GetCaretInfo(new CaretPosition(i)).CodePointIndex);
                var run = RunAt(tb, i);
                var hit = tb.HitTest(MiddleOf(run, i), run.Line.YCoord + run.Line.Height / 2);
                Assert.Equal(i, hit.OverCodePointIndex);
            }
        }

        static Style PlainStyle => new Style() { FontFamily = "Arial", FontSize = 20 };

        static Style OverrideStyle(TextDirection direction)
        {
            return new Style() { FontFamily = "Arial", FontSize = 20, TextDirection = direction };
        }

        static Style BoldOverrideStyle(TextDirection direction)
        {
            var style = OverrideStyle(direction);
            style.FontWeight = 700;
            return style;
        }

        static TextBlock CreateTextBlock(TextDirection baseDirection, string text)
        {
            var tb = new TextBlock() { BaseDirection = baseDirection };
            tb.AddText(text, PlainStyle);
            return tb;
        }

        internal static (string Text, Style Style) Plain(string text)
        {
            return (text, PlainStyle);
        }

        internal static (string Text, Style Style) Override(string text, TextDirection direction)
        {
            return (text, OverrideStyle(direction));
        }

        internal static TextBlock CreateTextBlock(TextDirection baseDirection, params (string Text, Style Style)[] parts)
        {
            var tb = new TextBlock() { BaseDirection = baseDirection };
            foreach (var part in parts)
                tb.AddText(part.Text, part.Style);
            return tb;
        }

        static void AssertPartsLeftToRight(TextDirection baseDirection, (string Text, Style Style)[] parts, params string[] words)
        {
            // Arrange
            var tb = CreateTextBlock(baseDirection, parts);

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, string.Concat(parts.Select(p => p.Text)), words);
        }

        static float MeasureWidth(TextDirection baseDirection, string text)
        {
            var tb = CreateTextBlock(baseDirection, text);
            tb.Layout();
            return tb.MeasuredWidth;
        }

        static void AssertWordsLeftToRight(TextDirection baseDirection, string text, params string[] words)
        {
            // Arrange
            var tb = CreateTextBlock(baseDirection, text);

            // Act
            tb.Layout();

            // Assert
            AssertWordsInOrder(tb, text, words);
        }

        static void AssertWordsInOrder(TextBlock tb, string text, params string[] words)
        {
            var actual = words.OrderBy(w => RunAt(tb, text.IndexOf(w)).XCoord).ToArray();
            Assert.Equal(words, actual);
        }

        static void AssertEllipsisEndsLine(TextBlock tb, TextDirection baseDirection)
        {
            var runs = tb.Lines[0].Runs;
            var ellipsis = runs.Single(r => r.RunKind == FontRunKind.Ellipsis);
            var others = runs.Where(r => r != ellipsis).ToList();
            if (baseDirection == TextDirection.LTR)
                Assert.True(ellipsis.XCoord >= others.Max(Right) - Tolerance);
            else
                Assert.True(Right(ellipsis) <= others.Min(r => r.XCoord) + Tolerance);
        }

        static float XCoordOf(TextBlock tb, int codePointIndex)
        {
            return RunAt(tb, codePointIndex).GetXCoordOfCodePointIndex(codePointIndex);
        }

        // The x-coord halfway across a code point (one code point per cluster)
        static float MiddleOf(FontRun run, int codePointIndex)
        {
            var leading = run.GetXCoordOfCodePointIndex(codePointIndex);
            var trailing = codePointIndex + 1 < run.End
                ? run.GetXCoordOfCodePointIndex(codePointIndex + 1)
                : run.Direction == TextDirection.LTR ? Right(run) : run.XCoord;
            return (leading + trailing) / 2;
        }

        static float Right(FontRun fr)
        {
            return fr.XCoord + fr.Width;
        }

        static FontRun RunAt(TextBlock tb, int codePointIndex)
        {
            return tb.Lines.SelectMany(l => l.Runs).Single(r => r.Start <= codePointIndex && codePointIndex < r.End);
        }
    }
}
