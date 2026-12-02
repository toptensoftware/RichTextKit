using System.Linq;
using Topten.RichTextKit.Utils;
using Xunit;

namespace Topten.RichTextKit.Test
{
    public class BidiIsolateAllocationTests
    {
        // TextBlock lays out text direction overrides as isolates on every layout, with
        // several paragraphs. Once its buffers have grown, that should allocate nothing.
        [Fact]
        void ResolvingOverridesAsIsolatesInReusedBuffersAllocatesNothing()
        {
            // Arrange
            var tb = new TextBlock() { BaseDirection = TextDirection.RTL };
            tb.AddText("אבג ", new Style() { TextDirection = TextDirection.RTL });
            tb.AddText("abc (def)\nghi", new Style() { TextDirection = TextDirection.LTR });
            tb.AddText(" 12 ", new Style());
            tb.AddText("דהו\nזחט", new Style() { TextDirection = TextDirection.RTL });
            var styleRuns = tb.StyleRuns.ToList();
            var codePoints = tb.CodePoints.AsSlice();
            var data = new BidiData();
            var bidi = new Bidi();
            var dataLevels = new sbyte[codePoints.Length * 2];
            var levels = new Slice<sbyte>(new sbyte[codePoints.Length]);
            var isolateLevels = new Slice<sbyte>(new sbyte[codePoints.Length]);

            // Act
            long bytesPerCall = Allocations.BytesPerCall(1000, i =>
            {
                data.Init(codePoints, 1);
                data.InsertIsolates(styleRuns);
                var resolved = new Slice<sbyte>(dataLevels, 0, data.Types.Length);
                bidi.ProcessParagraphs(data, resolved);
                data.GetCodePointLevels(resolved, levels, isolateLevels);
            });

            // Assert
            Assert.Equal(0, bytesPerCall);
        }
    }
}
