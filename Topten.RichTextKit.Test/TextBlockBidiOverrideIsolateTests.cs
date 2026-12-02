using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;
using static Topten.RichTextKit.Test.TextBlockBidiLayoutTests;

namespace Topten.RichTextKit.Test
{
    // A Style.TextDirection override should lay out like the same text with the override
    // written as an isolate (LRI or RLI ... PDI), which is what a browser does with
    // <span dir="...">, and each paragraph should be resolved on its own (UAX #9 rules P1
    // and HL3). Every test here lays the text out both ways and compares the visual order.
    //
    // The text is written with overrides in braces: "{L:abc}" is "abc" with a left-to-right
    // override, "{R:abc}" with a right-to-left one. Everything else has no override.
    public class TextBlockBidiOverrideIsolateTests
    {
        const char LRI = '\u2066';
        const char RLI = '\u2067';
        const char PDI = '\u2069';

        // An override has no characters of its own to keep its content apart from the text
        // directly next to it, so content and neighbour at the same level are reversed as one
        // sequence.
        [Theory]
        [InlineData(TextDirection.RTL, "{R:a}b")]
        [InlineData(TextDirection.RTL, "abc{R:de}")]
        [InlineData(TextDirection.LTR, "אבג{R:דה}")]
        void OverrideNextToTextOfTheSameLevel(TextDirection baseDirection, string markup)
        {
            AssertMatchesIsolates(baseDirection, markup);
        }

        // The same with neutrals and numbers in or next to the override.
        [Theory]
        [InlineData(TextDirection.LTR, "א{R:,}")]
        [InlineData(TextDirection.LTR, "{R:.}א")]
        [InlineData(TextDirection.LTR, "א{R:!}")]
        [InlineData(TextDirection.LTR, "א{R:%}")]
        [InlineData(TextDirection.LTR, "א{R:1}")]
        [InlineData(TextDirection.LTR, "{R:2}א")]
        [InlineData(TextDirection.RTL, "c{R:1}")]
        [InlineData(TextDirection.RTL, "{L:c}1 ")]
        [InlineData(TextDirection.RTL, " c{L:2}")]
        [InlineData(TextDirection.RTL, "{L:12}2")]
        [InlineData(TextDirection.LTR, "אבג 5{L:abc} דהו")]
        [InlineData(TextDirection.LTR, "אבג {L:abc}5 דהו")]
        [InlineData(TextDirection.LTR, "אב{L: ג ד}1הaו")]
        void OverrideNextToNeutralOrNumber(TextDirection baseDirection, string markup)
        {
            AssertMatchesIsolates(baseDirection, markup);
        }

        // Two overrides with nothing between them: with different directions they are two
        // isolates; with the same direction they are one, as when part of a <span dir> has
        // another style.
        [Theory]
        [InlineData(TextDirection.RTL, "{R:b}{R:c}")]
        [InlineData(TextDirection.RTL, "{R:b}{L:a}")]
        [InlineData(TextDirection.RTL, "{L:c}{L:-}")]
        [InlineData(TextDirection.RTL, "{L:!}{R:a}")]
        [InlineData(TextDirection.RTL, "{R:2}{L:!}")]
        [InlineData(TextDirection.RTL, "{L:%}{L:2}")]
        [InlineData(TextDirection.RTL, "{L:! }{L:b}")]
        [InlineData(TextDirection.LTR, "{R:! }{R:c}")]
        [InlineData(TextDirection.LTR, "{R:a }{R:,}")]
        [InlineData(TextDirection.LTR, "{R:-}{R: a}")]
        [InlineData(TextDirection.LTR, "{R: .}{R:b}")]
        [InlineData(TextDirection.LTR, "{L:אבג}{L:דה}")]
        [InlineData(TextDirection.LTR, "{R:אבג}{R:דה}")]
        [InlineData(TextDirection.RTL, "{L:abc}{L:de}")]
        [InlineData(TextDirection.RTL, "{R:abc}{R:de}")]
        [InlineData(TextDirection.LTR, "{R:abc}{L:אבג}")]
        [InlineData(TextDirection.RTL, "{L:אבג}{R:abc}")]
        [InlineData(TextDirection.RTL, "{L:a}{L:b}")]
        [InlineData(TextDirection.LTR, "{R:א}{R:ב}")]
        [InlineData(TextDirection.LTR, "אבג {L:abc }{L:def} דהו")]
        void AdjacentOverrides(TextDirection baseDirection, string markup)
        {
            AssertMatchesIsolates(baseDirection, markup);
        }

        // Cases that were right before same-direction overrides were raised above the level
        // around them: the raised override now meets raised text next to it (a number after
        // Hebrew, or Latin at the end of a right-to-left override).
        [Theory]
        [InlineData(TextDirection.RTL, "אבג abc 12 {R:de abc}{L:אבג 12} abc")]
        [InlineData(TextDirection.LTR, "abc אבג de, abc דה{L:דה}12 אבג 12 אבג 12")]
        [InlineData(TextDirection.LTR, "a- גגב{R: בa}{L:ג}  גc")]
        [InlineData(TextDirection.LTR, "ב1{L:ג1}.ג.ג cc1{L:גba}")]
        [InlineData(TextDirection.LTR, "c2א1{L:ב}.ג!ג{L:b1bג}{L:cב1.b}")]
        [InlineData(TextDirection.LTR, "ב באא{L:אג}{R:aג.,},גא%ג")]
        void RaisedOverrideNextToRaisedText(TextDirection baseDirection, string markup)
        {
            AssertMatchesIsolates(baseDirection, markup);
        }

        // Each paragraph is resolved on its own: text beyond a line break affects nothing on
        // this side of it. These have no overrides at all.
        [Theory]
        // Neutrals at the end or start of a line (rules N1 and N2)
        [InlineData(TextDirection.LTR, "אבג !\nדהו")]
        [InlineData(TextDirection.LTR, "אבג\n! דהו")]
        [InlineData(TextDirection.LTR, "אבג -\n- דהו")]
        [InlineData(TextDirection.RTL, "abc !\ndef")]
        [InlineData(TextDirection.RTL, "abc\n! def")]
        // A number after Arabic on the line before (rule W2)
        [InlineData(TextDirection.RTL, "ابج\n12-34")]
        [InlineData(TextDirection.LTR, "ابج\n12-34 abc")]
        // A bracket pair split over two lines (rule N0)
        [InlineData(TextDirection.LTR, "אבג (\nדהו) abc")]
        [InlineData(TextDirection.RTL, "abc (\ndef) אבג")]
        // The direction of a first strong isolate (FSI) in a later paragraph, past a nested isolate
        [InlineData(TextDirection.LTR, "abc\n\u2068\u2066x\u2069 אבג\u2069 def")]
        [InlineData(TextDirection.LTR, "abc\n\u2068{L:x} אבג\u2069 def")]
        void ParagraphsAreResolvedSeparately(TextDirection baseDirection, string markup)
        {
            AssertMatchesIsolates(baseDirection, markup);
        }

        // Line breaks in and around overrides.
        [Theory]
        [InlineData(TextDirection.RTL, "abc {L:אבג\nדהו} def")]
        // Inside an explicit isolate the edge of the paragraph is at the isolate's level
        [InlineData(TextDirection.LTR, "x \u2067אבג {L:abc}\nדהו\u2069 y")]
        [InlineData(TextDirection.RTL, "א \u2066abc {R:אבג}\ndef\u2069 ב")]
        [InlineData(TextDirection.LTR, "x \u2067{L:abc}\nדהו\u2069 y")]
        [InlineData(TextDirection.LTR, "x \u2067אבג\n{L:abc} דהו\u2069 y")]
        [InlineData(TextDirection.RTL, "א \u2066{R:אבג}\n def\u2069 ב")]
        // The other paragraph separators: CR LF, CR on its own, and U+2029
        [InlineData(TextDirection.RTL, "אבג {L:abc\r\nxyz} דהו")]
        [InlineData(TextDirection.LTR, "abc {R:אבג\rזחט} def")]
        [InlineData(TextDirection.LTR, "abc {R:אבג\u2029דהו} def")]
        // An override that holds nothing but the paragraph separator
        [InlineData(TextDirection.LTR, "אבג{L:\n}דהו")]
        [InlineData(TextDirection.LTR, "אבג{L:\r\n}זחט")]
        // The line separator U+2028 breaks the line but not the paragraph, so the isolate
        // carries on over it
        [InlineData(TextDirection.LTR, "abc {R:זחט\u2028דהו} def")]
        [InlineData(TextDirection.RTL, "אבג {L:abc\u2028def} דהו")]
        void LineBreaksAndOverrides(TextDirection baseDirection, string markup)
        {
            AssertMatchesIsolates(baseDirection, markup);
        }

        // Random text, one character at a time, so that overrides touch everything.
        [Fact]
        void RandomCharacters()
        {
            string[] alphabet =
            {
                "a", "b", "c", "a", "b", "c",
                "א", "ב", "ג", "א", "ב", "ג",
                "1", "2",
                " ", " ", " ",
                ".", "-", "!", "%", ",",
                "\n",
            };
            var rnd = new Random(12345);

            AssertRandomTextMatchesIsolates(rnd, () =>
            {
                var sb = new StringBuilder();
                int partCount = rnd.Next(1, 6);
                for (int p = 0; p < partCount; p++)
                    sb.Append(RandomPart(rnd, 1, 5, "", alphabet));
                return sb.ToString();
            });
        }

        // Random text made of whole words, mostly with a space between the parts.
        [Fact]
        void RandomWords()
        {
            string[] words = { "abc", "de", "אבג", "דה", "12", "abc", "אבג" };
            string[] separators = { " ", " ", " ", " ", " ", " ", ", ", ".\n", "\n", "" };
            var rnd = new Random(12345);

            AssertRandomTextMatchesIsolates(rnd, () =>
            {
                var sb = new StringBuilder();
                int partCount = rnd.Next(1, 6);
                for (int p = 0; p < partCount; p++)
                {
                    if (p > 0)
                        sb.Append(separators[rnd.Next(separators.Length)]);
                    sb.Append(RandomPart(rnd, 1, 3, " ", words));
                }
                return sb.ToString();
            });
        }

        static string RandomPart(Random rnd, int minItems, int maxItems, string joiner, string[] items)
        {
            int count = rnd.Next(minItems, maxItems + 1);
            var text = string.Join(joiner, Enumerable.Range(0, count).Select(_ => items[rnd.Next(items.Length)]));
            switch (rnd.Next(4))
            {
                case 0: return "{L:" + text + "}";
                case 1: return "{R:" + text + "}";
                default: return text;
            }
        }

        static void AssertRandomTextMatchesIsolates(Random rnd, Func<string> createMarkup)
        {
            const int count = 3000;
            var failures = new List<string>();
            for (int i = 0; i < count; i++)
            {
                var baseDirection = rnd.Next(2) == 0 ? TextDirection.LTR : TextDirection.RTL;
                var markup = createMarkup();
                var (actual, expected) = LayOutBothWays(baseDirection, markup);
                if (actual != expected)
                    failures.Add($"{baseDirection} \"{Describe(markup)}\": \"{actual}\", expected \"{expected}\"");
            }

            Assert.True(failures.Count == 0,
                $"{failures.Count} of {count} differ from the same text with isolates. The shortest:\n"
                + string.Join("\n", failures.OrderBy(f => f.Length).Take(20)));
        }

        static void AssertMatchesIsolates(TextDirection baseDirection, string markup)
        {
            // Arrange, Act
            var (actual, expected) = LayOutBothWays(baseDirection, markup);

            // Assert
            Assert.Equal(expected, actual);
        }

        // Lays out the text with overrides, and each of its paragraphs with isolates in place
        // of the overrides. Returns the visual order of both, with " / " between the lines.
        static (string Actual, string Expected) LayOutBothWays(TextDirection baseDirection, string markup)
        {
            var parts = ParseMarkup(markup);

            var tb = CreateTextBlock(baseDirection, parts
                .Select(p => p.Direction == TextDirection.Auto ? Plain(p.Text) : Override(p.Text, p.Direction))
                .ToArray());
            tb.Layout();

            var expected = new List<string>();
            foreach (var paragraph in ParagraphsWithIsolates(parts))
            {
                if (paragraph.Length == 0)
                {
                    expected.Add("");
                    continue;
                }
                var oracle = CreateTextBlock(baseDirection, Plain(paragraph));
                oracle.Layout();
                expected.AddRange(oracle.Lines.Select(VisualOrder));
            }

            var actual = tb.Lines.Select(VisualOrder).ToList();
            while (actual.Count < expected.Count)
                actual.Add("");

            return (string.Join(" / ", actual), string.Join(" / ", expected));
        }

        static List<(string Text, TextDirection Direction)> ParseMarkup(string markup)
        {
            var parts = new List<(string Text, TextDirection Direction)>();
            int pos = 0;
            while (pos < markup.Length)
            {
                if (markup[pos] == '{')
                {
                    int end = markup.IndexOf('}', pos);
                    var direction = markup[pos + 1] == 'L' ? TextDirection.LTR : TextDirection.RTL;
                    parts.Add((markup.Substring(pos + 3, end - pos - 3), direction));
                    pos = end + 1;
                }
                else
                {
                    int end = markup.IndexOf('{', pos);
                    if (end < 0)
                        end = markup.Length;
                    parts.Add((markup.Substring(pos, end - pos), TextDirection.Auto));
                    pos = end;
                }
            }
            return parts;
        }

        // The text of each paragraph, with the overrides written as isolates. Consecutive
        // overrides with the same direction are one isolate, and an override that holds a
        // paragraph separator is one isolate in each paragraph.
        static List<string> ParagraphsWithIsolates(List<(string Text, TextDirection Direction)> parts)
        {
            var paragraphs = new List<StringBuilder> { new StringBuilder() };
            var open = TextDirection.Auto;
            foreach (var part in parts)
            {
                if (part.Direction != open)
                    CloseIsolate();

                var pieces = Regex.Split(part.Text, "\r\n|[\r\n\u2029]");
                for (int i = 0; i < pieces.Length; i++)
                {
                    if (i > 0)
                    {
                        CloseIsolate();
                        paragraphs.Add(new StringBuilder());
                    }
                    if (pieces[i].Length == 0)
                        continue;

                    var paragraph = paragraphs[paragraphs.Count - 1];
                    if (part.Direction != open)
                    {
                        paragraph.Append(part.Direction == TextDirection.LTR ? LRI : RLI);
                        open = part.Direction;
                    }
                    paragraph.Append(pieces[i]);
                }
            }
            CloseIsolate();
            return paragraphs.Select(p => p.ToString()).ToList();

            void CloseIsolate()
            {
                if (open != TextDirection.Auto)
                    paragraphs[paragraphs.Count - 1].Append(PDI);
                open = TextDirection.Auto;
            }
        }

        // The visible characters of a line from left to right.
        static string VisualOrder(TextLine line)
        {
            var sb = new StringBuilder();
            foreach (var run in line.Runs.OrderBy(r => r.XCoord))
            {
                var visible = Enumerable.Range(run.Start, run.Length)
                    .Where(i => IsVisible(run.CodePointBuffer[i]))
                    .OrderBy(i => run.GetXCoordOfCodePointIndex(i));
                foreach (var i in visible)
                    sb.Append(char.ConvertFromUtf32(run.CodePointBuffer[i]));
            }
            return sb.ToString();
        }

        // Not whitespace and not a directional formatting character
        static bool IsVisible(int codePoint)
        {
            return !char.IsWhiteSpace(char.ConvertFromUtf32(codePoint), 0)
                && (codePoint < 0x202A || codePoint > 0x202E)
                && (codePoint < 0x2066 || codePoint > 0x2069);
        }

        static string Describe(string markup)
        {
            return markup.Replace("\r", "\\r").Replace("\n", "\\n");
        }
    }
}
