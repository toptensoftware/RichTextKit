using System;
using System.Linq;
using Topten.RichTextKit.Utils;
using Xunit;

namespace Topten.RichTextKit.Test
{
    // Rule N0: a non-spacing mark (NSM) straight after a paired bracket that N0 gave a
    // direction takes that direction too.  That is a resolved type: the types passed in
    // must be left as they were.
    //
    //   U+0028, U+0029 parentheses (ON)   U+0301 combining acute accent (NSM)
    //   U+0061, U+0062 a, b (L)           U+05D0, U+05D1 Hebrew (R)
    public class BidiPairedBracketTests
    {
        [Theory]
        // After the opening bracket
        [InlineData("0061 0028 0301 0062 0029", 0, "0 0 0 0 0")]
        [InlineData("05D0 0028 0301 05D1 0029", 0, "1 1 1 1 1")]
        [InlineData("05D0 0028 0301 05D1 0029", 1, "1 1 1 1 1")]
        // After the closing bracket
        [InlineData("05D0 0028 05D1 0029 0301", 0, "1 1 1 1 1")]
        void NonSpacingMarkAfterBracketTakesItsDirection(string codePoints, sbyte paragraphLevel, string expectedLevels)
        {
            // Arrange
            var data = new BidiData();
            data.Init(new Slice<int>(ParseCodePoints(codePoints)), paragraphLevel);
            var typesBefore = data.Types.ToArray();
            var levels = new Slice<sbyte>(new sbyte[data.Types.Length]);

            // Act
            new Bidi().Process(data, levels);

            // Assert
            Assert.Equal(expectedLevels, string.Join(" ", levels.ToArray()));
            Assert.Equal(typesBefore, data.Types.ToArray());
        }

        static int[] ParseCodePoints(string codePoints)
        {
            return codePoints.Split(' ').Select(x => Convert.ToInt32(x, 16)).ToArray();
        }
    }
}
