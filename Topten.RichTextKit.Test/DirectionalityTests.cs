using System;
using System.Linq;
using Xunit;

namespace Topten.RichTextKit.Test
{
    public class DirectionalityTests
    {
        [Fact]
        void OnlyLriRliAndFsiAreIsolateInitiators()
        {
            var initiators = Enum.GetValues(typeof(Directionality))
                .Cast<Directionality>()
                .Where(type => type.IsIsolateInitiator())
                .ToArray();

            Assert.Equal(new[] { Directionality.LRI, Directionality.RLI, Directionality.FSI }, initiators);
        }
    }
}
