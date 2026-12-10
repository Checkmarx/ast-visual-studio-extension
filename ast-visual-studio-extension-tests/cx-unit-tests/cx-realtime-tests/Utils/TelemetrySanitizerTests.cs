using ast_visual_studio_extension.CxExtension.CxAssist.Core;
using Xunit;

namespace ast_visual_studio_extension_tests.cx_unit_tests.cx_realtime_tests.Utils
{
    public class TelemetrySanitizerTests
    {
        [Fact]
        public void SanitizeText_DoubleQuotes_AreReplaced()
        {
            string result = TelemetrySanitizer.SanitizeText("invalid \"foo bar\" value\"");

            Assert.DoesNotContain("\"", result);
            Assert.Equal("invalid 'foo bar' value'", result);
        }

        [Fact]
        public void SanitizeText_NullOrBlank_ReturnsEmpty()
        {
            Assert.Equal(string.Empty, TelemetrySanitizer.SanitizeText(null));
            Assert.Equal(string.Empty, TelemetrySanitizer.SanitizeText("   "));
        }

        [Fact]
        public void SanitizeText_KeepsPlainMessages()
        {
            Assert.Equal("Authentication failed. Reason: invalid credentials",
                TelemetrySanitizer.SanitizeText("Authentication failed. Reason: invalid credentials"));
        }

        [Theory]
        [InlineData("call failed, Authorization: Bearer abc.def.ghi-123")]
        [InlineData("failed with api_key=sk_live_12345")]
        [InlineData("token: abcdef123")]
        [InlineData("password=hunter2 rejected")]
        public void SanitizeText_RedactsCredentials(string text)
        {
            string result = TelemetrySanitizer.SanitizeText(text);

            Assert.Contains("[redacted]", result);
            Assert.DoesNotContain("abc.def.ghi", result);
            Assert.DoesNotContain("sk_live", result);
            Assert.DoesNotContain("abcdef123", result);
            Assert.DoesNotContain("hunter2", result);
        }

        [Fact]
        public void SanitizeText_RedactsLongOpaqueStrings()
        {
            string result = TelemetrySanitizer.SanitizeText("bad key 0123456789abcdef0123456789abcdef0123456789");

            Assert.Equal("bad key [redacted]", result);
        }

        [Fact]
        public void SanitizeText_RemovesLineBreaksAndCapsLength()
        {
            string result = TelemetrySanitizer.SanitizeText("line one\r\nline two");
            Assert.Equal("line one line two", result);

            string longText = new string('a', 10) + " " + new string('b', 1000);
            Assert.True(TelemetrySanitizer.SanitizeText(longText).Length <= TelemetrySanitizer.MAX_LENGTH);
        }
    }
}
