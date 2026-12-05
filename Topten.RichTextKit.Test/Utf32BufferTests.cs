using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Topten.RichTextKit.Utils;
using Xunit;

namespace Topten.RichTextKit.Test
{
    public class Utf32BufferTests
    {
        [Fact]
        public void AddText()
        {
            // Arrange
            var buf = new Utf32Buffer();
            var str = "ab🌐cde";

            // Act
            buf.Add(str);

            // Assert
            Assert.Equal(7, str.Length);
            Assert.Equal(6, buf.Length);
            Assert.Equal(str, buf.ToString());
        }

        [Theory]
        [InlineData("\U00010000", 0x10000)]     // first code point outside plane 0
        [InlineData("\U0001F310", 0x1F310)]     // plane 1
        [InlineData("\U00020BB7", 0x20BB7)]     // plane 2 (CJK Extension B)
        [InlineData("\U00030000", 0x30000)]     // plane 3
        [InlineData("\U000E0067", 0xE0067)]     // plane 14 (tag character, used by subdivision flags)
        [InlineData("\U0010FFFD", 0x10FFFD)]    // plane 16
        [InlineData("\U0010FFFF", 0x10FFFF)]    // last code point (low surrogate 0xDFFF)
        public void AddText_DecodesSurrogatePairs(string str, int expectedCodePoint)
        {
            // Arrange
            var buf = new Utf32Buffer();

            // Act
            buf.Add(str);

            // Assert
            Assert.Equal(1, buf.Length);
            Assert.Equal(expectedCodePoint, buf[0]);
            Assert.Equal(str, buf.ToString());
        }

        // Inputs are escaped (and unescaped in the test) because xUnit can't
        // serialize strings containing unpaired surrogates.
        [Theory]
        [InlineData(@"a\uD83Cb", "a\uFFFDb")]           // high surrogate followed by a non-surrogate
        [InlineData(@"a\uD83C", "a\uFFFD")]             // high surrogate at end of text
        [InlineData(@"a\uD83C\uD83C\uDF10", "a\uFFFD\U0001F310")]   // high surrogate followed by a valid pair
        [InlineData(@"a\uDF10b", "a\uFFFDb")]           // lone low surrogate
        [InlineData(@"\uDF10\uD83C", "\uFFFD\uFFFD")]   // low then high (reversed pair)
        [InlineData(@"a\uDF10\uDF10b", "a\uFFFD\uFFFDb")]    // two low surrogates
        [InlineData(@"a\uD83C\uFF01", "a\uFFFD\uFF01")]       // high surrogate followed by a unit above the low surrogates
        [InlineData(@"a\uD83C\nb", "a\uFFFD\nb")]       // high surrogate followed by a line break
        public void AddText_ReplacesUnpairedSurrogates(string escapedInput, string expected)
        {
            // Arrange
            var input = System.Text.RegularExpressions.Regex.Unescape(escapedInput);
            var buf = new Utf32Buffer();

            // Act
            buf.Add(input);

            // Assert: each unpaired surrogate becomes one U+FFFD...
            Assert.Equal(expected, buf.ToString());

            // ...and offsets still map to the original UTF-16 positions
            Assert.Equal(input.Length, buf.Utf32OffsetToUtf16Offset(buf.Length));
            for (int i32 = 0; i32 < buf.Length; i32++)
            {
                Assert.Equal(i32, buf.Utf16OffsetToUtf32Offset(buf.Utf32OffsetToUtf16Offset(i32)));
            }
        }

        [Fact]
        public void AddSpan_DoesNotReadPastItsEnd()
        {
            // Arrange
            // The span ends after the high surrogate; the low surrogate after it isn't part of the input
            var buf = new Utf32Buffer();
            var span = "\U0001F600".AsSpan(0, 1);

            // Act
            buf.Add(span);

            // Assert
            Assert.Equal("\uFFFD", buf.ToString());
        }

        [Fact]
        public void InsertText()
        {
            // Arrange
            var buf = new Utf32Buffer();
            var strA = "abcd";
            var strB = "xx🌐xx";

            // Act
            buf.Add(strA);
            buf.Insert(2, strB);

            // Assert
            Assert.Equal("abxx🌐xxcd", buf.ToString());
        }

        [Fact]
        public void DeleteText()
        {
            // Arrange
            var buf = new Utf32Buffer();

            // Act
            buf.Add("abxx🌐xxcd");
            buf.Delete(2, 5);

            // Assert
            Assert.Equal("abcd", buf.ToString());
        }

        [Fact]
        public void DeleteTextStart()
        {
            // Arrange
            var buf = new Utf32Buffer();

            // Act
            buf.Add("abxx🌐xxcd");
            buf.Delete(0, 5);

            // Assert
            Assert.Equal("xxcd", buf.ToString());
        }

        [Fact]
        public void DeleteTextEnd()
        {
            // Arrange
            var buf = new Utf32Buffer();

            // Act
            buf.Add("abxx🌐xxcd");
            buf.Delete(4, 5);

            // Assert
            Assert.Equal("abxx", buf.ToString());
        }


        const string mixedString = "This\na\nstring\n🌐 🍪 🍕 🚀\n يتكلّم \n हालाँकि प्रचलित रूप पूज 緳 踥踕 \U00020BB7";


        [Fact]
        public void Map32to16Test()
        {
            // Arrange
            var buf = new Utf32Buffer();

            // Act
            buf.Add(mixedString);

            // Assert
            for (int i32 = 0; i32 < buf.Length; i32++)
            {
                var i16 = buf.Utf32OffsetToUtf16Offset(i32);
                var i32b = buf.Utf16OffsetToUtf32Offset(i16);
                Assert.Equal(i32, i32b);
            }

        }

        [Fact]
        public void Map16to32Test()
        {
            // Arrange
            var buf = new Utf32Buffer();

            // Act
            buf.Add(mixedString);

            // Assert
            for (int i = 0; i < mixedString.Length; i++)
            {
                char ch = mixedString[i];
                var ch32 = buf[buf.Utf16OffsetToUtf32Offset(i)];
                if (ch >= 0xD800 && ch <= 0xDFFF)
                {
                    var chL = mixedString[i+1];
                    Assert.Equal(char.ConvertToUtf32(ch, chL), ch32);
                    i++;
                }
                else if (ch == '\r' && mixedString[i+1] == '\n')
                {
                    Assert.Equal('\n', ch32);
                    i++;
                }
                else
                {
                    Assert.Equal(ch, ch32);
                }
            }
        }

        [Fact]
        public void MapSurrogateToBase()
        {
            // Arrange
            var buf = new Utf32Buffer();

            // Act
            buf.Add(mixedString);

            // Assert
            for (int i = 0; i < mixedString.Length; i++)
            {
                char ch = mixedString[i];
                if ((ch >= 0xDC00 && ch <= 0xDFFF) || (ch == '\n' && mixedString[i-1] == '\r'))
                {
                    int prior = buf.Utf16OffsetToUtf32Offset(i - 1);
                    int current = buf.Utf16OffsetToUtf32Offset(i);
                    Assert.Equal(prior, current);
                }
            }
        }

        [Fact]
        public void ConvertToUtf16()
        {
            // Arrange
            var buf = new Utf32Buffer();

            // Act
            buf.Add(mixedString);
            var str2 = Utf32Utils.FromUtf32(buf.AsSlice());

            // Assert
            Assert.Equal(mixedString.Replace("\r", ""), str2);
        }
    }
}
