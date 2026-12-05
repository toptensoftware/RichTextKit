using System.Text.RegularExpressions;
using Xunit;

namespace Topten.RichTextKit.Test
{
    // An unpaired surrogate is one code point (U+FFFD), so it maps to one character of the
    // original string and leaves the character after it alone.
    // Inputs are escaped (and unescaped in the test) because xUnit can't serialize strings
    // containing unpaired surrogates.
    public class TextBlockUnpairedSurrogateTests
    {
        [Theory]
        [InlineData(@"ab\uDE00cd")]     // lone low surrogate
        [InlineData(@"ab\uD83Dcd")]     // high surrogate followed by a letter
        [InlineData(@"abc\uD83D")]      // high surrogate at end of text
        void EndCodePointMapsToEndOfString(string escapedInput)
        {
            // Arrange
            var input = Regex.Unescape(escapedInput);
            var tb = BuildBlock(input);

            // Act
            var end = tb.CodePointToCharacterIndex(tb.Length);

            // Assert
            Assert.Equal(input.Length, end);
        }

        [Fact]
        void LineBreakAfterHighSurrogateStartsANewLine()
        {
            // Arrange
            var input = Regex.Unescape(@"ab\uD83D\ncd");

            // Act
            var tb = BuildBlock(input);

            // Assert
            Assert.Equal(2, tb.Lines.Count);
        }

        static TextBlock BuildBlock(string text)
        {
            var tb = new TextBlock();
            tb.AddText(text, new Style() { FontFamily = "Arial", FontSize = 20 });
            return tb;
        }
    }
}
